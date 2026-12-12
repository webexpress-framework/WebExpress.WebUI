/**
 * Represents a control in which a signed-in user replaces their password: the current
 * password, the new one and its repetition, posted as JSON to the endpoint the server names.
 *
 * On its own the control draws a card with a heading around the form. Inside the body of a
 * dialog the dialog is the card: the title bar names it and the footer holds its actions, so
 * the control renders the form plain there and hands its submit button to the dialog through
 * liftSubmitButton, as the login does. The change itself - the fields, the checks, the request
 * and what follows success and failure - is the same in both places.
 *
 * The endpoint answers { success, message, field }: a refusal is shown above the fields and
 * the field it names ("currentPassword", "newPassword", "confirmPassword") is marked. A
 * variant sends through another channel by overriding _send.
 *
 * The following events are triggered on the host element:
 * - webexpress.webui.Event.DATA_REQUESTED_EVENT
 * - webexpress.webui.Event.DATA_ARRIVED_EVENT
 */
webexpress.webui.PasswordChangeCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Where the control counts as framed by a dialog: the content section a dialog control
     * renders on the server, or the body a dialog controller assembled on the client.
     */
    static DIALOG_BODY_SELECTOR = ".wx-modal-content, .modal-body";

    static _nextId = 0;

    /**
     * Creates a new password change control.
     * @param {HTMLElement} element - The host element.
     */
    constructor(element) {
        super(element);

        this._uri = element.dataset.uri || null;
        this._username = element.dataset.username || "";
        this._title = element.dataset.title || this._i18n("webexpress.webui:password.change.title", "Change password");
        this._description = element.dataset.description || "";
        // the outline level of the title: second level on a page of its own, deeper when embedded
        this._headingLevel = Math.min(6, Math.max(1, parseInt(element.dataset.headingLevel, 10) || 2));
        this._requireCurrent = element.dataset.requireCurrent !== "false";
        this._minimumLength = Math.max(0, parseInt(element.dataset.minimumLength, 10) || 0);
        this._redirectUri = element.dataset.redirect || null;
        this._plain = !!element.closest(webexpress.webui.PasswordChangeCtrl.DIALOG_BODY_SELECTOR);

        // the labels point at the fields and a lifted button points back at the form, so two
        // controls on one page must not share ids
        this._id = element.id || ("wx-password-change-" + (++webexpress.webui.PasswordChangeCtrl._nextId));

        this._form = null;
        this._errorContainer = null;
        this._currentInput = null;
        this._newInput = null;
        this._confirmInput = null;
        this._submitBtn = null;
        this._buttonGroup = null;
        this._submitting = false;

        element.textContent = "";
        element.classList.add(this._plain ? "wx-password-change-plain" : "wx-password-change");
        for (const name of ["data-uri", "data-username", "data-title", "data-description",
            "data-heading-level", "data-require-current", "data-minimum-length", "data-redirect"]) {
            element.removeAttribute(name);
        }

        this._buildDom();
        this._attachEventHandlers();
    }

    /**
     * Builds the control: the form, inside a card unless a dialog frames it.
     */
    _buildDom() {
        this._buildForm();

        if (this._plain) {
            this._element.appendChild(this._form);
            return;
        }

        const card = document.createElement("div");
        card.className = "card shadow-sm mx-auto";
        card.style.maxWidth = "400px";

        const body = document.createElement("div");
        body.className = "card-body p-4";

        // the h2 class keeps the look whatever level the outline asks for
        const heading = document.createElement("h" + this._headingLevel);
        heading.className = "card-title h2 text-center mb-4";
        heading.textContent = this._title;

        body.appendChild(heading);
        body.appendChild(this._form);
        card.appendChild(body);
        this._element.appendChild(card);
    }

    /**
     * Builds the form: description, error container, the fields and the submit button.
     */
    _buildForm() {
        this._form = document.createElement("form");
        this._form.id = this._id + "-form";
        this._form.noValidate = true;

        if (this._description) {
            const description = document.createElement("p");
            description.className = "wx-password-change-description";
            description.textContent = this._description;
            this._form.appendChild(description);
        }

        this._errorContainer = document.createElement("div");
        this._errorContainer.className = "alert alert-danger";
        this._errorContainer.setAttribute("role", "alert");
        this._errorContainer.hidden = true;
        this._form.appendChild(this._errorContainer);

        // password managers file the new password under the account this field names
        if (this._username) {
            const username = document.createElement("input");
            username.type = "text";
            username.name = "username";
            username.autocomplete = "username";
            username.value = this._username;
            username.hidden = true;
            username.setAttribute("aria-hidden", "true");
            username.tabIndex = -1;
            this._form.appendChild(username);
        }

        if (this._requireCurrent) {
            this._currentInput = this._buildField("current", "currentPassword", "current-password",
                this._i18n("webexpress.webui:password.change.current", "Current password"));
        }

        const hint = this._minimumLength > 0
            ? this._i18n("webexpress.webui:password.change.hint.length", "At least {0} characters.").replace("{0}", this._minimumLength)
            : null;
        this._newInput = this._buildField("new", "newPassword", "new-password",
            this._i18n("webexpress.webui:password.change.new", "New password"), hint);
        this._confirmInput = this._buildField("confirm", "confirmPassword", "new-password",
            this._i18n("webexpress.webui:password.change.confirm", "Repeat new password"));

        this._buttonGroup = document.createElement("div");
        this._buttonGroup.className = "d-grid mt-4";

        this._submitBtn = document.createElement("button");
        this._submitBtn.className = "btn btn-primary";
        this._submitBtn.type = "submit";
        this._submitBtn.id = this._id + "-submit";

        // labelled like the buttons of every dialog: an icon in front of the text
        const glyph = document.createElement("i");
        glyph.className = this._iconClass("key") + " me-2";
        glyph.setAttribute("aria-hidden", "true");
        this._submitBtn.append(glyph, document.createTextNode(this._i18n("webexpress.webui:password.change.submit", "Change password")));

        this._buttonGroup.appendChild(this._submitBtn);
        this._form.appendChild(this._buttonGroup);
    }

    /**
     * Builds one password field with its label and an optional hint.
     * @param {string} suffix - The id suffix of the field.
     * @param {string} name - The field name, as the endpoint and its refusals name it.
     * @param {string} autocomplete - What the field holds, for autofill and password managers.
     * @param {string} label - The label text.
     * @param {string|null} [hint] - A hint shown below the field.
     * @returns {HTMLInputElement} The field.
     */
    _buildField(suffix, name, autocomplete, label, hint = null) {
        const group = document.createElement("div");
        group.className = "mb-3";

        const caption = document.createElement("label");
        caption.className = "form-label";
        caption.setAttribute("for", this._id + "-" + suffix);
        caption.textContent = label;

        // a plain field, not the marker of the password control: on a bare input the control
        // would strip the id and the name, and with them the label the field is named by
        const input = document.createElement("input");
        input.className = "form-control";
        input.type = "password";
        input.id = this._id + "-" + suffix;
        input.name = name;
        input.autocomplete = autocomplete;
        input.required = true;
        input.addEventListener("input", () => input.classList.remove("is-invalid"));

        group.appendChild(caption);
        group.appendChild(input);

        if (hint) {
            const text = document.createElement("div");
            text.className = "form-text";
            text.id = input.id + "-hint";
            text.textContent = hint;
            input.setAttribute("aria-describedby", text.id);
            group.appendChild(text);
        }

        this._form.appendChild(group);

        return input;
    }

    /**
     * Moves the submit button onto a bar outside the form - the footer of the dialog the
     * control is framed by. The form attribute keeps the button the form's own, so a click on
     * the bar submits and Enter in a field still triggers it.
     * @param {HTMLElement} bar - The element that takes the button.
     * @param {HTMLElement} [before] - The child of the bar the button goes in front of; appended without one.
     */
    liftSubmitButton(bar, before = null) {
        this._submitBtn.setAttribute("form", this._form.id);
        bar.insertBefore(this._submitBtn, before);

        if (this._buttonGroup && this._buttonGroup.children.length === 0) {
            this._buttonGroup.remove();
            this._buttonGroup = null;
        }
    }

    /**
     * Puts the caret into the first field to type into.
     */
    focus() {
        (this._currentInput || this._newInput).focus({ preventScroll: true });
    }

    /**
     * Empties the fields and the error, for a dialog opened again.
     */
    reset() {
        for (const input of this._inputs()) {
            input.value = "";
            input.classList.remove("is-invalid");
        }
        this._hideError();
    }

    /**
     * Attaches the submit handler.
     */
    _attachEventHandlers() {
        this._form.addEventListener("submit", (e) => {
            e.preventDefault();
            this._submit();
        });
    }

    /**
     * Checks the fields and sends the change.
     * @returns {Promise<void>} Settles once the answer is handled.
     */
    async _submit() {
        if (this._submitting) {
            return;
        }

        this._hideError();

        const currentPassword = this._currentInput ? this._currentInput.value : null;
        const newPassword = this._newInput.value;
        const confirmPassword = this._confirmInput.value;

        const refusal = this._check(currentPassword, newPassword, confirmPassword);
        if (refusal) {
            this._showError(refusal.message, refusal.field);
            return;
        }

        const payload = { newPassword, confirmPassword };
        if (this._currentInput) {
            payload.currentPassword = currentPassword;
        }

        this._submitting = true;
        this._submitBtn.disabled = true;

        this._dispatch(webexpress.webui.Event.DATA_REQUESTED_EVENT, {});

        const result = await this._send(payload);
        const data = result && result.data && typeof result.data === "object" ? result.data : null;

        this._submitting = false;
        this._submitBtn.disabled = false;

        if (result && result.error && result.error.kind === "abort") {
            return;
        }

        if (data) {
            this._dispatch(webexpress.webui.Event.DATA_ARRIVED_EVENT, data);
        }

        // only the agreed confirmation is a success: a page answered with 200 instead - a
        // wrong address, a proxy's own page - changed nothing, and taking it for a success
        // would empty the fields and reload as if the password were new
        if (result && result.ok && data && data.success === true) {
            this._succeeded();
            return;
        }

        if (data && data.message) {
            // the server answered and said no: its reason names the field
            this._showError(data.message, data.field);
        } else {
            this._showError(this._i18n("webexpress.webui:password.change.error", "The password could not be changed. Please try again."));
        }
    }

    /**
     * Checks what the browser can check before anything is sent.
     * @param {string|null} currentPassword - The current password, null when not asked for.
     * @param {string} newPassword - The new password.
     * @param {string} confirmPassword - Its repetition.
     * @returns {{message: string, field: string}|null} The refusal, or null when the fields pass.
     */
    _check(currentPassword, newPassword, confirmPassword) {
        if (this._currentInput && !currentPassword) {
            return { message: this._i18n("webexpress.webui:password.change.error.empty", "Please fill in all fields."), field: "currentPassword" };
        }
        if (!newPassword) {
            return { message: this._i18n("webexpress.webui:password.change.error.empty", "Please fill in all fields."), field: "newPassword" };
        }
        if (this._minimumLength > 0 && newPassword.length < this._minimumLength) {
            return {
                message: this._i18n("webexpress.webui:password.change.error.length", "The new password must be at least {0} characters long.")
                    .replace("{0}", this._minimumLength),
                field: "newPassword"
            };
        }
        if (newPassword !== confirmPassword) {
            return { message: this._i18n("webexpress.webui:password.change.error.mismatch", "The new passwords do not match."), field: "confirmPassword" };
        }
        if (this._currentInput && newPassword === currentPassword) {
            return { message: this._i18n("webexpress.webui:password.change.error.same", "The new password must differ from the current one."), field: "newPassword" };
        }

        return null;
    }

    /**
     * Sends the change. The plain control posts to the address the server named; a variant
     * overrides this to send through its own channel.
     * @param {object} payload - The JSON body.
     * @returns {Promise<object>} The normalised result of the transport: ok, status, data, error.
     */
    _send(payload) {
        if (!this._uri) {
            return Promise.resolve({
                ok: false,
                data: { success: false, message: this._i18n("webexpress.webui:password.change.error.uri", "No address is configured for the password change.") },
                error: { kind: "config" }
            });
        }

        return webexpress.webui.Transport.request(this._uri, {
            method: "POST",
            headers: { "Content-Type": "application/json; charset=utf-8" },
            body: JSON.stringify(payload)
        });
    }

    /**
     * Follows a successful change: the redirect when the server named one, otherwise a
     * reload, which shows the page as the changed account now sees it.
     */
    _succeeded() {
        for (const input of this._inputs()) {
            input.value = "";
        }

        if (this._redirectUri) {
            window.location.href = this._redirectUri;
        } else {
            window.location.reload();
        }
    }

    /**
     * Shows a refusal above the fields and marks the field it names.
     * @param {string} message - The message.
     * @param {string} [field] - The name of the field to mark.
     */
    _showError(message, field = null) {
        this._errorContainer.textContent = message;
        this._errorContainer.hidden = false;

        const input = field ? this._inputs().find((x) => x.name === field) : null;
        if (input) {
            input.classList.add("is-invalid");
            input.focus({ preventScroll: true });
        }
    }

    /**
     * Hides the error and the marks.
     */
    _hideError() {
        this._errorContainer.hidden = true;
        this._errorContainer.textContent = "";
        for (const input of this._inputs()) {
            input.classList.remove("is-invalid");
        }
    }

    /**
     * Gets the password fields the control shows.
     * @returns {HTMLInputElement[]} The fields.
     */
    _inputs() {
        return [this._currentInput, this._newInput, this._confirmInput].filter((x) => x);
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-webui-password-change", webexpress.webui.PasswordChangeCtrl);
