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
            const header = Array.from(frame.children).find(child => child.classList.contains("wx-addon-header"));
            if (!definition || !header) return;
            if (definition.child) {
                this._addHeaderButton(editor, header, "add-child", "plus", definition.child.label, () => this._insertChild(editor, frame, definition.child));
            }
            if (definition.properties?.length) {
                this._addHeaderButton(editor, header, "properties", "gear", webexpress.webui.I18N.translate("webexpress.webui:editor.addon.properties"),
                    () => this._openSettingsForNode(editor, frame));
            }
        });
    },

    /**
     * Places a command beside the frame options, so it costs no line of its own.
     * @param {object} editor - The editor owning the frame.
     * @param {HTMLElement} header - The header of the frame.
     * @param {string} command - The name of the command.
     * @param {string} icon - The icon.
     * @param {string} label - The localized name.
     * @param {Function} action - What the command does.
     */
    _addHeaderButton: function(editor, header, command, icon, label, action) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "wx-editor-btn wx-editor-frame-settings";
        button.dataset.addonCommand = command;
        button.title = label;
        button.setAttribute("aria-label", button.title);
        const image = document.createElement("i");
        image.className = webexpress.webui.IconSet.resolve(icon);
        button.appendChild(image);
        button.addEventListener("mousedown", event => { editor._saveCurrentSelection(); event.preventDefault(); });
        button.addEventListener("click", () => { if (!editor.disabled) action(); });
        header.insertBefore(button, header.querySelector(".wx-editor-frame-options"));
    },

    /**
     * Appends a part to an add-on that consists of parts, such as a tab to the tabs, and puts
     * the caret into it.
     * @param {object} editor - The editor owning the frame.
     * @param {HTMLElement} frame - The frame of the add-on.
     * @param {object} child - What is added: the `name` of its add-on and its `data` by count.
     */
    _insertChild: function(editor, frame, child) {
        const Model = webexpress.webui.EditorModel;
        const parent = Model.find(editor._state.doc, editor.nodeId(frame))?.node;
        if (!parent) return;
        const parts = parent.children.filter(node => node.type === "addon" && node.attrs.name === child.name);
        // the paragraph an emptied container is left with makes room for the first part
        const kept = parts.length ? parent.children : parent.children.filter(node => node.type !== "p" || node.children.length);
        const node = Model.node("addon", [Model.node("p")], { name: child.name, data: child.data?.(parts.length) ?? {}, inline: false, container: true });
        editor.updateNode(parent.id, {}, [...kept, node]);
        const entry = Model.find(editor._state.doc, node.id);
        if (entry) editor.selection = { anchor: entry.start, focus: entry.start };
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
        const stored = active?.node.attrs.data;
        // the document keeps what it holds until the author saves the dialog
        const values = (stored && addonDef.upgrade?.(stored)) ?? stored ?? {};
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
            const color = prop.type === "color" && !prop.create;
            if (color) input.dataset.value = value;
            else input.value = value;

            wrapper.appendChild(label);
            wrapper.appendChild(input);
            formContainer.appendChild(wrapper);
            if (color) this._propertyColorControls.set(prop.name, new webexpress.webui.InputColorCtrl(input));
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
     * (by default "true" and "false"). `type: "range"` is a slider between `min` and `max`
     * in steps of `step`, its value shown with `unit`. `type: "search"` is a selection whose
     * entries the property finds itself (`_createSearch`). Color properties
     * receive a host for InputColorCtrl; remaining types use native input fields. A property
     * with `create(id)` brings its own field, which is filled and read through `value`.
     * @param {object} prop - The property definition.
     * @param {string} id - The id the label of the property points at.
     * @returns {HTMLElement} The field element.
     */
    _createPropertyInput: function(prop, id) {
        if (typeof prop.create === "function") {
            return prop.create(id);
        }

        if (prop.type === "color") {
            const host = document.createElement("div");
            host.id = id;
            return host;
        }
        if (prop.type === "select") {
            return webexpress.webui.InputSelectionCtrl.create({ id: id, choices: prop.options });
        }

        if (prop.type === "search") {
            return this._createSearch(prop, id);
        }

        if (prop.type === "range") {
            return this._createRange(prop, id);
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
     * Builds a selection whose entries are found elsewhere, usually by the server, so an author
     * picks what a property names instead of typing its key. The property declares
     * `search(term, context)`, which answers the entries as `{ value, text, icon, image, group }`
     * or a promise of them; the context names what is chosen as `values` and what the other
     * fields of the dialog say as `data`, by which an entry can depend on another field.
     *
     * The document may name something that is not found any more, or that the author may not
     * see. Such a value stays chosen under its own name, so that opening the dialog and saving
     * it never loses it.
     * @param {object} prop - The property definition with `search`, `placeholder` and, for a
     * list, `multiple` and the `separator` its values are stored with (a semicolon by default).
     * @param {string} id - The id the label of the property points at.
     * @returns {HTMLElement} The field element.
     */
    _createSearch: function(prop, id) {
        const separator = prop.separator ?? ";";
        let term = "";
        let round = 0;
        let timer = null;

        const offer = (found) => {
            const known = new Map(field.choices.map(choice => [choice.value, choice]));
            const missing = field.values.filter(value => !found.some(choice => String(choice.value) === value));
            field.choices = [...missing.map(value => known.get(value)), ...found];
        };
        const find = async () => {
            const current = ++round;
            clearTimeout(timer);
            let found = [];
            try {
                found = await prop.search(term, { values: field.values, data: this._propertyValues() }) || [];
            } catch (error) {
                console.warn("The entries of the property " + prop.name + " could not be read.", error);
            }
            // an answer that was overtaken by a later question belongs to another term
            if (current === round) offer(found);
        };
        const field = webexpress.webui.InputSelectionCtrl.create({
            id: id,
            placeholder: prop.placeholder,
            multiple: prop.multiple === true,
            stickySelection: false,
            search: value => {
                term = value;
                clearTimeout(timer);
                timer = setTimeout(find, 200);
            }
        });
        // another field may have changed what is offered since the menu was open last
        field.addEventListener(webexpress.webui.Event.DROPDOWN_SHOW_EVENT, find);

        Object.defineProperty(field, "value", {
            get: () => field.values.join(separator),
            set: value => {
                const text = String(value ?? "");
                const values = (prop.multiple ? text.split(separator) : [text]).map(x => x.trim()).filter(Boolean);
                field.choices = values.map(x => ({ value: x, text: x }));
                field.values = values;
                // the names follow, once the fields the search may depend on are there too
                Promise.resolve().then(find);
            }
        });

        return field;
    },

    /**
     * Builds a slider with its current value beside it, filled and read through `value`.
     * @param {object} prop - The property definition with `min`, `max`, `step` and `unit`.
     * @param {string} id - The id the label of the property points at.
     * @returns {HTMLElement} The field element.
     */
    _createRange: function(prop, id) {
        const field = document.createElement("div");
        field.className = "wx-editor-range";

        const input = document.createElement("input");
        input.id = id;
        input.type = "range";
        input.className = "form-range";
        input.min = String(prop.min ?? 0);
        input.max = String(prop.max ?? 100);
        input.step = String(prop.step ?? 1);
        const output = document.createElement("output");
        output.setAttribute("for", id);
        const show = () => output.textContent = input.value + (prop.unit ?? "");
        input.addEventListener("input", show);
        field.appendChild(input);
        field.appendChild(output);

        Object.defineProperty(field, "value", {
            get: () => input.value,
            set: value => {
                input.value = value;
                show();
            }
        });

        return field;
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
     * Returns what the fields of the property dialog say.
     * @returns {object} The values by the name of their property.
     */
    _propertyValues: function() {
        const data = {};

        this._propModal.querySelectorAll("[data-prop-name]").forEach(input => {
            data[input.dataset.propName] = this._propertyColorControls.get(input.dataset.propName)?.value ?? input.value;
        });

        return data;
    },

    /**
     * Saves properties from the dialog and updates or inserts the add-on.
     */
    _handlePropertySave: function() {
        const addonId = this._propModal.dataset.addonId;
        const addonDef = webexpress.webui.EditorAddOns.get(addonId);
        const data = this._propertyValues();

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
