/** Registers document add-ons through the same model used by editor and reading views. */
(function () {
    const ui = webexpress.webui;
    /**
     * Resolves the document add-on vocabulary.
     * @param {string} key The key suffix.
     * @returns {string} The localized label.
     */
    const t = key => ui.I18N.translate("webexpress.webui:editor.addon.document." + key);
    const tones = ["info", "success", "warning", "danger", "secondary", "primary"];
    const toneProperty = { name: "tone", label: t("tone"), type: "select", default: "info",
        options: tones.map(value => ({ value, label: t(value) })) };
    ui.EditorAddOns.register("callout", {
        label: t("callout"), description: t("callout.description"), icon: "circle-info",
        type: "block", category: t("category"), isContainer: true, bodyClass: "wx-editor-callout",
        properties: [toneProperty, { name: "title", label: t("title"), type: "text", default: "" }],
        content: "<p></p>"
    });
    ui.EditorAddOns.register("status", {
        label: t("status"), description: t("status.description"), icon: "tag",
        type: "inline", category: t("category"),
        properties: [{ name: "text", label: t("text"), type: "text", default: t("status") }, toneProperty],
        /**
         * Formats escaped model properties and restricts CSS variants to known values.
         * @param {object} data The escaped add-on configuration.
         * @returns {string} Safe widget markup.
         */
        renderer: data => `<span class="badge bg-${tones.includes(data.tone) ? data.tone : "secondary"}">${data.text || ""}</span>`
    });
    ui.EditorAddOns.register("toc", {
        label: t("toc"), description: t("toc.description"), icon: "list-ol",
        type: "block", category: t("category"), properties: [],
        /** @returns {string} The controller host shared by both views. */
        renderer: () => '<nav class="wx-document-toc wx-webui-document-toc"></nav>'
    });

    /**
     * Collects the pictures the author placed, leaving out those an add-on draws for itself.
     * @param {HTMLElement} root The document, in the editor or in the reading view.
     * @returns {HTMLImageElement[]} The pictures in document order.
     */
    const pictures = root => Array.from(root.querySelectorAll("img")).filter(image => image.getAttribute("src")
        && !image.closest(".wx-document-carousel,.wx-addon-body-widget,.wx-content-inline,.wx-addon-inline-frame,.wx-editor-frame-toolbar"));
    const speeds = ["0", "10", "5", "3", "2"];
    /**
     * Reads the stored choice of pictures.
     * @param {string} value A JSON list of addresses, or nothing for every picture.
     * @returns {string[]|null} The chosen addresses, or null for every picture.
     */
    const chosen = value => {
        try {
            const list = JSON.parse(value || "null");
            return Array.isArray(list) && list.length ? list : null;
        } catch {
            return null;
        }
    };
    ui.EditorAddOns.register("carousel", {
        label: t("carousel"), description: t("carousel.description"), icon: "images",
        type: "block", category: t("category"),
        properties: [
            { name: "images", label: t("carousel.images"), type: "images", default: "", hint: t("carousel.images.hint"),
                options: root => [...new Map(pictures(root).map(image => [image.getAttribute("src"), image.getAttribute("alt") || ""]))]
                    .map(([value, label]) => ({ value, label: label || value.split("/").pop(), image: value })) },
            { name: "interval", label: t("carousel.interval"), type: "select", default: "5",
                options: speeds.map(value => ({ value, label: t("carousel.interval." + value) })) }
        ],
        /**
         * Keeps only the choice and the pace in the document; the pictures are read from it when shown.
         * @param {object} data The add-on configuration.
         * @returns {HTMLElement} The controller host shared by both views.
         */
        build: data => {
            const host = document.createElement("div");
            host.className = "wx-document-carousel wx-webui-document-carousel";
            host.setAttribute("data-interval", speeds.includes(data?.interval) ? data.interval : "5");
            if (chosen(data?.images)) host.setAttribute("data-images", data.images);
            return host;
        }
    });

    /** Shows every picture of its document as an endlessly repeating sequence of slides. */
    ui.DocumentCarouselCtrl = class extends ui.Ctrl {
        /**
         * Defers root discovery until the controller host has joined its document.
         * @param {HTMLElement} element The add-on host.
         */
        constructor(element) {
            super(element);
            this._timer = setTimeout(() => {
                this._root = element.closest(".wx-editor-content") || element.closest(".wx-content");
                if (!this._root) return;
                // pictures arrive by typing, pasting, uploading and by other authors, none
                // of which is certain to raise an input event
                this._observer = new MutationObserver(() => this.render());
                this._observer.observe(this._root, { childList: true, subtree: true, attributes: true, attributeFilter: ["src", "alt"] });
                this.render();
            }, 0);
        }
        /** Rebuilds the slides, but only when the pictures differ, as its own changes are observed too. */
        render() {
            if (!this._root) return;
            const selection = chosen(this._element.getAttribute("data-images"));
            const slides = pictures(this._root).map(image => [image.getAttribute("src"), image.getAttribute("alt") || ""])
                .filter(([src]) => !selection || selection.includes(src));
            const signature = JSON.stringify(slides);
            if (signature === this._signature) return;
            this._signature = signature;
            this._disposeCarousel();
            this._element.textContent = "";
            if (!slides.length) {
                const note = document.createElement("span");
                note.className = "wx-document-carousel-empty";
                note.textContent = t("carousel.empty");
                this._element.appendChild(note);
                return;
            }
            const create = (tag, className, attributes = {}) => {
                const node = document.createElement(tag);
                node.className = className;
                for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
                return node;
            };
            const carousel = create("div", "carousel");
            carousel.setAttribute("data-wx-interval", String(Number(this._element.getAttribute("data-interval") ?? 5) * 1000));
            const track = create("div", "carousel-inner");
            slides.forEach(([src, alt]) => {
                const slide = create("div", "carousel-item");
                slide.appendChild(create("img", "", { src, alt }));
                track.appendChild(slide);
            });
            carousel.appendChild(track);
            if (slides.length > 1) {
                for (const [direction, label] of [["prev", "previous"], ["next", "next"]]) {
                    const button = create("button", "carousel-control-" + direction, { type: "button", "data-wx-slide": direction,
                        "aria-label": ui.I18N.translate("webexpress.webui:carousel." + label) });
                    button.appendChild(create("span", "carousel-control-" + direction + "-icon", { "aria-hidden": "true" }));
                    carousel.appendChild(button);
                }
                const indicators = create("div", "carousel-indicators");
                slides.forEach((picture, index) => indicators.appendChild(create("button", "",
                    { type: "button", "data-wx-slide-to": String(index), "aria-label": String(index + 1) })));
                carousel.appendChild(indicators);
            }
            this._element.appendChild(carousel);
            this._carousel = new ui.CarouselCtrl(carousel);
        }
        /** Stops the timer and observers of the slides about to be replaced. */
        _disposeCarousel() {
            this._carousel?.destroy();
            this._carousel = null;
        }
        /** Releases the deferred render, the observer and the slides when the widget is removed. */
        destroy() {
            clearTimeout(this._timer);
            this._observer?.disconnect();
            this._disposeCarousel();
            super.destroy();
        }
    };
    ui.Controller.registerClass("wx-webui-document-carousel", ui.DocumentCarouselCtrl);

    /** Builds a contents list scoped to its document without altering editor model content. */
    ui.DocumentTocCtrl = class extends ui.Ctrl {
        /**
         * Defers root discovery until the controller host has joined its document.
         * @param {HTMLElement} element The add-on host.
         */
        constructor(element) {
            super(element);
            this._onInput = () => this.render();
            this._timer = setTimeout(() => {
                this._root = element.closest(".wx-editor-content") || element.closest(".wx-content");
                this._root?.addEventListener("input", this._onInput);
                this.render();
            }, 0);
        }
        /** Rebuilds entries after document edits using text nodes for heading captions. */
        render() {
            if (!this._root) return;
            const editing = this._root.classList.contains("wx-editor-content");
            const headings = Array.from(this._root.querySelectorAll("h1,h2,h3,h4,h5,h6"))
                .filter(heading => !heading.closest(".wx-document-toc,.wx-editor-frame-toolbar") && heading.textContent.trim());
            this._element.textContent = "";
            this._element.setAttribute("aria-label", t("toc"));
            const title = document.createElement("strong");
            title.textContent = t("toc");
            this._element.appendChild(title);
            const list = document.createElement("ol");
            headings.forEach((heading, index) => {
                const item = document.createElement("li");
                item.style.marginLeft = (Number(heading.tagName.slice(1)) - 1) + "em";
                const caption = document.createElement(editing ? "span" : "a");
                caption.textContent = heading.textContent;
                if (!editing) {
                    if (!heading.id) {
                        let id = "wx-heading-" + index;
                        while (document.getElementById(id)) id += "-";
                        heading.id = id;
                    }
                    caption.setAttribute("href", "#" + encodeURIComponent(heading.id));
                }
                item.appendChild(caption);
                list.appendChild(item);
            });
            if (!headings.length) list.textContent = t("toc.empty");
            this._element.appendChild(list);
        }
        /** Releases the deferred render and document listener when the widget is removed. */
        destroy() {
            clearTimeout(this._timer);
            this._root?.removeEventListener("input", this._onInput);
            super.destroy();
        }
    };
    ui.Controller.registerClass("wx-webui-document-toc", ui.DocumentTocCtrl);
})();
