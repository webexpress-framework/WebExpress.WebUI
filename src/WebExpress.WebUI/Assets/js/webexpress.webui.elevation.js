/**
 * The prompt a privileged action is confirmed in: a standard dialog, built and labelled like
 * the confirmation dialog of the framework.
 *
 * Everything it shows comes from the challenge the server answered with: the action, the
 * resource, the account that confirms and the one method the server chose - the strongest the
 * user has - with the inputs it asks for. A new method on the server, a one-time code or a
 * recovery key, is asked for without a script of its own. Secrets typed here never outlive the
 * dialog: they are cleared whenever it closes.
 */
webexpress.webui.ModalElevation = class extends webexpress.webui.ModalCtrl {
    static _nextId = 0;

    _form = document.createElement("form");
    _confirmButton = document.createElement("button");
    _errorElement = document.createElement("p");
    _fieldsHost = document.createElement("div");
    _inputs = [];
    _elevation = null;
    _resolve = null;
    _pending = false;

    /**
     * Owns a dialog outside the caller's DOM, so the prompt overlays whatever asked for it.
     */
    constructor() {
        super(document.createElement("dialog"));

        const id = "wx-elevation-" + (++webexpress.webui.ModalElevation._nextId);
        this._id = id;
        this._form.id = id + "-form";
        this._fieldsHost.addEventListener("input", () => this._clearError());
        this._form.addEventListener("submit", (event) => {
            event.preventDefault();
            this._submit();
        });

        this._confirmButton.type = "submit";
        this._confirmButton.className = "btn btn-primary";
        // the button sits on the footer bar, outside the form, and still submits it
        this._confirmButton.setAttribute("form", this._form.id);
        this._labelButton(this._confirmButton, "check", this._i18n("webexpress.webui:elevation.submit", "Confirm"));
        this._labelButton(this._cancelButton, "xmark", this._i18n("webexpress.webui:cancel", "Cancel"));
        this._errorElement.className = "text-danger mt-3 mb-0";
        this._errorElement.setAttribute("role", "alert");
        this._bodyDiv.id = id + "-body";
        this._element.setAttribute("aria-describedby", this._bodyDiv.id);
        this._element.addEventListener("close", () => {
            // the browser delivers close as a task of its own: a dialog reopened for the next
            // challenge in the meantime belongs to that challenge, which this close must not end
            if (!this._element.open) {
                this._settle("cancelled");
            }
        });

        document.body.appendChild(this._element);
    }

    /**
     * Asks the user to confirm the action a challenge names.
     * @param {object} elevation - The elevation part of the challenge the server answered with.
     * @returns {Promise<string>} "granted" once confirmed, "stale" when the server no longer
     *     accepts the challenge and the request has to be sent again, "cancelled" otherwise.
     */
    prompt(elevation) {
        if (this._resolve || !elevation) {
            return Promise.resolve("cancelled");
        }

        this._elevation = elevation;
        this._render();
        this.openerIcon = webexpress.webui.Icon.create("lock");

        return new Promise((resolve) => {
            this._resolve = resolve;
            this.show();
            this._focusFirst();
        });
    }

    /**
     * Keeps the prompt open while a proof is on its way, so its answer has a place to go.
     */
    hide() {
        if (!this._pending) {
            super.hide();
        }
    }

    /**
     * Builds the prompt from the challenge; every text is set as text, never as markup.
     */
    _render() {
        const elevation = this._elevation;
        const method = this._method();
        const fields = method && Array.isArray(method.fields) ? method.fields : [];

        this._titleHeading.textContent = elevation.name ||
            this._i18n("webexpress.webui:elevation.title", "Confirm action");

        const parts = [];

        parts.push(this._paragraph(elevation.description ||
            this._i18n("webexpress.webui:elevation.intro", "This action needs your confirmation before it runs.")));

        if (elevation.subject) {
            parts.push(this._paragraph(this._i18n("webexpress.webui:elevation.subject", "Concerns") + ": ", elevation.subject));
        }

        if (elevation.account) {
            parts.push(this._paragraph(this._i18n("webexpress.webui:elevation.account", "Signed in as") + " ", elevation.account));
        }

        if (fields.length === 0) {
            parts.push(this._paragraph(this._i18n("webexpress.webui:elevation.consent",
                "Continue only if you started this action yourself.")));
        }

        if (elevation.singleUse) {
            parts.push(this._paragraph(this._i18n("webexpress.webui:elevation.once",
                "The confirmation applies to this one execution only.")));
        }

        this._renderFields(fields);
        parts.push(this._form);

        this._errorElement.textContent = "";
        this._errorElement.hidden = true;
        parts.push(this._errorElement);
        this._bodyDiv.replaceChildren(...parts);

        this._setBusy(false);
        this._confirmButton.disabled = !method;
        this._footerDiv.replaceChildren(this._confirmButton, this._cancelButton);
    }

    /**
     * Labels a footer button the way the buttons of every dialog are labelled: an icon in
     * front of the text.
     * @param {HTMLButtonElement} button - The button.
     * @param {string} icon - The symbolic name of the icon.
     * @param {string} text - The label.
     */
    _labelButton(button, icon, text) {
        const glyph = document.createElement("i");
        glyph.className = this._iconClass(icon) + " me-2";
        glyph.setAttribute("aria-hidden", "true");
        button.replaceChildren(glyph, document.createTextNode(text));
    }

    /**
     * Creates a paragraph of text, with an emphasized part for a value the server named.
     * @param {string} text - The text.
     * @param {string} [value] - The value to emphasize after the text.
     * @returns {HTMLParagraphElement} The paragraph.
     */
    _paragraph(text, value) {
        const paragraph = document.createElement("p");
        paragraph.textContent = text;

        if (value) {
            const strong = document.createElement("strong");
            strong.textContent = value;
            paragraph.appendChild(strong);
        }

        return paragraph;
    }

    /**
     * Shows the inputs of the method; a mere confirmation has none. A password is asked for
     * with the password input of the framework, so it looks and behaves like every other one.
     * @param {object[]} fields - The inputs the method asks for.
     */
    _renderFields(fields) {
        this._inputs = [];

        const parts = fields.map((field, index) => {
            const id = this._id + "-field-" + index;
            const group = document.createElement("div");
            group.className = "mb-3";
            const label = document.createElement("label");
            label.className = "form-label";
            label.setAttribute("for", id);
            label.textContent = field.label || field.name;
            group.appendChild(label);

            if (field.kind === "password") {
                const host = document.createElement("div");
                host.className = "wx-webui-input-password";
                host.id = id;
                group.appendChild(host);
                // mounted by the controller, which takes the marker off the host: a host that
                // still carried it would be mounted a second time once the dialog is attached,
                // and the input typed into would no longer be the one read
                webexpress.webui.Controller.createInstances(host);
                const ctrl = webexpress.webui.Controller.getInstanceByElement(host);
                const input = [...host.querySelectorAll("input")].find((x) => x.type === "password");
                input.required = true;
                input.autocomplete = "current-password";
                this._inputs.push({ name: field.name, element: input, read: () => ctrl.value, clear: () => { ctrl.value = ""; } });
                return group;
            }

            const input = document.createElement("input");
            input.className = "form-control";
            input.id = id;
            input.type = "text";
            input.required = true;
            input.setAttribute("spellcheck", "false");

            if (field.kind === "otp") {
                // lets the browser offer a code it received and phones show the digit pad
                input.autocomplete = "one-time-code";
                input.setAttribute("inputmode", "numeric");
            } else {
                input.autocomplete = "off";
            }

            group.appendChild(input);
            this._inputs.push({ name: field.name, element: input, read: () => input.value, clear: () => { input.value = ""; } });
            return group;
        });

        this._fieldsHost.replaceChildren(...parts);
        this._form.replaceChildren(this._fieldsHost);
    }

    /**
     * Returns the method the server chose.
     * @returns {object|null} The method of the challenge.
     */
    _method() {
        return (this._elevation && this._elevation.method) || null;
    }

    /**
     * Puts the caret into the first input, or onto the confirm button for a mere confirmation.
     */
    _focusFirst() {
        const first = this._inputs[0];
        (first ? first.element : this._confirmButton).focus({ preventScroll: true });
    }

    /**
     * Keeps a proof from being sent twice while it is on its way.
     * @param {boolean} busy - Whether a proof is on its way.
     */
    _setBusy(busy) {
        this._confirmButton.disabled = busy;
        this._cancelButton.disabled = busy;
    }

    /**
     * Sends the proof and decides from the answer whether the prompt is done.
     */
    async _submit() {
        const method = this._method();

        if (this._pending || !this._resolve || !method) {
            return;
        }

        const proof = {};
        this._inputs.forEach((input) => {
            proof[input.name] = input.read();
        });

        this._pending = true;
        this._setBusy(true);
        this._clearError();

        const result = await webexpress.webui.Transport.request(
            webexpress.webui.Elevation.endpoint + "?application=" + encodeURIComponent(this._elevation.application || ""), {
                method: "POST",
                headers: { "X-WebExpress-Auth": "1", "Content-Type": "application/json" },
                body: JSON.stringify({ challenge: this._elevation.challenge, method: method.method, proof: proof })
            });

        this._pending = false;
        this._setBusy(false);

        if (result.ok) {
            this._settle("granted");
            this.hide();
            return;
        }

        const code = result.data && result.data.error;

        if (code === "elevation_rejected") {
            // the challenge expired or belongs to an earlier sign-in; sending the request again
            // brings a fresh one
            this._settle("stale");
            this.hide();
            return;
        }

        this._clearSecrets();
        this._errorElement.textContent = code === "elevation_failed"
            ? this._i18n("webexpress.webui:elevation.failed", "The confirmation did not succeed. Please check your entry.")
            : code === "try_again_later"
                ? this._i18n("webexpress.webui:elevation.throttled", "Too many failed attempts. Please wait a few minutes.")
                : code === "elevation_unavailable"
                    ? this._i18n("webexpress.webui:elevation.unavailable", "This method cannot confirm the action.")
                    : this._i18n("webexpress.webui:elevation.error", "The confirmation could not be sent. Please try again.");
        this._errorElement.hidden = false;
        this._focusFirst();
    }

    /**
     * Hides the reason of the last refusal once the user corrects the entry.
     */
    _clearError() {
        this._errorElement.hidden = true;
    }

    /**
     * Empties every input, so no secret stays in the page after it was used.
     */
    _clearSecrets() {
        this._inputs.forEach((input) => input.clear());
    }

    /**
     * Hands the outcome to whoever asked, once.
     * @param {string} outcome - "granted", "stale" or "cancelled".
     */
    _settle(outcome) {
        const resolve = this._resolve;
        this._resolve = null;
        this._clearSecrets();

        if (resolve) {
            resolve(outcome);
        }
    }
};

/**
 * Confirms privileged actions for every request a control sends.
 *
 * The server refuses a privileged action that was not confirmed with a challenge (403,
 * error "elevation_required"). This middleware of the transport answers it: it shows the
 * prompt, and once the user confirmed it sends the very same request again, so a control
 * neither knows that its request was privileged nor needs a code path for it. A cancelled
 * prompt hands the control the refusal as it came. Prompts are shown one at a time; a request
 * that waited behind a prompt is sent again before it asks, because the confirmation given
 * meanwhile may already cover it.
 */
webexpress.webui.Elevation = new class {
    /**
     * Installs the middleware.
     */
    constructor() {
        this.endpoint = "/api/auth/elevate";
        this.HEADER = "X-WebExpress-Elevation";
        this.MAX_ROUNDS = 3;
        this.GRANTED_EVENT = "webexpress.webui.elevation.granted";

        this._modal = null;
        this._queue = Promise.resolve();
        this._generation = 0;

        webexpress.webui.Transport.intercept((next, url, init) => this._intercept(next, url, init));
    }

    /**
     * Tells whether a result is the server's challenge for a privileged action.
     * @param {object} result - A transport result.
     * @returns {boolean} True for a challenge.
     */
    isChallenge(result) {
        const data = result && !result.ok && result.status === 403 ? result.data : null;
        return !!(data && data.error === "elevation_required" && data.elevation &&
            typeof data.elevation.challenge === "string");
    }

    /**
     * Shows the prompt for a challenge, after any prompt that is open already.
     * @param {object} elevation - The elevation part of the challenge.
     * @param {number} [seen] - The number of confirmations given when the challenge arrived.
     * @returns {Promise<string>} "granted", "stale" or "cancelled".
     */
    prompt(elevation, seen = this._generation) {
        const run = async () => {
            if (seen !== this._generation) {
                return "stale";
            }

            const modal = this._dialog();
            const outcome = modal ? await modal.prompt(elevation) : "cancelled";

            if (outcome === "granted") {
                this._generation++;
                document.dispatchEvent(new CustomEvent(this.GRANTED_EVENT, {
                    detail: { action: elevation.action, subject: elevation.subject ?? null }
                }));
            }

            return outcome;
        };

        const turn = this._queue.then(run, run);
        this._queue = turn.catch(() => { });
        return turn;
    }

    /**
     * Confirms what a page the browser navigated to requires. The page itself cannot be sent
     * again like a request, so the challenge is fetched for it: the server answers the page's
     * address with the challenge once it is asked with the prompt header.
     * @param {string} url - The address of the page.
     * @returns {Promise<string>} "granted" once the page can open, "cancelled" when the user
     *     declined, "unavailable" when the page cannot be confirmed.
     */
    async confirm(url) {
        for (let round = 0; round < this.MAX_ROUNDS; round++) {
            const seen = this._generation;
            // the built-in adapter, past the middlewares: their answer to the challenge would
            // be to load the page itself, which only this caller can do
            const result = await webexpress.webui.Transport.builtIn.request(url, this._mark({
                method: "GET",
                headers: { Accept: "application/json" }
            }));

            if (!this.isChallenge(result)) {
                return result.ok ? "granted" : "unavailable";
            }

            const outcome = await this.prompt(result.data.elevation, seen);

            if (outcome !== "stale") {
                return outcome;
            }
        }

        return "cancelled";
    }

    /**
     * Gives up every confirmation the user holds in an application, before leaving a shared
     * computer or after finishing a series of privileged actions.
     * @param {string} application - The application id.
     * @returns {Promise<object>} The transport result.
     */
    drop(application) {
        return webexpress.webui.Transport.request(this.endpoint + "?application=" + encodeURIComponent(application || ""), {
            method: "DELETE",
            headers: { "X-WebExpress-Auth": "1" }
        });
    }

    /**
     * Sends a request, answers its challenges and sends it again.
     * @param {function} next - Hands the request on.
     * @param {string} url - The request url.
     * @param {object} init - The fetch init.
     * @returns {Promise<object>} The result of the last attempt.
     */
    async _intercept(next, url, init) {
        // the authentication endpoints answer for themselves, the elevation endpoint included,
        // and another origin never sees the header that would make it preflight every request
        if (!this._sameOrigin(url) || this._authentication(url)) {
            return next(url, init);
        }

        // counted before each attempt: a confirmation given while the attempt was under way
        // may already cover it, so it is sent again rather than prompted for
        let seen = this._generation;
        let result = await next(url, this._mark(init));

        for (let round = 0; round < this.MAX_ROUNDS && this.isChallenge(result); round++) {
            if (init.signal && init.signal.aborted) {
                break;
            }

            const outcome = await this.prompt(result.data.elevation, seen);

            if (outcome === "cancelled") {
                break;
            }

            seen = this._generation;
            result = await next(url, this._mark(init));
        }

        return result;
    }

    /**
     * Adds the header that tells the server a prompt can be shown.
     * @param {object} init - The fetch init.
     * @returns {object} A copy of the init with the header.
     */
    _mark(init) {
        const headers = init.headers;

        if (typeof Headers !== "undefined" && headers instanceof Headers) {
            const copy = new Headers(headers);
            copy.set(this.HEADER, "1");
            return Object.assign({}, init, { headers: copy });
        }

        return Object.assign({}, init, { headers: Object.assign({}, headers || {}, { [this.HEADER]: "1" }) });
    }

    /**
     * Tells whether a url belongs to the page's own origin.
     * @param {string} url - The url.
     * @returns {boolean} True for the own origin.
     */
    _sameOrigin(url) {
        try {
            return new URL(String(url), window.location.href).origin === window.location.origin;
        } catch {
            return true;
        }
    }

    /**
     * Tells whether a url is one of the authentication endpoints.
     * @param {string} url - The url.
     * @returns {boolean} True for an authentication endpoint.
     */
    _authentication(url) {
        try {
            return new URL(String(url), window.location.href).pathname.startsWith("/api/auth/");
        } catch {
            return String(url).startsWith("/api/auth/");
        }
    }

    /**
     * Returns the prompt, created on first use.
     * @returns {webexpress.webui.ModalElevation|null} The prompt, or null without a document.
     */
    _dialog() {
        if (!this._modal && typeof document !== "undefined" && document.body) {
            this._modal = new webexpress.webui.ModalElevation();
        }
        return this._modal;
    }
};

/**
 * Tells the user that the page works under a confirmed privileged action and lets them give it
 * up. Elevated rights nobody sees are rights nobody gives back; on a shared computer the next
 * person would inherit them. No end is named, because every use of the confirmation extends it.
 */
webexpress.webui.ElevationNoticeCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Builds the notice from the attributes the server rendered.
     * @param {HTMLElement} element - The host element.
     */
    constructor(element) {
        super(element);

        this._application = element.getAttribute("data-wx-application") || "";
        this._action = element.getAttribute("data-wx-action") || "";
        this._returnUri = element.getAttribute("data-wx-return") || "/";
        this._pending = false;

        // a bar across the page rather than a box in it: it belongs to the page as a whole
        element.classList.add("alert", "alert-warning", "d-flex", "align-items-center", "flex-wrap", "gap-2",
            "m-0", "rounded-0", "border-start-0", "border-end-0");

        this._icon = document.createElement("i");
        this._icon.className = webexpress.webui.IconSet.resolve("shield-halved");
        this._icon.setAttribute("aria-hidden", "true");
        this._text = document.createElement("span");
                this._button = document.createElement("button");
        this._button.type = "button";
        this._button.className = "btn btn-sm btn-outline-dark ms-auto";
        this._button.addEventListener("click", () => this._onClick());

        this._text.textContent = this._i18n("webexpress.webui:elevation.notice.active", "You are working with elevated rights") +
            (this._action ? ": " + this._action + "." : ".");
        webexpress.webui.Icon.label(this._button, "lock", this._i18n("webexpress.webui:elevation.notice.drop", "Give up elevated rights"));

        element.replaceChildren(this._icon, this._text, this._button);
    }

    /**
     * Gives the rights up.
     */
    async _onClick() {
        if (this._pending) {
            return;
        }

        this._pending = true;
        this._button.disabled = true;

        const result = await webexpress.webui.Elevation.drop(this._application);

        this._pending = false;
        this._button.disabled = false;

        if (result && result.ok) {
            // the page needed the rights; staying on it would only ask for them again
            this._navigate(this._returnUri);
            return;
        }

        this._text.textContent = this._i18n("webexpress.webui:elevation.notice.failed", "The elevated rights could not be given up. Please try again.");
    }

    /**
     * Leaves the page.
     * @param {string} uri - The destination.
     */
    _navigate(uri) {
        window.location.assign(uri);
    }

    /**
     * Translates a key of the WebUI catalogue.
     * @param {string} key - The key.
     * @param {string} fallback - The text without a catalogue.
     * @returns {string} The text.
     */
    _i18n(key, fallback) {
        const text = webexpress.webui.I18N?.translate(key);
        return text && text !== key ? text : fallback;
    }
};

/**
 * Stands in for a page the user navigated to that requires a privileged action they have not
 * confirmed. It opens the prompt at once and loads the page again once it was confirmed; a user
 * who declines keeps a way to confirm later and a way back.
 */
webexpress.webui.ElevationPromptCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Builds the stand-in and opens the prompt.
     * @param {HTMLElement} element - The host element.
     */
    constructor(element) {
        super(element);

        this._uri = element.getAttribute("data-wx-uri") || window.location.href;
        this._returnUri = element.getAttribute("data-wx-return") || "/";
        const action = element.getAttribute("data-wx-action") || "";

        const text = document.createElement("p");
        text.className = "wx-elevation-prompt-text";
        text.textContent = this._i18n("webexpress.webui:elevation.prompt.text", "This page opens once you have confirmed that it is you.");

        const parts = [text];

        if (action) {
            const name = document.createElement("p");
            name.className = "fs-5 fw-bold";
            name.textContent = action;
            parts.unshift(name);
        }

        this._message = document.createElement("p");
        this._message.className = "text-danger";
        this._message.setAttribute("role", "alert");
        this._message.hidden = true;

        this._button = document.createElement("button");
        this._button.type = "button";
        this._button.className = "btn btn-primary me-2";
        webexpress.webui.Icon.label(this._button, "check", this._i18n("webexpress.webui:elevation.submit", "Confirm"));
        this._button.addEventListener("click", () => this.run());

        const back = document.createElement("a");
        back.className = "btn btn-outline-secondary";
        back.setAttribute("href", this._returnUri);
        webexpress.webui.Icon.label(back, "arrow-left", this._i18n("webexpress.webui:elevation.prompt.back", "Back"));

        element.replaceChildren(...parts, this._message, this._button, back);

        this._running = this.run();
    }

    /**
     * Opens the prompt and loads the page once it was confirmed.
     * @returns {Promise<string>} The outcome of the confirmation.
     */
    async run() {
        if (this._button.disabled) {
            return "pending";
        }

        this._button.disabled = true;
        this._message.hidden = true;

        const outcome = await webexpress.webui.Elevation.confirm(this._uri);

        this._button.disabled = false;

        if (outcome === "granted") {
            this._reload();
        } else if (outcome === "unavailable") {
            this._message.textContent = this._i18n("webexpress.webui:elevation.prompt.unavailable", "This page cannot be confirmed. Please contact your administrator.");
            this._message.hidden = false;
        }

        return outcome;
    }

    /**
     * Loads the page again, which opens now.
     */
    _reload() {
        window.location.reload();
    }

    /**
     * Translates a key of the WebUI catalogue.
     * @param {string} key - The key.
     * @param {string} fallback - The text without a catalogue.
     * @returns {string} The text.
     */
    _i18n(key, fallback) {
        const text = webexpress.webui.I18N?.translate(key);
        return text && text !== key ? text : fallback;
    }
};

webexpress.webui.Controller.registerClass("wx-webui-elevation-notice", webexpress.webui.ElevationNoticeCtrl);
webexpress.webui.Controller.registerClass("wx-webui-elevation-prompt", webexpress.webui.ElevationPromptCtrl);
