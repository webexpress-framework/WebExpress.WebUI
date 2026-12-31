/**
 * A button that has to be held down before it counts as clicked.
 * The click reaches the bound actions and listeners only after the hold has completed.
 * Who cannot hold it - a short key press, a click of assistive technology - presses it twice:
 * the first press asks for the second one, without a limit of time between them.
 * The following events are triggered:
 * - webexpress.webui.Event.CONFIRM_EVENT
 */
webexpress.webui.HoldButtonCtrl = class extends webexpress.webui.Ctrl {
    static DEFAULT_DURATION = 1500;
    static HOLDING_CLASS = "wx-holding";
    static CONFIRMED_CLASS = "wx-confirmed";
    static ARMED_CLASS = "wx-armed";
    static REPEAT_DELAY = 1500;

    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        this._timer = null;
        this._repeatTimer = null;
        this._confirming = false;
        this._pointed = false;
        this._duration = webexpress.webui.HoldButtonCtrl.DEFAULT_DURATION;
        this.duration = element.dataset.duration;
        element.removeAttribute("data-duration");
        this._confirmText = element.dataset.confirmText
            || this._i18n("webexpress.webui:button.hold.confirmed", "Confirmed");
        element.removeAttribute("data-confirm-text");
        this._repeatable = element.dataset.repeatable === "true";
        element.removeAttribute("data-repeatable");

        element.classList.add("wx-button-hold");
        if (!element.getAttribute("title")) {
            element.setAttribute("title", this._i18n("webexpress.webui:button.hold.hint", "Press and hold to confirm"));
        }

        this._progress = document.createElement("span");
        this._progress.className = "wx-button-hold-progress";
        this._progress.setAttribute("aria-hidden", "true");
        element.appendChild(this._progress);

        this._check = document.createElement("span");
        this._check.className = "wx-button-hold-check";
        const icon = document.createElement("i");
        icon.className = webexpress.webui.IconSet.resolve("check");
        icon.setAttribute("aria-hidden", "true");
        // the text is filled in on confirm only, so it never becomes part of the button's name
        this._message = document.createElement("span");
        this._check.appendChild(icon);
        this._check.appendChild(this._message);
        element.appendChild(this._check);

        // beside the button rather than in it: what a button contains is read as its name only
        this._live = document.createElement("span");
        this._live.className = "visually-hidden";
        this._live.setAttribute("role", "status");

        this._listeners = {
            pointerdown: (e) => this._onPointerDown(e),
            pointermove: (e) => this._onPointerMove(e),
            pointerup: () => this.cancel(),
            pointerleave: () => this.cancel(),
            pointercancel: () => this.cancel(),
            blur: () => { this.cancel(); this._disarm(); },
            keydown: (e) => this._onKeyDown(e),
            keyup: (e) => this._onKeyUp(e),
            click: (e) => this._guard(e),
            dblclick: (e) => this._guard(e),
            // a long press on touch devices would otherwise open the context menu
            contextmenu: (e) => e.preventDefault()
        };
        // capture runs ahead of the action listeners on the same element, whatever
        // order they were registered in, which is what lets the guard stop them
        for (const [type, listener] of Object.entries(this._listeners)) {
            element.addEventListener(type, listener, true);
        }
    }

    /**
     * Returns the hold duration.
     * @returns {number} The duration in milliseconds.
     */
    get duration() {
        return this._duration;
    }

    /**
     * Sets the hold duration; anything but a positive number is ignored.
     * @param {number|string} value - The duration in milliseconds.
     */
    set duration(value) {
        const duration = Number(value);
        if (duration > 0) {
            this._duration = duration;
        }
    }

    /**
     * Returns the text shown after a completed hold.
     * @returns {string} The confirmation text.
     */
    get confirmText() {
        return this._confirmText;
    }

    /**
     * Sets the text shown after a completed hold.
     * @param {string} value - The confirmation text.
     */
    set confirmText(value) {
        this._confirmText = value || "";
    }

    /**
     * Returns whether the button offers its action again after a confirmation.
     * @returns {boolean} True if the button can be confirmed repeatedly.
     */
    get repeatable() {
        return this._repeatable;
    }

    /**
     * Sets whether the button offers its action again; applies from the next confirmation on.
     * @param {boolean} value - True to allow repeated confirmations.
     */
    set repeatable(value) {
        this._repeatable = value === true;
    }

    /**
     * Returns whether the hold has been completed.
     * @returns {boolean} True until the button is reset.
     */
    get confirmed() {
        return this._element.classList.contains(webexpress.webui.HoldButtonCtrl.CONFIRMED_CLASS);
    }

    /**
     * Returns whether the button was pressed once and waits for the second press.
     * @returns {boolean} True until the second press, a hold, or until the focus leaves.
     */
    get armed() {
        return this._element.classList.contains(webexpress.webui.HoldButtonCtrl.ARMED_CLASS);
    }

    /**
     * Takes the confirmation back, so the button can be held again.
     */
    reset() {
        clearTimeout(this._repeatTimer);
        this._disarm();
        this._element.classList.remove(webexpress.webui.HoldButtonCtrl.CONFIRMED_CLASS);
        this._message.textContent = "";
        this._element.style.minWidth = "";
    }

    /**
     * Starts the hold, unless it is running, completed or the button is disabled.
     */
    start() {
        if (this._timer !== null || this.confirmed || this._isDisabled()) {
            return;
        }
        this._element.style.setProperty("--wx-hold-duration", `${this._duration}ms`);
        this._element.classList.add(webexpress.webui.HoldButtonCtrl.HOLDING_CLASS);
        this._timer = setTimeout(() => this._confirm(), this._duration);
    }

    /**
     * Aborts a running hold.
     */
    cancel() {
        if (this._timer === null) {
            return;
        }
        clearTimeout(this._timer);
        this._endHold();
    }

    /**
     * Removes the listeners and stops a pending hold.
     */
    destroy() {
        this.cancel();
        this.reset();
        for (const [type, listener] of Object.entries(this._listeners)) {
            this._element.removeEventListener(type, listener, true);
        }
        this._progress.remove();
        this._check.remove();
        this._live.remove();
    }

    /**
     * Counts a press that is no hold: the first one asks for the second, which confirms.
     */
    _press() {
        if (this.confirmed || this._isDisabled()) {
            return;
        }
        if (this.armed) {
            this._confirm();
            return;
        }
        const text = this._i18n("webexpress.webui:button.hold.again", "Press again to confirm");
        this._element.classList.add(webexpress.webui.HoldButtonCtrl.ARMED_CLASS);
        this._showMessage(text);
        this._element.after(this._live);
        this._live.textContent = text;
    }

    /**
     * Forgets the first press.
     */
    _disarm() {
        if (!this.armed) {
            return;
        }
        this._element.classList.remove(webexpress.webui.HoldButtonCtrl.ARMED_CLASS);
        this._message.textContent = "";
        this._element.style.minWidth = "";
        this._live.textContent = "";
        this._live.remove();
    }

    /**
     * Tells whether the button must not act.
     * @returns {boolean} True for a disabled button.
     */
    _isDisabled() {
        return this._element.disabled || this._element.classList.contains("disabled");
    }

    _confirm() {
        this._endHold();
        this._disarm();
        // the click is replayed so bound actions work exactly as on a plain button
        this._confirming = true;
        try {
            this._element.click();
        } finally {
            this._confirming = false;
        }
        this._showCheck();
        this._dispatch(webexpress.webui.Event.CONFIRM_EVENT, {});
    }

    _endHold() {
        this._timer = null;
        this._element.classList.remove(webexpress.webui.HoldButtonCtrl.HOLDING_CLASS);
    }

    _showCheck() {
        this._element.classList.add(webexpress.webui.HoldButtonCtrl.CONFIRMED_CLASS);
        this._showMessage(this._confirmText);
        if (this._repeatable) {
            this._repeatTimer = setTimeout(() => this.reset(), webexpress.webui.HoldButtonCtrl.REPEAT_DELAY);
        }
    }

    _showMessage(text) {
        this._message.textContent = text;
        // a text longer than the label would be clipped by the fill's overflow guard
        const style = getComputedStyle(this._element);
        const needed = this._check.offsetWidth + parseFloat(style.paddingLeft || 0) + parseFloat(style.paddingRight || 0);
        if (needed > this._element.offsetWidth) {
            this._element.style.minWidth = `${Math.ceil(needed)}px`;
        }
    }

    _guard(e) {
        if (this._confirming && e.type === "click") {
            return;
        }
        e.preventDefault();
        e.stopImmediatePropagation();
        // a pointer that clicks could have held; a click without one comes from assistive
        // technology, which has no other way
        if (e.type === "click" && !this._pointed) {
            this._press();
        }
        this._pointed = false;
    }

    _onPointerDown(e) {
        this._pointed = true;
        if (e.button === 0) {
            this.start();
        }
    }

    _onPointerMove(e) {
        if (this._timer === null) {
            return;
        }
        // touch keeps the pointer captured, so sliding off never raises pointerleave
        const rect = this._element.getBoundingClientRect();
        if (e.clientX < rect.left || e.clientX > rect.right || e.clientY < rect.top || e.clientY > rect.bottom) {
            this.cancel();
        }
    }

    _onKeyDown(e) {
        this._pointed = false;
        if (e.key === "Escape") {
            this.cancel();
            this._disarm();
        } else if (e.key === "Enter" || e.key === " ") {
            // enter would click at once and auto repeat would restart the hold after it confirmed
            e.preventDefault();
            if (!e.repeat) {
                this.start();
            }
        }
    }

    _onKeyUp(e) {
        if (e.key === "Enter" || e.key === " ") {
            e.preventDefault();
            // a key let go early was a press; one pressed elsewhere started nothing here
            const pressed = this._timer !== null;
            this.cancel();
            if (pressed) {
                this._press();
            }
        }
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-webui-button-hold", webexpress.webui.HoldButtonCtrl);
