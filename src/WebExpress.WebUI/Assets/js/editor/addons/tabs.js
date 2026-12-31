/**
 * Registers tabs as an add-on of the editor: a container whose sections are containers of their
 * own, so a section takes whatever a document takes, tables, pictures and other add-ons included.
 * The author sees the sections one below the other and works on all of them at once; the reading
 * view turns them into the panes of a TabCtrl, and on paper they stand below each other again,
 * each under its title.
 */
(function () {
    const ui = webexpress.webui;
    /**
     * Resolves the vocabulary of the add-on.
     * @param {string} key The key suffix.
     * @returns {string} The localized text.
     */
    const t = key => ui.I18N.translate("webexpress.webui:editor.addon.document.tab" + key);
    /**
     * Names a section nobody titled.
     * @param {number} number The place of the section, counted from one.
     * @returns {string} The title.
     */
    const untitled = number => t(".new").replace("{n}", String(number));

    ui.EditorAddOns.register("tabs", {
        label: t("s"), description: t("s.description"), icon: "tab-page",
        type: "block", category: ui.I18N.translate("webexpress.webui:editor.addon.document.category"), isContainer: true,
        contentClass: "wx-document-tabs wx-webui-document-tabs",
        // the frame offers to add one of these, because a section is no add-on of the library
        child: { name: "tab", label: t(".add"), data: count => ({ title: untitled(count + 1) }) },
        /** @returns {DocumentFragment} The two sections a new block starts with. */
        build: () => {
            const sections = document.createDocumentFragment();
            for (const number of [1, 2]) {
                const frame = document.createElement("div");
                frame.className = "wx-addon-frame";
                frame.setAttribute("data-addon-id", "tab");
                frame.setAttribute("data-title", untitled(number));
                const body = document.createElement("div");
                body.className = "wx-addon-body-container";
                body.appendChild(document.createElement("p"));
                frame.appendChild(body);
                sections.appendChild(frame);
            }
            return sections;
        }
    });

    ui.EditorAddOns.register("tab", {
        label: t(""), icon: "tab-section", type: "block", isContainer: true, contentClass: "wx-document-tab",
        // named by its parent, it is left out of the library
        parent: "tabs",
        /** @param {object} data The configuration. @returns {string} The title of the frame. */
        caption: data => data.title,
        properties: [{ name: "title", label: ui.I18N.translate("webexpress.webui:editor.addon.document.title"), type: "text", default: "" }],
        content: "<p></p>"
    });

    /** Turns the sections of a tabs block into the panes of a tab control. */
    ui.DocumentTabsCtrl = class extends ui.Ctrl {
        static _nextId = 0;

        /**
         * Hands the sections to a tab control. What the author wrote between two sections joins
         * the one before it, and what stands ahead of the first one stays above the tabs.
         * @param {HTMLElement} element - The add-on block of the reading view.
         */
        constructor(element) {
            super(element);
            const host = document.createElement("div");
            let view = null;
            for (const node of Array.from(element.childNodes)) {
                if (node.nodeType === 1 && node.classList.contains("wx-document-tab")) {
                    view = document.createElement("div");
                    // the control derives its ids from the time, which two blocks of a page share
                    view.id = "wx-document-tab-" + (++ui.DocumentTabsCtrl._nextId);
                    view.className = "wx-tab-view";
                    view.dataset.label = (node.getAttribute("data-title") || "").trim() || untitled(host.childNodes.length + 1);
                    while (node.firstChild) view.appendChild(node.firstChild);
                    node.remove();
                    host.appendChild(view);
                } else if (ui.ContentFormat._isEmptyParagraph(node)) node.remove();
                else if (view) view.appendChild(node);
            }
            if (!view) return;
            element.appendChild(host);
            this._tabs = new ui.TabCtrl(host);
            this._onHash = () => this._reveal();
            window.addEventListener("hashchange", this._onHash);
            // a page opened with an anchor changes no hash. The contents list gives the headings
            // their anchors in a timer of its own, which may be set after this one, so the anchor
            // is looked for one timer later
            if (window.location?.hash) this._timer = setTimeout(() => { this._timer = setTimeout(this._onHash, 0); }, 0);
        }

        /**
         * Finds the element the address names, by the anchor as it stands and decoded.
         * @returns {HTMLElement|null} The element, or null without one.
         */
        _target() {
            const anchor = (window.location?.hash || "").slice(1);
            if (!anchor) return null;
            let decoded = anchor;
            // a percent sign that encodes nothing is part of the name
            try { decoded = decodeURIComponent(anchor); } catch { /* taken as it stands */ }
            return document.getElementById(anchor) || document.getElementById(decoded);
        }

        /** Opens the pane an address leads into, since the browser cannot scroll to a hidden one. */
        _reveal() {
            const target = this._target();
            const pane = target && this._element.contains(target) ? target.closest(".tab-pane") : null;
            // a block inside of a section opens its own pane; this one opens the section around it
            for (let node = pane; node; node = node.parentElement?.closest(".tab-pane")) this._tabs.selectTab(node.id);
            if (pane) target.scrollIntoView();
        }

        /** Releases the tab control, the timer and the listener when the block is removed. */
        destroy() {
            clearTimeout(this._timer);
            if (this._onHash) window.removeEventListener("hashchange", this._onHash);
            this._tabs?.destroy();
            this._tabs = null;
            super.destroy();
        }
    };
    ui.Controller.registerClass("wx-webui-document-tabs", ui.DocumentTabsCtrl);
})();
