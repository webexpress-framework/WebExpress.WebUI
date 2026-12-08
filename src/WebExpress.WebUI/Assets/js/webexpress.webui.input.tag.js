/**
 * A control field for adding and removing tags with basic functionality and configuration options.
 * It is based on the behavior of simpletags.js and integrates as a WebExpress WebUI control.
 * The following events are triggered:
 * - webexpress.webui.Event.ADD_EVENT
 * - webexpress.webui.Event.REMOVE_EVENT
 * - webexpress.webui.Event.CHANGE_VALUE_EVENT
 */
webexpress.webui.InputTagCtrl = class extends webexpress.webui.Ctrl {
    /**
     * The counter behind the ids of the entry fields; a field without id or name is flagged by
     * the browser's autofill, and a name would post the half-typed tag with the form.
     */
    static _nextId = 0;

    /**
     * Constructor: Initializes the control and DOM structure.
     * @param {HTMLElement} element - Host element for the tag control.
     */
    constructor(element) {
        super(element);

        // extract configuration from attributes
        const fieldId = element.getAttribute("id");
        const fieldName = element.getAttribute("name") || "tags";
        const initialTags = (element.getAttribute("data-value") || "")
            .split(";")
            .map(t => t.trim())
            .filter(t => t.length > 0);

        // extract color configuration from data-color
        this._colorCss = element.getAttribute("data-color-css") || null;
        this._colorStyle = element.getAttribute("data-color-style") || null;

        // extract and store placeholder text
        this._placeholderText = element.getAttribute("placeholder") || "";

        // save tag array; a tag may bring its own color (value set as { value, color } items),
        // which wins over the color of the control
        this._tags = initialTags;
        this._colors = new Map();

        // build DOM structure
        element.classList.add("wx-tag");
        element.classList.add("form-control");

        // clean up the DOM element
        element.innerHTML = "";
        element.removeAttribute("id");
        element.removeAttribute("name");
        element.removeAttribute("placeholder");
        element.removeAttribute("data-tags");
        element.removeAttribute("data-color-css");
        element.removeAttribute("data-color-style");

        // list for tags
        this._list = document.createElement("ul");
        element.appendChild(this._list);

        // hidden field for form
        this._hidden = document.createElement("input");
        this._hidden.type = "hidden";
        if (fieldId) {
            this._hidden.id = fieldId;
        }
        this._hidden.name = fieldName;
        element.appendChild(this._hidden);

        // input field for new tags
        this._input = document.createElement("input");
        this._input.type = "text";
        this._input.id = "wx-tag-input-" + (++webexpress.webui.InputTagCtrl._nextId);
        this._input.autocomplete = "off";
        this._input.className = "input";
        // placeholder will be set dynamically depending on tags present; the field label
        // names the input where the form rendered one, the generic name is the fallback
        this._adoptFieldLabel(this._input, fieldId, element);
        if (!this._input.hasAttribute("aria-labelledby") && !this._input.hasAttribute("aria-label")) {
            this._input.setAttribute("aria-label", this._i18n("webexpress.webui:tag.add", "add Tag"));
        }

        // initial rendering
        this.render();

        // event: Add tag by separator
        this._input.addEventListener("keyup", (event) => {
            // check for separator key
            if (event.key === "," || event.key === ";" || event.key === " ") {
                this._commitInput(this._input.value);
                this._input.value = "";
            }
        });

        // event: Remove last tag with backspace/delete if input is empty
        this._input.addEventListener("keydown", (event) => {
            // through _removeTag, so the removal is announced and a derived control can persist it
            if ((event.key === "Backspace" || event.key === "Delete") && this._input.value === "" && this._tags.length > 0) {
                this._removeTag(this._tags[this._tags.length - 1]);
            }
        });

        // also handle cases where value is set via assignment (fires 'change')
        this._hidden.addEventListener("change", () => {
            this.value = this._hidden.value;
        });

        element.appendChild(this._input);
    }

    /**
     * Adds a single tag to the control unless it is empty or already present.
     * Fires ADD_EVENT and re-renders on success. Derived classes can override
     * this method to hook into the add behavior (e.g. to persist the tag).
     * @param {string} tag - The tag to add.
     * @returns {boolean} True when the tag was added; false on empty or duplicate.
     */
    _addTag(tag) {
        const value = (tag || "").trim();
        if (!value || this._tags.includes(value)) {
            return false;
        }
        this._tags.push(value);
        // fire add event when a tag is added
        this._dispatch(webexpress.webui.Event.ADD_EVENT, { detail: value });
        this.render();
        this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: this.value });
        return true;
    }

    /**
     * Splits a raw input value by the tag separators and adds each resulting tag.
     * @param {string} rawValue - The raw input string.
     */
    _commitInput(rawValue) {
        (rawValue || "").split(/[,; ]+/)
            .map(t => t.trim())
            .filter(t => t.length > 0)
            .forEach(tag => this._addTag(tag));
    }

    /**
     * Removes the given tag from the control. Fires REMOVE_EVENT and re-renders.
     * Derived classes can override this method to hook into the remove behavior
     * (e.g. to persist the deletion).
     * @param {string} tag - The tag to remove.
     */
    _removeTag(tag) {
        const index = this._tags.indexOf(tag);
        if (index < 0) {
            return;
        }
        this._tags.splice(index, 1);
        // fire remove event when a tag is removed
        this._dispatch(webexpress.webui.Event.REMOVE_EVENT, { detail: tag });
        this.render();
        this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: this.value });
    }

    /**
     * Updates the placeholder visibility depending on tag presence.
     * Placeholder is only shown when there are no tags.
     */
    _updatePlaceholder() {
        // show placeholder only if no tags
        if (this._tags.length === 0) {
            if (this._placeholderText) {
                this._input.setAttribute("placeholder", this._placeholderText);
            }
        } else {
            this._input.removeAttribute("placeholder");
        }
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
     * Renders tags as <li> with x-button before the input field and updates the hidden field.
     * A tag is painted in its own color, else in the color of the control, else in primary.
     */
    render() {
        // remove all tag elements
        this._list.innerHTML = "";

        // create tag elements with color and remove button
        this._tags.forEach((tag, index) => {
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

            // the remove control is a button, not a link to nowhere: it acts, it does not navigate
            const removeBtn = document.createElement("button");
            removeBtn.type = "button";
            removeBtn.className = "wx-tag-remove";
            removeBtn.innerHTML = "&times;";
            removeBtn.title = this._i18n("webexpress.webui:remove");
            removeBtn.setAttribute("aria-label", `Tag "${tag}" ${removeBtn.title}`);
            removeBtn.addEventListener("click", (e) => {
                e.preventDefault();
                this._removeTag(tag);
            });

            tagElement.appendChild(removeBtn);
            this._list.appendChild(tagElement);
        });

        // update hidden field
        this._hidden.value = this._tags.map(t => t).join(";");

        // update placeholder visibility
        this._updatePlaceholder();
    }

    /**
     * Gets the tags as a string separated by semicolons.
     * @returns {string} Tags as semicolon-separated string.
     */
    get value() {
        // returns the current tags as string, separated by semicolon
        return this._tags.map(t => t).join(";");
    }

    /**
     * Sets the tags from a semicolon-separated string or array. An array may hold strings or
     * objects naming the tag (value, tag, label or name) and optionally its color. Tags that
     * differ from the current ones are announced; writing the current tags back is not.
     * @param {string|Array} value - Tags as semicolon-separated string or array.
     */
    set value(value) {
        const before = this.value;

        // array input
        if (Array.isArray(value)) {
            this._tags = value
                .map(item => {
                    if (item == null) return null;

                    // object with tag and, possibly, its color
                    if (typeof item === "object") {
                        const name = item.value || item.tag || item.label || item.name;
                        if (!name) return null;
                        const tag = String(name).trim();
                        if (item.color) {
                            this._colors.set(tag, item.color);
                        }
                        return tag;
                    }

                    // primitive string
                    if (typeof item === "string") {
                        return item.trim();
                    }

                    return null;
                })
                .filter(t => t && t.length > 0);
        }
        // semicolon-separated string
        else if (typeof value === "string") {
            this._tags = value
                .split(";")
                .map(t => t.trim())
                .filter(t => t.length > 0);
        }
        // fallback
        else {
            this._tags = [];
        }

        this.render();

        if (this.value !== before) {
            this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: this.value });
        }
    }
};

// Controller registration
webexpress.webui.Controller.registerClass("wx-webui-input-tag", webexpress.webui.InputTagCtrl);