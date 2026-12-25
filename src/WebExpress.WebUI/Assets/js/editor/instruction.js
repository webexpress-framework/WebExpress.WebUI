/**
 * Plugin that provides a toolbar button to insert an "Instruction Text" (Anweisungstext)
 * into the editor via a modal dialog. This text is meant to be a visual hint or instruction for authors.
 * It is displayed prominently within the editor but hidden by default outside of it.
 */
webexpress.webui.EditorPlugins.register("instruction", 5000, {
    instructionModal: null,

    /**
     * Selects instruction atoms explicitly because browsers do not place a caret inside them.
     * @param {object} editor - The editor that owns the instruction and its history.
     * @returns {Function} The cleanup that releases the instruction dialog with its editor.
     */
    init: function(editor) {
        const root = editor.getEditorElement();
        editor.listen(root, "click", event => {
            const instruction = event.target.closest?.(".wx-editor-instruction");
            if (event.button !== 0 || editor.disabled || !instruction) return;
            event.preventDefault();
            instruction.closest('[contenteditable="true"]')?.focus({ preventScroll: true });
            const range = document.createRange();
            range.selectNode(instruction);
            webexpress.webui.EditorSelection.apply(range);
            editor._saveCurrentSelection();
        });
        editor.listen(root, "dblclick", event => {
            const instruction = event.target.closest?.(".wx-editor-instruction");
            if (editor.disabled || !instruction) return;
            event.preventDefault();
            this.getContextMenuItems(editor, instruction)[0].action();
        });
        return () => {
            this.instructionModal?.ctrl?.destroy();
            this.instructionModal?.element?.remove();
        };
    },

    /**
     * Provides context menu items for an instruction text element. Surfaced via
     * the bubble menu when the caret/selection sits on an instruction.
     * @param {object} editor - The editor instance.
     * @param {HTMLElement} target - The element that triggered the menu.
     * @returns {Array<object>} Context menu descriptor array.
     */
    getContextMenuItems: function(editor, target) {
        let element = target;
        if (element && element.nodeType === 3) {
            element = element.parentNode;
        }
        const instruction = element && element.closest ? element.closest(".wx-editor-instruction") : null;
        if (!instruction || !editor.getEditorElement().contains(instruction)) {
            return [];
        }

        return [
            {
                label: webexpress.webui.I18N.translate("webexpress.webui:editor.edit"),
                icon: "edit",
                // the instruction stays in the document; the dialog updates it in place on
                // submit, so cancelling keeps it untouched
                action: () => this._openModal(editor, (instruction.textContent || "").trim(), editor.nodeId(instruction))
            },
            {
                label: webexpress.webui.I18N.translate("webexpress.webui:editor.remove"),
                icon: "trash",
                action: () => editor.removeNode(instruction)
            }
        ];
    },

    /**
     * Creates toolbar controls for the plugin.
     * @param {object} editor - the editor instance
     * @returns {HTMLElement} toolbar group element
     */
    createToolbar: function(editor) {
        const group = document.createElement("div");
        group.className = "wx-editor-btn-group";

        const btn = document.createElement("button");
        btn.className = "wx-editor-btn";
        btn.type = "button";
        btn.title = webexpress.webui.I18N.translate("webexpress.webui:editor.instruction.title");
        btn.setAttribute("aria-label", webexpress.webui.I18N.translate("webexpress.webui:editor.instruction.title"));
        btn.innerHTML = `<i class="${webexpress.webui.IconSet.resolve("circle-info")}"></i>`;

        btn.addEventListener("mousedown", (e) => {
            e.preventDefault(); // prevent losing focus
            if (typeof editor._saveCurrentSelection === "function") {
                editor._saveCurrentSelection();
            }
        });

        btn.addEventListener("click", () => this._openModal(editor, (editor._savedRange?.toString() ?? "").trim()));

        group.appendChild(btn);
        return group;
    },

    /**
     * Opens the instruction dialog, which is created on first use.
     * @param {object} editor - The editor instance.
     * @param {string} text - The text to start from.
     * @param {string|null} [id=null] - The instruction to update in place, or null to insert one.
     * The id survives a render while the dialog is open, a rendered element does not.
     */
    _openModal: function(editor, text, id = null) {
        this.instructionModal ??= this._createModal("editor-instruction", "webexpress.webui:editor.instruction.title");
        const { ctrl, element } = this.instructionModal;
        ctrl._editor = editor;
        ctrl._instructionPrefill = { text };
        ctrl._instructionTarget = id;
        // the caret at opening time, because focus moves into the dialog
        ctrl._instructionSelection = editor.selection;
        const submit = element.querySelector(".submit-btn");
        if (submit) webexpress.webui.Icon.label(submit, id ? "floppy-disk" : "plus", webexpress.webui.I18N.translate(id ? "webexpress.webui:save" : "webexpress.webui:insert"));
        editor.preserveDialogSelection(element);
        ctrl.show();
    },

    /**
     * Creates a minimal ModalSidebarPanelCtrl instance and returns a wrapper object.
     * @param {string} key - Registry key or identifier used by dialog panels.
     * @param {string} title - Modal header title.
     * @returns {{ element: HTMLElement, ctrl: object }} Wrapper containing element and controller.
     */
    _createModal: function(key, title) {
        const id = "wx-msp-" + key + "-" + Date.now();
        const el = document.createElement("dialog");
        el.id = id;
        el.setAttribute("data-size", "modal-md");
        el.setAttribute("data-key", key);
        el.setAttribute("aria-hidden", "true");

        // build minimal modal shell securely with static html
        el.innerHTML = `
            <div class="wx-modal-header">
                <span class="wx-modal-icon" aria-hidden="true"><i class="${webexpress.webui.IconSet.resolve("circle-info")}"></i></span>
                <h5 class="modal-title">${webexpress.webui.I18N.translate(title)}</h5>
            </div>
            <div class="wx-modal-content"></div>
            <div class="wx-modal-footer">
                <button class="btn btn-primary submit-btn" disabled><i class="${webexpress.webui.IconSet.resolve("plus")} me-2"></i>${webexpress.webui.I18N.translate("webexpress.webui:insert")}</button>
            </div>`;

        document.body.appendChild(el);
        const ctrl = new webexpress.webui.ModalSidebarPanelCtrl(el);

        return { element: el, ctrl: ctrl };
    }
});