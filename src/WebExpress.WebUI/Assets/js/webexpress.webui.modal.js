/**
 * A modular window/dialog.
 * The following events are triggered:
 * - webexpress.webui.Event.MODAL_SHOW_EVENT
 * - webexpress.webui.Event.MODAL_HIDE_EVENT
 */
webexpress.webui.ModalCtrl = class extends webexpress.webui.Ctrl {

    static DIALOG_SELECTOR = "dialog";
    static _nextId = 0;

    _closeLabel = null;
    _size = null;
    _autoShow = null;
    _headerDiv = document.createElement("header");
    // a second-level heading: a dialog is content of the page it opens on, whose first level
    // is taken, and a first level here would break the outline of that page
    _titleHeading = document.createElement("h2");
    _icon = null;
    _openerIcon = null;
    _badge = null;
    _bodyDiv = document.createElement("div");
    _footerDiv = document.createElement("footer");
    _cancelButton = document.createElement("button");
    _fullscreenButton = document.createElement("button");
    _fullscreenMode = "true"; // "true" (css) or "native" or ""
    _opener = null; // what had the focus when the dialog opened
    _entry = null;

    /**
     * Creates a new instance of the class.
     * @param {HTMLElement} element - The DOM element associated with the modal control.
     */
    constructor(element) {
        super(element);

        // retrieve custom attributes or use default values
        this._closeLabel = element.getAttribute("data-close-label") || this._i18n("webexpress.webui:close");
        this._size = element.getAttribute("data-size") || "";
        this._autoShow = element.getAttribute("data-auto-show") === "true";
        // scrollable by default
        this._scrollable = element.getAttribute("data-scrollable") !== "false";

        // cleanup the dom element
        element.removeAttribute("data-close-label");
        element.removeAttribute("data-size");
        element.removeAttribute("data-auto-show");
        element.removeAttribute("data-scrollable");
        element.id ||= "wx-dialog-" + (++webexpress.webui.ModalCtrl._nextId);
        element.classList.add("modal");
        element.classList.toggle("wx-dialog-scrollable", this._scrollable);

        // create modal elements
        this._bodyDiv.className = "modal-body";
        this._headerDiv.className = "modal-header";
        this._titleHeading.className = "modal-title fs-5 flex-grow-1";
        this._footerDiv.className = "modal-footer";

        this._icon = this._liftHeaderPart(this._element, "wx-modal-icon");
        this._badge = this._liftHeaderPart(this._element, "wx-modal-badge");
        this.liftTitle(this._element);

        // extract and append all .wx-modal-content elements directly to body div
        const contents = [...this._element.querySelectorAll(".wx-modal-content")]
            .filter(content => content.closest("dialog") === this._element);

        // a body reserved for a filling element stops scrolling and passes its height down, so a
        // writing surface ends exactly where the dialog does instead of guessing at the chrome
        // around it. Asked before the content is moved, while it is still whole.
        const fills = [...contents].some(content => content.querySelector("[data-fill=\"true\"]"));

        contents.forEach(content => {
            this._bodyDiv.appendChild(this._detachElement(content));
        });

        this._bodyDiv.classList.toggle("wx-modal-fill", fills);
        this.liftFooter(this._element);

        // create header content
        if (this._icon) {
            this._headerDiv.appendChild(this._icon);
        }
        this._headerDiv.appendChild(this._titleHeading);
        if (this._badge) {
            // the badge follows the title closely, so the heading gives up the free space of
            // the bar; the badge passes it on to the buttons (see webexpress.webui.modal.css)
            this._titleHeading.classList.remove("flex-grow-1");
            this._headerDiv.appendChild(this._badge);
        }

        if (this._fullscreenMode && this._size !== "modal-fullscreen") {
            // create fullscreen toggle button
            this._fullscreenButton.type = "button";
            this._fullscreenButton.className = "btn wx-button-fullscreen ms-auto";
            this._fullscreenButton.innerHTML = `<i class="${this._iconClass("expand")}"></i>`;
            this._fullscreenButton.setAttribute("aria-label", this._i18n("webexpress.webui:fullscreen.toggle", "Toggle Fullscreen"));
            this._fullscreenButton.addEventListener("click", () => {
                this.toggleFullscreen();
            });
            this._headerDiv.appendChild(this._fullscreenButton);
        }

        // create close button
        const closeButton = document.createElement("button");
        closeButton.type = "button";
        closeButton.className = "btn wx-button-close";
        closeButton.setAttribute("data-wx-dismiss", "modal");
        closeButton.innerHTML = `<i class="${this._iconClass("xmark")}"></i>`;
        closeButton.setAttribute("aria-label", this._closeLabel);
        closeButton.addEventListener("click", () => {
            this.hide();
        });
        this._headerDiv.appendChild(closeButton);

        // create footer content
        this._cancelButton.type = "button";
        this._cancelButton.className = "btn btn-secondary";
        this._cancelButton.setAttribute("data-wx-dismiss", "modal");
        this._cancelButton.innerHTML = `<i class="${this._iconClass("xmark")} me-2"></i>${this._closeLabel}`;
        this._cancelButton.addEventListener("click", () => {
            this.hide();
        });
        this._footerDiv.appendChild(this._cancelButton);

        this._element.append(this._headerDiv, this._bodyDiv, this._footerDiv);
        this._titleHeading.id = this._element.id + "-title";
        if (this._badge) {
            // the badge is text that says something about the dialog, so it joins the
            // accessible name, which a heading of its own would otherwise leave it out of
            this._badge.id ||= this._element.id + "-badge";
            this._element.setAttribute("aria-labelledby", this._titleHeading.id + " " + this._badge.id);
        } else {
            this._element.setAttribute("aria-labelledby", this._titleHeading.id);
        }
        this._entry = new webexpress.webui.FocusEntry(this._element, () => this._focusFallback(), true);
        this._element.addEventListener("cancel", (event) => {
            event.preventDefault();
            this.hide();
        });
        this._element.addEventListener("close", () => {
            this._entry.end();
            this._focusInvoker();
            // the icon an opener lent the dialog belongs to that opening only; it stays until
            // the dialog has faded out, since taking it away at once swaps the title bar's
            // icon while the dialog is still visible. An opening that comes first keeps its own
            const lent = this._openerIcon;
            const fading = this._element.getAnimations().map(animation => animation.finished);
            Promise.allSettled(fading).then(() => {
                if (!this._element.open && this._openerIcon === lent) {
                    this.openerIcon = null;
                }
            });
            this._dispatch(webexpress.webui.Event.MODAL_HIDE_EVENT, {});
        });

        // auto-show if specified
        if (this._autoShow) {
            queueMicrotask(() => this.show());
        }
    }

    /**
     * Moves the title sections a subtree declares onto the dialog's own title bar.
     *
     * What a dialog is made of is decided here, in the base, rather than in one of the
     * controllers built on it: every dialog has a title bar and a footer bar, so every dialog
     * has to be able to take the sections an author wrote for them. A subclass that assembles
     * its dialog from somewhere else - a page it fetched, say - passes that root in instead of
     * repeating the rule.
     *
     * @param {HTMLElement} root - The element whose sections are lifted.
     * @returns {number} How many sections were found, so a caller can fall back to a title of
     * its own when the subtree declared none.
     */
    liftTitle(root) {
        return this._lift(root, ".wx-modal-header", "header", this._titleHeading);
    }

    /**
     * Takes a part the dialog was authored with - its icon or its badge - out of its header
     * section.
     *
     * Such a part stands beside the heading instead of inside it: a remote dialog rewrites the
     * heading with the title of what it loads, and icon and badge belong to the dialog, not to
     * the page shown in it. A part of a dialog nested inside this one is left to that dialog.
     *
     * @param {HTMLElement} root - The element whose part is taken.
     * @param {string} className - The class the part is marked with.
     * @returns {HTMLElement|null} The part, or null when the dialog has none.
     */
    _liftHeaderPart(root, className) {
        const owner = root.closest(webexpress.webui.ModalCtrl.DIALOG_SELECTOR);
        const part = [...root.querySelectorAll(".wx-modal-header > ." + className)]
            .find(element => element.closest(webexpress.webui.ModalCtrl.DIALOG_SELECTOR) === owner);

        return part ? this._detachElement(part) : null;
    }

    /**
     * Moves the footer sections a subtree declares onto the dialog's own footer bar.
     *
     * The footer is where a form puts what belongs beside its buttons - a save state, a hint, a
     * validation summary - so it is lifted onto the bar those buttons end up on rather than
     * dropped into the body, where it would comment on a decision taken somewhere else.
     *
     * @param {HTMLElement} root - The element whose sections are lifted.
     * @returns {number} How many sections were found.
     */
    liftFooter(root) {
        return this._lift(root, ".wx-modal-footer", "footer", this._footerDiv);
    }

    /**
     * Moves the sections of one bar out of a subtree and onto that bar.
     *
     * A section is recognised either by the class a control authored it with or by the element
     * an author wrote by hand. The class is looked up anywhere below the root, which is how the
     * dialog controls have always emitted it; the element only among the root's own children,
     * because a &lt;footer&gt; deeper down belongs to the content and is not the dialog's.
     *
     * A section that belongs to a dialog nested inside the root is left where it is. A form can
     * carry a whole dialog of its own - the document editor is one - and taking its title bar
     * away to build this one would dismantle it.
     *
     * @param {HTMLElement} root - The element whose sections are lifted.
     * @param {string} className - The class a control marks the section with.
     * @param {string} tagName - The element an author writes the section as.
     * @param {HTMLElement} bar - The bar the sections are moved onto.
     * @returns {number} How many sections were moved.
     */
    _lift(root, className, tagName, bar) {
        if (!root) {
            return 0;
        }

        const owner = root.closest(webexpress.webui.ModalCtrl.DIALOG_SELECTOR);
        const sections = [
            ...root.querySelectorAll(className),
            ...root.querySelectorAll(":scope > " + tagName)
        ].filter(section => section.closest(webexpress.webui.ModalCtrl.DIALOG_SELECTOR) === owner);

        for (const section of sections) {
            bar.appendChild(this._detachElement(section));
        }

        return sections.length;
    }

    /**
     * Toggles the modal fullscreen state.
     */
    toggleFullscreen() {
        // determine mode and toggle accordingly
        if (this._fullscreenMode === "native") {
            // call controller to request/exit native fullscreen
            if (typeof webexpress.webui.Controller !== "undefined" && webexpress.webui.Controller && typeof webexpress.webui.Controller.toggleNativeFullscreen === "function") {
                webexpress.webui.Controller.toggleNativeFullscreen(this._element);
            } else {
                // fallback to css if controller not available
                this._element.classList.toggle("modal-fullscreen");
            }
            return;
        }

        // default: css/light fullscreen toggle
        const isFullscreen = this._element.classList.toggle("modal-fullscreen");
        const icon = this._fullscreenButton ? this._fullscreenButton.querySelector("i") : null;

        if (isFullscreen) {
            if (icon) {
                icon.className = this._iconClass("compress");
            }
            this._fullscreenButton.setAttribute("aria-pressed", "true");
            this._element.classList.remove("modal-sm", "modal-md", "modal-lg", "modal-xl");
        } else {
            if (icon) {
                icon.className = this._iconClass("expand");
            }
            this._fullscreenButton.setAttribute("aria-pressed", "false");
            if (this._size) {
                this._element.classList.add(this._size);
            }
        }
    }

    /**
     * Updates the modal content with fetched data from the URI.
     */
    update() {

        // remove all known size classes except fullscreen if it was toggled manually
        this._element.classList.remove("modal-sm", "modal-md", "modal-lg", "modal-xl", "modal-fullscreen");

        // reset icon state
        const icon = this._fullscreenButton.querySelector("i");
        if (icon) {
            icon.className = this._iconClass("expand");
        }
        this._fullscreenButton.setAttribute("aria-pressed", "false");

        if (this._size) {
            // apply modal size class
            this._element.classList.add(this._size);
        }
    }

    /**
     * Enters the browser top layer so focus and background inertness follow the dialog.
     * Ensures the modal is properly initialized before showing it.
     */
    show() {
        // ensure modal content is refreshed
        this.update();

        if (this._element.open) {
            return;
        }
        this._opener = document.activeElement;
        this._element.showModal();
        const given = document.activeElement;

        // trigger event for showing the modal
        this._dispatch(webexpress.webui.Event.MODAL_SHOW_EVENT, {});

        // a dialog that chose the start itself, by attribute or while it was shown, keeps it
        const active = document.activeElement;
        const chosen = active && this._element.contains(active) && (active !== given || active.hasAttribute("autofocus"));
        this._entry.begin(!chosen);
    }

    /**
     * Names where the reader starts in a dialog that asks for nothing: at the button that
     * leaves it without consequences, and at the dialog itself when it has none.
     * @returns {HTMLElement|null} The element, or null while the button is locked.
     */
    _focusFallback() {
        const buttons = [this._cancelButton, ...this._element.querySelectorAll("[data-wx-dismiss='modal']")];
        const button = buttons.find((candidate) => this._element.contains(candidate)
            && webexpress.webui.FocusEntry._isVisible(candidate));
        if (button) {
            // a form locks its buttons while it loads
            return button.disabled ? null : button;
        }
        if (!this._element.hasAttribute("tabindex")) {
            this._element.setAttribute("tabindex", "-1");
        }
        return this._element;
    }

    /**
     * Returns the focus to the menu a dialog was opened from. The browser returns it to the
     * entry itself, which is hidden by then, and the focus ends up on the page.
     */
    _focusInvoker() {
        const opener = this._opener;
        this._opener = null;

        // the event may come before the browser has taken the focus out of the closed dialog
        const active = document.activeElement;
        if (!active || active === document.body || this._element.contains(active)) {
            webexpress.webui.NativeMenu.invokerOf(opener)?.focus({ preventScroll: true });
        }
    }

    /**
     * Stops looking after the focus of a dialog that is removed while it is open.
     */
    destroy() {
        this._entry.end();
        super.destroy();
    }

    /**
     * Releases the browser top layer and restores focus to the invoking control.
     * If an instance exists, it triggers the hide action.
     */
    hide() {
        if (this._element.open) {
            this._element.close();
        }
    }

    /**
     * Gets the icon the opener of the current opening lent the dialog, or null.
     * @returns {HTMLElement|null} The icon element.
     */
    get openerIcon() {
        return this._openerIcon?.firstElementChild ?? null;
    }

    /**
     * Shows the icon of the button or menu entry that opens the dialog in front of its title.
     *
     * A dialog shared by many openers - the form dialog every add, edit and delete of a page
     * loads its form into - cannot be authored with one icon that fits them all, while each
     * opener shows the icon of its own action. The icon is lent for one opening: the next
     * opener replaces it, and closing removes it. A dialog authored with an icon keeps its own.
     *
     * @param {HTMLElement|null} value - The icon element, or null to remove a lent icon.
     */
    set openerIcon(value) {
        this._openerIcon?.remove();
        this._openerIcon = null;

        if (!value || this._icon) {
            return;
        }

        const span = document.createElement("span");
        span.className = "wx-modal-icon";
        span.setAttribute("aria-hidden", "true");
        span.appendChild(value);
        this._headerDiv.prepend(span);
        this._openerIcon = span;
    }

    /**
     * Gets the size of the modal.
     * @returns {string} The size.
     */
    get size() {
        return this._size;
    }

    /**
     * Sets the size of the modal.
     * @param {string} value The size.
     */
    set size(value) {
        this._size = value;
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-webui-modal", webexpress.webui.ModalCtrl);