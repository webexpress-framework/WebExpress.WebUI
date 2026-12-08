/**
 * A control field for adding and removing tags with basic functionality and configuration options.
 * It is based on the behavior of simpletags.js and integrates as a WebExpress WebUI control.
 * The following events are triggered:
 * - webexpress.webui.Event.ADD_EVENT
 * - webexpress.webui.Event.REMOVE_EVENT
 */
webexpress.webui.TagCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Constructor: Initializes the control and DOM structure.
     * @param {HTMLElement} element - Host element for the tag control.
     */
    constructor(element) {
        super(element);

        // extract configuration from attributes
        const initialValue = element.getAttribute("data-value") || "";
        this._tags = this._parseTags(initialValue);
        // a tag may bring its own color (value set as { value, color } items), which wins over
        // the color of the control
        this._colors = new Map();

        // extract color configuration from data-color
        this._colorCss = element.getAttribute("data-color-css") || null;
        this._colorStyle = element.getAttribute("data-color-style") || null;

        // build dom structure
        element.classList.add("wx-tag");

        // clean up the dom element
        element.innerHTML = "";
        element.removeAttribute("data-tags");
        element.removeAttribute("data-value");
        element.removeAttribute("data-color-css");
        element.removeAttribute("data-color-style");

        // list for tags
        this._list = document.createElement("ul");
        element.appendChild(this._list);

        // initial rendering
        this.render();
    }

    /**
     * Parses a semicolon-separated string into an array of tags.
     * @param {string} value - The raw string value.
     * @returns {string[]} An array of cleaned tag strings.
     */
    _parseTags(value) {
        if (!value) {
            return [];
        }
        return String(value)
            .split(";")
            .map((t) => { return t.trim(); })
            .filter((t) => { return t.length > 0; });
    }

    /**
     * Returns the fill of a tag that brought its own color.
     * @param {string} tag - The tag.
     * @returns {string|null} The declaration, or null when the tag has no color of its own.
     */
    _tagFill(tag) {
        return webexpress.webui.ContrastColor.fill(this._colors.get(tag));
    }

    /**
     * Renders the tags as <li> elements. A tag is painted in its own color, else in the color
     * of the control, else in primary.
     */
    render() {
        // remove all tag elements
        this._list.innerHTML = "";

        if (!this._tags || this._tags.length === 0) {
            return;
        }

        // use document fragment for efficient batch insertion
        const fragment = document.createDocumentFragment();

        // create tag elements
        this._tags.forEach((tag) => {
            const tagElement = document.createElement("li");
            tagElement.textContent = tag.toLowerCase();
            const fill = this._tagFill(tag);

            // set color if defined
            if (fill) {
                webexpress.webui.ContrastColor.paint(tagElement, fill);
            } else if (this._colorCss) {
                tagElement.classList.add(this._colorCss);
            } else if (this._colorStyle) {
                webexpress.webui.ContrastColor.paint(tagElement, this._colorStyle);
            } else {
                tagElement.classList.add("wx-tag-primary");
            }

            fragment.appendChild(tagElement);
        });

        this._list.appendChild(fragment);
    }

    /**
     * Gets the tags as a string separated by semicolons.
     * @returns {string} Tags as semicolon-separated string.
     */
    get value() {
        // returns the current tags as string, separated by semicolon
        return this._tags.map((t) => { return t.toLowerCase(); }).join(";");
    }

    /**
     * Sets the tags from a semicolon-separated string or array. An array may hold strings or
     * objects naming the tag (value, tag, label or name) and optionally its color.
     * @param {string|Array} value - Tags as semicolon-separated string or array.
     */
    set value(value) {
        let newTags = [];
        let recolored = false;

        if (Array.isArray(value)) {
            newTags = value
                .map((item) => {
                    if (item != null && typeof item === "object") {
                        const name = item.value || item.tag || item.label || item.name;
                        if (!name) {
                            return null;
                        }
                        const tag = String(name).trim();
                        if (item.color && this._colors.get(tag) !== item.color) {
                            this._colors.set(tag, item.color);
                            recolored = true;
                        }
                        return tag;
                    }
                    return item == null ? null : String(item).trim();
                })
                .filter((t) => { return t && t.length > 0; });
        } else if (typeof value === "string") {
            newTags = this._parseTags(value);
        }

        // check for changes before re-rendering (simple shallow comparison); a tag that only
        // changed its color is drawn again without announcing a change of value
        if (this._tags.join(";") !== newTags.join(";")) {
            this._tags = newTags;
            this.render();
            this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: this.value });
        } else if (recolored) {
            this.render();
        }
    }
};

// controller registration
webexpress.webui.Controller.registerClass("wx-webui-tag", webexpress.webui.TagCtrl);