/**
 * The size of a picture as a slider: its left end is the original size, the rest a share of the
 * text width, and the height follows the proportions. A width the slider cannot express - one
 * entered in pixels, say - is shown as unchanged and kept until the slider is moved. The image
 * toolbar of the editor and the image pages of other modules use the same control.
 */
webexpress.webui.EditorImageSize = class {
    /**
     * Builds the slider and the text of its value.
     */
    constructor() {
        this._width = "";

        this.input = document.createElement("input");
        this.input.type = "range";
        this.input.className = "form-range";
        this.input.min = "0";
        this.input.max = "100";
        this.input.step = "5";
        this.input.setAttribute("aria-label", this._text("label"));
        this.output = document.createElement("output");

        this.input.addEventListener("input", () => {
            this._width = this.input.value === "0" ? "" : this.input.value + "%";
            this._paint();
        });
        this._paint();
    }

    /**
     * Gets the chosen width.
     * @returns {string|undefined} A percentage, empty for the original size, or undefined to
     *   keep what the picture has.
     */
    get width() {
        return this._width;
    }

    /**
     * Shows a width without announcing a change.
     * @param {string|undefined} value - A width, empty for the original size, or undefined to
     *   keep what the picture has.
     */
    set width(value) {
        this._width = value;
        this.input.value = String(/%$/.test(value || "") ? parseInt(value, 10) : 0);
        this._paint();
    }

    /**
     * Writes the value beside the slider and names it for assistive technology.
     */
    _paint() {
        const width = this._width;
        const text = width === undefined ? this._text("keep")
            : width === "" ? this._text("original")
            : width.replace("%", " %");
        this.output.textContent = text;
        this.input.setAttribute("aria-valuetext", text);
    }

    /**
     * Translates a key of the image sizes.
     * @param {string} key - The key below editor.image.size.
     * @returns {string} The text.
     */
    _text(key) {
        return webexpress.webui.I18N.translate("webexpress.webui:editor.image.size." + key);
    }
};
