/**
 * Owns document validation and editing without depending on a browser or DOM.
 * Positions count UTF-16 code units, one unit per atom and one per text-block end.
 */
webexpress.webui.EditorModel = class {
    static VERSION = 1;
    static MAX_DEPTH = 40;
    static MAX_NODES = 50000;
    static MAX_TEXT = 2000000;
    static _nextId = 0;

    /**
     * Distinguishes the ids this client creates from those of other clients. While documents are
     * shared, two clients counting from the same start would otherwise mint the same node id.
     */
    static idTag = "";
    static TEXT_BLOCKS = new Set(["p", "h1", "h2", "h3", "h4", "h5", "h6", "pre"]);
    static CONTAINERS = new Set(["doc", "row", "region", "blockquote", "ul", "ol", "li", "table", "thead", "tbody", "tfoot", "tr", "td", "th", "addon"]);
    static MISPLACED = new Set(["doc", "row", "region", "li", "thead", "tbody", "tfoot", "tr", "td", "th"]);
    static MARKS = new Set(["bold", "italic", "underline", "strikethrough", "superscript", "subscript", "code", "color", "background", "font", "size", "link", "comment"]);
    static ID = /^n\d{1,15}(?:-[a-z\d]{1,12})?$/;
    static FILE_TYPES = /\.(?:html?|php|aspx?|jsp|md|txt|json|xml|pdf|png|jpe?g|gif|svg|webp|avif|bmp|ico|css|js)$/i;

    /** Keeps caller-owned objects out of transactions and published values. */
    static clone(value) { return JSON.parse(JSON.stringify(value)); }

    /** Produces keys for node-targeted actions that survive a complete render. */
    static node(type, children = [], attrs = {}) {
        return { type, id: this._id(), attrs, children };
    }

    /**
     * Mints a node id unique within this client and, with an id tag, across clients.
     * @returns {string} The id.
     */
    static _id() {
        return "n" + (++this._nextId) + (this.idTag ? "-" + this.idTag : "");
    }

    /** Rejects executable and obfuscated URL schemes at every input boundary. */
    static url(value, image = false) {
        const text = String(value ?? "").trim();
        if (!text || /[\u0000-\u0020\u007f-\u009f\\]/.test(text)) return "";
        if (/^(?:https?:)/i.test(text)) return text;
        if (!image && /^(?:mailto:|tel:)/i.test(text)) return text;
        return !/^[^/?#]*:/.test(text) && !text.startsWith("//") ? text : "";
    }

    /**
     * Completes an address typed into a dialog before url() judges it. Only a bare host gets a
     * scheme, because relative, query and fragment addresses are how internal pages and site files
     * are reached; a first segment ending in a file type stays relative for the same reason.
     * Characters url() rejects are percent-encoded, so a path with spaces stays usable.
     * @param {string} value - The address as entered.
     * @returns {string} The completed address.
     */
    static completeUrl(value) {
        const text = String(value ?? "").trim().replace(/[\u0000- \u007f-\u009f\\]/g, c => encodeURIComponent(c));
        if (/^[\w.+-]+@[\w-]+(?:\.[\w-]+)+$/.test(text)) return "mailto:" + text;
        const segment = text.split(/[/?#]/, 1)[0], host = segment.replace(/:\d{1,5}$/, "");
        const isHost = /^(?:localhost|\d{1,3}(?:\.\d{1,3}){3}|(?:[a-z\d-]+\.)+[a-z]{2,63})$/i.test(host) && (/^www\./i.test(host) || !this.FILE_TYPES.test(host));
        return isHost ? "https://" + text : text;
    }

    /** Restricts CSS values to inert values supported by the document schema. */
    static style(name, value) {
        const text = String(value ?? "").trim();
        if (name === "color" || name === "background") {
            return /^(?:#[\da-f]{3,8}|[a-z]{1,24}|(?:rgb|rgba|hsl|hsla)\([\d\s.,%+-]+\))$/i.test(text) ? text : "";
        }
        if (name === "font") return /^[\w ,'-]{1,100}$/.test(text) ? text : "";
        if (name === "size") return /^(?:\d+(?:\.\d+)?)(?:px|pt|em|rem|%)$/.test(text) ? text : "";
        return "";
    }

    /**
     * Canonicalizes marks so comparisons and persisted annotations use validated values.
     * @param {object} value - The untrusted inline marks supplied by a document or command.
     * @returns {object} The supported marks with inert style and annotation values.
     */
    static marks(value) {
        const result = {};
        for (const name of [...this.MARKS].sort()) {
            const raw = value?.[name];
            if (name === "comment") {
                // the text is optional: a comment store keeps it outside the document and the mark only anchors it
                if (typeof raw?.id === "string" && /^[\w-]{1,100}$/.test(raw.id)) {
                    if (raw.text === undefined) result.comment = { id: raw.id };
                    else if (typeof raw.text === "string" && raw.text.trim()) result.comment = { id: raw.id, text: raw.text.trim().slice(0, 10000) };
                }
            } else if (name === "link") {
                const href = this.url(raw?.href ?? raw);
                if (href) result.link = { href, target: raw?.target === "_blank" ? "_blank" : "" };
            } else if (["color", "background", "font", "size"].includes(name)) {
                const valid = this.style(name, raw);
                if (valid) result[name] = valid;
            } else if (raw === true) result[name] = true;
        }
        if (result.subscript) delete result.superscript;
        return result;
    }

    /** Whitelists structural data before it can become renderable state. */
    static attributes(type, raw = {}) {
        const a = {};
        if (type === "region") a.weight = Math.max(1, Math.min(12, Number(raw.weight) || 1));
        if (["left", "right", "center", "justify", "start", "end"].includes(raw.align)) a.align = raw.align;
        if (["ltr", "rtl"].includes(raw.dir)) a.dir = raw.dir;
        if (Number.isInteger(raw.indent)) a.indent = Math.max(0, Math.min(12, raw.indent));
        if (raw.background && this.style("background", raw.background)) a.background = this.style("background", raw.background);
        if (["td", "th"].includes(type)) {
            for (const key of ["colspan", "rowspan"]) a[key] = Math.max(1, Math.min(100, Math.floor(Number(raw[key]) || 1)));
            if (["row", "col"].includes(raw.scope)) a.scope = raw.scope;
        }
        if (type === "table" && Array.isArray(raw.widths)) a.widths = raw.widths.slice(0, 100).map(w => Math.max(30, Math.min(2000, Number(w) || 100)));
        // written only where they are on, so a table without them is stored as it always was
        if (type === "table") for (const key of ["sortable", "filterable"]) if (raw[key] === true) a[key] = true;
        if (type === "ol") a.start = Math.max(1, Math.min(100000, Math.floor(Number(raw.start) || 1)));
        if (type === "image") {
            a.src = this.url(raw.src, true);
            a.alt = String(raw.alt ?? "").slice(0, 10000);
            for (const key of ["width", "height"]) {
                const v = String(raw[key] ?? "");
                if (/^(?:\d+(?:\.\d+)?|\.\d+)(?:px|%)?$/.test(v) && parseFloat(v) > 0) a[key] = /(?:px|%)$/.test(v) ? v : v + "px";
            }
            if (raw.align === "inline") a.align = "inline";
            const link = this.marks({ link: raw.link }).link;
            if (link) a.link = link;
        }
        if (type === "atom") {
            a.kind = ["instruction", "mention", "date"].includes(raw.kind) ? raw.kind : "instruction";
            for (const key of ["text", "value", "format"]) a[key] = String(raw[key] ?? "").slice(0, 10000);
            const href = a.kind === "mention" ? this.url(raw.href) : "";
            if (href) a.href = href;
        }
        if (type === "addon") {
            // test() would coerce a number or null into a matching string and keep the non-string value
            a.name = typeof raw.name === "string" && /^[\w.-]{1,100}$/.test(raw.name) ? raw.name : "";
            a.inline = raw.inline === true;
            a.container = raw.container === true && !a.inline;
            a.data = {};
            for (const [key, value] of Object.entries(raw.data ?? {}).slice(0, 100)) {
                if (/^[a-z][\w-]{0,80}$/i.test(key) && !["constructor", "prototype", "__proto__"].includes(key) && ["string", "number", "boolean"].includes(typeof value)) a.data[key] = String(value).slice(0, 10000);
            }
        }
        return a;
    }

    /** Normalizes imported JSON once; invalid versions fail without replacing a document. */
    static validate(input) {
        if (!input || input.version !== this.VERSION || input.doc?.type !== "doc") throw new TypeError("Invalid editor state or unsupported version.");
        let count = 0, textSize = 0;
        const ids = new Set();
        const read = (raw, depth) => {
            if (++count > this.MAX_NODES || depth > this.MAX_DEPTH) throw new RangeError("Editor document exceeds its structural limit.");
            if (!raw || typeof raw !== "object") return null;
            if (raw.type === "text") {
                if (typeof raw.text !== "string") return null;
                textSize += raw.text.length;
                if (textSize > this.MAX_TEXT) throw new RangeError("Editor document exceeds its text limit.");
                return { type: "text", text: raw.text, marks: this.marks(raw.marks) };
            }
            if (!this.TEXT_BLOCKS.has(raw.type) && !this.CONTAINERS.has(raw.type) && !["image", "atom", "br", "hr"].includes(raw.type)) return null;
            let id = typeof raw.id === "string" && this.ID.test(raw.id) && !ids.has(raw.id) ? raw.id : this._id();
            while (ids.has(id)) id = this._id();
            this._nextId = Math.max(this._nextId, parseInt(id.slice(1), 10));
            ids.add(id);
            const attrs = this.attributes(raw.type, raw.attrs);
            if (raw.type === "image" && !attrs.src) return null;
            return { type: raw.type, id, attrs, children: this.atomic({ type: raw.type, attrs }) ? [] : (Array.isArray(raw.children) ? raw.children : []).map(n => read(n, depth + 1)).filter(Boolean) };
        };
        const doc = read(input.doc, 0);
        this.normalize(doc);
        const max = this.size(doc);
        const clamp = n => Number.isFinite(n) ? Math.max(0, Math.min(max, Math.floor(n))) : 0;
        return { version: this.VERSION, doc, selection: { anchor: clamp(input.selection?.anchor), focus: clamp(input.selection?.focus) }, storedMarks: input.storedMarks == null ? null : this.marks(input.storedMarks) };
    }

    /** Supplies a reachable caret even when all document content has been removed. */
    static empty() { return this.validate({ version: this.VERSION, doc: this.node("doc", [this.node("p")]) }); }

    /** Atom descendants belong to their control, never to the text editor. */
    static atomic(node) { return ["image", "atom", "br", "hr"].includes(node.type) || node.type === "addon" && !node.attrs.container; }
    static inline(node) { return ["text", "image", "atom", "br"].includes(node.type) || node.type === "addon" && node.attrs.inline; }
    static size(node) { return node.type === "text" ? node.text.length : this.atomic(node) ? 1 : (node.children ?? []).reduce((sum, child) => sum + this.size(child), 0) + (this.TEXT_BLOCKS.has(node.type) ? 1 : 0); }

    /** Enforces legal parent/child shapes and merges equivalent adjacent text runs. */
    static normalize(node) {
        if (node.type === "text" || this.atomic(node)) return;
        node.children.forEach(n => this.normalize(n));
        let children = node.children;
        if (node.type === "doc") {
            const rows = [], pending = [];
            const flush = () => {
                if (pending.length) { rows.push(this.node("row", [this.node("region", pending.splice(0), { weight: 1 })])); }
            };
            children.forEach(child => { if (child.type === "row") { flush(); rows.push(child); } else pending.push(child); });
            flush();
            node.children = rows.length ? rows : [this.node("row", [this.node("region", [this.node("p")], { weight: 1 })])];
            node.children.forEach(child => this.normalize(child));
            return;
        }
        if (node.type === "row") {
            node.children = children.filter(child => child.type === "region");
            if (!node.children.length) node.children.push(this.node("region", [this.node("p")], { weight: 1 }));
            node.children.forEach(child => this.normalize(child));
            return;
        }
        if (this.TEXT_BLOCKS.has(node.type)) children = children.flatMap(n => this.inline(n) ? [n] : this.leaves(n).filter(leaf => this.inline(leaf)));
        if (["region", "li", "blockquote", "td", "th"].includes(node.type) || node.type === "addon" && node.attrs.container) {
            // structure that only lives inside its own parent, such as a cell outside a row, gives up its wrapper but not its content
            const unwrap = n => this.MISPLACED.has(n.type) ? n.children.flatMap(unwrap) : [n];
            children = children.flatMap(unwrap);
            const blocks = [];
            let run = [];
            const flush = () => { if (run.length) { blocks.push(this.node("p", run)); run = []; } };
            children.forEach(n => { if (this.inline(n)) run.push(n); else { flush(); blocks.push(n); } });
            flush();
            children = blocks.length ? blocks : [this.node("p")];
        }
        const expected = { ul: ["li"], ol: ["li"], table: ["thead", "tbody", "tfoot"], thead: ["tr"], tbody: ["tr"], tfoot: ["tr"], tr: ["td", "th"] }[node.type];
        if (expected) children = children.filter(n => expected.includes(n.type));
        if (["ul", "ol"].includes(node.type) && !children.length) children = [this.node("li", [this.node("p")])];
        const merged = [];
        for (const child of children) {
            if (child.type === "text" && !child.text) continue;
            const last = merged[merged.length - 1];
            if (last?.type === "text" && child.type === "text" && JSON.stringify(last.marks) === JSON.stringify(child.marks)) last.text += child.text;
            else merged.push(child);
        }
        node.children = merged;
    }

    static leaves(node) { return node.type === "text" || this.atomic(node) ? [node] : node.children.flatMap(n => this.leaves(n)); }

    /** Builds an index from model nodes only; no DOM paths enter edit operations. */
    static entries(doc) {
        const out = [];
        const walk = (node, start, parent, index, ancestors) => {
            const entry = { node, start, end: start + this.size(node), parent, index, ancestors };
            out.push(entry);
            let pos = start;
            if (!this.atomic(node)) for (let i = 0; i < (node.children ?? []).length; i++) {
                walk(node.children[i], pos, node, i, [...ancestors, node]);
                pos += this.size(node.children[i]);
            }
        };
        walk(doc, 0, null, 0, []);
        return out;
    }

    static block(doc, position) { return this.entries(doc).find(e => this.TEXT_BLOCKS.has(e.node.type) && position >= e.start && position < e.end); }
    static region(doc, position) { return this.entries(doc).find(e => e.node.type === "region" && position >= e.start && position < e.end); }
    static find(doc, id) { return this.entries(doc).find(e => e.node.id === id); }
    static bounds(state) { return [Math.min(state.selection.anchor, state.selection.focus), Math.max(state.selection.anchor, state.selection.focus)]; }

    /** Reads insertion marks from the text on the caret's left within its block. */
    static activeMarks(state) {
        if (state.storedMarks !== null) return this.clone(state.storedMarks);
        const pos = state.selection.focus, block = this.block(state.doc, pos);
        const texts = this.entries(state.doc).filter(e => e.node.type === "text" && e.start >= (block?.start ?? 0) && e.end <= (block?.end ?? 0));
        return this.clone((texts.find(e => e.start < pos && e.end >= pos) ?? texts.find(e => e.start === pos))?.node.marks ?? {});
    }

    /** Splits text runs without splitting atom nodes or losing their metadata. */
    static slice(children, from, to) {
        const result = [];
        let pos = 0;
        for (const child of children) {
            const end = pos + this.size(child);
            if (end > from && pos < to) {
                if (child.type === "text") result.push({ ...child, marks: { ...child.marks }, text: child.text.slice(Math.max(0, from - pos), Math.min(child.text.length, to - pos)) });
                else result.push(this.clone(child));
            }
            pos = end;
        }
        return result;
    }

    /**
     * Replaces a selection in the model, merging paragraphs only within one text flow.
     * @param {object} state - The state whose selection is replaced.
     * @param {Array<object>} nodes - The nodes to insert.
     * @param {boolean} [whole=false] - Whether the nodes are complete blocks, such as paragraphs
     * selected up to and including their end, which are placed between blocks instead of being
     * merged into the text at the caret.
     */
    static replace(state, nodes, whole = false) {
        const [from, to] = this.bounds(state);
        const first = this.block(state.doc, from), last = this.block(state.doc, to);
        // a range from the start of a block to the start of a later one covers whole blocks; deleted
        // or replaced by whole blocks they go entirely, and the block behind them keeps its own
        // kind rather than taking the first's. Text typed over them still continues the first.
        const closed = (whole || !nodes.length) && first && last && first.node !== last.node && from === first.start && to === last.start;
        const firstId = closed ? null : first?.node.id;
        const lastId = last?.node.id;
        // blocks join across list items and quotes, but never out of a cell or an add-on
        const flow = e => e.ancestors.findLast(n => ["region", "td", "th", "addon"].includes(n.type));
        const joined = !closed && first && last && first.node !== last.node && flow(first) === flow(last);
        const prune = (node, start) => {
            if (node.type === "text") {
                const a = Math.max(0, from - start), b = Math.min(node.text.length, to - start);
                if (a < b) node.text = node.text.slice(0, a) + node.text.slice(b);
                return !!node.text;
            }
            const end = start + this.size(node);
            if (this.atomic(node)) return !(start >= from && end <= to && from < to);
            // a table the range covers only partly keeps its grid; its covered cells are emptied, because
            // removing single cells would shift every following column
            if (!["doc", "row", "region", "thead", "tbody", "tfoot", "tr", "td", "th"].includes(node.type) && start >= from && end <= to && node.id !== firstId && node.id !== lastId) return false;
            let pos = start;
            node.children = node.children.filter(child => { const childStart = pos; pos += this.size(child); return prune(child, childStart); });
            return true;
        };
        if (from < to) prune(state.doc, 0);
        if (joined) {
            first.node.children.push(...last.node.children);
            // the item, list or quote that held only the joined block goes with it, so no empty
            // bullet is left where the range ended
            let holder = this.find(state.doc, last.node.id);
            while (holder?.parent) {
                const parent = holder.parent;
                parent.children.splice(holder.index, 1);
                if (parent.children.length || !["li", "ul", "ol", "blockquote"].includes(parent.type)) break;
                holder = this.find(state.doc, parent.id);
            }
        }
        let entry = firstId && this.find(state.doc, firstId);
        if (!entry) {
            entry = this.block(state.doc, Math.min(from, this.size(state.doc) - 1));
            if (!entry) {
                const p = this.node("p");
                const region = this.region(state.doc, from)?.node ?? state.doc.children[0].children[0];
                region.children.push(p);
                entry = this.find(state.doc, p.id);
            }
        }
        const offset = Math.max(0, Math.min(from - entry.start, this.size(entry.node) - 1));
        const left = this.slice(entry.node.children, 0, offset), right = this.slice(entry.node.children, offset, Infinity);
        let caret = entry.start + offset;
        if (nodes.every(n => this.inline(n))) {
            entry.node.children = [...left, ...nodes, ...right];
            caret += nodes.reduce((sum, n) => sum + this.size(n), 0);
        } else {
            const blocks = [];
            let run = [];
            const flush = () => { if (run.length) { blocks.push(this.node("p", run)); run = []; } };
            nodes.forEach(n => { if (this.inline(n)) run.push(n); else { flush(); blocks.push(n); } });
            flush();
            // the inserted blocks are opened at both ends: the first continues the text before the
            // caret and the last takes the text behind it, so no block is split off or left empty.
            // A first block at the start of the target keeps its own kind, so a heading placed
            // before a paragraph stays a heading; a single paragraph is just text in the target.
            const text = n => this.TEXT_BLOCKS.has(n.type);
            const head = { ...entry.node, children: left };
            // the text behind the caret keeps the block's identity when nothing stays before it
            const tail = () => left.length ? this.node(entry.node.type, [], this.clone(entry.node.attrs)) : { ...entry.node, children: [] };
            // without text behind the caret the last inserted block ends the insertion, and the
            // caret goes behind its content; an atomic block still needs a paragraph to stand in
            let lead, rest, end, offset = null;
            const following = entry.parent.children[entry.index + 1];
            if (whole) {
                // whole blocks stay whole: before the block at its start, behind it at its end,
                // and in the middle they split it
                end = blocks.at(-1);
                lead = left.length ? [head] : [];
                rest = right.length ? [...blocks, { ...tail(), children: right }] : blocks;
            } else if (!right.length && !text(blocks.at(-1)) && !this.atomic(blocks.at(-1))) {
                end = blocks.at(-1);
                lead = left.length ? [head] : [];
                rest = blocks;
            } else if (!right.length && blocks.length === 1 && blocks[0].type === "addon" && following && text(following)) {
                // the block behind already offers a place to write, so an add-on inserted on a
                // blank line or at the end of a paragraph brings no empty paragraph of its own
                end = following;
                offset = 0;
                lead = left.length ? [head] : [];
                rest = blocks;
            } else {
                const single = blocks.length === 1 && text(blocks[0]);
                // a blank line takes the structure of a heading or code block placed into it; a
                // plain paragraph never overrides the block it lands in
                if (single && !left.length && !right.length && blocks[0].type !== "p") Object.assign(head, { type: blocks[0].type, attrs: blocks[0].attrs });
                const opened = text(blocks[0]) && (single || left.length > 0);
                if (opened) head.children = [...left, ...blocks.shift().children];
                end = !blocks.length ? head : text(blocks.at(-1)) ? blocks.pop() : tail();
                offset = end.children.reduce((sum, n) => sum + this.size(n), 0);
                end.children = [...end.children, ...right];
                lead = opened || left.length ? [head] : [];
                rest = end === head ? blocks : [...blocks, end];
            }
            const item = entry.parent.type === "li" && this.find(state.doc, entry.parent.id);
            if (item?.parent) {
                // each block becomes an item of its own, so a later list command reaches only the
                // paragraph it is given; what followed the caret's paragraph in its item goes with
                // the text behind the caret, and stays where it is when nothing follows it
                const trailing = !whole || right.length ? entry.parent.children.splice(entry.index + 1) : [];
                entry.parent.children.splice(entry.index, 1, ...lead);
                // the items of a list placed into a list join it rather than nesting in one item
                const items = rest.flatMap(block => ["ul", "ol"].includes(block.type) ? block.children : [this.node("li", [block])]);
                if (["ul", "ol"].includes(end.type) && rest.includes(end)) end = end.children.at(-1);
                (items.at(-1)?.children ?? entry.parent.children).push(...trailing);
                if (entry.parent.children.length) item.parent.children.splice(item.index + 1, 0, ...items);
                else item.parent.children.splice(item.index, 1, ...items);
            } else entry.parent.children.splice(entry.index, 1, ...lead, ...rest);
            const placed = this.find(state.doc, end.id);
            caret = placed.start + (offset ?? (this.atomic(end) ? this.size(end) : this.size(end) - 1));
        }
        this.normalize(state.doc);
        state.selection = { anchor: caret, focus: caret };
    }

    /** Deletes complete grapheme clusters, keeping combining marks and emoji intact. */
    static delete(state, direction, unit = "grapheme") {
        let [from, to] = this.bounds(state);
        if (from !== to) { this.replace(state, []); return; }
        const block = this.block(state.doc, from);
        if (!block) return;
        const offset = from - block.start;
        const length = this.size(block.node) - 1;
        if (direction < 0 && offset === 0 || direction > 0 && offset === length) {
            const sibling = block.parent.children[block.index + direction];
            if (sibling && this.TEXT_BLOCKS.has(sibling.type)) {
                const caret = direction < 0 ? block.start - 1 : from;
                if (direction < 0) sibling.children.push(...block.node.children);
                else block.node.children.push(...sibling.children);
                block.parent.children.splice(block.index + (direction < 0 ? 0 : 1), 1);
                this.normalize(state.doc);
                state.selection = { anchor: caret, focus: caret };
            } else if (sibling && this.atomic(sibling)) {
                block.parent.children.splice(block.index + direction, 1);
                const caret = direction < 0 ? from - 1 : from;
                state.selection = { anchor: caret, focus: caret };
            } else if (direction < 0 && block.parent.type === "li") this.list(state, "outdent");
            else if (direction < 0 && block.parent.type === "blockquote") this.lift(state, block.node.id);
            else if (!this.join(state, block, direction) && direction < 0 && !sibling && block.parent.type !== "addon") block.node.type = "p";
            return;
        }
        const content = block.node.children.map(n => n.type === "text" ? n.text : "\ufffc").join("");
        let edge;
        if (unit === "line") edge = direction < 0 ? 0 : content.length;
        else {
            const segments = Array.from(new Intl.Segmenter(undefined, { granularity: unit === "word" ? "word" : "grapheme" }).segment(content));
            if (direction < 0) {
                const candidates = segments.filter(s => s.index < offset);
                edge = candidates.pop()?.index ?? 0;
                if (unit === "word" && /^\s*$/.test(content.slice(edge, offset))) edge = candidates.pop()?.index ?? edge;
            } else {
                const candidates = segments.filter(s => s.index + s.segment.length > offset);
                let next = candidates.shift();
                edge = next ? next.index + next.segment.length : content.length;
                if (unit === "word" && /^\s*$/.test(content.slice(offset, edge))) { next = candidates.shift(); if (next) edge = next.index + next.segment.length; }
            }
        }
        state.selection = { anchor: from, focus: block.start + edge };
        this.replace(state, []);
    }

    /**
     * Joins a block with the neighbouring one across list items and quotes. Cells, add-ons and
     * regions are separate text flows, so nothing is ever pulled out of or into them.
     * @param {object} state - The mutable transaction state.
     * @param {object} block - The entry of the block holding the caret at its edge.
     * @param {number} direction - Negative joins the previous block, positive the next one.
     * @returns {boolean} True if a neighbour in the same flow was joined.
     */
    static join(state, block, direction) {
        const neighbour = this.block(state.doc, direction < 0 ? block.start - 1 : block.end);
        const flow = e => e.ancestors.findLast(n => ["region", "td", "th", "addon"].includes(n.type));
        if (!neighbour || flow(neighbour) !== flow(block)) return false;
        const [first, last] = direction < 0 ? [neighbour, block] : [block, neighbour];
        state.selection = { anchor: first.end - 1, focus: last.start };
        this.replace(state, []);
        return true;
    }

    /**
     * Moves one child of a quote out of it and splits the quote around it. Quotes occupy no
     * positions of their own, so the selection stays valid.
     * @param {object} state - The mutable transaction state.
     * @param {string} id - The id of the direct child of the quote.
     */
    static lift(state, id) {
        const entry = this.find(state.doc, id), quote = entry && this.find(state.doc, entry.parent.id);
        if (quote?.node.type !== "blockquote") return;
        const before = quote.node.children.slice(0, entry.index), after = quote.node.children.slice(entry.index + 1);
        quote.parent.children.splice(quote.index, 1,
            ...(before.length ? [{ ...quote.node, children: before }] : []),
            entry.node,
            ...(after.length ? [this.node("blockquote", after, { ...quote.node.attrs })] : []));
    }

    /**
     * Puts the selected blocks into one quote, or takes them out when all of them are quoted.
     * @param {object} state - The mutable transaction state.
     */
    static quote(state) {
        const blocks = this.selectedBlocks(state), quoteOf = e => e.ancestors.findLast(n => n.type === "blockquote");
        if (blocks.length && blocks.every(quoteOf)) {
            const ids = blocks.map(e => { const path = [...e.ancestors, e.node]; return path[path.indexOf(quoteOf(e)) + 1].id; });
            new Set(ids).forEach(id => this.lift(state, id));
            return;
        }
        const groups = [];
        for (const e of blocks.filter(e => !quoteOf(e))) {
            const last = groups.at(-1);
            if (last?.parent === e.parent && last.index + last.nodes.length === e.index) last.nodes.push(e.node);
            else groups.push({ parent: e.parent, index: e.index, nodes: [e.node] });
        }
        groups.reverse().forEach(g => g.parent.children.splice(g.index, g.nodes.length, this.node("blockquote", g.nodes)));
    }

    /** Paragraph breaks split lists and headings using model structure. */
    static split(state) {
        this.replace(state, []);
        const entry = this.block(state.doc, state.selection.focus);
        if (!entry) return;
        if (entry.parent.type === "li" && !this.leaves(entry.node).length) { this.list(state, "outdent"); return; }
        if (entry.parent.type === "blockquote" && !this.leaves(entry.node).length) { this.lift(state, entry.node.id); return; }
        const offset = state.selection.focus - entry.start;
        if (entry.node.type === "pre") {
            // a line break continues the code; a second one at its end leaves the block, which has
            // no other way out by keyboard
            const last = entry.node.children.at(-1);
            if (entry.parent.type === "addon" || offset < this.size(entry.node) - 1 || !last?.text?.endsWith("\n")) {
                this.replace(state, [{ type: "text", text: "\n", marks: this.insertionMarks(state) }]);
                return;
            }
            last.text = last.text.slice(0, -1);
            const next = this.node("p");
            entry.parent.children.splice(entry.index + 1, 0, next);
            const pos = this.find(state.doc, next.id).start;
            state.selection = { anchor: pos, focus: pos };
            return;
        }
        const right = this.slice(entry.node.children, offset, Infinity);
        entry.node.children = this.slice(entry.node.children, 0, offset);
        const next = this.node(offset === this.size(entry.node) - 1 && !right.length ? "p" : entry.node.type, right, { ...entry.node.attrs });
        if (entry.parent.type === "li") {
            const item = this.find(state.doc, entry.parent.id);
            const trailing = entry.parent.children.splice(entry.index + 1);
            item.parent.children.splice(item.index + 1, 0, this.node("li", [next, ...trailing]));
        } else entry.parent.children.splice(entry.index + 1, 0, next);
        const pos = this.find(state.doc, next.id).start;
        state.selection = { anchor: pos, focus: pos };
    }

    /**
     * Applies inline changes without losing links or annotations when formatting is cleared.
     * @param {object} state - The mutable transaction state and selection.
     * @param {string} name - The mark or formatting removal command.
     * @param {*} value - The explicit mark value, or null to toggle a boolean mark.
     * @returns {void}
     */
    static format(state, name, value) {
        const [from, to] = this.bounds(state);
        const clear = name === "removeformat", unlink = name === "unlink";
        if (!clear && !unlink && !this.MARKS.has(name)) return;
        const toggle = value == null && !clear && !unlink;
        const enabled = toggle ? !this.query(state, name) : value;
        const change = marks => {
            let result = { ...marks };
            if (clear) result = Object.fromEntries(Object.entries(result).filter(([key]) => ["link", "comment"].includes(key)));
            else if (unlink) delete result.link;
            else if (!enabled) delete result[name];
            else result[name] = enabled;
            if (name === "subscript" && enabled) delete result.superscript;
            if (name === "superscript" && enabled) delete result.subscript;
            return this.marks(result);
        };
        if (from === to) { state.storedMarks = change(this.activeMarks(state)); return; }
        const entries = this.entries(state.doc).filter(e => e.node.type === "text" && e.end > from && e.start < to).reverse();
        for (const e of entries) {
            const a = Math.max(0, from - e.start), b = Math.min(e.node.text.length, to - e.start);
            const text = e.node.text, marks = e.node.marks;
            e.parent.children.splice(e.index, 1, { type: "text", text: text.slice(0, a), marks }, { type: "text", text: text.slice(a, b), marks: change(marks) }, { type: "text", text: text.slice(b), marks });
        }
        state.storedMarks = null;
        this.normalize(state.doc);
    }

    /**
     * Creates document-local annotation identities that remain independent after clipboard imports.
     * @returns {string} An identifier suitable for persisted comment marks.
     */
    static commentId() { return "c" + Date.now().toString(36) + "-" + (++this._nextId); }

    /**
     * Adds an annotation to existing text or updates every run belonging to one annotation.
     * Overlapping comments are rejected so a selection cannot silently replace an earlier note.
     * @param {object} state - The mutable transaction state.
     * @param {object} action - The comment identifier, text and optional removal flag.
     * @returns {void}
     */
    static comment(state, action) {
        const entries = this.entries(state.doc).filter(e => e.node.type === "text");
        if (action.id) {
            const comment = this.marks({ comment: { id: action.id, text: action.text } }).comment;
            if (!action.remove && !comment) return;
            for (const entry of entries) {
                if (entry.node.marks.comment?.id !== action.id) continue;
                if (action.remove) delete entry.node.marks.comment;
                else entry.node.marks.comment = comment;
            }
            state.storedMarks = null;
            return;
        }
        const [from, to] = this.bounds(state);
        const selected = entries.filter(e => e.end > from && e.start < to);
        if (action.remove || from === to || !selected.length || selected.some(e => e.node.marks.comment)) return;
        // a comment store chooses the anchor id and keeps the text, so the mark then holds the id only
        const id = typeof action.anchor === "string" && /^[\w-]{1,100}$/.test(action.anchor) ? action.anchor : this.commentId();
        const comment = this.marks({ comment: action.anchor ? { id } : { id, text: action.text } }).comment;
        if (comment) this.format(state, "comment", comment);
    }

    /**
     * Extends annotations only when typing inside their existing text, never at their edges.
     * @param {object} state - The document and insertion selection.
     * @returns {object} The marks inherited by inserted text.
     */
    static insertionMarks(state) {
        const marks = this.activeMarks(state);
        const [from, to] = this.bounds(state);
        if (marks.comment && from === to) {
            const entries = this.entries(state.doc).filter(e => e.node.type === "text");
            const left = entries.find(e => e.start < from && e.end >= from);
            const right = entries.find(e => e.start <= from && e.end > from);
            if (left?.node.marks.comment?.id !== marks.comment.id || right?.node.marks.comment?.id !== marks.comment.id) delete marks.comment;
        }
        return marks;
    }

    static query(state, name) {
        const [from, to] = this.bounds(state);
        if (from === to) return !!this.activeMarks(state)[name];
        const texts = this.entries(state.doc).filter(e => e.node.type === "text" && e.end > from && e.start < to);
        return texts.length > 0 && texts.every(e => !!e.node.marks[name]);
    }

    static selectedBlocks(state) {
        const [from, to] = this.bounds(state);
        return this.entries(state.doc).filter(e => this.TEXT_BLOCKS.has(e.node.type) && (from === to ? from >= e.start && from < e.end : e.end > from && e.start < to));
    }

    /** Preserves the caret's block identity across operations that add delimiters. */
    static preserve(state, change) {
        const points = [state.selection.anchor, state.selection.focus].map(pos => {
            const entry = this.block(state.doc, pos);
            return { id: entry?.node.id, offset: pos - (entry?.start ?? 0), pos };
        });
        change();
        this.normalize(state.doc);
        const positions = points.map(p => { const e = this.find(state.doc, p.id); return e ? e.start + Math.min(p.offset, this.size(e.node) - 1) : Math.min(p.pos, this.size(state.doc) - 1); });
        state.selection = { anchor: positions[0], focus: positions[1] };
    }

    /** Lists are tree operations so nested lists never depend on browser commands. */
    static list(state, command) {
        this.preserve(state, () => {
            const blocks = this.selectedBlocks(state);
            if (["indent", "outdent"].includes(command)) {
                const ids = [...new Set(blocks.map(e => e.ancestors.findLast(n => n.type === "li")?.id).filter(Boolean))];
                if (!ids.length) { blocks.forEach(e => { e.node.attrs.indent = Math.max(0, Math.min(12, (e.node.attrs.indent || 0) + (command === "indent" ? 1 : -1))); }); return; }
                for (const id of ids) {
                    const item = this.find(state.doc, id), list = item && this.find(state.doc, item.parent.id);
                    if (!item || !list) continue;
                    if (command === "indent") {
                        const previous = item.parent.children[item.index - 1];
                        if (!previous) continue;
                        let nested = previous.children.findLast(n => n.type === item.parent.type);
                        if (!nested) { nested = this.node(item.parent.type); previous.children.push(nested); }
                        item.parent.children.splice(item.index, 1);
                        nested.children.push(item.node);
                    } else if (list.parent.type === "li") {
                        const parentItem = this.find(state.doc, list.parent.id);
                        // the items behind it become its children, so the reading order never changes
                        const [, ...following] = item.parent.children.splice(item.index);
                        if (following.length) {
                            let nested = item.node.children.at(-1);
                            if (nested?.type !== list.node.type) { nested = this.node(list.node.type); item.node.children.push(nested); }
                            nested.children.push(...following);
                        }
                        parentItem.parent.children.splice(parentItem.index + 1, 0, item.node);
                        if (!list.node.children.length) list.parent.children.splice(list.index, 1);
                    } else {
                        const before = list.node.children.slice(0, item.index), after = list.node.children.slice(item.index + 1);
                        list.parent.children.splice(list.index, 1, ...(before.length ? [{ ...list.node, children: before }] : []), ...item.node.children, ...(after.length ? [this.node(list.node.type, after, { ...list.node.attrs })] : []));
                    }
                }
                return;
            }
            const type = command === "insertorderedlist" ? "ol" : "ul";
            const lists = [...new Set(blocks.map(e => e.ancestors.findLast(n => ["ul", "ol"].includes(n.type))).filter(Boolean))];
            if (lists.length && blocks.every(e => e.ancestors.some(n => ["ul", "ol"].includes(n.type)))) {
                if (lists.every(n => n.type === type)) { this.list(state, "outdent"); return; }
                lists.forEach(n => { n.type = type; });
                return;
            }
            for (const e of blocks.reverse()) {
                if (e.ancestors.some(n => n.type === "li")) continue;
                const index = e.parent.children.indexOf(e.node);
                e.parent.children.splice(index, 1, this.node(type, [this.node("li", [e.node])]));
            }
            const merge = n => {
                if (!n.children) return;
                for (let i = n.children.length - 1; i > 0; i--) {
                    const a = n.children[i - 1], b = n.children[i];
                    if (["ul", "ol"].includes(a.type) && a.type === b.type) { a.children.push(...b.children); n.children.splice(i, 1); }
                }
                n.children.forEach(merge);
            };
            merge(state.doc);
        });
    }

    /**
     * Keeps each user intention in one validated, undoable transaction.
     * @param {object} previous - The immutable state before the action.
     * @param {object} action - The requested content or layout operation.
     * @returns {object} The validated result, or the unchanged state for rejected actions.
     */
    static reduce(previous, action) {
        const state = this.clone(previous);
        if (action.selection) state.selection = this.clone(action.selection);
        const [from, to] = this.bounds(state);
        const region = this.region(state.doc, from), endRegion = this.region(state.doc, Math.max(from, to - 1));
        if (!["layout", "comment"].includes(action.type) && region && endRegion && region.node !== endRegion.node) return previous;
        if (action.type === "batch") {
            if (!Array.isArray(action.actions) || action.actions.length > 100 || action.actions.some(a => a.type === "batch")) throw new TypeError("Invalid editor action batch.");
            return action.actions.reduce((current, next) => this.reduce(current, next), state);
        }
        switch (action.type) {
            case "insertText": this.replace(state, [{ type: "text", text: String(action.text ?? ""), marks: this.insertionMarks(state) }]); break;
            case "insertNodes": this.replace(state, this.clone(action.nodes ?? []), action.whole === true); state.storedMarks = null; break;
            case "delete": this.delete(state, action.direction ?? -1, action.unit); break;
            case "split": this.split(state); break;
            case "format": this.format(state, action.mark, action.value); break;
            case "comment": this.comment(state, action); break;
            case "list": this.list(state, action.command); break;
            case "block":
                // a quoted paragraph is one already, so asking for a paragraph means leaving the quote
                if (action.block === "blockquote" || action.block === "p" && this.selectedBlocks(state).every(e => e.node.type === "p" && e.ancestors.some(n => n.type === "blockquote"))) {
                    this.quote(state);
                    break;
                }
                this.selectedBlocks(state).forEach(e => {
                    if (this.TEXT_BLOCKS.has(action.block)) e.node.type = action.block;
                    e.node.attrs = this.attributes(e.node.type, { ...e.node.attrs, ...action.attrs });
                });
                break;
            case "insertParagraph": {
                const e = this.find(state.doc, action.id), next = this.node("p");
                if (!e?.parent || !this.accepts(this.SCHEMA[e.parent.type]?.content, next)) return previous;
                e.parent.children.splice(e.index + (action.after ? 1 : 0), 0, next);
                const position = this.find(state.doc, next.id).start;
                state.selection = { anchor: position, focus: position };
                state.storedMarks = null;
                break;
            }
            case "removeNode": {
                const e = this.find(state.doc, action.id);
                if (e?.parent) { e.parent.children.splice(e.index, 1); state.selection = { anchor: e.start, focus: e.start }; }
                break;
            }
            case "updateNode": {
                const e = this.find(state.doc, action.id);
                if (e) {
                    const attrs = this.attributes(e.node.type, { ...e.node.attrs, ...action.attrs });
                    // validation drops an image without a source, so a rejected address must not delete it
                    if (e.node.type === "image" && !attrs.src) return previous;
                    e.node.attrs = attrs;
                    if (action.children) e.node.children = this.clone(action.children);
                }
                break;
            }
            case "moveNode": {
                const e = this.find(state.doc, action.id);
                const target = action.targetId && this.find(state.doc, action.targetId);
                if (e?.parent && target?.parent && e.node !== target.node && !target.ancestors.includes(e.node) &&
                    (["region", "addon"].includes(target.parent.type) || e.node.type === "addon" && ["td", "th"].includes(target.parent.type)) && !["row", "region"].includes(e.node.type)) {
                    e.parent.children.splice(e.index, 1);
                    const index = target.parent.children.indexOf(target.node) + (action.after ? 1 : 0);
                    target.parent.children.splice(index, 0, e.node);
                    const position = this.find(state.doc, e.node.id).start;
                    state.selection = { anchor: position, focus: position };
                    state.storedMarks = null;
                } else if (!action.targetId && e?.parent && (action.position < e.start || action.position > e.end)) {
                    const pos = action.position > e.end ? action.position - this.size(e.node) : action.position;
                    e.parent.children.splice(e.index, 1);
                    state.selection = { anchor: pos, focus: pos };
                    this.replace(state, [e.node]);
                }
                break;
            }
            case "moveContent": {
                const [start, end] = this.bounds({ selection: action.source }), at = action.position;
                if (start === end || at >= start && at <= end || this.region(state.doc, start)?.node !== this.region(state.doc, end - 1)?.node) return previous;
                const insert = () => { state.selection = { anchor: at, focus: at }; this.replace(state, this.clone(action.nodes ?? []), action.whole === true); };
                const remove = () => {
                    // a paragraph whose whole text moved away goes with it, together with the
                    // item and list that held only it, rather than staying behind as an empty line
                    const source = this.block(state.doc, start);
                    const emptied = source && start === source.start && end === source.end - 1 && this.size(source.node) > 1 && source.node.id;
                    state.selection = { anchor: start, focus: end };
                    this.replace(state, []);
                    let entry = emptied && this.find(state.doc, emptied);
                    if (!entry || this.leaves(entry.node).length) return;
                    while (entry.parent?.children.length === 1 && ["li", "ul", "ol", "blockquote"].includes(entry.parent.type)) entry = this.find(state.doc, entry.parent.id);
                    // the caret is set by the insertion afterwards, so it needs no correction here
                    if (entry.parent?.children.length > 1) entry.parent.children.splice(entry.index, 1);
                };
                if (at < start) { remove(); insert(); }
                else {
                    // the source is removed after the insertion so neither changes the other's
                    // position; merging blocks makes the removed size unknown, but the distance of
                    // the inserted end to the document end survives the removal before it
                    insert();
                    const rest = this.size(state.doc) - state.selection.focus;
                    remove();
                    const caret = this.size(state.doc) - rest;
                    state.selection = { anchor: caret, focus: caret };
                }
                state.storedMarks = null;
                break;
            }
            case "table": this.table(state, action); break;
            case "layout": this.layout(state, action); break;
            default: return previous;
        }
        return this.validate(state);
    }

    /**
     * Preserves region identity and bounded row structure during layout changes.
     * @param {object} state - The transaction state that owns the regions.
     * @param {object} action - The layout command and its source or destination identifiers.
     */
    static layout(state, action) {
        const region = action.regionId ? this.find(state.doc, action.regionId) : this.region(state.doc, state.selection.focus);
        if (!region || region.node.type !== "region") return;
        const row = this.find(state.doc, region.parent.id);
        let target = region.node;
        if (action.command === "addRow") {
            if (state.doc.children.length >= 100) return;
            target = this.node("region", [this.node("p")], { weight: 1 });
            state.doc.children.splice(row.index + 1, 0, this.node("row", [target]));
        } else if (action.command === "addColumn") {
            if (row.node.children.length >= 6) return;
            target = this.node("region", [this.node("p")], { weight: 1 });
            row.node.children.splice(region.index + 1, 0, target);
        } else if (action.command === "removeRegion") {
            if (state.doc.children.length === 1 && row.node.children.length === 1) return;
            row.node.children.splice(region.index, 1);
            if (!row.node.children.length) state.doc.children.splice(row.index, 1);
            target = row.node.children[Math.min(region.index, row.node.children.length - 1)] ?? state.doc.children[Math.min(row.index, state.doc.children.length - 1)].children[0];
        } else if (action.command === "resizeRegion") {
            target.attrs.weight = Math.max(1, Math.min(12, Number(action.weight) || 1));
        } else if (action.command === "moveRegion") {
            const destination = this.find(state.doc, action.targetId);
            if (!destination || destination.node.type !== "region" || destination.node === target) return;
            const separateRow = ["above", "below"].includes(action.placement);
            if (!separateRow && !["before", "after"].includes(action.placement)) return;
            if (!separateRow && destination.parent !== row.node && destination.parent.children.length >= 6) return;
            if (separateRow && row.node.children.length > 1 && state.doc.children.length >= 100) return;
            row.node.children.splice(region.index, 1);
            if (!row.node.children.length) state.doc.children.splice(row.index, 1);
            if (separateRow) {
                const index = state.doc.children.indexOf(destination.parent) + (action.placement === "below" ? 1 : 0);
                state.doc.children.splice(index, 0, this.node("row", [target]));
            } else {
                const index = destination.parent.children.indexOf(destination.node) + (action.placement === "after" ? 1 : 0);
                destination.parent.children.splice(index, 0, target);
            }
        } else return;
        const position = this.find(state.doc, target.id).start;
        state.selection = { anchor: position, focus: position };
        state.storedMarks = null;
    }

    /** Computes a logical table grid including occupied rowspan/colspan positions. */
    static tableGrid(table) {
        const rows = table.children.flatMap(section => section.children.map(row => ({ row, section })));
        const grid = [], positions = new Map();
        rows.forEach(({ row, section }, r) => {
            grid[r] ??= [];
            let c = 0;
            for (const cell of row.children) {
                while (grid[r][c]) c++;
                const height = Math.min(cell.attrs.rowspan || 1, rows.filter((x, i) => i >= r && x.section === section).length);
                const width = cell.attrs.colspan || 1;
                positions.set(cell.id, { top: r, bottom: r + height - 1, left: c, right: c + width - 1, cell, row, section });
                for (let y = r; y < r + height; y++) for (let x = c; x < c + width; x++) { grid[y] ??= []; grid[y][x] = cell; }
                c += width;
            }
        });
        return { rows, grid, positions, width: Math.max(0, ...grid.map(r => r.length)) };
    }

    /** Table commands operate on logical cells so spans remain meaningful after edits. */
    static table(state, action) {
        const entries = this.entries(state.doc), selected = (action.ids ?? []).map(id => entries.find(e => e.node.id === id)).filter(Boolean);
        const table = selected[0]?.ancestors.findLast(n => n.type === "table");
        if (!table || selected.some(e => !e.ancestors.includes(table))) return;
        const { rows, grid, positions, width } = this.tableGrid(table);
        const cells = selected.map(e => positions.get(e.node.id)).filter(Boolean);
        if (!cells.length) return;
        const first = cells[0], command = action.command;
        const fresh = type => this.node(type, [this.node("p")], { colspan: 1, rowspan: 1 });
        if (command === "background") cells.forEach(p => { p.cell.attrs.background = this.style("background", action.color); });
        else if (command === "clearCells") cells.forEach(p => { p.cell.children = [this.node("p")]; });
        else if (command === "fillCells") this.fillTable(state, table, first, this.clone(action.source));
        else if (command === "deleteTable") { const e = this.find(state.doc, table.id); e.parent.children.splice(e.index, 1); }
        else if (command === "mergeCells") {
            if (cells.length < 2 || cells.some(p => p.section !== first.section)) return;
            const top = Math.min(...cells.map(p => p.top)), bottom = Math.max(...cells.map(p => p.bottom));
            const left = Math.min(...cells.map(p => p.left)), right = Math.max(...cells.map(p => p.right));
            const ids = new Set(cells.map(p => p.cell.id));
            for (let r = top; r <= bottom; r++) for (let c = left; c <= right; c++) if (!ids.has(grid[r]?.[c]?.id)) return;
            const ordered = cells.sort((a, b) => a.top - b.top || a.left - b.left), target = ordered[0].cell;
            // empty cells contribute no blank lines to the merged one
            const filled = ordered.filter(p => this.leaves(p.cell).length);
            target.children = (filled.length ? filled : ordered.slice(0, 1)).flatMap(p => p.cell.children);
            target.attrs.colspan = right - left + 1; target.attrs.rowspan = bottom - top + 1;
            ordered.slice(1).forEach(p => p.row.children.splice(p.row.children.indexOf(p.cell), 1));
        } else if (command === "splitCell") {
            first.cell.attrs.colspan = 1; first.cell.attrs.rowspan = 1;
            for (let r = first.top; r <= first.bottom; r++) {
                const row = rows[r].row;
                const after = row.children.findIndex(n => positions.get(n.id)?.left > first.right);
                const newCells = [];
                for (let c = first.left; c <= first.right; c++) if (r !== first.top || c !== first.left) newCells.push(fresh(first.cell.type));
                row.children.splice(after < 0 ? row.children.length : after, 0, ...newCells);
            }
        } else if (["insertRowAbove", "insertRowBelow", "insertIntermediateHeader"].includes(command)) {
            const at = command === "insertRowBelow" ? first.bottom + 1 : first.top;
            const section = first.section, row = this.node("tr");
            const occupied = new Set();
            for (const p of positions.values()) if (p.top < at && p.bottom >= at && p.section === section) { p.cell.attrs.rowspan++; for (let c = p.left; c <= p.right; c++) occupied.add(c); }
            for (let c = 0; c < width; c++) if (!occupied.has(c)) row.children.push(fresh(section.type === "thead" || grid[first.top]?.[c]?.attrs.scope === "row" ? "th" : "td"));
            if (command === "insertIntermediateHeader" && !occupied.size) row.children = [this.node("th", [this.node("p", [{ type: "text", text: String(action.text ?? ""), marks: {} }])], { colspan: width, rowspan: 1 })];
            const local = rows.slice(0, at).filter(x => x.section === section).length;
            section.children.splice(local, 0, row);
        } else if (["deleteRow", "deleteColumn"].includes(command)) {
            // from the end, so a deletion never shifts the lines still to be deleted
            const edge = command === "deleteRow" ? "top" : "left";
            [...new Set(cells.map(p => p[edge]))].sort((a, b) => b - a).forEach(at => command === "deleteRow" ? this.deleteTableRow(table, at) : this.deleteTableColumn(table, at));
        } else if (["insertColumnLeft", "insertColumnRight"].includes(command)) {
            const at = command === "insertColumnRight" ? first.right + 1 : first.left;
            const processed = new Set();
            rows.forEach(({ row, section }, r) => {
                const crossing = grid[r]?.[at];
                const p = crossing && positions.get(crossing.id);
                if (p && p.left < at) {
                    if (processed.has(crossing.id)) return;
                    processed.add(crossing.id);
                    crossing.attrs.colspan = (crossing.attrs.colspan || 1) + 1;
                } else {
                    const ref = row.children.findIndex(n => positions.get(n.id).left >= at);
                    row.children.splice(ref < 0 ? row.children.length : ref, 0, fresh(section.type === "thead" ? "th" : "td"));
                }
            });
            // without stored widths the columns size themselves, and a single one would land on the first
            if (table.attrs.widths?.length) table.attrs.widths.splice(at, 0, 100);
        } else if (command === "toggleLeftHeader") {
            const body = rows.filter(r => r.section.type !== "thead");
            const enabled = body[0]?.row.children[0]?.type === "th";
            body.forEach(({ row }) => { const cell = row.children[0]; if (cell && (cell.attrs.colspan || 1) === 1) { cell.type = enabled ? "td" : "th"; cell.attrs.scope = enabled ? "" : "row"; } });
        }
        if (!table.children.some(s => s.children.some(r => r.children.length))) {
            const e = this.find(state.doc, table.id);
            if (e?.parent) e.parent.children.splice(e.index, 1);
        }
        this.normalize(state.doc);
        const survivor = this.find(state.doc, first.cell.id) ?? this.entries(state.doc).find(e => e.ancestors.includes(table) && this.TEXT_BLOCKS.has(e.node.type));
        const pos = survivor?.start ?? Math.min(state.selection.focus, this.size(state.doc) - 1);
        state.selection = { anchor: pos, focus: pos };
    }

    /**
     * Cuts a rectangle out of a table. The cells keep their formatting, spans and section.
     * @param {object} table - The table node.
     * @param {Array<string>} ids - The ids of all cells of the rectangle.
     * @returns {{table: object, lines: Array<Array<object|null>>}} The smaller table, and its cells
     * by row and column, with null where a cell only continues.
     */
    static tableSlice(table, ids) {
        const { rows, positions } = this.tableGrid(table), cells = ids.map(id => positions.get(id)).filter(Boolean);
        const top = Math.min(...cells.map(p => p.top)), bottom = Math.max(...cells.map(p => p.bottom));
        const left = Math.min(...cells.map(p => p.left)), right = Math.max(...cells.map(p => p.right));
        const kept = rows.slice(top, bottom + 1), lines = kept.map(() => Array(right - left + 1).fill(null));
        cells.forEach(p => { lines[p.top - top][p.left - left] = p.cell; });
        const sections = table.children.map(section => ({ ...section, children: kept.filter(r => r.section === section)
            .map(({ row }) => ({ ...row, children: row.children.filter(cell => ids.includes(cell.id)) })) })).filter(section => section.children.length);
        const attrs = { ...table.attrs, ...(table.attrs.widths?.length ? { widths: table.attrs.widths.slice(left, right + 1) } : {}) };
        return { table: { ...table, attrs, children: sections }, lines };
    }

    /**
     * Fills cells from the ones of another table and adds the rows and columns that are missing.
     * The target keeps its own spans and header cells; only contents and backgrounds move over.
     * @param {object} state - The mutable transaction state.
     * @param {object} table - The table to fill.
     * @param {object} start - The grid position of the first cell to fill.
     * @param {object} source - The table to read, owned by the call.
     */
    static fillTable(state, table, start, source) {
        const from = this.tableGrid(source);
        const grow = (missing, command, last) => {
            for (let i = missing(this.tableGrid(table)); i > 0; i--) this.table(state, { command, ids: [last(this.tableGrid(table)).id] });
        };
        grow(g => start.top + from.rows.length - g.rows.length, "insertRowBelow", g => g.grid.at(-1).find(Boolean));
        grow(g => start.left + from.width - g.width, "insertColumnRight", g => g.grid.find(row => row[g.width - 1])[g.width - 1]);
        const { grid } = this.tableGrid(table), filled = new Set();
        for (const p of from.positions.values()) {
            const cell = grid[start.top + p.top]?.[start.left + p.left];
            if (!cell || filled.has(cell)) continue;
            filled.add(cell);
            cell.children = p.cell.children.length ? p.cell.children : [this.node("p")];
            if (p.cell.attrs.background) cell.attrs.background = p.cell.attrs.background;
        }
    }

    /**
     * Deletes one logical row; cells spanning it shrink, and one that starts in it moves down.
     * @param {object} table - The table node.
     * @param {number} at - The index of the row across all sections.
     */
    static deleteTableRow(table, at) {
        const { rows, positions } = this.tableGrid(table);
        for (const p of positions.values()) {
            if (p.top < at && p.bottom >= at) p.cell.attrs.rowspan--;
            else if (p.top === at && p.bottom > at && rows[at + 1]?.section === p.section) {
                p.cell.attrs.rowspan--;
                const next = rows[at + 1].row, ref = next.children.findIndex(n => positions.get(n.id)?.left > p.left);
                next.children.splice(ref < 0 ? next.children.length : ref, 0, p.cell);
            }
        }
        const { row, section } = rows[at];
        section.children.splice(section.children.indexOf(row), 1);
    }

    /**
     * Deletes one logical column; cells spanning it shrink.
     * @param {object} table - The table node.
     * @param {number} at - The index of the column.
     */
    static deleteTableColumn(table, at) {
        for (const p of this.tableGrid(table).positions.values()) {
            if (p.left > at || p.right < at) continue;
            if (p.left === p.right) p.row.children.splice(p.row.children.indexOf(p.cell), 1);
            else p.cell.attrs.colspan--;
        }
        table.attrs.widths?.splice(at, 1);
    }

    /**
     * The schema: which children each structured node type may hold, and how many at least.
     * normalize() produces exactly this shape and check() rejects everything else, so a document
     * that passes the check never changes when it is normalized. Content groups: "block" for
     * flow content, "inline" for text-level content, "section" for table sections, "cell" for
     * table cells; any other group names the one accepted node type. Atomic nodes and add-ons
     * that are no containers have no entry, because they hold no children.
     */
    static SCHEMA = {
        doc: { content: "row", min: 1 },
        row: { content: "region", min: 1 },
        region: { content: "block", min: 1 },
        blockquote: { content: "block", min: 1 },
        li: { content: "block", min: 1 },
        td: { content: "block", min: 1 },
        th: { content: "block", min: 1 },
        addon: { content: "block", min: 1 },
        ul: { content: "li", min: 1 },
        ol: { content: "li", min: 1 },
        table: { content: "section", min: 0 },
        thead: { content: "tr", min: 0 },
        tbody: { content: "tr", min: 0 },
        tfoot: { content: "tr", min: 0 },
        tr: { content: "cell", min: 0 },
        p: { content: "inline", min: 0 },
        h1: { content: "inline", min: 0 },
        h2: { content: "inline", min: 0 },
        h3: { content: "inline", min: 0 },
        h4: { content: "inline", min: 0 },
        h5: { content: "inline", min: 0 },
        h6: { content: "inline", min: 0 },
        pre: { content: "inline", min: 0 }
    };

    /**
     * Determines whether a content group accepts a node.
     * @param {string} group - The content group of the parent.
     * @param {object} node - The child.
     * @returns {boolean} True if the child is allowed.
     */
    static accepts(group, node) {
        if (group === "inline") return this.inline(node);
        if (group === "block") return !this.inline(node) && (this.TEXT_BLOCKS.has(node.type) || ["ul", "ol", "blockquote", "table", "hr", "addon"].includes(node.type));
        if (group === "section") return ["thead", "tbody", "tfoot"].includes(node.type);
        if (group === "cell") return node.type === "td" || node.type === "th";
        return node.type === group;
    }

    /**
     * Serializes a value with sorted keys, so sanitized and stored data compare independently
     * of the order their keys were written in.
     * @param {*} value - The JSON-compatible value.
     * @returns {string} The canonical JSON text.
     */
    static canonical(value) {
        if (value === undefined || value === null || typeof value !== "object") return JSON.stringify(value ?? null);
        if (Array.isArray(value)) return "[" + value.map(v => this.canonical(v)).join(",") + "]";
        return "{" + Object.keys(value).filter(k => value[k] !== undefined).sort().map(k => JSON.stringify(k) + ":" + this.canonical(value[k])).join(",") + "}";
    }

    /**
     * Verifies a document against the schema without changing it. Unlike validate(), nothing is
     * repaired: shared documents must be identical on every client and on the server, so a
     * document that would need repair is rejected instead of silently becoming another one.
     * Attributes and marks must already be in their sanitized form, which keeps unsafe URLs and
     * styles out of a document that arrives as transformation steps.
     * @param {object} doc - The document tree.
     * @returns {object} The document.
     * @throws {TypeError} If the document violates the schema; the message names the reason.
     */
    static check(doc) {
        const fail = reason => { throw new TypeError("Editor document violates its schema: " + reason + "."); };
        if (doc?.type !== "doc" || !Array.isArray(doc.children)) fail("no document root");
        const ids = new Set(), known = new Set([...this.TEXT_BLOCKS, ...this.CONTAINERS, "image", "atom", "br", "hr"]);
        let count = 0, text = 0;
        const walk = (node, depth) => {
            if (++count > this.MAX_NODES || depth > this.MAX_DEPTH) fail("structural limit exceeded");
            if (node.type === "text") {
                if (typeof node.text !== "string" || !node.text) fail("empty text");
                text += node.text.length;
                if (text > this.MAX_TEXT) fail("text limit exceeded");
                if (this.canonical(this.marks(node.marks)) !== this.canonical(node.marks ?? {})) fail("unsupported marks");
                return;
            }
            if (!known.has(node.type) || node.type === "doc" && depth) fail("unknown node " + node.type);
            if (depth) {
                if (typeof node.id !== "string" || !this.ID.test(node.id) || ids.has(node.id)) fail("invalid or duplicate id " + node.id);
                ids.add(node.id);
                if (this.canonical(this.attributes(node.type, node.attrs ?? {})) !== this.canonical(node.attrs ?? {})) fail("unsupported attributes on " + node.type);
                if (node.type === "image" && !node.attrs.src) fail("image without source");
            }
            if (!Array.isArray(node.children)) fail("children missing");
            if (this.atomic(node)) {
                if (node.children.length) fail(node.type + " holds children");
                return;
            }
            const rule = this.SCHEMA[node.type];
            if (node.children.length < rule.min) fail(node.type + " needs content");
            for (const child of node.children) {
                if (!child || typeof child !== "object") fail("malformed node");
                if (!this.accepts(rule.content, child)) fail(child.type + " inside " + node.type);
                walk(child, depth + 1);
            }
        };
        walk(doc, 0);
        return doc;
    }

    /**
     * Linearizes the document for operational transformation: every character, the opening and
     * the closing of every structured node and every atomic node occupy one position. The root
     * itself is not part of the sequence. Tokens share attribute and mark objects with the tree,
     * which is safe because neither side mutates them.
     * @param {object} doc - The document tree.
     * @returns {Array<object>} The tokens.
     */
    static tokens(doc) {
        const out = [];
        const walk = node => {
            if (node.type === "text") {
                // indexing walks UTF-16 code units, the unit model positions count in
                for (let i = 0; i < node.text.length; i++) out.push({ t: "c", v: node.text[i], m: node.marks });
                return;
            }
            if (this.atomic(node)) { out.push({ t: "l", n: node.type, id: node.id, a: node.attrs }); return; }
            out.push({ t: "o", n: node.type, id: node.id, a: node.attrs });
            node.children.forEach(walk);
            out.push({ t: "e", n: node.type, id: node.id });
        };
        doc.children.forEach(walk);
        return out;
    }

    /**
     * Rebuilds a document tree from tokens.
     * @param {Array<object>} tokens - The tokens.
     * @param {object} [options] - The options.
     * @param {string} [options.id] - The id of the root, which is not part of the tokens.
     * @param {boolean} [options.lenient=false] - Closes unbalanced nodes and ignores stray
     * closings instead of failing, which is how a document broken by concurrent structural
     * changes is turned back into a tree that normalize() can repair.
     * @returns {object} The document tree; attributes and marks are copies.
     * @throws {TypeError} If the tokens are unbalanced and lenient is not set.
     */
    static fromTokens(tokens, options = {}) {
        const doc = { type: "doc", id: options.id ?? "n0", attrs: {}, children: [] };
        const stack = [doc], memo = new Map();
        const key = m => { let k = memo.get(m); if (k === undefined) { k = this.canonical(m ?? {}); memo.set(m, k); } return k; };
        let run = null, runKey = null;
        const fail = () => { throw new TypeError("Editor tokens are unbalanced."); };
        for (const token of tokens) {
            const parent = stack[stack.length - 1];
            if (token.t === "c") {
                const k = key(token.m);
                if (run && runKey === k && parent.children[parent.children.length - 1] === run) run.text += token.v;
                else { run = { type: "text", text: token.v, marks: JSON.parse(k) }; runKey = k; parent.children.push(run); }
                continue;
            }
            run = null;
            if (token.t === "e") {
                const index = stack.findLastIndex(n => n !== doc && n.id === token.id && n.type === token.n);
                if (index === stack.length - 1) stack.pop();
                else if (!options.lenient) fail();
                else if (index > 0) stack.length = index;
                continue;
            }
            const node = { type: token.n, id: token.id, attrs: JSON.parse(JSON.stringify(token.a ?? {})), children: [] };
            const atomic = this.atomic(node);
            if (atomic !== (token.t === "l") && !options.lenient) fail();
            parent.children.push(node);
            if (!atomic && token.t === "o") stack.push(node);
        }
        if (stack.length !== 1 && !options.lenient) fail();
        return doc;
    }

    /**
     * Turns tokens that violate the schema into the nearest valid document, following the rules
     * of normalize(): inline content outside a text block is wrapped into a paragraph, misplaced
     * table and list structure gives up its wrapper, emptied containers receive an empty
     * paragraph and unbalanced nodes are closed where their parent ends.
     * @param {Array<object>} tokens - The broken tokens.
     * @returns {Array<object>} Valid tokens.
     */
    static repairTokens(tokens) {
        const doc = this.fromTokens(tokens, { lenient: true });
        return this.tokens(this.validate({ version: this.VERSION, doc }).doc);
    }

    /**
     * Maps every caret position to its linear token position. Caret positions count a text
     * block's end as one unit; linear positions count the opening and closing of every node, so
     * the caret at a block's end is the position right before its closing token.
     * @param {object} doc - The document tree.
     * @returns {Array<number>} The linear position per caret position, ascending.
     */
    static linearMap(doc) {
        const map = [];
        let linear = 0;
        const walk = node => {
            if (node.type === "text") { for (let i = 0; i < node.text.length; i++) map.push(linear++); return; }
            if (this.atomic(node)) { map.push(linear++); return; }
            linear++;
            node.children.forEach(walk);
            if (this.TEXT_BLOCKS.has(node.type)) map.push(linear);
            linear++;
        };
        doc.children.forEach(walk);
        map.push(linear);
        return map;
    }

    /**
     * Converts a caret position to a linear position.
     * @param {object} doc - The document tree.
     * @param {number} caret - The caret position.
     * @param {Array<number>} [map] - A precomputed linearMap().
     * @returns {number} The linear position.
     */
    static toLinear(doc, caret, map = this.linearMap(doc)) {
        return map[Math.max(0, Math.min(map.length - 1, Math.floor(caret) || 0))];
    }

    /**
     * Converts a linear position to the nearest caret position at or after it. Linear positions
     * between blocks have no caret of their own; they resolve into the following text block, or
     * to the document end when nothing follows.
     * @param {object} doc - The document tree.
     * @param {number} linear - The linear position.
     * @param {Array<number>} [map] - A precomputed linearMap().
     * @returns {number} The caret position.
     */
    static fromLinear(doc, linear, map = this.linearMap(doc)) {
        let low = 0, high = map.length - 2;
        if (high < 0) return 0;
        if (linear > map[high]) return high;
        while (low < high) {
            const mid = (low + high) >> 1;
            if (map[mid] < linear) low = mid + 1; else high = mid;
        }
        return low;
    }
};
