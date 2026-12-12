/**
 * A password change dialog: the password change control framed by a modal, so a signed-in
 * user replaces their password on top of the page they are on. The dialog lends the control
 * what a card would otherwise supply - the title bar names it, the footer carries its submit
 * button ahead of the close button - and leaves the control what is its: the fields, the
 * checks, the request and what follows success and failure. A variant of the control (the
 * application layer's REST-backed one, say) is therefore framed by this dialog unchanged.
 *
 * Every opening starts empty: a password typed and abandoned does not wait in the fields.
 *
 * The following events are triggered:
 * - webexpress.webui.Event.MODAL_SHOW_EVENT
 * - webexpress.webui.Event.MODAL_HIDE_EVENT
 */
webexpress.webui.ModalPasswordChangeCtrl = class extends webexpress.webui.ModalCtrl {
    _change = null;

    /**
     * Creates a new instance of the class.
     * @param {HTMLElement} element - The DOM element associated with the dialog.
     */
    constructor(element) {
        super(element);

        this._change = this._mountChange();

        if (this._change) {
            // the cancelling action closes the bar, so the submit goes in front of it
            this._change.liftSubmitButton(this._footerDiv, this._cancelButton);
        }

        this._element.addEventListener(webexpress.webui.Event.MODAL_SHOW_EVENT, () => {
            if (this._change) {
                this._change.reset();
                this._change.focus();
            }
        });
    }

    /**
     * Resolves the control the dialog frames. The controller framework mounts children ahead
     * of their parent, so the control the server rendered into the content section already
     * stands; a dialog created by hand still holds the unmounted host and mounts it here. The
     * body is mounted as a whole rather than by the control's marker, because the marker names
     * the variant and the dialog frames any of them.
     * @returns {webexpress.webui.PasswordChangeCtrl|null} The mounted control, or null when the body holds none.
     */
    _mountChange() {
        // mounting is idempotent, so a body the framework already mounted passes through
        webexpress.webui.Controller.createInstances(this._bodyDiv);

        const host = this._bodyDiv.querySelector(".wx-password-change-plain");

        return host ? webexpress.webui.Controller.getInstanceByElement(host) : null;
    }

    /**
     * Gets the control the dialog frames.
     * @returns {webexpress.webui.PasswordChangeCtrl|null} The password change controller.
     */
    get change() {
        return this._change;
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-webui-modal-password-change", webexpress.webui.ModalPasswordChangeCtrl);
