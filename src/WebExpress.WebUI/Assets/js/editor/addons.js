/**
 * Plugin for inserting and managing add-ons.
 * Provides a categorized selection modal, drag-and-drop placement
 * within the editor, and a property editor dialog.
 */
webexpress.webui.EditorPlugins.register("addons", 4000, {
    _selectionModal: null,
    _propModal: null,
    _currentEditor: null,
    _activeAddonId: null,
    _insertionSelection: null,
    _propertyColorControls: null,

    /**
     * Initializes the plugin.
     * Sets up event listeners for interactions (click, drag & drop) within the editor content.
     * @param {object} editor -The editor instance.
     */
    init: function(editor) {
        editor._addonPlugin = this;
        return () => {
            this._propModal?.remove();
            this._selectionModal?.ctrl?.destroy?.();
            this._selectionModal?.element?.remove();
            this._propModalCtrl?.destroy?.();
            this._propertyColorControls?.forEach(control => control.destroy());
        };
    },

    /**
     * Keeps property actions in the header of each add-on's own frame instead of the floating bubble.
     * @param {object} editor - The editor owning the newly rendered add-on frames.
     */
    onContentChange: function(editor) {
        editor.getEditorElement().querySelectorAll(".wx-addon-frame[data-addon-id],.wx-addon-inline-frame[data-addon-id]").forEach(frame => {
            const definition = webexpress.webui.EditorAddOns.get(frame.dataset.addonId);
            if (!definition?.properties?.length) return;
            const header = Array.from(frame.children).find(child => child.classList.contains("wx-addon-header"));
            if (!header) return;
            const button = document.createElement("button");
            button.type = "button";
            button.className = "wx-editor-btn wx-editor-frame-settings";
            button.dataset.addonCommand = "properties";
            button.title = webexpress.webui.I18N.translate("webexpress.webui:editor.addon.properties");
            button.setAttribute("aria-label", button.title);
            const icon = document.createElement("i");
            icon.className = webexpress.webui.IconSet.resolve("gear");
            button.appendChild(icon);
            button.addEventListener("mousedown", event => { editor._saveCurrentSelection(); event.preventDefault(); });
            button.addEventListener("click", () => { if (!editor.disabled) this._openSettingsForNode(editor, frame); });
            // beside the frame options, so the settings cost no line of their own
            header.insertBefore(button, header.querySelector(".wx-editor-frame-options"));
        });
    },
    /**
     * Creates the plugin toolbar button.
     * @param {object} editor -The editor instance.
     * @returns {HTMLElement} The button group element.
     */
    createToolbar: function(editor) {
        const group = document.createElement("div");
        group.className = "wx-editor-btn-group";

        const btn = document.createElement("button");
        btn.className = "wx-editor-btn";
        btn.type = "button";
        btn.title = webexpress.webui.I18N.translate("webexpress.webui:editor.insert.addon.tooltip");
        btn.setAttribute("aria-label", btn.title);
        btn.innerHTML = `<i class="${webexpress.webui.IconSet.resolve("plus")}"></i>`;

        btn.addEventListener("mousedown", (e) => {
            e.preventDefault();
            if (typeof editor._saveCurrentSelection === "function") {
                editor._saveCurrentSelection();
            }
        });

        btn.addEventListener("click", () => {
            this._openModal(editor, "_selectionModal", "editor-addon", "webexpress.webui:editor.insert.addon.title");
        });

        group.appendChild(btn);
        return group;
    },

    /**
     * Opens a modal and provides the editor context to the modal controller.
     * @param {object} editor -The editor instance.
     * @param {string} modalProperty -The property name where the modal wrapper is stored.
     * @param {string} key -Registry key or identifier for the modal.
     * @param {string} title -The title to display in the modal header.
     * @param {object} [selection=editor.selection] - The model range to replace on insertion.
     */
    _openModal: function(editor, modalProperty, key, title, selection = editor.selection) {
        this._currentEditor = editor;
        this._activeAddonId = null;
        this._insertionSelection = selection;
        if (!this[modalProperty]) {
            this[modalProperty] = this._createModal(key, title);
        }

        if (this[modalProperty] && this[modalProperty].ctrl) {
            const ctrl = this[modalProperty].ctrl;
            ctrl._editor = editor;

            if (typeof ctrl.show === "function") {
                editor.preserveDialogSelection(this[modalProperty].element);
                ctrl.show();
            }
        }
    },

    /**
     * Creates a minimal ModalSidebarPanelCtrl instance and returns a wrapper object.
     * @param {string} key -Registry key or identifier used by dialog panels.
     * @param {string} title -Modal header title.
     * @returns {{ element: HTMLElement, ctrl: object }} Wrapper containing element and controller.
     */
    _createModal: function(key, title) {
        const id = "wx-msp-" + key + "-" + Date.now();
        const el = document.createElement("dialog");
        el.id = id;
        el.setAttribute("data-size", "modal-xl");
        el.setAttribute("data-key", key);
        el.setAttribute("aria-hidden", "true");

        el.innerHTML = `
            <div class="wx-modal-header">
                <span class="wx-modal-icon" aria-hidden="true"><i class="${webexpress.webui.IconSet.resolve("plus")}"></i></span>
                <h5 class="modal-title">${webexpress.webui.I18N.translate(title)}</h5>
            </div>
            <div class="wx-modal-content p-0"></div>
            <div class="wx-modal-footer">
                <button class="btn btn-primary submit-btn" disabled><i class="${webexpress.webui.IconSet.resolve("plus")} me-2"></i>${webexpress.webui.I18N.translate("webexpress.webui:insert")}</button>
            </div>`;

        document.body.appendChild(el);
        const ctrl = new webexpress.webui.ModalSidebarPanelCtrl(el);

        return { element: el, ctrl: ctrl };
    },

    /**
     * Opens the property editor for a specific node (edit mode) or new add-on (insert mode).
     * @param {object} editor -Editor instance.
     * @param {HTMLElement} node -Existing add-on node (optional).
     */
    _openSettingsForNode: function(editor, node) {
        const addonId = node.dataset.addonId;
        const def = webexpress.webui.EditorAddOns.get(addonId);
        if (def && def.properties) {
            this._currentEditor = editor;
            // the id survives a render while the dialog is open, the element does not
            this._activeAddonId = editor.nodeId(node);
            this._insertionSelection = null;
            this._openPropertyDialog(def);
        }
    },

    /**
     * Creates and caches the property editor modal using the ModalCtrl.
     * Replaces manual DOM construction with the framework's modal controller.
     */
    _createPropertyModal: function() {
        if (this._propModalCtrl) {
            return;
        }

        this._propModal = document.createElement("dialog");
        // the fields derive their ids from it, and every editor of a page has its own dialog
        this._propModal.id = this._currentEditor._uiContainer.id + "-addon-properties";
        this._propModal.className = "wx-prop-modal";
        this._propModal.setAttribute("data-close-label", webexpress.webui.I18N.translate("webexpress.webui:cancel"));
        this._propModal.setAttribute("data-size", "modal-lg");

        const headerDiv = document.createElement("div");
        headerDiv.className = "wx-modal-header";
        headerDiv.textContent = webexpress.webui.I18N.translate("webexpress.webui:editor.addon.properties");
        this._propModal.appendChild(headerDiv);

        this._propBody = document.createElement("div");
        this._propBody.className = "wx-modal-content";
        this._propModal.appendChild(this._propBody);

        const footerDiv = document.createElement("div");
        footerDiv.className = "wx-modal-footer";

        const insertBtn = document.createElement("button");
        insertBtn.className = "btn btn-primary save-prop";
        insertBtn.type = "button";
        webexpress.webui.Icon.label(insertBtn, "plus", webexpress.webui.I18N.translate("webexpress.webui:insert"));
        insertBtn.addEventListener("click", () => {
            this._handlePropertySave();
        });

        footerDiv.appendChild(insertBtn);
        this._propModal.appendChild(footerDiv);

        document.body.appendChild(this._propModal);

        this._propModalCtrl = new webexpress.webui.ModalCtrl(this._propModal);
    },

    /**
     * Opens the property dialog and fills it with form fields based on definition.
     * @param {object} addonDef -Add-on definition.
     */
    _openPropertyDialog: function(addonDef) {
        if (!this._propModalCtrl) {
            this._createPropertyModal();
        }

        if (this._propModalCtrl && typeof this._propModalCtrl.update === "function") {
            this._propModalCtrl.update();
        }

        const formContainer = this._propModal.querySelector(".modal-body") || this._propModal.querySelector(".wx-modal-content");
        if (!formContainer) {
            return;
        }

        this._propertyColorControls?.forEach(control => control.destroy());
        this._propertyColorControls = new Map();
        formContainer.innerHTML = "";

        const active = this._activeAddonId && webexpress.webui.EditorModel.find(this._currentEditor._state.doc, this._activeAddonId);
        const values = active?.node.attrs.data ?? {};
        webexpress.webui.Icon.label(this._propModal.querySelector(".save-prop"), active ? "floppy-disk" : "plus",
            webexpress.webui.I18N.translate(active ? "webexpress.webui:save" : "webexpress.webui:insert"));

        addonDef.properties.forEach(prop => {
            const wrapper = document.createElement("div");
            wrapper.className = "mb-3";

            const label = document.createElement("label");
            label.className = "form-label";
            label.textContent = prop.label;

            const inputId = this._propModal.id + "-" + prop.name;
            const input = this._createPropertyInput(prop, inputId);
            input.dataset.propName = prop.name;
            label.setAttribute("for", inputId);
            // a value the author emptied is a choice, only a missing one falls back to the default
            const value = values[prop.name] ?? prop.default ?? "";
            if (prop.type === "color") input.dataset.value = value;
            else input.value = value;

            wrapper.appendChild(label);
            wrapper.appendChild(input);
            formContainer.appendChild(wrapper);
            if (prop.type === "color") this._propertyColorControls.set(prop.name, new webexpress.webui.InputColorCtrl(input));
        });

        this._propModal.dataset.addonId = addonDef.id;

        // the dialog serves every add-on, so the icon is lent for this opening
        if (this._propModalCtrl) {
            const icon = document.createElement("i");
            icon.className = webexpress.webui.IconSet.resolve(addonDef.icon || "gear");
            this._propModalCtrl.openerIcon = icon;
        }

        if (this._propModalCtrl && typeof this._propModalCtrl.show === "function") {
            const selection = this._insertionSelection;
            this._currentEditor.preserveDialogSelection(this._propModal, selection ? { anchor: selection.focus, focus: selection.focus } : this._currentEditor.selection);
            this._propModalCtrl.show();
        }
    },

    /**
     * Builds the form field of a property. A property with a fixed set of values declares
     * `type: "select"` and its `options` as `{ value, label }` pairs, which are offered in a
     * searchable selection. A yes-or-no
     * property declares `type: "switch"` and may name its two values as `on` and `off`
     * (by default "true" and "false"). `type: "images"` picks among pictures, its `options` a
     * function of the editor content answering `{ value, label, image }`. Color properties
     * receive a host for InputColorCtrl; remaining types use native input fields.
     * @param {object} prop - The property definition.
     * @param {string} id - The id the label of the property points at.
     * @returns {HTMLElement} The field element.
     */
    _createPropertyInput: function(prop, id) {
        if (prop.type === "color") {
            const host = document.createElement("div");
            host.id = id;
            return host;
        }
        if (prop.type === "select") {
            return webexpress.webui.InputSelectionCtrl.create({ id: id, choices: prop.options });
        }

        if (prop.type === "images") {
            return this._createImagePicker(prop, id);
        }

        if (prop.type === "switch") {
            return this._createSwitch(prop, id);
        }

        const input = document.createElement("input");
        input.id = id;
        input.className = "form-control";
        input.type = prop.type || "text";
        return input;
    },

    /**
     * Builds a switch that the dialog fills and reads like any other field, through `value`.
     * @param {object} prop - The property definition.
     * @param {string} id - The id the label of the property points at.
     * @returns {HTMLElement} The field element.
     */
    _createSwitch: function(prop, id) {
        const field = document.createElement("div");
        field.className = "form-check form-switch";

        const input = document.createElement("input");
        input.id = id;
        input.type = "checkbox";
        input.className = "form-check-input";
        input.setAttribute("role", "switch");
        field.appendChild(input);

        const on = prop.on ?? "true";
        Object.defineProperty(field, "value", {
            get: () => input.checked ? on : (prop.off ?? "false"),
            set: value => input.checked = String(value) === on
        });

        return field;
    },

    /**
     * Builds a grid of thumbnails to tick, filled and read through `value` as a JSON list. Every
     * picture ticked, or none, reads as blank, which also covers pictures added later.
     * @param {object} prop - The property definition.
     * @param {string} id - The id the label of the property points at.
     * @returns {HTMLElement} The field element.
     */
    _createImagePicker: function(prop, id) {
        const field = document.createElement("div");
        field.id = id;
        field.className = "wx-editor-image-picker";
        field.setAttribute("role", "group");
        field.setAttribute("aria-label", prop.label);

        const boxes = prop.options(this._currentEditor.getEditorElement()).map(option => {
            const tile = document.createElement("label");
            tile.className = "wx-editor-image-choice";
            tile.title = option.label;
            const box = document.createElement("input");
            box.type = "checkbox";
            box.className = "form-check-input";
            box.setAttribute("aria-label", option.label);
            const image = document.createElement("img");
            image.setAttribute("src", option.image);
            image.setAttribute("alt", "");
            tile.appendChild(box);
            tile.appendChild(image);
            field.appendChild(tile);
            return { box, value: option.value };
        });

        if (prop.hint) {
            const hint = document.createElement("div");
            hint.className = "form-text";
            hint.textContent = prop.hint;
            field.appendChild(hint);
        }

        Object.defineProperty(field, "value", {
            get: () => {
                const ticked = boxes.filter(entry => entry.box.checked).map(entry => entry.value);
                return ticked.length === boxes.length || !ticked.length ? "" : JSON.stringify(ticked);
            },
            set: value => {
                const list = value ? JSON.parse(value) : null;
                boxes.forEach(entry => entry.box.checked = !list || list.includes(entry.value));
            }
        });

        return field;
    },

    /**
     * Saves properties from the dialog and updates or inserts the add-on.
     */
    _handlePropertySave: function() {
        const addonId = this._propModal.dataset.addonId;
        const addonDef = webexpress.webui.EditorAddOns.get(addonId);
        const inputs = this._propModal.querySelectorAll("[data-prop-name]");
        const data = {};

        inputs.forEach(input => {
            data[input.dataset.propName] = this._propertyColorControls.get(input.dataset.propName)?.value ?? input.value;
        });

        if (this._activeAddonId) {
            this._currentEditor.updateNode(this._activeAddonId, { data });
        } else {
            this._insertAddon(addonDef, data);
        }

        if (this._propModalCtrl && typeof this._propModalCtrl.hide === "function") {
            this._propModalCtrl.hide();
        }
    },

    /**
     * Inserts a new add-on into the editor.
     * @param {object} addon -Add-on definition.
     * @param {object} data -Configuration data.
     */
    _insertAddon: function(addon, data) {
        const editor = this._currentEditor;
        if (!editor || editor.disabled) return;
        const Model = webexpress.webui.EditorModel;
        const content = addon.isContainer ? webexpress.webui.EditorHtml.read(webexpress.webui.EditorHtml.initial(addon, data)).nodes : [];
        const node = Model.node("addon", content, { name: addon.id, data: data || {}, inline: addon.type === "inline", container: !!addon.isContainer });
        editor.dispatch({ type: "insertNodes", nodes: [node], selection: this._insertionSelection || editor.selection });
        this._insertionSelection = null;
        if (addon.isContainer) { const entry = Model.find(editor._state.doc, node.id); if (entry) editor.selection = { anchor: entry.start, focus: entry.start }; }
    }
});
