/**
 * Imports HTML at the input boundary. Only schema data reaches the editor model.
 */
webexpress.webui.EditorHtml = class {
    /**
     * Renders an add-on. An add-on that builds elements (build) gets its configuration as it
     * is; one that writes markup (renderer) gets it escaped, before the browser can parse it.
     * @param {object} def - The add-on definition.
     * @param {object} data - The configuration.
     * @returns {DocumentFragment} The cleaned content.
     */
    static widget(def, data) {
        if (typeof def.build === "function") {
            const built = document.createDocumentFragment();
            built.appendChild(def.build(data));
            return this.clean(built);
        }
        const safe = {};
        for (const [key, value] of Object.entries(data)) safe[key] = String(value).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;").replace(/'/g, "&#39;");
        const template = document.createElement("template");
        template.innerHTML = typeof def.renderer === "function" ? def.renderer(safe) : def.content || "";
        const fragment = this.clean(template.content || template);
        const result = document.createDocumentFragment();
        while (fragment.firstChild) result.appendChild(fragment.firstChild);
        return result;
    }
    /**
     * Returns the initial content of a container add-on as markup the editor reads.
     * @param {object} def - The add-on definition.
     * @param {object} data - The configuration.
     * @returns {string} The markup.
     */
    static initial(def, data) {
        if (typeof def.build === "function") {
            const built = document.createElement("div");
            built.appendChild(def.build(data || {}));
            return built.innerHTML;
        }
        return typeof def.renderer === "function" ? def.renderer(data) : def.content || "";
    }
    /**
     * Removes executable markup from parsed, still inert HTML. Markup that is shown as it stands
     * rather than read into the model - add-on renderers, stored raw HTML, server-rendered
     * markdown - shares this one policy, so it must run before the nodes join the live document.
     * @param {DocumentFragment|HTMLElement} fragment - The inert parse result.
     * @returns {DocumentFragment|HTMLElement} The same node, cleaned.
     */
    static clean(fragment) {
        // noscript, xmp, template and the other raw text containers are parsed differently once the
        // markup is live, which turns their text into elements no check here has seen
        fragment.querySelectorAll("script,iframe,frame,frameset,object,embed,applet,portal,svg,math,style,link,meta,base,form,"
            + "noscript,noembed,noframes,xmp,plaintext,template,title").forEach(el => el.remove());
        fragment.querySelectorAll("*").forEach(el => {
            for (const attr of Array.from(el.attributes)) {
                const name = attr.name.toLowerCase();
                // every data-wx attribute is an instruction to the framework - an action that opens a
                // dialog at an address, a bind - which content a user wrote must not give; only the
                // editor's own markers stay, which the reading view needs to find its scaffolding
                if (name.startsWith("on") || name === "srcdoc" || name === "formaction" || name === "action"
                    || (name.startsWith("data-wx-") && name !== "data-wx-caret" && name !== "data-wx-focus-new")
                    || ["srcset", "ping", "lowsrc", "dynsrc", "background"].includes(name)) {
                    el.removeAttribute(attr.name);
                    continue;
                }
                if (["src", "href", "xlink:href", "poster"].includes(name) && !webexpress.webui.EditorModel.url(attr.value, name !== "href" && name !== "xlink:href")) el.removeAttribute(attr.name);
                if (name === "style" && /url\s*\(|expression|@import|\\/i.test(attr.value)) el.removeAttribute(attr.name);
            }
        });
        return fragment;
    }
    /**
     * Parses inert HTML so only supported document data reaches transactions.
     * @param {string} html - The HTML received at an input boundary.
     * @param {object} [options={}] - Import policy, including clipboard normalization.
     * @returns {object} The validated document and insertion nodes.
     */
    static read(html, options = {}) {
        const Model = webexpress.webui.EditorModel;
        if (typeof html !== "string" || html.length > Model.MAX_TEXT * 4) throw new RangeError("Invalid editor HTML input.");
        const template = document.createElement("template");
        template.innerHTML = html;
        const root = template.content || template;
        let count = 0;
        const commentIds = new Map();
        const read = (node, marks = {}, depth = 0) => {
            if (++count > Model.MAX_NODES || depth > Model.MAX_DEPTH) throw new RangeError("Editor HTML exceeds its structural limit.");
            if (node.nodeType === 3) return [{ type: "text", text: node.textContent, marks: Model.marks(marks) }];
            if (node.nodeType !== 1) return [];
            const tag = node.tagName.toLowerCase();
            if (["script", "style", "iframe", "object", "embed", "svg", "math", "template", "noscript", "input", "textarea", "select", "button", "form", "meta", "link", "base"].includes(tag)) return [];
            if (node.hasAttribute("data-wx-caret") || node.matches(".wx-editor-placeholder,.wx-drop-marker,.wx-col-resizer,.wx-addon-drag-handle,.wx-addon-settings-btn,.wx-editor-region-handle,.wx-editor-toolbar,.wx-editor-status")) return [];
            if (node.matches(".wx-addon-frame,.wx-addon-inline-frame") && node.getAttribute("data-type") === "table") {
                const table = node.querySelector("table");
                return table ? read(table, marks, depth + 1) : [];
            }
            if (node.matches(".wx-addon-frame,.wx-addon-inline-frame")) {
                const name = node.getAttribute("data-addon-id") || "";
                const def = webexpress.webui.EditorAddOns?.get(name);
                if (!def) {
                    const content = node.querySelector(".wx-addon-body-container");
                    return content ? Array.from(content.childNodes).flatMap(n => read(n, {}, depth + 1)) : [];
                }
                const body = node.querySelector(".wx-addon-body-container,.wx-addon-body-widget");
                const data = {};
                (def.properties ?? []).forEach(prop => {
                    const attribute = "data-" + prop.name.replace(/([a-z0-9])([A-Z])/g, "$1-$2").toLowerCase();
                    data[prop.name] = node.getAttribute(attribute) ?? "";
                });
                return [Model.node("addon", def.isContainer && body ? Array.from(body.childNodes).flatMap(n => read(n, {}, depth + 1)) : [], { name, data, inline: def.type === "inline", container: !!def.isContainer })];
            }
            const kind = node.matches(".wx-editor-instruction") ? "instruction" : node.matches(".wx-mention") ? "mention" : node.matches(".wx-editor-date,.wx-webui-date,.wx-date") ? "date" : null;
            if (kind) return [Model.node("atom", [], { kind, text: node.textContent.trim(), href: node.getAttribute("href"), value: node.getAttribute("data-value") || node.getAttribute("data-id") || "", format: node.getAttribute("data-format") || "" })];
            const inherited = { ...marks };
            if (node.matches(".wx-editor-comment")) {
                let id = node.getAttribute("data-comment-id");
                if (options.clipboard) {
                    if (!commentIds.has(id)) commentIds.set(id, Model.commentId());
                    id = commentIds.get(id);
                }
                inherited.comment = { id, text: node.getAttribute("data-comment-text") ?? undefined };
            }
            const mark = { b: "bold", strong: "bold", i: "italic", em: "italic", u: "underline", ins: "underline", s: "strikethrough", strike: "strikethrough", del: "strikethrough", sup: "superscript", sub: "subscript", code: "code", kbd: "code", samp: "code" }[tag];
            if (mark) inherited[mark] = true;
            if (tag === "a") inherited.link = { href: node.getAttribute("href"), target: node.getAttribute("target") };
            const style = node.style || {};
            if (style.fontWeight === "bold" || Number(style.fontWeight) >= 600) inherited.bold = true;
            if (style.fontStyle === "italic") inherited.italic = true;
            if ((style.textDecoration || style.textDecorationLine || "").includes("underline")) inherited.underline = true;
            if ((style.textDecoration || style.textDecorationLine || "").includes("line-through")) inherited.strikethrough = true;
            if (style.verticalAlign === "super") inherited.superscript = true;
            if (style.verticalAlign === "sub") inherited.subscript = true;
            for (const [prop, name] of [["color", "color"], ["backgroundColor", "background"], ["fontFamily", "font"], ["fontSize", "size"]]) {
                if (style[prop] && (!options.clipboard || name === "color")) inherited[name] = style[prop];
            }
            if (options.clipboard && tag === "font" && node.getAttribute("color")) inherited.color = node.getAttribute("color");
            if (tag === "img") return [Model.node("image", [], { src: node.getAttribute("src"), alt: node.getAttribute("alt"), width: style.width || node.getAttribute("width"), height: style.height || node.getAttribute("height"), align: style.display === "block" ? style.marginLeft === "auto" ? style.marginRight === "auto" ? "center" : "right" : "left" : "inline", link: inherited.link })];
            if (["br", "hr"].includes(tag)) return [Model.node(tag)];
            const children = Array.from(node.childNodes).flatMap(n => read(n, inherited, depth + 1));
            if (node.matches(".wx-editor-row")) return [Model.node("row", children)];
            if (node.matches(".wx-editor-region")) return [Model.node("region", children, { weight: Number(node.getAttribute("data-weight")) || 1 })];
            const attrs = { align: style.textAlign, dir: node.getAttribute("dir"), indent: Math.round((parseFloat(style.marginLeft) || 0) / 40), background: options.clipboard ? "" : style.backgroundColor };
            if (["td", "th"].includes(tag)) Object.assign(attrs, { colspan: Number(node.getAttribute("colspan")), rowspan: Number(node.getAttribute("rowspan")), scope: node.getAttribute("scope") });
            if (tag === "ol") attrs.start = Number(node.getAttribute("start"));
            if (tag === "table") {
                attrs.widths = Array.from(node.querySelectorAll("col")).map(col => parseFloat(col.style.width) || 100);
                for (const key of ["sortable", "filterable"]) attrs[key] = node.getAttribute("data-" + key) === "true";
            }
            if (["colgroup", "col"].includes(tag)) return [];
            if (Model.TEXT_BLOCKS.has(tag)) return [Model.node(tag, children.length === 1 && children[0].type === "br" ? [] : children, attrs)];
            if (Model.CONTAINERS.has(tag) && tag !== "doc" && tag !== "addon") return [Model.node(tag, children, attrs)];
            if (["div", "section", "article", "figure", "figcaption"].includes(tag)) {
                return children.every(n => Model.inline(n)) ? [Model.node("p", children, attrs)] : children;
            }
            return children;
        };
        const raw = Array.from(root.childNodes).flatMap(n => read(n));
        const inline = raw.every(n => Model.inline(n));
        const state = Model.validate({ version: Model.VERSION, doc: Model.node("doc", raw) });
        const content = state.doc.children[0].children[0].children;
        return { state, nodes: inline ? content[0].children : raw.some(n => n.type === "row") ? state.doc.children.flatMap(row => row.children.flatMap(region => region.children)) : content };
    }

    /**
     * Applies registered container capabilities when a saved widget becomes editable.
     * @param {object} state - The validated document read from persisted JSON.
     * @returns {object} The state with editable content initialized where necessary.
     */
    static restoreContainers(state) {
        const Model = webexpress.webui.EditorModel;
        let changed = false;
        for (const { node } of Model.entries(state.doc)) {
            if (node.type !== "addon" || node.attrs.container || node.attrs.inline) continue;
            const def = webexpress.webui.EditorAddOns?.get(node.attrs.name);
            if (!def?.isContainer) continue;
            node.attrs.container = true;
            if (!node.children.length) node.children = this.read(this.initial(def, node.attrs.data)).nodes;
            changed = true;
        }
        return changed ? Model.validate(state) : state;
    }
};

/**
 * Projects model nodes into DOM and maps selection boundaries back to model indices.
 * Rendered wrappers, placeholders and embedded controls are never serialized as content.
 */
webexpress.webui.EditorView = class {
    constructor(editor) { this.editor = editor; this.map = new WeakMap(); this.points = []; }

    /**
     * Rebuilds the projection after a transaction while excluding chrome from exports.
     * @param {object} state - The validated document to project.
     * @param {HTMLElement} root - The element receiving the projected document.
     * @param {boolean} [exporting=false] - Whether the projection is for HTML interchange.
     */
    render(state, root, exporting = false) {
        this.map = new WeakMap(); this.points = []; this._regionNumber = 0;
        this._multipleRegions = state.doc.children.reduce((count, row) => count + (row.type === "row" ? row.children.length : 0), 0) > 1;
        if (!exporting) root.classList.toggle("wx-editor-multiple-regions", this._multipleRegions);
        const fragment = document.createDocumentFragment();
        let pos = 0;
        for (const node of state.doc.children) { fragment.appendChild(this._node(node, pos, exporting)); pos += webexpress.webui.EditorModel.size(node); }
        while (root.firstChild) root.removeChild(root.firstChild);
        root.appendChild(fragment);
        this.map.set(root, { start: 0, end: pos, id: state.doc.id, node: state.doc });
    }

    /**
     * Maps content and editable islands to stable model positions independently of chrome.
     * @param {object} node - The model node to render.
     * @param {number} start - The node's first model position.
     * @param {boolean} exporting - Whether to omit editor-only controls.
     * @returns {Node} The node's DOM projection.
     */
    _node(node, start, exporting) {
        const Model = webexpress.webui.EditorModel, end = start + Model.size(node);
        let element;
        if (node.type === "text") {
            const text = document.createTextNode(node.text);
            element = text;
            const marks = node.marks;
            for (const [key, tag] of [["code", "code"], ["subscript", "sub"], ["superscript", "sup"], ["strikethrough", "s"], ["underline", "u"], ["italic", "em"], ["bold", "strong"]]) if (marks[key]) {
                const wrapper = document.createElement(tag); wrapper.appendChild(element); element = wrapper;
            }
            if (["color", "background", "font", "size"].some(k => marks[k])) {
                const span = document.createElement("span");
                for (const [key, prop] of [["color", "color"], ["background", "backgroundColor"], ["font", "fontFamily"], ["size", "fontSize"]]) if (marks[key]) span.style[prop] = marks[key];
                span.appendChild(element); element = span;
            }
            if (marks.link) element = this._link(element, marks.link);
            if (marks.comment) {
                const span = document.createElement("span");
                span.className = "wx-editor-comment";
                span.setAttribute("data-comment-id", marks.comment.id);
                // an anchor without text belongs to a comment store, which shows the text itself
                if (marks.comment.text) {
                    span.setAttribute("data-comment-text", marks.comment.text);
                    span.setAttribute("title", marks.comment.text);
                }
                span.appendChild(element);
                element = span;
            }
            const entry = { start, end, node, text };
            for (let n = text; n; n = n.parentNode) { this.map.set(n, entry); if (n === element) break; }
            this.points.push({ start, end, text });
            return element;
        }
        if (node.type === "image") {
            element = document.createElement("img");
            element.setAttribute("src", node.attrs.src); element.setAttribute("alt", node.attrs.alt);
            for (const key of ["width", "height"]) if (node.attrs[key]) element.style[key] = node.attrs[key];
            if (node.attrs.align && node.attrs.align !== "inline") {
                element.style.display = "block";
                element.style.marginLeft = ["center", "right"].includes(node.attrs.align) ? "auto" : "";
                element.style.marginRight = ["center", "left"].includes(node.attrs.align) ? "auto" : "";
            }
            this.map.set(element, { start, end, id: node.id, node });
            if (node.attrs.link) element = this._link(element, node.attrs.link);
        } else if (node.type === "atom") {
            // while editing, a mention is content to select rather than an address to follow
            const linked = exporting && node.attrs.href;
            element = document.createElement(linked ? "a" : "span");
            if (linked) webexpress.webui.Url.link(element, node.attrs.href);
            element.className = node.attrs.kind === "mention" ? "wx-mention" : "wx-editor-" + node.attrs.kind;
            element.setAttribute("data-value", node.attrs.value);
            element.setAttribute("data-format", node.attrs.format);
            element.textContent = node.attrs.text;
            element.setAttribute("contenteditable", "false");
        } else if (node.type === "addon") {
            element = this._addon(node, start, exporting);
        } else {
            element = document.createElement(["row", "region"].includes(node.type) ? "div" : node.type);
            const attrs = node.attrs;
            if (node.type === "row") {
                element.className = "wx-editor-row";
                if (!exporting) element.setAttribute("contenteditable", "false");
            }
            if (node.type === "region") {
                element.className = "wx-editor-region";
                element.style.flexGrow = String(attrs.weight || 1);
                element.setAttribute("data-weight", attrs.weight || 1);
                if (!exporting) {
                    element.setAttribute("contenteditable", this.editor?.disabled ? "false" : "true");
                    element.setAttribute("data-wx-editor-owned", "true");
                    element.setAttribute("role", "textbox");
                    element.setAttribute("aria-multiline", "true");
                    const region = webexpress.webui.I18N.translate("webexpress.webui:editor.region.label");
                    const numbered = region + " " + (++this._regionNumber);
                    // the region is what takes the focus, so it carries the name of the field;
                    // its place in the layout matters only beside others, where it is what tells
                    // the regions of an unnamed editor apart
                    const field = this.editor?.fieldName || "";
                    const place = this._multipleRegions ? numbered : "";
                    element.setAttribute("aria-label", [field, place].filter(Boolean).join(", ") || region);
                    element.setAttribute("data-region-label", numbered);
                    if (this._multipleRegions) element.appendChild(this._dragHandle("wx-editor-region-handle", "editor.region.move"));
                }
            }
            if (attrs.align) element.style.textAlign = attrs.align;
            if (attrs.dir) element.setAttribute("dir", attrs.dir);
            if (attrs.indent) element.style.marginLeft = attrs.indent * 40 + "px";
            if (attrs.background) element.style.backgroundColor = attrs.background;
            for (const key of ["colspan", "rowspan", "scope", "start"]) if (attrs[key]) element.setAttribute(key, attrs[key]);
            if (node.type === "table") {
                element.className = "table table-striped table-bordered wx-native-table";
                for (const key of ["sortable", "filterable"]) if (attrs[key]) element.setAttribute("data-" + key, "true");
                if (!exporting) {
                    element.setAttribute("contenteditable", this.editor?.disabled ? "false" : "true");
                    element.setAttribute("data-wx-editor-owned", "true");
                }
                if (attrs.widths?.length) {
                    const cols = document.createElement("colgroup");
                    attrs.widths.forEach(w => { const col = document.createElement("col"); col.style.width = w + "px"; cols.appendChild(col); });
                    element.appendChild(cols);
                }
            }
            let pos = start;
            for (const child of node.children) { element.appendChild(this._node(child, pos, exporting)); pos += Model.size(child); }
            if (Model.TEXT_BLOCKS.has(node.type)) {
                // a trailing line feed opens no line of its own, so the caret behind it needs a filler too
                if (!node.children.length || node.children.at(-1).type === "br" || !exporting && node.type === "pre" && node.children.at(-1).text?.endsWith("\n")) {
                    const filler = document.createElement("br");
                    if (!exporting) filler.setAttribute("data-wx-placeholder", "true");
                    element.appendChild(filler);
                }
                this.points.push({ start, end: end - 1, block: element });
            }
        }
        this.map.set(element, { start, end, id: node.id, node });
        if (node.type === "table" && !exporting) {
            const frame = document.createElement("div");
            frame.className = "wx-addon-frame wx-editor-table-frame card my-3 shadow-sm";
            frame.setAttribute("data-type", "table");
            frame.setAttribute("contenteditable", "false");
            frame.appendChild(this._frameHeader(webexpress.webui.I18N.translate("webexpress.webui:editor.table")));
            const body = document.createElement("div");
            body.className = "card-body p-2 wx-addon-body-container";
            body.appendChild(element); frame.appendChild(body); element = frame;
            this.map.set(frame, { start, end, id: node.id, node });
        }
        if (Model.atomic(node)) this.points.push({ start, end, atom: element });
        return element;
    }

    _link(element, data) {
        const link = document.createElement("a");
        // the address is document content a user wrote; only an allowed scheme is followed
        webexpress.webui.Url.link(link, data.href);
        if (data.target === "_blank") { link.setAttribute("target", "_blank"); link.setAttribute("rel", "noopener noreferrer"); }
        link.appendChild(element);
        return link;
    }

    /**
     * Separates configurable add-on frames from their editable or application-owned bodies.
     * @param {object} node - The validated add-on configuration and child content.
     * @param {number} start - The first model position of the add-on.
     * @param {boolean} exporting - Whether to omit movement and settings controls.
     * @returns {HTMLElement} The projected add-on frame.
     */
    _addon(node, start, exporting) {
        const def = webexpress.webui.EditorAddOns?.get(node.attrs.name);
        const frame = document.createElement(node.attrs.inline ? "span" : "div");
        frame.className = node.attrs.inline ? "wx-addon-inline-frame" : "wx-addon-frame card my-3 shadow-sm";
        frame.setAttribute("data-addon-id", node.attrs.name);
        frame.setAttribute("contenteditable", "false");
        for (const [key, value] of Object.entries(node.attrs.data)) frame.setAttribute("data-" + key.replace(/([a-z0-9])([A-Z])/g, "$1-$2").toLowerCase(), value);
        const body = document.createElement(node.attrs.inline ? "span" : "div");
        body.className = "card-body p-2 " + (node.attrs.container ? "wx-addon-body-container" : "wx-addon-body-widget");
        if (def?.bodyClass) body.classList.add(...def.bodyClass.split(/\s+/).filter(Boolean));
        if (node.attrs.name === "callout") {
            body.setAttribute("data-tone", node.attrs.data.tone || "info");
            body.setAttribute("data-title", node.attrs.data.title || "");
        }
        if (node.attrs.name === "box" && /^#[\da-f]{6}$/i.test(node.attrs.data.borderColor || "")) body.style.setProperty("--wx-box-line-color", node.attrs.data.borderColor);
        if (node.attrs.container) {
            if (node.attrs.name === "code") body.setAttribute("spellcheck", "false");
            body.setAttribute("contenteditable", this.editor?.disabled ? "false" : "true");
            body.setAttribute("data-wx-editor-owned", "true");
            let pos = start;
            node.children.forEach(child => { body.appendChild(this._node(child, pos, exporting)); pos += webexpress.webui.EditorModel.size(child); });
            this.map.set(body, { start, end: pos, node });
        } else if (def) {
            // registered renderers are application code; user HTML never becomes a widget
            body.appendChild(webexpress.webui.EditorHtml.widget(def, node.attrs.data));
        }
        if (!exporting) {
            // an add-on with a title of its own, such as a tab, is told apart by it
            frame.appendChild(this._frameHeader(def?.caption?.(node.attrs.data) || def?.label || node.attrs.name, node.attrs.inline));
        }
        if (!exporting && node.attrs.inline) frame.setAttribute("draggable", "true");
        frame.appendChild(body);
        return frame;
    }

    /**
     * Keeps movement controls outside editable text and identifies their purpose.
     * @param {string} className - The handle class used by delegated drag events.
     * @param {string} label - The translation key describing the movable item.
     * @returns {HTMLElement} The noneditable drag handle.
     */
    _dragHandle(className, label) {
        const handle = document.createElement("span");
        handle.className = className; handle.textContent = "⠿";
        handle.setAttribute("contenteditable", "false");
        handle.setAttribute("draggable", "true");
        handle.title = webexpress.webui.I18N.translate("webexpress.webui:" + label);
        handle.setAttribute("aria-label", handle.title);
        return handle;
    }

    /**
     * Gives tables and add-ons the same movable frame with trailing options.
     * @param {string} title - The visible frame title.
     * @param {boolean} [inline=false] - Whether the frame participates in an inline text run.
     * @returns {HTMLElement} The noneditable frame header.
     */
    _frameHeader(title, inline = false) {
        const header = document.createElement(inline ? "span" : "div");
        header.className = "card-header wx-addon-header";
        header.setAttribute("contenteditable", "false");
        header.appendChild(this._dragHandle("wx-addon-drag-handle", "editor.frame.move"));
        const label = document.createElement("span");
        label.className = "wx-addon-title"; label.textContent = title; header.appendChild(label);
        const options = document.createElement("button");
        options.type = "button";
        options.className = "wx-editor-btn wx-editor-frame-options";
        options.title = webexpress.webui.I18N.translate("webexpress.webui:editor.frame.options");
        options.setAttribute("aria-label", options.title);
        const icon = document.createElement("i");
        icon.className = webexpress.webui.IconSet.resolve("more");
        options.appendChild(icon);
        const menu = document.createElement(inline ? "span" : "div");
        menu.className = "dropdown-menu wx-editor-frame-menu";
        const remove = document.createElement("button");
        remove.type = "button";
        remove.className = "dropdown-item";
        remove.dataset.frameCommand = "delete";
        const trash = document.createElement("i");
        trash.className = webexpress.webui.IconSet.resolve("trash");
        remove.appendChild(trash);
        remove.appendChild(document.createTextNode(" " + webexpress.webui.I18N.translate("webexpress.webui:editor.frame.delete")));
        header.addEventListener("mousedown", event => { this.editor._saveCurrentSelection(); event.preventDefault(); });
        remove.addEventListener("click", () => {
            if (this.editor.disabled) return;
            webexpress.webui.NativeMenu.hide(menu);
            this.editor.removeNode(header.parentElement);
        });
        menu.appendChild(remove);
        header.appendChild(options);
        header.appendChild(menu);
        webexpress.webui.NativeMenu.bind(options, menu);
        return header;
    }

    /** Resolves any descendant of a rendered node to its persistent model key. */
    entry(element) {
        for (let node = element; node; node = node.parentNode) {
            const entry = this.map.get(node);
            if (entry) return entry;
        }
        return null;
    }

    /** DOM element offsets are translated through their mapped child boundaries. */
    index(container, offset) {
        const direct = this.map.get(container);
        if (container?.nodeType === 3 && direct?.text) return direct.start + Math.min(offset, direct.end - direct.start);
        const children = Array.from(container?.childNodes ?? []);
        for (let i = offset; i < children.length; i++) {
            const next = this.map.get(children[i]);
            if (next) return next.start;
        }
        for (let i = Math.min(offset, children.length) - 1; i >= 0; i--) {
            const previous = this.map.get(children[i]);
            if (previous) return previous.end;
        }
        if (direct) return direct.start;
        return null;
    }

    /** Keeps backward selections as anchor/focus pairs rather than ordered ranges. */
    selection(root) {
        const selection = window.getSelection();
        if (!selection?.rangeCount) return null;
        const range = selection.getRangeAt(0);
        const anchorNode = selection.anchorNode ?? range.startContainer, focusNode = selection.focusNode ?? range.endContainer;
        if (!root.contains(anchorNode) || !root.contains(focusNode)) return null;
        const anchor = this.index(anchorNode, selection.anchorOffset ?? range.startOffset), focus = this.index(focusNode, selection.focusOffset ?? range.endOffset);
        return anchor === null || focus === null ? null : { anchor, focus };
    }

    point(index) {
        const text = this.points.find(p => p.text && p.start <= index && p.end >= index);
        if (text) return { node: text.text, offset: index - text.start };
        const block = this.points.find(p => p.block && p.start <= index && p.end >= index);
        const atom = this.points.find(p => p.atom && (p.start === index || p.end === index));
        if (atom && (!block || atom.start >= block.start && atom.end <= block.end)) return { node: atom.atom.parentNode, offset: Array.from(atom.atom.parentNode.childNodes).indexOf(atom.atom) + (index === atom.end ? 1 : 0) };
        if (block) return { node: block.block, offset: index === block.start ? 0 : block.block.childNodes.length };
        if (atom) return { node: atom.atom.parentNode, offset: Array.from(atom.atom.parentNode.childNodes).indexOf(atom.atom) + (index === atom.end ? 1 : 0) };
        const last = this.points.filter(p => p.block).at(-1);
        return last ? { node: last.block, offset: last.block.childNodes.length } : { node: this.editor.getEditorElement(), offset: 0 };
    }

    /** Recreates the caret after all view-only plugin decorations have been applied. */
    restore(selection) {
        const a = this.point(selection.anchor), b = this.point(selection.focus), sel = window.getSelection();
        if (!sel) return;
        if (sel.setBaseAndExtent) sel.setBaseAndExtent(a.node, a.offset, b.node, b.offset);
        else {
            const range = document.createRange(), backward = selection.anchor > selection.focus;
            range.setStart(backward ? b.node : a.node, backward ? b.offset : a.offset);
            range.setEnd(backward ? a.node : b.node, backward ? a.offset : b.offset);
            sel.removeAllRanges(); sel.addRange(range);
        }
    }
};
