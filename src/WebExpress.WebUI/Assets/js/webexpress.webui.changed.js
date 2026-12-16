var webexpress = webexpress || {}
webexpress.webui = webexpress.webui || {}

/**
 * Marks the boxes of the fields of a form whose value was changed with the class wx-changed,
 * so a form shows at a glance what the user is about to save.
 *
 * A box is an element of the classes form-control or form-select inside a form. Whether it
 * was changed is asked of the field it belongs to, through webexpress.webui.Field.isDirty:
 * the control that built it (a selection, a tag input, a date picker), or else the native
 * input, select or textarea itself. The baseline is the value the field was rendered, loaded
 * or last saved with: the controller takes it for a control, a form (RestFormCtrl) after it
 * loaded or saved its fields, and this marker for a native field the first time it judges
 * it, which happens as soon as the field appears, before anyone can type into it. A value
 * changed back to its baseline loses the mark.
 *
 * A box that is disabled or read only shows its own state and is never marked; neither is
 * the title input of a dialog header nor a filter inside a dropdown, which are no fields of
 * the form, nor anything of a control that edits content rather than holding a value (the
 * wysiwyg editor, a code or spreadsheet surface, a condition builder; see exclude) or of an
 * element marked data-wx-changed="off".
 *
 * The marks follow the values: a box is judged again when the user types or picks, when a
 * control announces a new value, when a form is reset or saved, and when content is added or
 * a value attribute changes. A form that writes the values of its fields in code announces
 * it with the change event on itself, which judges the whole form again.
 */
webexpress.webui.ChangedFields = new class {
    /**
     * Creates the marker and starts listening on the document.
     */
    constructor() {
        this.className = "wx-changed";
        // the controls that edit content rather than hold a value: an editor, a code or
        // spreadsheet surface, a condition builder. Their box and every box inside them (a
        // toolbar filter, a panel of the editor) stay as they are. Named by the class the
        // controller adopts them by, so a control registered later is found all the same
        this._exclusions = new Set([
            "wx-webui-editor",
            "wx-webui-content",
            "wx-webui-code",
            "wx-webui-spreadsheet",
            "wx-webui-graph-editor",
            "wx-webui-dnf",
            "wx-webui-input-dnf",
            "wx-webapp-modal-editor",
            "wx-webapp-modal-spreadsheet",
            "wx-webapp-comment-composer",
            "wx-webapp-chat",
            "wx-webapp-collaborative",
            "wx-webapp-restform-editor",
            "wx-webapp-workflow-editor",
            "wx-webapp-hierarchy-editor",
            "wx-webapp-relation-editor",
            "wx-webapp-dnf",
            "wx-webapp-input-dnf",
            "wx-webapp-wql-prompt"
        ]);
        this._pending = new Set();
        this._scheduled = false;

        const onChange = (e) => this._queue(e && e.target);
        for (const type of ["input", "change", webexpress.webui.Event.CHANGE_VALUE_EVENT]) {
            document.addEventListener(type, onChange, true);
        }
        // a saved form takes its values as the new baseline
        document.addEventListener(webexpress.webui.Event.SAVED_EVENT, onChange, true);
        // a reset writes the values after the event, so the form is judged after it
        document.addEventListener("reset", (e) => setTimeout(() => this._queue(e && e.target), 0), true);

        this._observer = new MutationObserver((mutations) => {
            for (const mutation of mutations) {
                // content added outside a form is judged by itself, so a toast appended to the
                // body does not walk the whole page
                if (mutation.type === "childList" && !mutation.target?.closest?.("form")) {
                    mutation.addedNodes?.forEach((node) => this._queue(node));
                } else {
                    this._queue(mutation.target);
                }
            }
        });
        this._observer.observe(document, {
            childList: true,
            subtree: true,
            attributes: true,
            // a hidden input reflects every value written to it into this attribute
            attributeFilter: ["value", "disabled", "readonly"]
        });

        // the controls of the parsed page are built on DOMContentLoaded, which a deferred script
        // still precedes, so the page is judged then as well
        this._queue(document.documentElement);
        if (document.readyState !== "complete") {
            document.addEventListener("DOMContentLoaded", () => this._queue(document.documentElement), { once: true });
        }
    }

    /**
     * Judges every box in and around an element again, right away.
     * @param {HTMLElement} root - The element, usually a form or a field.
     */
    refresh(root) {
        if (!root || root.nodeType !== 1) {
            return;
        }
        const scope = root.closest?.("form") || root;
        const boxes = typeof scope.querySelectorAll === "function"
            ? Array.from(scope.querySelectorAll(".form-control, .form-select"))
            : [];
        if (scope.matches?.(".form-control, .form-select")) {
            boxes.push(scope);
        }
        for (const box of boxes) {
            this.update(box);
        }
    }

    /**
     * Judges one box and sets or takes away its mark.
     * @param {HTMLElement} box - An element of the class form-control or form-select.
     */
    update(box) {
        const changed = this.isChanged(box);
        if (box.classList.contains(this.className) !== changed) {
            box.classList.toggle(this.className, changed);
        }
    }

    /**
     * Tells whether a box shows a value of a form field that differs from its baseline. The
     * first look at a native field takes its value as the baseline.
     * @param {HTMLElement} box - An element of the class form-control or form-select.
     * @returns {boolean} True when the box is to be marked.
     */
    isChanged(box) {
        if (!box || !box.closest?.("form") || this._excluded(box)) {
            return false;
        }
        const field = this._field(box);
        if (!field) {
            return false;
        }
        const Field = webexpress.webui.Field;
        try {
            // asked first, so a field takes its baseline even while it is locked
            const dirty = Field.isDirty(field);
            return dirty && !Field.isDisabled(field) && !this._readOnly(field);
        } catch (error) {
            // a value that cannot be read yet is no change
            return false;
        }
    }

    /**
     * Excludes a control from the marks: its box and every box inside it stay as they are.
     * @param {string} selector - The class the controller adopts the control by, such as
     *     "wx-webui-editor"; a control derived from it is excluded as well.
     */
    exclude(selector) {
        if (selector) {
            this._exclusions.add(String(selector));
            this._queue(document.documentElement);
        }
    }

    /**
     * Tells whether a box is no field of its form: the title input of a dialog header, which
     * is styled as part of the header, a filter inside a dropdown, a plain text display, and
     * anything belonging to a control that edits content (see exclude) or to an element
     * marked data-wx-changed="off".
     * @param {HTMLElement} box - The box.
     * @returns {boolean} True when the box is never marked.
     */
    _excluded(box) {
        if (box.closest(".wx-modal-title-input, .dropdown-menu, [data-wx-changed='off']")
            || box.classList.contains("form-control-plaintext")) {
            return true;
        }
        const registry = webexpress.webui.Controller.classRegistry;
        const constructors = [];
        for (const selector of this._exclusions) {
            const ClassConstructor = registry.get(selector);
            if (ClassConstructor) {
                constructors.push(ClassConstructor);
            }
        }
        const form = box.closest("form");
        for (let el = box; el && el !== form; el = el.parentElement) {
            // a host the controller has not adopted yet still carries its class
            if (el.classList && [...this._exclusions].some((selector) => el.classList.contains(selector))) {
                return true;
            }
            const instance = webexpress.webui.Controller.getInstanceByElement(el);
            if (instance && constructors.some((ClassConstructor) => instance instanceof ClassConstructor)) {
                return true;
            }
        }
        return false;
    }

    /**
     * Gets the field a box belongs to: the control around it when that control is a field of
     * the same form, else the box when it is a native field.
     * @param {HTMLElement} box - The box.
     * @returns {webexpress.webui.Ctrl|HTMLElement|null} The field, or null for none.
     */
    _field(box) {
        const Field = webexpress.webui.Field;
        const form = box.closest("form");
        const ctrl = webexpress.webui.Controller.getClosestInstance(box);
        if (ctrl && ctrl._element && ctrl._element !== form && form.contains(ctrl._element) && Field.isField(ctrl)) {
            return ctrl;
        }
        if (Field._isNative(box) && !["hidden", "checkbox", "radio", "range", "color", "file", "button", "submit", "reset", "image"].includes(String(box.type || "").toLowerCase())) {
            return box;
        }
        return null;
    }

    /**
     * Tells whether a field can only be read.
     * @param {webexpress.webui.Ctrl|HTMLElement} field - The field.
     * @returns {boolean} True for a read-only input or the host of one.
     */
    _readOnly(field) {
        const el = webexpress.webui.Field._host(field);
        return !!el && (el.readOnly === true || el.hasAttribute?.("readonly") === true);
    }

    /**
     * Collects an element whose form is to be judged again and judges all collected ones once
     * before the next frame, so a burst of keystrokes or mutations costs one pass.
     * @param {*} target - The element an event or a mutation concerned.
     */
    _queue(target) {
        if (!target || target.nodeType !== 1) {
            target = target === document ? document.documentElement : null;
        }
        if (!target) {
            return;
        }
        this._pending.add(target);
        if (this._scheduled) {
            return;
        }
        this._scheduled = true;
        const run = () => this._flush();
        if (typeof requestAnimationFrame === "function") {
            requestAnimationFrame(run);
        } else {
            setTimeout(run, 0);
        }
    }

    /**
     * Judges the forms the collected elements belong to.
     */
    _flush() {
        this._scheduled = false;
        const roots = new Set();
        for (const target of this._pending) {
            if (target.isConnected === false) {
                continue;
            }
            roots.add(target.closest?.("form") || target);
        }
        this._pending.clear();
        for (const root of roots) {
            this.refresh(root);
        }
    }
}
