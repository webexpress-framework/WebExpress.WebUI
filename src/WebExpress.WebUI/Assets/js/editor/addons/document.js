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

    // "auto" leaves the pace to the control and respects reduced motion, a chosen time does not
    const speeds = ["auto", "0", "10", "5", "3", "2"];
    ui.EditorAddOns.register("carousel", {
        label: t("carousel"), description: t("carousel.description"), icon: "images",
        type: "block", category: t("category"), isContainer: true,
        // the author lays the pictures into the frame and sees them there side by side; only
        // the reading view turns the block into slides
        bodyClass: "wx-document-carousel-body", contentClass: "wx-document-carousel wx-webui-document-carousel",
        properties: [
            { name: "interval", label: t("carousel.interval"), type: "select", default: "auto",
                options: speeds.map(value => ({ value, label: t("carousel.interval." + value) })) },
            // the frame and the reading block carry these as data-align and data-width, the
            // stylesheet does the rest; its width rules follow the steps of the slider
            { name: "align", label: t("align"), type: "select", default: "left",
                options: ["left", "center", "right", "wrap-left", "wrap-right"].map(value => ({ value, label: t("align." + value) })) },
            { name: "width", label: t("width"), type: "range", default: "100", min: 20, max: 100, step: 5, unit: " %" }
        ],
        content: "<p></p>"
    });

    /** Turns the pictures inside a carousel block into an endlessly repeating sequence of slides. */
    ui.DocumentCarouselCtrl = class extends ui.Ctrl {
        /**
         * Replaces the content of the block with its pictures as slides.
         * @param {HTMLElement} element - The add-on block of the reading view.
         */
        constructor(element) {
            super(element);
            const slides = Array.from(element.querySelectorAll("img")).filter(image => image.getAttribute("src"))
                .map(image => [image.getAttribute("src"), image.getAttribute("alt") || ""]);
            element.textContent = "";
            if (!slides.length) {
                const note = document.createElement("span");
                note.className = "wx-document-carousel-empty";
                note.textContent = t("carousel.empty");
                element.appendChild(note);
                return;
            }
            const create = (tag, className, attributes = {}) => {
                const node = document.createElement(tag);
                node.className = className;
                for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
                return node;
            };
            const carousel = create("div", "carousel");
            // a block read back from HTML carries an empty value where none was chosen
            const pace = element.getAttribute("data-interval") || "auto";
            carousel.setAttribute("data-wx-interval", String(Number(pace === "auto" ? 10 : pace) * 1000));
            if (pace !== "auto") carousel.setAttribute("data-wx-motion", "always");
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
            element.appendChild(carousel);
            this._carousel = new ui.CarouselCtrl(carousel);
        }
        /** Stops the timer of the slides when the block is removed. */
        destroy() {
            this._carousel?.destroy();
            this._carousel = null;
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
