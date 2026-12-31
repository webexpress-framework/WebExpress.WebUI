/**
 * Previews of the pictures and documents a text shows or links to and of the files a file list
 * offers, in a modal that pages through all of them like a carousel.
 *
 * Pictures and PDF files are shown by the browser itself. The other formats are prepared by the
 * server (WebExpress.WebUI.WebPreview.FilePreview), whose address of the file is asked with
 * preview=true: CSV and XLSX arrive as a workbook, which the spreadsheet control shows read-only,
 * DOCX and PPTX as a page of their sheets or slides, which a frame without scripts shows and
 * the dialog pages through.
 */

/**
 * The preview dialog. It belongs to the document, opens above whatever dialog an editor is in
 * and pages through the items it was given.
 */
webexpress.webui.FilePreviewModal = class extends webexpress.webui.ModalCtrl {

    /**
     * The items of the dialog, the shown position, the number and the end of the latest request, the
     * spreadsheet of a shown workbook, the slides or sheets of a shown document, and when the
     * wheel last moved and last turned a slide.
     */
    _items = [];
    _index = 0;
    _request = 0;
    _abort = null;
    _sheet = null;
    _pages = [];
    _wheeled = -Infinity;
    _wheelTurned = -Infinity;

    /**
     * Builds the dialog with its stage, the two buttons beside it and the download link.
     */
    constructor() {
        super(document.createElement("dialog"));

        this._size = "modal-xl";
        this._element.classList.add("wx-file-preview");
        this._bodyDiv.classList.add("wx-file-preview-body");

        this._stage = document.createElement("div");
        this._stage.className = "wx-file-preview-stage";
        this._stage.tabIndex = 0;
        this._previous = this._arrow("prev", "previous", -1);
        this._next = this._arrow("next", "next", 1);
        this._bodyDiv.append(this._previous, this._stage, this._next);

        this._counter = document.createElement("span");
        this._counter.className = "wx-file-preview-counter me-auto";
        this._counter.setAttribute("role", "status");
        this._download = document.createElement("a");
        this._download.className = "btn btn-primary";
        webexpress.webui.Icon.label(this._download, "download", this._i18n("webexpress.webui:filepreview.download"));
        this._footerDiv.prepend(this._counter, this._buildPager(), this._download);

        this._element.addEventListener("keydown", event => {
            if (this._turn(event)) {
                return;
            }
            const direction = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
            // a stage wider than its window scrolls with these keys, and a spreadsheet moves
            // its selection, tab or caret
            if (!direction || this._items.length < 2 || event.defaultPrevented
                || event.target?.closest?.(".wx-file-preview-sheet")
                || event.target === this._stage && this._stage.scrollWidth > this._stage.clientWidth) {
                return;
            }
            event.preventDefault();
            this.goTo(this._index + direction);
        });
        this._element.addEventListener("close", () => {
            this._request++;
            this._abort?.abort();
            this._clear();
        });
        document.body.appendChild(this._element);
    }

    /**
     * Shows the items, starting with one of them.
     * @param {Array<object>} items - The items ({ type, src, name, download }).
     * @param {number} [index=0] - The item shown first.
     */
    open(items, index = 0) {
        this._items = items;
        this.show();
        // the keys belong to the file, not to the first button of the title bar
        this._stage.focus();
        this.goTo(index);
    }

    /**
     * Shows one item; the sequence closes into a circle.
     * @param {number} index - The position.
     * @returns {Promise<void>} Settles once the item is drawn.
     */
    async goTo(index) {
        const count = this._items.length;
        this._index = (index % count + count) % count;
        const item = this._items[this._index];
        const request = ++this._request;
        this._abort?.abort();
        this._abort = new AbortController();

        this._titleHeading.textContent = item.name;
        const icon = document.createElement("i");
        icon.className = this._iconClass(webexpress.webui.FilePreview.ICONS[item.type] ?? "file");
        this.openerIcon = icon;
        this._counter.textContent = count > 1 ? (this._index + 1) + " / " + count : "";
        this._previous.hidden = this._next.hidden = count < 2;
        this._download.href = item.download || item.src;
        this._download.setAttribute("download", item.name);
        this._message("webexpress.webui:filepreview.loading", "status");
        this._stage.setAttribute("aria-busy", "true");

        let content;
        try {
            content = await this._render(item, this._abort.signal);
        } catch (error) {
            content = this._note("webexpress.webui:filepreview.failed", "alert");
        }
        // a later item was asked for while this one was read
        if (request !== this._request) {
            return;
        }
        this._stage.removeAttribute("aria-busy");
        this._clear();
        if (content.sheets) {
            this._showWorkbook(content);
        } else {
            this._stage.appendChild(content);
        }
        this._stage.scrollTop = 0;
    }

    /**
     * Shows a workbook in a read-only spreadsheet, which measures itself and so is built in place.
     * It goes without the status bar, which tells the mode of editing and ends it.
     * @param {object} workbook - The workbook as JSON data.
     */
    _showWorkbook(workbook) {
        const host = document.createElement("div");
        host.className = "wx-file-preview-sheet";
        for (const [name, value] of Object.entries({ readonly: "true", toolbar: "false", "status-bar": "false", fill: "true" })) {
            host.setAttribute("data-" + name, value);
        }
        this._stage.appendChild(host);
        try {
            this._sheet = new webexpress.webui.SpreadsheetCtrl(host);
            this._sheet.setWorkbook(workbook, { emit: false });
        } catch (error) {
            console.warn("file preview: the workbook cannot be shown", error);
            this._message("webexpress.webui:filepreview.failed", "alert");
        }
    }

    /**
     * Empties the stage and releases the spreadsheet it showed.
     */
    _clear() {
        this._sheet?.destroy();
        this._sheet = null;
        this._pages = [];
        this._pager.hidden = true;
        this._stage.textContent = "";
    }

    /**
     * Draws one item.
     * @param {object} item - The item.
     * @param {AbortSignal} [signal] - Ends the request once another item is asked for.
     * @returns {Promise<HTMLElement|object>} The element to show, or the data of a workbook.
     */
    async _render(item, signal) {
        if (item.type === "image") {
            const image = document.createElement("img");
            image.className = "wx-file-preview-image";
            image.alt = item.name;
            image.addEventListener("error", () => {
                if (image.parentNode === this._stage) {
                    this._message("webexpress.webui:filepreview.failed", "alert");
                }
            });
            image.src = item.src;
            return image;
        }

        // the server turns a document into a page or a workbook; for a PDF the parameter only asks
        // a download address to show the file in place, and any other address ignores it
        const address = new URL(item.src, globalThis.location?.href);
        address.searchParams.set("preview", "true");
        const result = await webexpress.webui.Transport.request(address.href, { signal });
        if (result.status === 413) {
            return this._note("webexpress.webui:filepreview.toolarge", "status");
        }
        if (!result.ok) {
            throw new Error(result.error.message);
        }

        // an address that asks to be saved would start a download instead of filling the frame,
        // and a resource that knows nothing of previews answers the file itself
        const disposition = result.response?.headers?.get("Content-Disposition") || "";
        const type = result.contentType || "";
        const saved = /^\s*attachment/i.test(disposition);
        if (!saved && (item.type === "csv" || item.type === "xlsx") && /application\/json/i.test(type)) {
            if (Array.isArray(result.data?.sheets)) {
                return result.data;
            }
            throw new Error("no workbook");
        }
        if (!saved && (item.type === "docx" || item.type === "pptx") && /application\/xhtml\+xml/i.test(type)) {
            const page = this._frame(item);
            // the frame runs no script; the one permission lets the dialog page through it
            page.setAttribute("sandbox", "allow-same-origin");
            page.addEventListener("load", () => this._showPages(page, item));
            page.srcdoc = result.data.text;
            return page;
        }
        if (saved || !/application\/pdf/i.test(type)) {
            return this._note("webexpress.webui:filepreview.unavailable", "status");
        }
        // the browser keeps the answer that was just read, so the frame takes it from there
        const frame = this._frame(item);
        frame.src = address.href;
        return frame;
    }

    /**
     * Builds the frame a document is shown in.
     * @param {object} item - The item.
     * @returns {HTMLIFrameElement} The empty frame.
     */
    _frame(item) {
        const frame = document.createElement("iframe");
        frame.className = "wx-file-preview-frame";
        frame.title = item.name;
        return frame;
    }

    /**
     * Builds the two buttons that turn the slides or sheets of a document, and what stands
     * between them.
     * @returns {HTMLElement} The pager, hidden until a document is shown.
     */
    _buildPager() {
        this._pager = document.createElement("div");
        this._pager.className = "wx-file-preview-pager";
        this._pager.hidden = true;
        const button = (icon, step) => {
            const element = document.createElement("button");
            element.type = "button";
            element.className = "btn btn-sm btn-outline-secondary";
            element.innerHTML = `<i class="${this._iconClass(icon)}" aria-hidden="true"></i>`;
            element.addEventListener("click", () => this._turnTo(this._pageIndex() + step));
            return element;
        };
        this._pageUp = button("chevron-up", -1);
        this._pageDown = button("chevron-down", 1);
        this._pageStatus = document.createElement("span");
        this._pageStatus.setAttribute("role", "status");
        this._pager.append(this._pageUp, this._pageStatus, this._pageDown);
        return this._pager;
    }

    /**
     * Offers the slides or sheets of a document once its frame has read it.
     * @param {HTMLIFrameElement} frame - The frame.
     * @param {object} item - The item it shows.
     */
    _showPages(frame, item) {
        const page = frame.contentDocument;
        if (!page || frame.parentNode !== this._stage) {
            return;
        }
        this._pages = [...page.querySelectorAll("section")];
        this._slides = item.type === "pptx";
        const kind = this._slides ? "slide" : "sheet";
        for (const [button, step] of [[this._pageUp, "previous"], [this._pageDown, "next"]]) {
            const label = this._i18n(`webexpress.webui:filepreview.${kind}.${step}`);
            button.title = label;
            button.setAttribute("aria-label", label);
        }
        this._pageLabel = this._i18n("webexpress.webui:filepreview." + kind);
        // a presentation of a single slide says so, instead of looking as if paging were missing
        this._pager.hidden = this._pages.length < (this._slides ? 1 : 2);
        page.addEventListener("scroll", () => this._updatePager(), { passive: true });
        if (this._slides) {
            page.addEventListener("wheel", event => this._wheel(event), { passive: false });
        }
        // a key pressed within the frame does not reach the dialog
        page.addEventListener("keydown", event => {
            const direction = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
            if (event.key === "Escape") {
                this.hide();
            } else if (!this._turn(event) && direction && this._items.length > 1) {
                event.preventDefault();
                this.goTo(this._index + direction);
            }
        });
        this._updatePager();
    }

    /**
     * Turns the slides or sheets for a key: page up and down in any document, and in a
     * presentation also the vertical arrows, the space bar, home and end.
     * @param {KeyboardEvent} event - The key.
     * @returns {boolean} Whether the key was used.
     */
    _turn(event) {
        // the space bar presses the button that has the focus
        if (this._pages.length < 2 || event.ctrlKey || event.metaKey || event.altKey
            || event.key === " " && event.target?.closest?.("button, a")) {
            return false;
        }
        const index = this._pageIndex();
        const targets = { PageUp: index - 1, PageDown: index + 1 };
        if (this._slides) {
            Object.assign(targets, {
                ArrowUp: index - 1, ArrowDown: index + 1, " ": index + (event.shiftKey ? -1 : 1),
                Home: 0, End: this._pages.length - 1
            });
        }
        if (!(event.key in targets)) {
            return false;
        }
        event.preventDefault();
        this._turnTo(targets[event.key]);
        return true;
    }

    /**
     * Turns one slide per notch of the wheel. The fading events of a touchpad follow each other
     * closely and count as one movement, unless it lasts.
     * @param {WheelEvent} event - The movement.
     */
    _wheel(event) {
        // the wheel zooms with the control key
        if (event.ctrlKey || Math.abs(event.deltaY) <= Math.abs(event.deltaX)) {
            return;
        }
        event.preventDefault();
        const paused = event.timeStamp - this._wheeled > 120;
        this._wheeled = event.timeStamp;
        if (paused || event.timeStamp - this._wheelTurned > 600) {
            this._wheelTurned = event.timeStamp;
            this._turnTo(this._pageIndex() + Math.sign(event.deltaY));
        }
    }

    /**
     * Returns the slide or sheet in view: the last one that starts above the middle.
     * @returns {number} The position.
     */
    _pageIndex() {
        const middle = (this._stage.querySelector("iframe")?.clientHeight ?? 0) / 2;
        return Math.max(0, this._pages.findLastIndex(page => page.getBoundingClientRect().top <= middle));
    }

    /**
     * Brings a slide or sheet into view.
     * @param {number} index - The position, kept within the document.
     */
    _turnTo(index) {
        this._pages[Math.max(0, Math.min(index, this._pages.length - 1))]?.scrollIntoView({ block: "start" });
        this._updatePager();
    }

    /**
     * Writes which slide or sheet is in view.
     */
    _updatePager() {
        const index = this._pageIndex();
        const text = `${this._pageLabel} ${index + 1} / ${this._pages.length}`;
        // an unchanged status is not written again, as it would be read out again
        if (this._pageStatus.textContent !== text) {
            this._pageStatus.textContent = text;
        }
        this._pageUp.disabled = index === 0;
        this._pageDown.disabled = index === this._pages.length - 1;
    }

    /**
     * Builds one of the two buttons beside the stage.
     * @param {string} direction - "prev" or "next".
     * @param {string} label - The key of its name below filepreview.
     * @param {number} step - The positions it moves.
     * @returns {HTMLElement} The button.
     */
    _arrow(direction, label, step) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "wx-file-preview-arrow wx-file-preview-" + direction;
        button.setAttribute("aria-label", this._i18n("webexpress.webui:filepreview." + label));
        button.innerHTML = `<i class="${this._iconClass(direction === "prev" ? "angle-left" : "angle-right")}" aria-hidden="true"></i>`;
        button.addEventListener("click", () => this.goTo(this._index + step));
        return button;
    }

    /**
     * Builds a message of the stage.
     * @param {string} key - The i18n key.
     * @param {string} role - The ARIA role.
     * @returns {HTMLElement} The message.
     */
    _note(key, role) {
        const note = document.createElement("p");
        note.className = "wx-file-preview-note";
        note.setAttribute("role", role);
        note.textContent = this._i18n(key);
        return note;
    }

    /**
     * Replaces the content of the stage with a message.
     * @param {string} key - The i18n key.
     * @param {string} role - The ARIA role.
     */
    _message(key, role) {
        this._clear();
        this._stage.appendChild(this._note(key, role));
    }
};

/**
 * Opens the preview for a click on a picture or a linked document of a text, in the editor and
 * in the reading view alike, and for a click on a file of a file list.
 */
webexpress.webui.FilePreview = new class {

    /**
     * The texts whose pictures and links open the preview.
     */
    ROOTS = ".wx-editor-content, .wx-content";

    /**
     * The file lists whose files open the preview, and the element of one file within them.
     */
    LISTS = ".wx-file-view, .wx-file-list";
    ENTRY = "tr, li, .wx-file-view-card";

    /** File endings per preview. */
    TYPES = {
        image: ["png", "jpg", "jpeg", "jfif", "jpe", "gif", "webp", "bmp", "svg", "avif"],
        pdf: ["pdf"],
        csv: ["csv", "tsv"],
        docx: ["docx"],
        xlsx: ["xlsx", "xlsm"],
        pptx: ["pptx"]
    };

    /** The icon per preview, which the title bar of the dialog shows. */
    ICONS = {
        image: "file-image",
        pdf: "file-pdf",
        csv: "file-csv",
        docx: "file-word",
        xlsx: "file-excel",
        pptx: "file-powerpoint"
    };

    /** Pictures that are decoration of a widget rather than content of the text. */
    DECORATION = ".wx-mention, .wx-avatar, .avatar, .wx-icon, .wx-editor-instruction, [data-wx-preview=\"off\"]";

    /**
     * The dialog, built on first use, and the delayed opening of the editor.
     */
    _modal = null;
    _pending = null;

    /**
     * Listens for the clicks of the whole document.
     */
    constructor() {
        document.addEventListener("click", event => this._click(event));
        // in the editor a double click opens the settings of a picture, so it takes back the
        // preview its first click asked for
        document.addEventListener("dblclick", () => clearTimeout(this._pending));
    }

    /**
     * Shows items in the preview dialog.
     * @param {Array<object>} items - The items ({ type, src, name, download }).
     * @param {number} [index=0] - The item shown first.
     */
    open(items, index = 0) {
        if (!items?.length) {
            return;
        }
        this._modal ??= new webexpress.webui.FilePreviewModal();
        this._modal.open(items, index);
    }

    /**
     * Returns the preview a file name asks for.
     * @param {string} name - A file name or path.
     * @returns {string|null} The type, or null for a file without preview.
     */
    typeOf(name) {
        const extension = /\.([a-z0-9]+)\s*$/i.exec(name || "")?.[1]?.toLowerCase();
        return Object.keys(this.TYPES).find(type => this.TYPES[type].includes(extension)) ?? null;
    }

    /**
     * Describes a link to a file of this site. The file is told by its name: the data-file-name
     * attribute, a name, filename or file parameter, the path, or the text of the link.
     * @param {HTMLElement} link - The anchor.
     * @returns {object|null} The item, or null for a link that is no previewable file.
     */
    describeLink(link) {
        const href = link.getAttribute("href");
        let address;
        // an address within the page is no file; a file still being stored carries one
        if (!href || href.startsWith("#")) {
            return null;
        }
        try {
            address = new URL(href, globalThis.location?.href);
        } catch {
            return null;
        }
        // another site does not answer a script, and following the link is what it is for
        if (address.origin !== globalThis.location?.origin) {
            return null;
        }
        const file = address.pathname.split("/").pop();
        const names = [link.getAttribute("data-file-name"),
            ...["name", "filename", "file"].map(key => address.searchParams.get(key)),
            this._decode(file), (link.textContent || "").trim()];
        const name = names.find(candidate => this.typeOf(candidate));
        return name ? { type: this.typeOf(name), src: address.href, name, download: address.href } : null;
    }

    /**
     * Describes what a click on a node of a text shows.
     * @param {HTMLElement} node - A picture or anchor.
     * @param {HTMLElement} root - The text it belongs to.
     * @returns {object|null} The item, or null where the click keeps its own meaning.
     */
    describe(node, root) {
        if (node.tagName !== "IMG") {
            return this.describeLink(node);
        }
        const source = node.getAttribute("src");
        if (!source || node.closest(this.DECORATION)) {
            return null;
        }
        const link = node.closest("a[href]");
        if (link && root.contains(link)) {
            const file = this.describeLink(link);
            // a picture that leads somewhere else keeps leading there, unless the text is
            // being edited, where no link is followed
            if (file || !root.matches(".wx-editor-content")) {
                return file;
            }
        }
        const src = new URL(source, globalThis.location?.href).href;
        return { type: "image", src, name: node.getAttribute("alt") || this._decode(src.split(/[?#]/)[0].split("/").pop()), download: src };
    }

    /**
     * Lists everything of a text that can be previewed, in the order of the text.
     * @param {HTMLElement} root - The text.
     * @returns {Array<object>} The items, each address once.
     */
    collect(root) {
        const items = new Map();
        for (const node of root.querySelectorAll("img, a[href]")) {
            const item = this.describe(node, root);
            if (item && !items.has(item.src)) {
                items.set(item.src, item);
            }
        }
        return [...items.values()];
    }

    /**
     * Describes the file an entry of a file list stands for.
     * @param {HTMLElement} entry - The row, card or earlier version.
     * @returns {object|null} The item, or null for a file without preview.
     */
    describeEntry(entry) {
        const link = entry.querySelector("a.wx-link");
        if (!link) {
            return null;
        }
        const item = this.describeLink(link);
        if (item) {
            // the thumbnail is the address that serves the picture for display
            const thumbnail = item.type === "image" && entry.querySelector("img")?.getAttribute("src");
            return thumbnail ? { ...item, src: new URL(thumbnail, globalThis.location?.href).href } : item;
        }
        // an earlier version on a card shows its number, the card knows the file name
        const name = entry.closest(".wx-file-view-card")?.getAttribute("data-file-name");
        const href = link.getAttribute("href");
        const type = this.typeOf(name);
        if (!type || !href || href.startsWith("#")) {
            return null;
        }
        const address = new URL(href, globalThis.location?.href);
        return address.origin === globalThis.location?.origin
            ? { type, src: address.href, name, download: address.href }
            : null;
    }

    /**
     * Lists the files of a file list that can be previewed, each in its current version.
     * @param {HTMLElement} list - The file list.
     * @returns {Array<object>} The items, each address once.
     */
    collectFiles(list) {
        const items = new Map();
        for (const entry of list.querySelectorAll("tr, .wx-file-view-card")) {
            const item = entry.classList.contains("wx-file-version") ? null : this.describeEntry(entry);
            if (item && !items.has(item.src)) {
                items.set(item.src, item);
            }
        }
        return [...items.values()];
    }

    /**
     * Lists the files of all file lists of the page, such as the attachments beside a text.
     * @returns {Array<object>} The items.
     */
    _attached() {
        return [...document.querySelectorAll(this.LISTS)]
            .filter(list => !list.closest("dialog:not([open])"))
            .flatMap(list => this.collectFiles(list));
    }

    /**
     * Opens the dialog on an item, among the others where it is one of them.
     * @param {object} item - The item that was clicked.
     * @param {Array<object>} items - The items to page through; a repeated address counts once.
     */
    _show(item, items) {
        const unique = [...new Map(items.map(entry => [entry.src, entry])).values()];
        const index = unique.findIndex(entry => entry.src === item.src);
        this.open(index < 0 ? [item] : unique, Math.max(index, 0));
    }

    /**
     * Opens the preview for a click on the name or the thumbnail of a file.
     * @param {MouseEvent} event - The click.
     * @param {HTMLElement} node - The clicked picture or anchor.
     */
    _clickFile(event, node) {
        const entry = node.closest(this.ENTRY);
        const list = node.closest(".wx-file-view") ?? node.closest(".wx-file-list");
        // a link in the description of a file keeps its own meaning
        if (!entry || !list || node.tagName !== "IMG" && node !== entry.querySelector("a.wx-link")) {
            return;
        }
        const item = this.describeEntry(entry);
        if (item) {
            event.preventDefault();
            this._show(item, this.collectFiles(list));
        }
    }

    /**
     * Opens the preview for a plain click on a picture, document or file.
     * @param {MouseEvent} event - The click.
     */
    _click(event) {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) {
            return;
        }
        const node = event.target?.closest?.("img, a[href]");
        const root = node?.closest(this.ROOTS + ", " + this.LISTS);
        if (!root || node.closest("button")) {
            return;
        }
        if (root.matches(this.LISTS)) {
            this._clickFile(event, node);
            return;
        }
        const item = this.describe(node, root);
        if (!item) {
            return;
        }
        const editing = root.matches(".wx-editor-content");
        // text that was just marked by dragging is meant to be edited, not opened
        if (editing && node.tagName !== "IMG" && globalThis.getSelection?.()?.isCollapsed === false) {
            return;
        }
        event.preventDefault();
        clearTimeout(this._pending);
        const show = () => this._show(item, [...this.collect(root), ...this._attached()]);
        if (!editing) {
            show();
        } else if (event.detail < 2) {
            this._pending = setTimeout(show, 250);
        }
    }

    /**
     * Decodes a percent encoded name.
     * @param {string} text - The encoded text.
     * @returns {string} The name, or the text itself where it is not validly encoded.
     */
    _decode(text) {
        try {
            return decodeURIComponent(text);
        } catch {
            return text;
        }
    }
};
