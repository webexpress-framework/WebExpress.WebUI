/**
 * The settings dialog for a kanban board. It carries the WQL filter that
 * restricts which cards the board loads. On save the passed settings object is
 * mutated in place and the caller's callback runs, so the board persists the
 * change and re-queries with the new filter. A single instance is reused for
 * every open of a board.
 */
webexpress.webui.KanbanBoardSettings = class extends webexpress.webui.ModalCtrl {
    _okButton = document.createElement("button");
    // the wql prompt of the current opening; destroyed when the next opening replaces it
    _prompt = null;

    /**
     * Creates the dialog and attaches it to the document body. The modal is a
     * native dialog, so only a dialog element enters the top layer and is styled
     * as one.
     */
    constructor() {
        super(document.createElement("dialog"));

        document.body.appendChild(this._element);

        this._okButton.type = "button";
        this._okButton.className = "btn btn-primary";
    }

    /**
     * Opens the dialog, seeding the filter field from the current value. The same
     * dialog serves the board filter and a per-swimlane filter; the caller passes
     * the title that names which scope is being edited.
     * @param {object} settings - The settings object to edit in place, carrying { filter }.
     * @param {Function} onSave - Invoked after the settings have been updated.
     * @param {string} [title] - The dialog title; defaults to the board settings title.
     * @param {{baseUri: string}|null} [service] - The wql service the filter prompt asks for
     *     suggestions, history and validation; without one the prompt only highlights.
     */
    open(settings, onSave, title, service) {
        this._titleHeading.textContent = title || this._i18n("webexpress.webui:kanban.settings.title", "Board settings");

        // the gear of the menu entries that open the dialog, so the title bar says what the
        // dialog is about; it is lent for this opening and removed on close
        const icon = document.createElement("i");
        icon.className = this._iconClass("gear");
        this.openerIcon = icon;

        const form = document.createElement("form");
        form.className = "wx-kanban-settings-form";
        // a settings form has no submit target; entering must not reload the page
        form.addEventListener("submit", (e) => e.preventDefault());

        const filterInput = this._buildFilterField(form, settings.filter, service);

        this._bodyDiv.innerHTML = "";
        this._bodyDiv.appendChild(form);

        const saveIcon = document.createElement("i");
        saveIcon.className = this._iconClass("floppy-disk") + " me-2";
        this._okButton.replaceChildren(saveIcon, document.createTextNode(this._i18n("webexpress.webui:save", "Save")));
        this._okButton.onclick = () => {
            settings.filter = filterInput.read().trim();

            if (typeof onSave === "function") {
                onSave();
            }

            this.hide();
        };

        // rebuild the footer so the primary action precedes the inherited cancel
        this._footerDiv.innerHTML = "";
        this._footerDiv.appendChild(this._okButton);
        this._footerDiv.appendChild(this._cancelButton);

        this.show();
    }

    /**
     * Builds the labelled WQL filter row. When the DataWqlPrompt control is
     * available (WebApp loaded) the field is the full WQL prompt with live
     * syntax highlighting, and with a service also with suggestions, history and
     * validation while typing; otherwise it degrades to a plain monospace textarea.
     * A help line explains that only matching cards are shown.
     * @param {HTMLElement} form - The form to append to.
     * @param {string|null} value - The current filter, or null.
     * @param {{baseUri: string}|null} [service] - The wql service of the prompt.
     * @returns {{read: Function}} An accessor exposing the current value.
     */
    _buildFilterField(form, value, service) {
        const wrapper = document.createElement("div");
        wrapper.className = "mb-3";

        const labelEl = document.createElement("label");
        labelEl.className = "form-label";
        labelEl.textContent = this._i18n("webexpress.webui:kanban.settings.filter", "Filter (WQL)");

        const help = document.createElement("small");
        help.className = "form-text text-muted";
        help.textContent = this._i18n("webexpress.webui:kanban.settings.filter.help", "Only cards matching this WQL expression are shown.");

        const PromptCtrl = (typeof webexpress !== "undefined" && webexpress.webapp && webexpress.webapp.WqlPromptCtrl) || null;

        wrapper.appendChild(labelEl);

        // the prompt of the previous opening is dropped with its markup below; its
        // listeners and pending requests go with it
        if (this._prompt && typeof this._prompt.destroy === "function") {
            this._prompt.destroy();
        }
        this._prompt = null;

        if (PromptCtrl) {
            // the host deliberately omits the wx-webapp-wql-prompt selector class
            // so the global controller does not also construct the prompt
            const host = document.createElement("div");
            host.className = "wx-kanban-settings-filter";

            // the prompt reads its service from a wx-service island of its host, the
            // channel the server emits for a prompt on the page
            const registry = webexpress.webapp.ServiceRegistry;
            if (service && service.baseUri && registry && typeof registry.islandElement === "function") {
                host.appendChild(registry.islandElement({
                    name: "data", kind: "rest", baseUri: service.baseUri, method: "GET"
                }));
            }

            wrapper.appendChild(host);
            wrapper.appendChild(help);
            form.appendChild(wrapper);

            const prompt = new PromptCtrl(host);
            prompt.value = value != null ? String(value) : "";
            this._prompt = prompt;

            return { read: () => prompt.value };
        }

        const textarea = document.createElement("textarea");
        textarea.className = "form-control wx-kanban-settings-filter";
        textarea.rows = 3;
        textarea.value = value != null ? String(value) : "";
        textarea.placeholder = this._i18n("webexpress.webui:kanban.settings.filter.placeholder", "e.g. priority = 'high'");

        wrapper.appendChild(textarea);
        wrapper.appendChild(help);
        form.appendChild(wrapper);

        return { read: () => textarea.value };
    }
};
