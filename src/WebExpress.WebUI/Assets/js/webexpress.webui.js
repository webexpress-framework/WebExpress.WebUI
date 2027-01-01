var webexpress = webexpress || {}
webexpress.webui = webexpress.webui || {}

/**
 * Namespace webexpress.webui
 * The Controller class monitors changes in the DOM and creates instances
 * of registered classes for new DOM elements. These instances are managed
 * in a map and are removed from the map when the corresponding DOM
 * elements are removed.
 */
webexpress.webui.Controller = new class {
    /**
     * Creates a new instance of the class.
     */
    constructor() {
        this.instanceMap = new Map();
        this.classRegistry = new Map();
        this._wxRegisteredElements = new WeakSet(); // prevent duplicate bindings
        this._inoperable = new WeakMap(); // the disabled state the tab stop of an action follows
        this.observer = new MutationObserver(this.handleMutations.bind(this));

        // while the parser builds the page, an element is reported as soon as its start tag
        // is read, before its children exist; a control created then reads half its content
        // (a tab control misses the templates further down), so the parsed page is
        // instantiated once, when it is complete. a deferred script already finds the page
        // parsed ("interactive"), but the scripts after it - which register the classes -
        // have not run yet; DOMContentLoaded still follows all of them, so it waits as well
        this._parsing = document.readyState === "loading" || document.currentScript?.defer === true;
        if (this._parsing) {
            document.addEventListener("DOMContentLoaded", () => {
                this._parsing = false;
                try {
                    this.createInstances(document.documentElement);
                } finally {
                    this._reveal();
                }
            }, { once: true });
        } else {
            this._reveal();
        }

        // observe attribute changes
        this.observer.observe(document, {
            childList: true,
            subtree: true,
            attributes: true,
            attributeFilter: [
                "data-wx-primary-action",
                "data-wx-secondary-action",
                "data-wx-dismiss",
                "data-wx-bind",
                "data-wx-bind-icon-light",
                "data-wx-bind-icon-dark",
                "data-wx-bind-text-light",
                "data-wx-bind-text-dark"
            ]
        });

        this.overrideCreateElement();
        this.initModalHandler();

        // re-added native fullscreen listeners
        document.addEventListener("fullscreenchange", () => {
            this._onFullscreenChange();
        });
        document.addEventListener("webkitfullscreenchange", () => {
            this._onFullscreenChange();
        });
        document.addEventListener("mozfullscreenchange", () => {
            this._onFullscreenChange();
        });
        document.addEventListener("MSFullscreenChange", () => {
            this._onFullscreenChange();
        });
    }

    /**
     * Shows the page, which the server renders hidden until its controls are built from it.
     */
    _reveal() {
        document.documentElement.removeAttribute("data-wx-pending");
    }

    /**
     * Initializes modal handling using custom attributes.
     */
    initModalHandler() {
        // wait for domcontentloaded event to ensure dom is ready
        document.addEventListener("DOMContentLoaded", () => {
            const filterPrimaryElements = document.querySelectorAll("[data-wx-primary-action='filter']");
            const filterPrimaryDefs = Array.from(filterPrimaryElements).filter(el => !el.closest("[data-wx-quickbar-scope]")).map(el => this._quickfilterDefinition(el, "wxPrimary"));
            if (filterPrimaryDefs.length > 0) {
                webexpress.webui.FilterRegistry.registerFilters(filterPrimaryDefs);
            }
            const filterSecondaryElements = document.querySelectorAll("[data-wx-secondary-action='filter']");
            const filterSecondaryDefs = Array.from(filterSecondaryElements).filter(el => !el.closest("[data-wx-quickbar-scope]")).map(el => this._quickfilterDefinition(el, "wxSecondary"));
            if (filterSecondaryDefs.length > 0) {
                webexpress.webui.FilterRegistry.registerFilters(filterSecondaryDefs);
            }
            webexpress.webui.FilterRegistry.init();
            // register both toggle and dismiss elements initially
            document.querySelectorAll("[data-wx-primary-action], [data-wx-secondary-action], [data-wx-dismiss], [data-wx-bind]").forEach((el) => {
                this._registerWxEvents(el);
            });
        });
    }

    /**
     * Registers wx-* click handlers for a single element.
     * This method is invoked during the initial DOM setup as well as for
     * dynamically added elements detected by the MutationObserver.
     * @param {HTMLElement} element - The element for which wx-* event handlers should be registered.
     */
    _registerWxEvents(element) {
        if (this._wxRegisteredElements.has(element)) {
            return; // already bound
        }

        // a template is inert; its data-wx-* attributes belong to the control that
        // instantiates it (the tab control binds its items with them), not to a WebUI bind
        if (element.tagName && element.tagName.toUpperCase() === "TEMPLATE") {
            return;
        }

        let bound = false;

        // primary actions – delegate to the Actions registry
        const primaryAction = element.getAttribute("data-wx-primary-action");
        if (primaryAction) {
            const actionDef = webexpress.webui.Actions.get(primaryAction);
            if (actionDef) {
                element.addEventListener("click", (e) => {
                    // a button or a link inside the element - in a table row, a card - owns
                    // its click, whether it came from the pointer or from enter on it. an
                    // anchor without an address leads nowhere and owns no click: the sidebar
                    // builds the label of an entry as one, and the click on it belongs to the
                    // action of the entry
                    const control = e.target && e.target.closest ? e.target.closest("a[href], button, input, select, textarea, [role='button']") : null;
                    if (control && control !== element && element.contains(control)) {
                        return;
                    }
                    // an anchor or a card knows no disabled state of its own, and a screen reader
                    // presses it without regard to the style that keeps the pointer away
                    if (this._isInoperable(element)) {
                        e.preventDefault();
                        return;
                    }
                    actionDef.execute(element, "primary", this, e);
                    // a link to "#" carries the action and leads nowhere itself: followed, it
                    // resolves against the <base> of the page and leaves the page behind the
                    // dialog that just opened
                    if (element.getAttribute("href") === "#") {
                        e.preventDefault();
                    }
                });
                if (typeof actionDef.init === "function") {
                    actionDef.init(element, "primary", this);
                }
                this._makeOperable(element);
                bound = true;
            }
        }

        // secondary actions – delegate to the Actions registry
        const secondaryAction = element.getAttribute("data-wx-secondary-action");
        if (secondaryAction) {
            const actionDef = webexpress.webui.Actions.get(secondaryAction);
            if (actionDef) {
                element.addEventListener("dblclick", (e) => {
                    actionDef.execute(element, "secondary", this, e);
                });
                if (typeof actionDef.init === "function") {
                    actionDef.init(element, "secondary", this);
                }
                bound = true;
            }
        }

        // dismiss actions
        // css fullscreen dismiss support
        if (element.matches("[data-wx-dismiss='fullscreen']")) {
            element.addEventListener("click", (e) => {
                e.preventDefault();
                e.stopPropagation();

                const targetSelector = element.getAttribute("data-wx-target");
                let targetEl = targetSelector ? document.querySelector(targetSelector) : document.querySelector(".wx-fullscreen-active");

                // fallback to closest full screen element
                if (!targetEl) {
                    targetEl = element.closest(".wx-fullscreen-active");
                }

                if (targetEl && this._isCssFullscreenElement(targetEl)) {
                    this.toggleFullscreen(targetEl);
                }
            });
            bound = true;
        }

        // native fullscreen dismiss support
        if (element.matches("[data-wx-dismiss='native-fullscreen']")) {
            element.addEventListener("click", (e) => {
                e.preventDefault();
                e.stopPropagation();
                this._exitNativeFullscreen();
            });
            bound = true;
        }

        // bind
        const bindAttr = element.getAttribute("data-wx-bind");
        if (bindAttr) {
            const binds = bindAttr.split(",").map((b) => {
                return b.trim();
            }).filter((b) => {
                return b.length > 0;
            });

            binds.forEach((bindName) => {
                const bindDef = webexpress.webui.Binds.get(bindName);
                if (bindDef) {
                    bindDef.bind(element, this);
                } else {
                    console.warn(`Bind "${bindName}" is not registered.`);
                }
            });

            bound = true;
        }

        if (bound) {
            this._wxRegisteredElements.add(element);
        }
    }

    /**
     * Opens an action to the keyboard. The browser gives a tab stop and an activation key to
     * buttons and to links with an address; an anchor that only carries an action and a card
     * have neither, so the action would answer the pointer alone. An element with controls of
     * its own is operated through them.
     * @param {HTMLElement} element - The element carrying the primary action.
     */
    _makeOperable(element) {
        const bare = element.tagName === "A" && !element.hasAttribute("href");
        if ((!bare && !element.classList.contains("wx-tile-card")) || element.hasAttribute("tabindex")
            || element.querySelector("a[href], button, input, select, textarea, [tabindex]")) {
            return;
        }

        const role = element.getAttribute("role");
        if (!role || role === "group") {
            element.setAttribute("role", element.closest("[role='menu']") ? "menuitem" : "button");
        }
        this._syncTabStop(element);
        this._operableObserver ??= new MutationObserver((records) => {
            records.forEach((record) => this._syncTabStop(record.target));
        });
        this._operableObserver.observe(element, { attributes: true, attributeFilter: ["class", "aria-disabled"] });
        element.addEventListener("keydown", (event) => {
            if (event.target !== element || event.defaultPrevented || (event.key !== "Enter" && event.key !== " ")
                || event.ctrlKey || event.altKey || event.metaKey) {
                return;
            }
            // the space bar would scroll the page
            event.preventDefault();
            // the state is the one of this moment, not the one the element was registered in
            if (!event.repeat && !this._isInoperable(element)) {
                element.click();
            }
        });
    }

    /**
     * Tells whether an element is marked as disabled.
     * @param {HTMLElement} element - The element carrying the action.
     * @returns {boolean} True when it must not act.
     */
    _isInoperable(element) {
        return element.classList.contains("disabled") || element.getAttribute("aria-disabled") === "true";
    }

    /**
     * Takes a disabled element out of the tab order and brings it back once it is enabled. A
     * tab stop somebody else has set meanwhile (a group with one stop) stays as long as the
     * state does.
     * @param {HTMLElement} element - An element _makeOperable opened to the keyboard.
     */
    _syncTabStop(element) {
        const inoperable = this._isInoperable(element);
        if (this._inoperable.get(element) !== inoperable) {
            this._inoperable.set(element, inoperable);
            element.setAttribute("tabindex", inoperable ? "-1" : "0");
        }
    }

    /**
     * Handler for DOM mutations.
     * @param {MutationRecord[]} mutationsList - List of MutationRecords representing the changes in the DOM.
     */
    handleMutations(mutationsList) {
        for (const mutation of mutationsList) {
            if (mutation.type === "attributes" && mutation.target instanceof HTMLElement) {
                // quickfilter
                if (mutation.target.dataset.wxPrimaryAction === "filter") {
                    this._registerQuickfilterElement(mutation.target);
                }
                this._registerWxEvents(mutation.target);
                continue;
            }
            // handle added nodes
            for (const node of mutation.addedNodes) {
                if (node.nodeType === Node.ELEMENT_NODE) {
                    // a record describes the dom as it was, not as it is: while the
                    // page is parsed, the batch still carries the insertion of an
                    // element that a control has since detached to hold on to (the
                    // smart edit takes its editor out of the host it was parsed
                    // into). clearing the mark on that stale record would strip the
                    // protection from an element a control still owns, and the next
                    // batch would destroy it. only a node that is connected now was
                    // really re-attached.
                    if (node.isConnected) {
                        delete node._wxDetached;
                    }
                    // the quickfilters of the parsed page are registered on DOMContentLoaded as well
                    if (this._parsing) {
                        continue;
                    }
                    this.createInstances(node);
                    // quickfilter
                    node.querySelectorAll?.("[data-wx-primary-action='filter']").forEach(el => {
                        this._registerQuickfilterElement(el);
                    });
                }
            }
            // handle removed nodes - destroy instances deterministically
            for (const node of mutation.removedNodes) {
                if (node.nodeType === Node.ELEMENT_NODE) {
                    this.removeInstances(node);
                }
            }
        }
    }

    /**
     * Creates instances for new DOM elements.
     * @param {Element} element - The DOM element for which instances should be created.
     */
    createInstances(element) {
        // initialize children first (depth-first)
        Array.from(element.children).forEach((child) => {
            try {
                this.createInstances(child);
            } catch (error) {
                console.error("Error creating instances for child element", child, error);
            }
        });

        // register wx events for dynamically added elements
        this._registerWxEvents(element);

        // initialize the element itself if it matches a registered selector
        for (const [selector, ClassConstructor] of this.classRegistry.entries()) {
            if (element.classList.contains(selector)) {
                element.classList.remove(selector);
                try {
                    const instance = new ClassConstructor(element);
                    this.instanceMap.set(element, instance);
                    webexpress.webui.Field.adopt(instance);
                } catch (error) {
                    console.error(`Failed to create instance for selector "${selector}"`, error);
                }
            }
        }
    }

    /**
     * Creates an instance from a registered classType string and a DOM element.
     * @param {string} classType - The registered class name (selector).
     * @param {HTMLElement} element - The DOM element to bind the instance to.
     * @returns {Object|null} - The created instance or null if not found.
     */
    createInstanceByClassType(classType, element) {
        const ClassConstructor = this.classRegistry.get(classType);
        if (ClassConstructor) {
            try {
                const instance = new ClassConstructor(element);
                this.instanceMap.set(element, instance);
                webexpress.webui.Field.adopt(instance);
                return instance;
            } catch (error) {
                console.error(`Failed to instantiate class "${classType}"`, error);
            }
        } else {
            console.warn(`Class "${classType}" is not registered.`);
        }
        return null;
    }

    /**
     * Removes instances for removed DOM elements. The instance of the element
     * and of every descendant is destroyed and dropped from the instance map,
     * which gives every subscription, timer and in-flight request a
     * deterministic teardown. An element that is still connected at the time
     * the mutation batch is processed was moved rather than removed, for
     * example through a temporary detach, and is left untouched. The same
     * applies to an intentionally detached element nested in the removed
     * subtree: a control that parks such an element inside a container it later
     * clears (the smart edit puts its editor into a form and empties the host
     * again when the edit ends) still holds it and will re-attach it.
     * @param {Element} element - The DOM element whose instances should be removed.
     */
    removeInstances(element) {
        if (element.isConnected || element._wxDetached) {
            return;
        }

        const destroyInstance = (el) => {
            // run cleanups that binds registered on the element
            if (Array.isArray(el._wxCleanup)) {
                for (const cleanup of el._wxCleanup) {
                    try {
                        cleanup();
                    } catch (error) {
                        console.error("Error running element cleanup", el, error);
                    }
                }
                delete el._wxCleanup;
            }

            const instance = this.instanceMap.get(el);
            if (instance) {
                try {
                    instance.destroy?.();
                } catch (error) {
                    console.error("Error destroying instance", el, error);
                }
                this.instanceMap.delete(el);
            }
        };

        // walked by hand rather than through querySelectorAll, because a
        // detached branch has to be skipped as a whole: its content belongs to
        // the control that holds it, not to the subtree being torn down
        const destroySubtree = (el) => {
            if (el._wxDetached) {
                return;
            }
            destroyInstance(el);
            Array.from(el.children).forEach(destroySubtree);
        };

        destroyInstance(element);
        Array.from(element.children).forEach(destroySubtree);
    }

    /**
     * Registers a class with a selector.
     * @param {string} selector - The CSS selector to identify the DOM elements.
     * @param {Function} ClassConstructor - The constructor of the class to be created for the DOM elements.
     */
    registerClass(selector, ClassConstructor) {
        this.classRegistry.set(selector, ClassConstructor);
    }

    /**
     * Overrides document.createElement to track newly created elements.
     */
    overrideCreateElement() {
        const originalCreateElement = document.createElement.bind(document);
        document.createElement = (tagName, options) => {
            const element = originalCreateElement(tagName, options);
            this.createInstances(element);
            return element;
        };
    }

    /**
     * Retrieves an instance based on a CSS selector (ID or class).
     * @param {string} selector - The CSS selector for the DOM element.
     * @param {Function} [ClassConstructor] - (Optional) The constructor of the expected class instance.
     * @returns {Object|null} - The instance associated with the element, or null if not found.
     */
    getInstance(selector, ClassConstructor) {
        const element = document.querySelector(selector);
        if (element && this.instanceMap.has(element)) {
            const instance = this.instanceMap.get(element);
            if (ClassConstructor) {
                return instance instanceof ClassConstructor ? instance : null;
            }
            return instance;
        }
        return null;
    }

    /**
     * Retrieves an instance based on a DOM element.
     * @param {HTMLElement} element - The DOM element.
     * @param {Function} [ClassConstructor] - (Optional) The constructor of the expected class instance.
     * @returns {Object|null} - The instance associated with the element, or null.
     */
    getInstanceByElement(element, ClassConstructor) {
        if (element._wx_controller) {
            return element._wx_controller;
        }

        if (this.instanceMap.has(element)) {
            const instance = this.instanceMap.get(element);
            if (ClassConstructor) {
                return instance instanceof ClassConstructor ? instance : null;
            }
            return instance;
        }
        return null;
    }

    /**
     * Retrieves the closest instance by traversing up the DOM tree from the given element.
     * @param {HTMLElement} element - The starting DOM element.
     * @param {Function} [ClassConstructor] - (Optional) The constructor of the expected class instance.
     * @returns {Object|null} - The closest instance found, or null if none exists.
     */
    getClosestInstance(element, ClassConstructor) {
        let current = element;
        while (current) {
            const instance = this.getInstanceByElement(current, ClassConstructor);
            if (instance) {
                return instance;
            }
            current = current.parentElement;
        }
        return null;
    }

    /**
     * Toggles "light" fullscreen state (CSS based) for the provided element.
     * @param {HTMLElement} el - target element to toggle fullscreen for
     */
    toggleFullscreen(el) {
        if (!el) {
            return;
        }

        const isFullscreen = el.classList.toggle("wx-fullscreen-active");

        if (isFullscreen) {
            document.body.style.overflow = "hidden";
        } else {
            const anyFullscreen = document.querySelector(".wx-fullscreen-active");
            if (!anyFullscreen) {
                document.body.style.overflow = "";
            }
        }

        this._onFullscreenChange(el);
    }

    /**
     * Toggles "native" browser fullscreen for the provided element.
     * @param {HTMLElement} el - target element
     */
    toggleNativeFullscreen(el) {
        if (!el) {
            return;
        }
        if (this._isNativeFullscreenElement(el)) {
            this._exitNativeFullscreen();
        } else {
            this._enterNativeFullscreen(el);
        }
    }

    /**
     * Returns whether the provided element is currently in "light" (CSS) fullscreen.
     * @param {HTMLElement} el - element to test
     * @returns {boolean} true when element is fullscreen
     */
    _isCssFullscreenElement(el) {
        return el.classList.contains("wx-fullscreen-active");
    }

    /**
     * Returns whether the provided element is currently the native fullscreen element.
     * @param {HTMLElement} el - element to test
     * @returns {boolean} true when element is native fullscreen
     */
    _isNativeFullscreenElement(el) {
        const fs = document.fullscreenElement || document.webkitFullscreenElement || document.mozFullScreenElement || document.msFullscreenElement || null;
        return fs === el;
    }

    /**
     * Requests native fullscreen for an element with vendor fallbacks.
     * @param {HTMLElement} el - target element
     */
    _enterNativeFullscreen(el) {
        if (el.requestFullscreen) {
            el.requestFullscreen().catch(() => { /* ignore user-denied errors */ });
        } else if (el.webkitRequestFullscreen) {
            el.webkitRequestFullscreen();
        } else if (el.mozRequestFullScreen) {
            el.mozRequestFullScreen();
        } else if (el.msRequestFullscreen) {
            el.msRequestFullscreen();
        }
    }

    /**
     * Exits native fullscreen (document-level) with vendor fallbacks.
     */
    _exitNativeFullscreen() {
        if (document.exitFullscreen) {
            document.exitFullscreen().catch(() => { /* ignore */ });
        } else if (document.webkitExitFullscreen) {
            document.webkitExitFullscreen();
        } else if (document.mozCancelFullScreen) {
            document.mozCancelFullScreen();
        } else if (document.msExitFullscreen) {
            document.msExitFullscreen();
        }
    }

    /**
     * Handler for global fullscreen change event.
     * @param {HTMLElement} [changedEl] - The element that changed state (for CSS fullscreen)
     */
    _onFullscreenChange(changedEl) {
        const nativeFsEl = document.fullscreenElement || document.webkitFullscreenElement || document.mozFullScreenElement || document.msFullscreenElement || null;

        document.querySelectorAll("[data-wx-primary-action='fullscreen']").forEach((btn) => {
            const targetSelector = btn.getAttribute("data-wx-primary-target") || null;
            const target = targetSelector ? document.querySelector(targetSelector) : document.documentElement;

            const active = target && this._isCssFullscreenElement(target);
            this._updateButtonState(btn, active);
        });

        document.querySelectorAll("[data-wx-primary-action='native-fullscreen']").forEach((btn) => {
            const targetSelector = btn.getAttribute("data-wx-primary-target") || null;
            const target = targetSelector ? document.querySelector(targetSelector) : document.documentElement;

            const active = target && (nativeFsEl === target);
            this._updateButtonState(btn, active);
        });

        document.dispatchEvent(new CustomEvent(webexpress.webui.Event.SIZE_CHANGE_EVENT, {
            detail: {
                sender: document,
                fullscreenElement: nativeFsEl || changedEl
            },
            bubbles: true,
            composed: true
        }));
    }

    /**
     * Helper to update button visual state (aria, data attr, icons).
     * @param {HTMLElement} btn - The button element
     * @param {boolean} active - Whether the state is active
     */
    _updateButtonState(btn, active) {
        btn.setAttribute("aria-pressed", active ? "true" : "false");

        if (active) {
            btn.setAttribute("data-wx-fullscreen-active", "true");
            const icon = btn.querySelector("i");
            if (icon) {
                if (icon.classList.contains("fa-expand")) {
                    icon.classList.replace("fa-expand", "fa-compress");
                    btn.title = webexpress.webui.I18N.translate("webexpress.webui:fullscreen.exit");
                }
            }
        } else {
            btn.removeAttribute("data-wx-fullscreen-active");
            const icon = btn.querySelector("i");
            if (icon) {
                if (icon.classList.contains("fa-compress")) {
                    icon.classList.replace("fa-compress", "fa-expand");
                    btn.title = webexpress.webui.I18N.translate("webexpress.webui:fullscreen.toggle");
                }
            }
        }
    }

    /**
     * Reads the definition of a quickfilter from the data attributes of the element that
     * triggers it: id, name, group, exclusive, reset and the condition (field and value) a
     * control holding its rows itself evaluates. The registration on page load and the one
     * of an element inserted later read it alike, so a filter means the same either way.
     * @param {HTMLElement} el - The quickfilter UI element.
     * @param {string} prefix - The dataset prefix of the action: "wxPrimary" or "wxSecondary".
     * @returns {Object} The filter definition.
     */
    _quickfilterDefinition(el, prefix) {
        const data = el.dataset;
        return {
            id: el.id,
            name: el.textContent.trim(),
            group: data[`${prefix}Group`] || null,
            exclusive: data[`${prefix}Exclusive`] === "true",
            reset: data[`${prefix}Reset`] === "true",
            field: data[`${prefix}Field`] || null,
            value: data[`${prefix}Value`] ?? null
        };
    }

    /**
     * Registers a quickfilter definition in the global FilterRegistry based on the given element.
     * This function is used in mutation observers to automatically register new quickfilter UI elements.
     * @param {HTMLElement} el - The quickfilter UI element (e.g., button or any filter-triggering element).
     */
    _registerQuickfilterElement(el) {
        // rendered scoped chips already have a definition under their logical id
        if (el.dataset.wxFilterId) {
            return;
        }
        // register the definition in the global FilterRegistry
        webexpress.webui.FilterRegistry.forElement(el).registerFilters([this._quickfilterDefinition(el, "wxPrimary")]);
    }
};

/**
 * Keeps optional UI preferences on the client without making controls depend
 * on storage access, which browsers may deny or exhaust independently of the UI.
 */
webexpress.webui.LocalStorage = class {
    /**
     * Returns a preference when storage is available, otherwise the default.
     * @param {string|null} key - A stable preference key, or null to disable persistence.
     * @returns {string|null} The stored value, or null.
     */
    static getItem(key) {
        if (!key) return null;
        try {
            return localStorage.getItem(key);
        } catch {
            return null;
        }
    }

    /**
     * Remembers a preference without interrupting an interaction when storage is unavailable.
     * @param {string|null} key - A stable preference key, or null to disable persistence.
     * @param {string} value - The preference to retain across visits.
     * @returns {boolean} Whether the value was stored, so callers whose earlier value must not
     * outlive a failed write can remove it.
     */
    static setItem(key, value) {
        if (!key) return false;
        try {
            localStorage.setItem(key, value);
            return true;
        } catch {
            // storage is optional; the control still keeps its current state
            return false;
        }
    }

    /**
     * Forgets a value once it no longer applies, without interrupting an interaction
     * when storage is unavailable.
     * @param {string|null} key - A stable preference key.
     */
    static removeItem(key) {
        if (!key) return;
        try {
            localStorage.removeItem(key);
        } catch {
            // storage is optional; a value that cannot be removed is ignored when read
        }
    }

    /**
     * Treats damaged JSON as a missing preference so controls can use their defaults.
     * @param {string|null} key - A stable preference key.
     * @returns {*} The stored JSON value, or null.
     */
    static getJson(key) {
        try {
            return JSON.parse(this.getItem(key));
        } catch {
            return null;
        }
    }

    /**
     * Retains structured UI state as JSON for subsequent visits.
     * @param {string|null} key - A stable preference key.
     * @param {*} value - JSON-serializable UI state.
     * @returns {boolean} Whether the value was stored.
     */
    static setJson(key, value) {
        return this.setItem(key, JSON.stringify(value));
    }
};

/**
 * Central registry for managing client-side quick filters.
 * Handles state, enforces group exclusivity, persists to localStorage, and notifies observers.
 */
webexpress.webui.FilterRegistry = new class FilterRegistry {
    /** @type {Map<string, FilterRegistry>} The registries shared by controls in each scope. */
    _scopes = new Map();

    /**
     * Resolves the registry used by a filter bar, action, or bound control.
     * @param {HTMLElement} element The element carrying or inheriting a filter scope.
     * @returns {FilterRegistry} The named registry or the default document registry.
     */
    forElement(element) {
        const scope = element.closest("[data-wx-quickbar-scope]")?.dataset.wxQuickbarScope || "";
        if (!scope) {
            return this;
        }
        if (!this._scopes.has(scope)) {
            this._scopes.set(scope, new FilterRegistry(scope));
        }
        return this._scopes.get(scope);
    }

    /**
     * Creates a registry with an independent persistence key.
     * @param {string} [scope=""] The scope associated with this registry.
     */
    constructor(scope = "") {
        this.scope = scope;
        this._knownFilters = new Map();
        this._activeFilters = new Set();
        this._storageKey = scope ? `wx_quickfilters:${scope}` : "wx_quickfilters";
        this._saveTimer = null;
        this._debounceTime = 300;
    }

    /**
     * Registers an array of available filters in the system.
     * @param {Array} filters - array of filter definition objects.
     */
    registerFilters(filters) {
        if (Array.isArray(filters)) {
            for (let i = 0; i < filters.length; i++) {
                const f = filters[i];
                if (f && f.id) {
                    this._knownFilters.set(f.id, this._normalize(f));
                }
            }
        }
    }

    /**
     * Adds or replaces a single filter definition and announces the change, so
     * every bound control shows a new or changed filter at once instead of on
     * the next reload. Unlike registerFilters this is meant for the rare
     * definition change, not for the bulk registration that runs on each render.
     * @param {Object} filter - the filter definition.
     * @param {string} [origin] - the id of the control that caused the change.
     */
    defineFilter(filter, origin) {
        if (!filter || !filter.id) {
            return;
        }

        this._knownFilters.set(filter.id, this._normalize(filter));
        this._notifyDefinitionListeners(filter.id, origin);
        this._notifyListeners();
    }

    /**
     * Removes a filter definition, deactivating it first so no control keeps
     * showing a chip for a filter that no longer exists.
     * @param {string} id - the id of the filter.
     * @param {string} [origin] - the id of the control that caused the change.
     */
    undefineFilter(id, origin) {
        if (!this._knownFilters.has(id)) {
            return;
        }

        this._activeFilters.delete(id);
        this._knownFilters.delete(id);
        this._updateResetStates();
        this._scheduleSave();
        this._notifyDefinitionListeners(id, origin);
        this._notifyListeners();
    }

    /**
     * Normalizes a filter definition. Beyond the fields the registry evaluates
     * itself it keeps the display properties and the opaque criteria, so a
     * control can rebuild a chip from the registry alone.
     * @param {Object} filter - the filter definition.
     * @returns {Object} the normalized definition.
     */
    _normalize(filter) {
        return {
            id: filter.id,
            name: filter.name || filter.id,
            group: filter.group || null,
            exclusive: filter.exclusive === true,
            reset: filter.reset === true,
            custom: filter.custom === true,
            criteria: filter.criteria ?? null,
            // the condition a control holding its items itself evaluates: the items whose
            // field carries the value; a filter without it is left to the server
            field: filter.field || null,
            value: filter.field && filter.value != null ? String(filter.value) : null,
            icon: filter.icon || null,
            color: filter.color || null,
            colorValue: filter.colorValue || null,
            badge: filter.badge != null ? String(filter.badge) : null,
            badgeColor: filter.badgeColor || null,
            badgeStyle: filter.badgeStyle || null
        };
    }

    /**
     * Initializes the state from localStorage and broadcasts it when the restore
     * changed the active filters. Every quick filter bar of a page calls this once
     * its filters are known, and each broadcast re-queries every bound table and
     * board; announcing a state nobody has to act on loaded each of them again
     * per bar.
     */
    init() {
        const savedData = this._readState();
        const before = Array.from(this._activeFilters).sort().join("\n");
        let changed = false;

        if (savedData.length) {
            const parsedIds = savedData;
            for (let i = 0; i < parsedIds.length; i++) {
                const id = parsedIds[i].trim();
                // validate against known filters to prevent manipulation
                if (this._knownFilters.has(id)) {
                    const filter = this._knownFilters.get(id);
                    // do not add reset filters to active set
                    if (!filter.reset) {
                        this._activeFilters.add(id);
                        const el = (this.scope ? null : document.getElementById(id));
                        if (el) {
                            el.classList.add("active");
                        }
                    }
                } else {
                    changed = true;
                }
            }
        }

        // update reset visual states based on initially active filters
        this._updateResetStates();

        // if unknown filters were dropped, update localStorage immediately
        if (changed) {
            this._scheduleSave();
        }

        if (Array.from(this._activeFilters).sort().join("\n") !== before) {
            this._notifyListeners();
        }
    }

    /**
     * Activates a specific filter by its id and enforces group constraints.
     * @param {string} id - The unique identifier of the filter.
     */
    activate(id) {
        if (!this._knownFilters.has(id)) {
            return;
        }

        const filter = this._knownFilters.get(id);

        if (filter.reset) {
            // clear the group if it is a reset filter
            if (filter.group) {
                this.clearGroup(filter.group);
            }
            return;
        }

        // enforce exclusive group logic
        if (filter.group && filter.exclusive) {
            const activeArray = Array.from(this._activeFilters);
            for (let i = 0; i < activeArray.length; i++) {
                const activeId = activeArray[i];
                const activeConfig = this._knownFilters.get(activeId);

                if (activeConfig && activeConfig.group === filter.group && activeId !== id) {
                    this._activeFilters.delete(activeId);
                    const el = (this.scope ? null : document.getElementById(activeId));
                    if (el) {
                        el.classList.remove("active");
                    }
                }
            }
        }

        if (!this._activeFilters.has(id)) {
            this._activeFilters.add(id);
            this._updateResetStates();
            this._scheduleSave();
            this._notifyListeners();
            const el = (this.scope ? null : document.getElementById(id));
            if (el) {
                el.classList.add("active");
            }
        }
    }

    /**
     * Deactivates a specific filter by its id.
     * @param {string} id - The unique identifier of the filter.
     */
    deactivate(id) {
        if (this._activeFilters.has(id)) {
            this._activeFilters.delete(id);
            this._updateResetStates();
            this._scheduleSave();
            this._notifyListeners();
            const el = (this.scope ? null : document.getElementById(id));
            if (el) {
                el.classList.remove("active");
            }
        }
    }

    /**
     * Toggles the state of a specific filter.
     * @param {string} id - The unique identifier of the filter.
     */
    toggle(id) {
        const filter = this._knownFilters.get(id);
        if (filter && filter.reset) {
            if (filter.group) {
                this.clearGroup(filter.group);
            }
        } else if (this._activeFilters.has(id)) {
            this.deactivate(id);
        } else {
            this.activate(id);
        }
    }

    /**
     * Clears all filters within a specific group.
     * @param {string} group - The group name to clear.
     */
    clearGroup(group) {
        let changed = false;
        const activeArray = Array.from(this._activeFilters);
        for (let i = 0; i < activeArray.length; i++) {
            const activeId = activeArray[i];
            const activeConfig = this._knownFilters.get(activeId);

            if (activeConfig && activeConfig.group === group) {
                this._activeFilters.delete(activeId);
                const el = (this.scope ? null : document.getElementById(activeId));
                if (el) {
                    el.classList.remove("active");
                }
                changed = true;
            }
        }

        if (changed) {
            this._updateResetStates();
            this._scheduleSave();
            this._notifyListeners();
        }
    }

    /**
     * Clears all currently active filters.
     */
    clearAll() {
        if (this._activeFilters.size > 0) {
            const activeArray = Array.from(this._activeFilters);
            for (let i = 0; i < activeArray.length; i++) {
                const el = (this.scope ? null : document.getElementById(activeArray[i]));
                if (el) {
                    el.classList.remove("active");
                }
            }
            this._activeFilters.clear();
            this._updateResetStates();
            this._scheduleSave();
            this._notifyListeners();
        }
    }

    /**
     * Returns an array of all currently active filter ids.
     * @returns {Array} List of active filter identifiers.
     */
    getActiveFilters() {
        return Array.from(this._activeFilters);
    }

    /**
     * Returns the configuration details for a given filter id.
     * @param {string} id - the identifier of the filter.
     * @returns {Object|null} - the filter configuration.
     */
    getFilterConfig(id) {
        if (this._knownFilters.has(id)) {
            return this._knownFilters.get(id);
        }
        return null;
    }

    /**
     * Returns all registered filters, grouped or as a flat list.
     * @returns {Array} List of all known filter configurations.
     */
    getAllKnownFilters() {
        return Array.from(this._knownFilters.values());
    }

    /**
     * Builds the test a control holding its items itself narrows them with: an item passes
     * when, in every group of active filters, one of the group's filters names a field whose
     * value the item carries. Filters of one group are alternatives, groups narrow each
     * other; a filter without a field is left to the server and ignored here.
     * @param {Array<Object>} definitions - The active filter definitions.
     * @param {Function} valueOf - Reads the value of a field from an item: (item, field) => value.
     * @returns {Function|null} The test (item) => boolean, or null when nothing narrows.
     */
    predicate(definitions, valueOf) {
        const groups = new Map();

        for (const definition of definitions || []) {
            if (!definition || !definition.field || definition.value == null) {
                continue;
            }
            const key = definition.group || definition.id;
            if (!groups.has(key)) {
                groups.set(key, []);
            }
            groups.get(key).push(definition);
        }

        if (groups.size === 0) {
            return null;
        }

        const conditions = Array.from(groups.values());

        return (item) => conditions.every((group) => group.some((definition) => {
            const value = valueOf(item, definition.field);
            const values = Array.isArray(value) ? value : [value];
            return values.some((x) => x != null && String(x) === definition.value);
        }));
    }

    /**
     * Dispatches a custom event to notify components about state changes.
     */
    _notifyListeners() {
        const eventName = webexpress.webui.Event.CHANGE_FILTER_EVENT;
        const payload = {
            scope: this.scope,
            activeFilters: this.getActiveFilters()
        };

        const event = new CustomEvent(eventName, {
            detail: payload,
            bubbles: true
        });
        document.dispatchEvent(event);
    }

    /**
     * Announces that a filter definition was added, changed or removed. The
     * origin lets the control that performed the change ignore its own event,
     * because it has already updated itself and would otherwise reload.
     * @param {string} id - the id of the affected filter.
     * @param {string} [origin] - the id of the control that caused the change.
     */
    _notifyDefinitionListeners(id, origin) {
        const event = new CustomEvent(webexpress.webui.Event.CHANGE_FILTER_DEFINITION_EVENT, {
            detail: { id: id, origin: origin || null, scope: this.scope },
            bubbles: true
        });
        document.dispatchEvent(event);
    }

    /**
     * Debounces filter changes to avoid repeated synchronous storage writes.
     */
    _scheduleSave() {
        if (this._saveTimer) {
            clearTimeout(this._saveTimer);
        }
        this._saveTimer = setTimeout(() => {
            this._persistState();
        }, this._debounceTime);
    }

    /**
     * Remembers active filters across visits without sending them with HTTP requests.
     */
    _persistState() {
        webexpress.webui.LocalStorage.setJson(this._storageKey, Array.from(this._activeFilters));
    }

    /**
     * Ignores damaged preferences so filter initialization can use its defaults.
     * @returns {Array<string>} The remembered filter identifiers.
     */
    _readState() {
        const value = webexpress.webui.LocalStorage.getJson(this._storageKey);
        return Array.isArray(value) ? value.filter(id => typeof id === "string") : [];
    }

    /**
     * Updates the visual state of reset elements depending on their group's active filters.
     */
    _updateResetStates() {
        const groupHasActive = new Map();

        // determine which groups have active filters
        const activeArray = Array.from(this._activeFilters);
        for (let i = 0; i < activeArray.length; i++) {
            const activeId = activeArray[i];
            const activeConfig = this._knownFilters.get(activeId);
            if (activeConfig && activeConfig.group) {
                groupHasActive.set(activeConfig.group, true);
            }
        }

        // update the active state of reset elements
        const filters = Array.from(this._knownFilters.values());
        for (let i = 0; i < filters.length; i++) {
            const filter = filters[i];
            if (filter.reset && filter.group) {
                const el = (this.scope ? null : document.getElementById(filter.id));
                if (el) {
                    if (!groupHasActive.has(filter.group)) {
                        el.classList.add("active");
                    } else {
                        el.classList.remove("active");
                    }
                }
            }
        }
    }
};

/**
 * Central singleton that tracks the current color scheme (light or dark),
 * persists it to localStorage, applies it to the root element via
 * <c>data-wx-theme</c>, and notifies observers via
 * <c>webexpress.webui.Event.CHANGE_DARKMODE_EVENT</c>.
 */
webexpress.webui.DarkMode = new class {
    /**
     * Creates a new instance of the class.
     */
    constructor() {
        this._storageKey = "wx_darkmode";
        this._current = this._resolveInitialMode();

        // apply the resolved mode so localStorage wins over the server-rendered default
        this._apply(this._current);
    }

    /**
     * Gets the current color mode.
     * @returns {"light"|"dark"} The currently active mode.
     */
    get current() {
        return this._current;
    }

    /**
     * Sets the current color mode, updates the root element, persists the
     * preference and notifies observers. A no-op if the mode is unchanged.
     * @param {"light"|"dark"} mode - The mode to switch to.
     */
    set current(mode) {
        const normalized = mode === "dark" ? "dark" : "light";
        if (normalized === this._current) {
            return;
        }
        this._current = normalized;
        this._apply(normalized);
        this._persistState(normalized);
        this._notify(normalized);
    }

    /**
     * Toggles between the light and dark color modes.
     * @returns {"light"|"dark"} The newly active mode.
     */
    toggle() {
        this.current = this._current === "dark" ? "light" : "dark";
        return this._current;
    }

    /**
     * Determines the initial mode: localStorage first, then the server-rendered
     * attribute on the root element, then falling back to "light".
     * @returns {"light"|"dark"} The initial mode.
     */
    _resolveInitialMode() {
        // a page whose server keeps the choice renders it; a browser copy would contradict
        // the choice made on another device or on the settings page
        if (this._serverOwned()) {
            return document.documentElement.getAttribute("data-wx-theme") === "dark" ? "dark" : "light";
        }
        const fromStorage = this._readState();
        if (fromStorage === "dark" || fromStorage === "light") {
            return fromStorage;
        }
        const attr = document.documentElement.getAttribute("data-wx-theme");
        return attr === "dark" ? "dark" : "light";
    }

    /**
     * Applies the given mode to the root element's <c>data-wx-theme</c>.
     * @param {"light"|"dark"} mode - The mode to apply.
     */
    _apply(mode) {
        document.documentElement.setAttribute("data-wx-theme", mode);
    }

    /**
     * Dispatches the change event on the document.
     * @param {"light"|"dark"} mode - The new mode.
     */
    _notify(mode) {
        document.dispatchEvent(new CustomEvent(webexpress.webui.Event.CHANGE_DARKMODE_EVENT, {
            detail: { mode: mode },
            bubbles: true
        }));
    }

    /**
     * Retains the chosen scheme across visits on this origin.
     * @param {"light"|"dark"} mode - The selected scheme.
     */
    _persistState(mode) {
        // the server stores it instead, triggered by the change event this switch dispatches
        if (!this._serverOwned()) {
            webexpress.webui.LocalStorage.setItem(this._storageKey, mode);
        }
    }

    /**
     * Tells whether the server keeps the scheme, which it announces with the address of the
     * service that stores it.
     * @returns {boolean} True when the root carries data-wx-theme-service.
     */
    _serverOwned() {
        return document.documentElement.hasAttribute("data-wx-theme-service");
    }

    /**
     * Allows the server default to apply when there is no saved preference.
     * @returns {string|null} The remembered scheme.
     */
    _readState() {
        return webexpress.webui.LocalStorage.getItem(this._storageKey);
    }
};

/**
 * Internationalization (i18n) registry the dictionaries under i18n/ register into.
 */
webexpress.webui.I18N = new class {
    /**
     * Creates an instance of the I18N class.
     * The language follows the page, but can be overridden.
     * @param {string} [language] - Optional language code (e.g., "en" or "de").
     */
    constructor(language) {
        this.language = language || this._detectLanguage();
        this.translations = {};
    }

    /**
     * Detects the language the page is rendered in. The server writes the request
     * culture to the lang attribute of the html element, and that culture may have
     * been chosen by the user (e.g. ?lang=de) against the browser setting - client
     * texts must match the server-rendered ones, so the browser is only the fallback.
     * Only the primary language code is used (e.g., "en" from "en-US").
     * @returns {string} The detected language code, defaults to "en" if not available.
     */
    _detectLanguage() {
        const pageLanguage = typeof document !== "undefined" ? document.documentElement?.getAttribute("lang") : null;
        if (pageLanguage) {
            return pageLanguage.split("-")[0].toLowerCase();
        }
        if (navigator.language) {
            return navigator.language.split("-")[0].toLowerCase();
        }
        if (navigator.languages && navigator.languages.length > 0) {
            return navigator.languages[0].split("-")[0].toLowerCase();
        }
        return "en";
    }

    /**
     * Returns the language with the region the page names, for dates and numbers: the texts
     * are the same in the US and in Great Britain, 3/4/2024 is not. A language set against the
     * page, and a tag Intl does not know, leave the language alone.
     * @returns {string} The language tag, for example "en-GB".
     */
    get locale() {
        const page = typeof document !== "undefined" ? document.documentElement?.getAttribute("lang") : null;
        if (page && page.split("-")[0].toLowerCase() === this.language) {
            try {
                return Intl.getCanonicalLocales(page)[0];
            } catch {
                // the tag is no language Intl could format with
            }
        }
        return this.language;
    }

    /**
     * Registers translation values for a specific language and module.
     * Ensures existing translations are preserved and extended.
     * @param {string} lang - Language code (e.g. "en")
     * @param {string} module - Namespace/module name (e.g. "webexpress.webui")
     * @param {object} values - Key-value map of translations
     */
    register(lang, module, values) {
        this.translations[lang] = this.translations[lang] || {};
        this.translations[lang][module] = Object.assign(
            {},
            this.translations[lang][module] || {},
            values
        );
    }

    /**
     * Sets the current language for translations.
     * @param {string} language - The language code (e.g., "en" or "de").
     */
    setLanguage(language) {
        this.language = language;
    }

    /**
     * Retrieves the translation for the specified key.
     * A key is qualified by its module (e.g. 'webexpress.webui:calendar.may'), because
     * dictionaries are registered per module; an unqualified value cannot be resolved
     * and is returned as given, so callers can pass plain text where a key is optional.
     * Falls back to English if the key is not found in the current language.
     * Returns the key itself if no translation is available.
     * @param {string} key - The translation key to look up.
     * @param {string} [language] - The language to read instead of the current one.
     * @returns {string}
     */
    translate(key, language = this.language) {
        const separator = key.indexOf(":");
        if (separator < 0) {
            return key;
        }

        const module = key.substring(0, separator);
        const localKey = key.substring(separator + 1);

        return this.translations[language]?.[module]?.[localKey]
            || this.translations.en?.[module]?.[localKey]
            || key;
    }
}

/**
 * This class handles the registration and retrieval of syntax configurations for different programming languages.
 * Each language can have its own set of keywords, types, operators, and regex rules for syntax highlighting.
 */
webexpress.webui.Syntax = new class {
    /**
     * Creates a new instance of the class.
     */
    constructor() {
        // initialize the syntax object to store language-specific configurations
        this.syntax = {};
    }

    /**
     * Registers syntax values for a specific language and alias.
     * @param {string} language - Language code (e.g., "csharp").
     * @param {string} alias - Alias for the language (e.g., "c#").
     * @param {object|function} syntax - Syntax highlighting configuration or function.
     */
    register(language, alias, syntax) {
        if (!language || !syntax) {
            return; // ensure both language and regex are provided
        }

        // store language-specific syntax configurations in syntax object
        this.syntax[language] = syntax || {};

        // optional: Store under alias if provided
        if (alias) {
            this.syntax[alias] = syntax || {};
        }
    }

    /**
     * Escapes the text of a source line for the markup a highlighter builds. The highlighters
     * assemble html from the source, so a source that contains markup of its own - a sample
     * that shows a button - would otherwise be rendered rather than shown.
     * @param {string} text - The source text.
     * @returns {string} The text with the characters that open markup replaced.
     */
    escape(text) {
        return String(text ?? "").replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
    }

    /**
     * Retrieves the syntax configuration for a specific language.
     * @param {string} language - The language code (e.g., "csharp").
     * @returns {object|null} The syntax configuration for the language, or null if not registered.
     */
    get(language) {
        if (!language) {
            // ensure language parameter is provided
            return null;
        }

        // return the syntax configuration for the given language or null if not found
        return this.syntax[language] || null;
    }
};

/**
 * Decides whether an address from data may become the target of a link or the source of an
 * image. Mirrors UrlPolicy of WebExpress.WebCore.
 *
 * A link built from data runs whatever its address says when it is followed, so addresses are
 * allowed by an allowlist of schemes - relative, http, https, mailto, tel - and never by a list of
 * bad ones. The scheme is read as a browser reads it: whitespace and control characters inside
 * it are ignored ("java\tscript:" is "javascript:") and its case does not matter.
 */
webexpress.webui.Url = new class {
    /**
     * Tells whether an address may be followed as a link.
     * @param {string} url - The address.
     * @returns {boolean} True for a relative address or one with an allowed scheme.
     */
    isSafeLink(url) {
        const scheme = this._scheme(url);
        return scheme !== null && ["", "http", "https", "mailto", "tel"].includes(scheme);
    }

    /**
     * Tells whether an address may be loaded as an image; a data address only for raster formats,
     * since an svg can carry script.
     * @param {string} url - The address.
     * @returns {boolean} True when the image may be loaded.
     */
    isSafeImage(url) {
        const scheme = this._scheme(url);
        if (scheme === "" || scheme === "http" || scheme === "https") {
            return true;
        }
        return scheme === "data" && /^data:image\/(png|jpeg|gif|webp)[;,]/i.test(this._normalize(url));
    }

    /**
     * Points an anchor at an address from data. Without an address that may be followed the
     * anchor keeps "#" with its default action suppressed: it still looks and behaves like a link
     * and runs the action it carries, but never navigates - neither to an unsafe address nor to
     * the top of the page. This replaces the "javascript:void(0)" placeholder, which the content
     * security policy blocks.
     * @param {HTMLAnchorElement} anchor - The anchor.
     * @param {string} url - The address, or nothing.
     */
    link(anchor, url) {
        const safe = this.safeLink(url);
        anchor.setAttribute("href", safe ?? "#");
        anchor.href = safe ?? "#";
        if (safe === null && !anchor._wxNoTarget) {
            anchor._wxNoTarget = true;
            anchor.addEventListener("click", (e) => {
                if (anchor.getAttribute("href") === "#") {
                    e.preventDefault();
                }
            });
        }
    }

    /**
     * Returns the address when it may be followed, otherwise null.
     * @param {string} url - The address.
     * @returns {string|null} The address, or null.
     */
    safeLink(url) {
        return typeof url === "string" && url.length > 0 && this.isSafeLink(url) ? url : null;
    }

    /**
     * Reads the scheme of an address.
     * @param {string} url - The address.
     * @returns {string|null} The scheme in lower case, "" for a relative address, null for none.
     */
    _scheme(url) {
        if (typeof url !== "string") {
            return null;
        }
        const normalized = this._normalize(url);
        for (let i = 0; i < normalized.length; i++) {
            const c = normalized[i];
            if (c === ":") {
                return i === 0 ? null : normalized.slice(0, i).toLowerCase();
            }
            // a path, query or fragment before any colon makes the address relative
            if (!/[A-Za-z0-9+.\-]/.test(c)) {
                return "";
            }
        }
        return "";
    }

    /**
     * Removes what a browser ignores when it reads a scheme.
     * @param {string} url - The address.
     * @returns {string} The address without whitespace and control characters.
     */
    _normalize(url) {
        return Array.from(url).filter((c) => {
            const code = c.codePointAt(0);
            return code > 0x20 && !(code >= 0x7f && code <= 0xa0) && !(code >= 0x2000 && code <= 0x200b)
                && code !== 0x2028 && code !== 0x2029 && code !== 0x3000 && code !== 0xfeff;
        }).join("");
    }
};

/**
 * Turns data into markup that cannot run script. Mirrors HtmlSanitizer of WebExpress.WebCore.
 *
 * The html fields of tables, boards, tiles and dashboards are written by applications from their
 * data, which users wrote, and are put into the page with innerHTML. They are reduced to an
 * allowlist of elements and attributes first: elements that run or load content are removed with
 * their content, other unknown elements are unwrapped, every event handler, data attribute and id
 * is dropped, addresses are checked by webexpress.webui.Url and inline styles keep harmless
 * declarations only. The markup is parsed into an inert template, where nothing loads or runs.
 */
webexpress.webui.Html = new class {
    static ALLOWED = new Set(["a", "abbr", "b", "bdi", "bdo", "blockquote", "br", "caption", "cite", "code", "col",
        "colgroup", "dd", "del", "details", "dfn", "div", "dl", "dt", "em", "figcaption", "figure", "h1", "h2", "h3",
        "h4", "h5", "h6", "hr", "i", "img", "ins", "kbd", "li", "mark", "ol", "p", "pre", "q", "s", "samp", "small",
        "span", "strong", "sub", "summary", "sup", "table", "tbody", "td", "tfoot", "th", "thead", "time", "tr", "u",
        "ul", "var", "wbr"]);
    static REMOVED = new Set(["script", "style", "iframe", "frame", "frameset", "object", "embed", "applet",
        "template", "noscript", "noembed", "noframes", "xmp", "plaintext", "title", "textarea", "select", "option",
        "button", "form", "input", "svg", "math", "link", "meta", "base", "head", "audio", "video", "source",
        "track", "canvas", "portal", "dialog"]);
    static GLOBAL_ATTRIBUTES = new Set(["class", "title", "lang", "dir", "role", "style"]);
    static ELEMENT_ATTRIBUTES = {
        a: ["href"], img: ["src", "alt", "width", "height"], td: ["colspan", "rowspan"], th: ["colspan", "rowspan", "scope"],
        col: ["span"], colgroup: ["span"], ol: ["start", "type", "reversed"], li: ["value"], time: ["datetime"],
        q: ["cite"], blockquote: ["cite"], details: ["open"]
    };
    static STYLE_PROPERTIES = new Set(["color", "background-color", "text-align", "font-weight", "font-style",
        "text-decoration", "vertical-align", "white-space"]);

    /**
     * Escapes text for the content of an element or an attribute value.
     * @param {*} text - The text.
     * @returns {string} The escaped text.
     */
    escape(text) {
        return String(text ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" })[c]);
    }

    /**
     * Sanitizes markup from data.
     * @param {*} html - The markup.
     * @returns {string} The markup that remains, safe to assign to innerHTML.
     */
    sanitize(html) {
        if (html === null || html === undefined || html === "") {
            return "";
        }
        const template = document.createElement("template");
        template.innerHTML = String(html);
        const root = template.content || template;
        this._clean(root, 0);
        if (root === template) {
            return template.innerHTML;
        }
        // serialized in the inert document of the template, where an image does not load
        const holder = (root.ownerDocument || document).createElement("div");
        holder.appendChild(root);
        return holder.innerHTML;
    }

    /**
     * Cleans the children of a node.
     * @param {Node} node - The node.
     * @param {number} depth - The nesting depth.
     */
    _clean(node, depth) {
        const Html = webexpress.webui.Html.constructor;
        for (const child of Array.from(node.childNodes || [])) {
            if (child.nodeType === 3) {
                continue;
            }
            if (child.nodeType !== 1) {
                child.remove();
                continue;
            }
            const name = String(child.tagName || "").toLowerCase();
            if (Html.REMOVED.has(name)) {
                child.remove();
                continue;
            }
            this._clean(child, depth + 1);
            if (!Html.ALLOWED.has(name) || depth >= 64) {
                // unwrapped: the tag goes, its content stays
                child.replaceWith(...Array.from(child.childNodes));
                continue;
            }
            this._cleanAttributes(child, name);
        }
    }

    /**
     * Keeps the attributes that are allowed for the element.
     * @param {Element} element - The element.
     * @param {string} name - Its name in lower case.
     */
    _cleanAttributes(element, name) {
        const Html = webexpress.webui.Html.constructor;
        const own = Html.ELEMENT_ATTRIBUTES[name] || [];
        for (const attribute of Array.from(element.attributes || [])) {
            const attributeName = String(attribute.name).toLowerCase();
            const allowed = Html.GLOBAL_ATTRIBUTES.has(attributeName) || own.includes(attributeName)
                || (attributeName.startsWith("aria-") && attributeName.length > 5);
            let value = attribute.value;
            if (allowed && (attributeName === "href" || attributeName === "cite")) {
                value = webexpress.webui.Url.isSafeLink(value) ? value : null;
            } else if (allowed && attributeName === "src") {
                value = webexpress.webui.Url.isSafeImage(value) ? value : null;
            } else if (allowed && attributeName === "style") {
                value = this._cleanStyle(value);
            }
            if (!allowed || value === null) {
                element.removeAttribute(attribute.name);
            } else if (value !== attribute.value) {
                element.setAttribute(attribute.name, value);
            }
        }
        if (name === "a" && element.hasAttribute("href")) {
            element.setAttribute("rel", "nofollow noopener noreferrer");
        }
    }

    /**
     * Keeps the declarations of an inline style that can neither load anything nor break out.
     * @param {string} style - The style.
     * @returns {string|null} The remaining declarations, or null.
     */
    _cleanStyle(style) {
        const Html = webexpress.webui.Html.constructor;
        const kept = String(style || "").split(";").map((declaration) => {
            const colon = declaration.indexOf(":");
            if (colon <= 0) {
                return null;
            }
            const property = declaration.slice(0, colon).trim().toLowerCase();
            const value = declaration.slice(colon + 1).trim();
            return Html.STYLE_PROPERTIES.has(property) && value.length > 0 && value.length <= 64
                && /^[A-Za-z0-9 #%.,()\-]+$/.test(value) && !/url|expression/i.test(value)
                ? property + ": " + value + ";"
                : null;
        }).filter(Boolean);
        return kept.length > 0 ? kept.join(" ") : null;
    }
};

/**
 * Registry for action plugins.
 * Allows actions to be extended freely from external files.
 * Each action is identified by a name (e.g. "modal", "frame") and provides
 * an execute callback that is invoked when the action is triggered.
 */
webexpress.webui.Actions = new class {
    /**
     * Creates a new instance of the class.
     */
    constructor() {
        this._actions = {};
    }

    /**
     * Registers a new action.
     * @param {string} name - The unique action name (e.g. "modal", "frame").
     * @param {object} definition - The action definition object.
     * @param {Function} definition.execute - Called when the action is triggered.
     *   Receives (element, prefix, controller, event) where prefix is "primary" or "secondary".
     * @param {Function} [definition.init] - Optional initialization hook called once per element binding.
     * @returns {this} The registry instance for chaining.
     */
    register(name, definition) {
        if (!name || !definition) return this;

        this._actions[name] = definition;
        return this;
    }

    /**
     * Retrieves an action definition by name.
     * @param {string} name - The action name.
     * @returns {object|null} The action definition or null if not found.
     */
    get(name) {
        if (typeof name !== "string" || name.trim() === "") {
            return null;
        }

        if (Object.prototype.hasOwnProperty.call(this._actions, name)) {
            return this._actions[name];
        }

        return null;
    }

    /**
     * Checks whether an action is registered.
     * @param {string} name - The action name.
     * @returns {boolean} True if registered.
     */
    has(name) {
        return Object.prototype.hasOwnProperty.call(this._actions, name);
    }

    /**
     * Returns all registered action names.
     * @returns {Array<string>} List of action names.
     */
    getAll() {
        return Object.keys(this._actions);
    }

    /**
     * Unregisters an action by name.
     * @param {string} name - The action name to remove.
     * @returns {void}
     */
    unregister(name) {
        if (typeof name !== "string" || name.trim() === "") {
            return;
        }

        if (Object.prototype.hasOwnProperty.call(this._actions, name)) {
            delete this._actions[name];
        }
    }

    /**
     * Clears the entire registry.
     * @returns {void}
     */
    clear() {
        this._actions = {};
    }
};

/**
 * Builds the guide column of a tree row: one entry per nesting level, telling
 * whether the branch of that level continues below this row.
 * @remarks
 * The controls that draw a tree (table, list) render a flat sequence of rows, so
 * a row has to know the shape of the whole path above it in order to draw the
 * connecting lines: a vertical line is only drawn in an ancestor's column while
 * that ancestor still has a sibling to come, otherwise the branch has ended and
 * the column stays blank. The last entry belongs to the row itself and decides
 * whether its elbow is a tee or a corner.
 *
 * The walk goes upwards through the parent chain, which every tree node of both
 * controls carries, so no control has to keep a second index of the hierarchy.
 * @param {object} node - The tree node, carrying `parent` and `children`.
 * @returns {Array<boolean>} One flag per level, outermost first. Empty at the root.
 */
webexpress.webui.treeGuides = function (node) {
    const guides = [];
    let current = node;
    let hops = 0;

    // the hop limit is a guard against a parent chain that loops back on itself,
    // which a malformed payload can produce and which would otherwise hang the render
    while (current && current.parent && hops++ < 512) {
        const siblings = current.parent.children || [];
        const index = siblings.indexOf(current);

        guides.unshift(index >= 0 && index < siblings.length - 1);
        current = current.parent;
    }

    return guides;
};

/**
 * Registry for bind plugins.
 * Allows bindings to be extended freely from external files.
 * Each bind is identified by a name (e.g. "filter", "darkmode") and provides
 * a bind callback that is invoked once per element when the binding is registered.
 */
webexpress.webui.Binds = new class {
    /**
     * Creates a new instance of the class.
     */
    constructor() {
        this._binds = {};
    }

    /**
     * Registers a new bind.
     * @param {string} name - The unique bind name (e.g. "filter", "darkmode").
     * @param {object} definition - The bind definition object.
     * @param {Function} definition.bind - Called once when the binding is established for an element.
     *   Receives (element, controller) where element carries all data-wx-bind-* attributes.
     * @returns {this} The registry instance for chaining.
     */
    register(name, definition) {
        if (!name || !definition) return this;

        this._binds[name] = definition;
        return this;
    }

    /**
     * Retrieves a bind definition by name.
     * @param {string} name - The bind name.
     * @returns {object|null} The bind definition or null if not found.
     */
    get(name) {
        if (typeof name !== "string" || name.trim() === "") {
            return null;
        }

        if (Object.prototype.hasOwnProperty.call(this._binds, name)) {
            return this._binds[name];
        }

        return null;
    }

    /**
     * Checks whether a bind is registered.
     * @param {string} name - The bind name.
     * @returns {boolean} True if registered.
     */
    has(name) {
        return Object.prototype.hasOwnProperty.call(this._binds, name);
    }

    /**
     * Returns all registered bind names.
     * @returns {Array<string>} List of bind names.
     */
    getAll() {
        return Object.keys(this._binds);
    }

    /**
     * Unregisters a bind by name.
     * @param {string} name - The bind name to remove.
     * @returns {void}
     */
    unregister(name) {
        if (typeof name !== "string" || name.trim() === "") {
            return;
        }

        if (Object.prototype.hasOwnProperty.call(this._binds, name)) {
            delete this._binds[name];
        }
    }

    /**
     * Clears the entire registry.
     * @returns {void}
     */
    clear() {
        this._binds = {};
    }
};

/**
 * Global icon registry.
 *
 * The framework ships one icon set - the light set - whose drawings are applied as css
 * masks by webexpress.webui.icon.css. Controls resolve icons through here rather than
 * writing class names themselves, so the day a second set is registrable only this
 * resolver changes.
 */
webexpress.webui.IconSet = new class {
    /**
     * The css class prefix the light set publishes its icons under.
     */
    PREFIX = "wx-icon-light";

    /**
     * FontAwesome names the light set publishes under a different name. Kept because such
     * names still arrive from stored dashboards, addon definitions and user data. A legacy
     * name that matches a drawing one to one needs no entry - it resolves to itself.
     */
    ALIAS = {
        "info-circle": "circle-info",
        "ellipsis-v": "more",
        "ellipsis-vertical": "more",
        "exclamation-triangle": "triangle-exclamation",
        "calendar-days": "calendar",
        "file-lines": "file",
        "file-alt": "file",
        "file-archive": "file-zipper",
        "trash-alt": "trash",
        "save": "floppy-disk",
        "tasks": "list-check",
        "map-marked-alt": "map-location-dot",
        "map-marker-alt": "location-dot"
    };

    /**
     * Resolves an icon reference to the css class pair of the active set. Accepts a
     * symbolic name ("anchor"), an already resolved class string, or a legacy FontAwesome
     * class, because icon references reach the client from control code, server payloads
     * and stored user data alike.
     * @param {string|null|undefined} icon - The icon reference.
     * @returns {string} The class string, or "" when nothing was passed.
     */
    resolve(icon) {
        const value = (icon || "").trim();
        if (!value) {
            return "";
        }

        const prefix = this.PREFIX;
        if (value.startsWith(prefix + " ")) {
            return value;
        }
        if (value.startsWith(prefix + "-")) {
            return prefix + " " + value;
        }

        // the style token (fa-solid, fa-regular, fa-brands) is not the icon name
        const legacy = /\bfa-(?!solid\b|regular\b|brands\b)([a-z0-9-]+)/.exec(value);
        const name = legacy
            ? (this.ALIAS[legacy[1]] ?? legacy[1])
            : value;

        return prefix + " " + prefix + "-" + name;
    }
};

/**
 * Single factory for assigning icons to controls built in JavaScript. It
 * unifies the two icon kinds a control may use: a CSS/font icon (a class string
 * such as "plus", rendered as an <i>) and an image icon (a path, URL or
 * data URI, rendered as an <img>). Controls should build every icon through
 * this factory instead of writing raw markup or unicode glyphs, so an image can
 * be substituted for a font glyph anywhere without touching the control.
 *
 * This concern is deliberately independent of webexpress.webui.IconSet, which turns an
 * icon reference into css classes; this factory decides between a css icon and an image.
 * A caller that has a symbolic name resolves it first and passes the result here.
 */
webexpress.webui.Icon = new class {
    /**
     * Builds an icon element from a spec. A spec that points at an image (an
     * absolute or relative path, a data URI, an http(s) URL or a value carrying
     * an image file extension) yields an <img>; any other non-empty spec is
     * treated as a CSS class string and yields an <i>. An empty spec yields
     * null, so a caller can omit the icon without a branch of its own.
     * @param {string|null|undefined} spec - The CSS class string or image source.
     * @param {string|null} [extraClass] - Extra CSS class(es) for the element.
     * @returns {HTMLElement|null} The icon element, or null.
     */
    create(spec, extraClass) {
        const value = (spec || "").trim();
        if (!value) {
            return null;
        }

        const extra = (extraClass || "").trim();

        if (this._isImage(value)) {
            const img = document.createElement("img");
            img.className = ("wx-icon-img " + extra).trim();
            img.src = value;
            // decorative by default; controls add a label on the host element
            img.alt = "";
            return img;
        }

        const i = document.createElement("i");
        // a spec may be a symbolic name, an already resolved class string or a legacy
        // FontAwesome class; the set decides which, so callers never have to
        i.className = (webexpress.webui.IconSet.resolve(value) + " " + extra).trim();
        return i;
    }

    /**
     * Labels a button with an icon and a text, replacing what it showed. A button whose text
     * changes while it lives is labelled through here again, as writing its textContent would
     * drop the icon.
     * @param {HTMLElement} button - The button.
     * @param {string} icon - The icon spec, as create takes it.
     * @param {string} text - The visible text.
     */
    label(button, icon, text) {
        const drawing = this.create(icon, "me-2");
        drawing.setAttribute("aria-hidden", "true");

        button.textContent = "";
        button.appendChild(drawing);
        button.appendChild(document.createTextNode(text));
    }

    /**
     * Determines whether a spec denotes an image source rather than a CSS class.
     * @param {string} value - The trimmed spec.
     * @returns {boolean} True when the spec is an image source.
     */
    _isImage(value) {
        return /^(https?:|data:|\.{0,2}\/)/i.test(value)
            || /\.(svg|png|jpe?g|gif|webp|ico|bmp|avif)(\?.*)?$/i.test(value);
    }
};

/**
 * Registry for editor plugins.
 * Allows decoupling of functionality into separate files.
 */
webexpress.webui.EditorPlugins = new class {
    /**
     * Creates a new instance of the class.
     */
    constructor() {
        this._plugins = [];
    }

    /**
     * Registers a new editor plugin.
     * Supports optional positioning.
     * Overloads:
     * register(name, definition) - Default position (10)
     * register(name, position, definition) - Explicit position
     * @param {string} name - The unique name of the plugin.
     * @param {number|object} arg2 - The position (number) or the definition (object).
     * @param {object} [arg3] - The definition object if arg2 is the position.
     * @returns {this} The registry instance.
     */
    register(name, arg2, arg3) {
        let position = 10; // default priority
        let definition = arg2;

        // check for overload register(name, position, definition)
        if (typeof arg2 === "number") {
            position = arg2;
            definition = arg3;
        }

        if (!name || !definition) return this;

        this._plugins.push({
            name: name,
            position: position,
            definition: definition
        });

        // ensure plugins are sorted by position
        this._plugins.sort((a, b) => a.position - b.position);

        return this;
    }

    /**
     * Returns all registered plugins sorted by position.
     * @returns {Array<object>} List of plugin definitions.
     */
    getAll() {
        return this._plugins.map((p) => { return p.definition; });
    }
};

/*
 * Registry for editor add-ons.
 * Manages the collection of available add-ons that can be inserted via the editor plugin.
 */
webexpress.webui.EditorAddOns = new class {
    /**
     * Creates a new instance of the class.
     */
    constructor() {
        this._addOns = [];
    }

    /**
     * Registers a new add-on.
     * @param {string} id - Unique identifier for the add-on.
     * @param {object} definition - The add-on definition object.
     * @param {string} definition.label - Display name used in the UI.
     * @param {string} definition.icon - Icon CSS class (e.g., 'wx-icon-light wx-icon-light-star').
     * @param {string} [definition.category] - Category group (e.g., 'Widgets', 'Layout'). Defaults to 'General'.
     * @param {string} [definition.type] - Layout type: 'block' (default) or 'inline'.
     * @param {boolean} [definition.isContainer] - If true, the body is editable (for nesting).
     * @param {string} [definition.contentClass] - Marker class the reading view puts on the block, so a registered controller adopts the content of a container add-on the way it adopts a server-rendered host.
     * @param {string} [definition.bodyClass] - Presentation classes shared by the editable body and reading view.
     * @param {string} [definition.content] - Static HTML content (used if no renderer is provided).
     * @param {string} [definition.description] - Optional description text shown in the picker.
     * @param {Array<object>} [definition.properties] - Array of property definitions for the settings dialog. A property with `type: "select"` lists its values as `options` of `{ value, label }`, one with `create(id)` brings its own field. One with `content: true` is what the add-on shows: it is edited with the pen of the frame and asked for on insertion, while the others are options behind the gear.
     * @param {Function} [definition.edit] - Function({ editor, data, save }) opening the add-on's own editor for its content instead of the dialog; `save(data)` writes the changed properties. It may return the control of its dialog, so the caret comes back when that is closed, or false to have the dialog of the properties opened instead.
     * @param {Function} [definition.upgrade] - Function(data) returning the properties a document of an earlier version stands for today; the settings dialog opens with them.
     * @param {Function} [definition.caption] - Function(data) returning the title of the frame, for an add-on whose configuration tells several of them apart. Falls back to the label.
     * @param {object} [definition.child] - The part a container consists of, added from its frame: the `name` of its add-on, the `label` of the command and `data(count)`, the configuration of the next part.
     * @param {string} [definition.parent] - The add-on this one is a part of; the library does not offer it on its own.
     * @param {Function} [definition.build] - Function(data) returning the DOM node that shows the properties; preferred to renderer, because nothing has to be escaped.
     * @param {Function} [definition.renderer] - Function(data) returning HTML string based on properties.
     * @returns {this} The registry instance for chaining.
     */
    register(id, definition) {
        if (!id || !definition) return this;

        // ensure the ID is included in the definition object for downstream usage
        definition.id = id;

        this._addOns.push({
            id: id,
            definition: definition
        });
        return this;
    }

    /**
     * Retrieves a specific add-on definition by ID.
     * @param {string} id - The add-on ID.
     * @returns {object|undefined} The add-on definition or undefined if not found.
     */
    get(id) {
        const entry = this._addOns.find(item => item.id === id);
        return entry ? entry.definition : undefined;
    }

    /**
     * Returns all registered add-ons as an array.
     * @returns {Array<object>} List of all add-on definitions.
     */
    getAll() {
        return this._addOns.map((item) => { return item.definition; });
    }

    /**
     * Unregisters an add-on.
     * @param {string} id - The add-on ID to remove.
     * @returns {boolean} True if removed, false otherwise.
     */
    unregister(id) {
        const idx = this._addOns.findIndex(item => item.id === id);
        if (idx !== -1) {
            this._addOns.splice(idx, 1);
            return true;
        }
        return false;
    }

    /**
     * Clears all registered add-ons.
     */
    clear() {
        this._addOns = [];
    }
};

/**
 * Registry for editor slash commands and inline triggers.
 */
webexpress.webui.EditorShortcuts = new class {
    /**
     * Creates a new instance of the registry.
     */
    constructor() {
        this._shortcuts = {};
    }

    /**
     * Registers a new shortcut. Re-registering the same id replaces the entry.
     * @param {string} id - Unique identifier for the shortcut (e.g. "insert.date").
     * @param {object} definition - The shortcut definition object.
     * @param {string} definition.label - Display name shown in the slash menu.
     * @param {string} [definition.description] - Optional secondary line.
     * @param {string} [definition.icon] - Icon name. Defaults to 'bolt'.
     * @param {string} [definition.category] - Group header in the menu. Defaults to 'General'.
     * @param {Array<string>} [definition.keywords] - Extra search terms.
     * @param {Function} [definition.execute] - Handler called with (editor).
     * @param {string} [definition.tag] - Alternative: applies formatBlock(<tag>).
     * @param {string} [definition.cmd] - Alternative: runs execCommand(cmd).
     * @param {string} [definition.cmdArg] - Optional argument to execCommand.
     * @param {string} [definition.html] - Alternative: insertHtmlAtCursor(html).
     * @returns {this} The registry instance for chaining.
     */
    register(id, definition) {
        if (!id || !definition) {
            return this;
        }

        // ensure the id is included in the definition object for downstream usage
        definition.id = id;

        this._shortcuts[id] = definition;
        return this;
    }

    /**
     * Retrieves a specific shortcut definition by id.
     * @param {string} id - The shortcut id.
     * @returns {object|null} The shortcut definition or null if not found.
     */
    get(id) {
        if (typeof id !== "string" || id.trim() === "") {
            return null;
        }

        if (Object.prototype.hasOwnProperty.call(this._shortcuts, id)) {
            return this._shortcuts[id];
        }

        return null;
    }

    /**
     * Checks whether a shortcut is registered.
     * @param {string} id - The shortcut id.
     * @returns {boolean} True if registered.
     */
    has(id) {
        return Object.prototype.hasOwnProperty.call(this._shortcuts, id);
    }

    /**
     * Returns all registered shortcut definitions.
     * @returns {Array<object>} List of all shortcut definitions in registration order.
     */
    getAll() {
        return Object.values(this._shortcuts);
    }

    /**
     * Unregisters a shortcut by id.
     * @param {string} id - The shortcut id to remove.
     * @returns {void}
     */
    unregister(id) {
        if (typeof id !== "string" || id.trim() === "") {
            return;
        }

        if (Object.prototype.hasOwnProperty.call(this._shortcuts, id)) {
            delete this._shortcuts[id];
        }
    }

    /**
     * Clears the entire registry. Useful for tests.
     * @returns {void}
     */
    clear() {
        this._shortcuts = {};
    }
};

/**
 * Stores panel definitions by key, optionally scoped via a modalId property on the panel object.
 * A "panel definition" is a plain object that may contain metadata and render/onShow/onSubmit hooks.
 */
webexpress.webui.DialogPanels = new class {
    /**
     * Creates a new instance of the class.
     */
    constructor() {
        this._panels = {};
    }

    /**
     * Registers one or multiple panels by modal key. Multiple panels per key are supported.
     * Optional modal scoping can be expressed by setting `modalId` on the panel object itself.
     * @param {string} modalKey - unique panel key used for lookup/autoload (e.g., data-key).
     * @param {object} panel - panel definition.
     * @returns {this} the registry instance for chaining.
     */
    register(modalKey, panel) {
        // validate inputs
        if (typeof modalKey !== "string" || modalKey.trim() === "") {
            return this;
        }
        if (!panel || typeof panel !== "object") {
            return this;
        }

        // ensure storage for key
        if (!Array.isArray(this._panels[modalKey])) {
            this._panels[modalKey] = [];
        }

        // store shallow copy to avoid external mutation
        const copy = Object.assign({}, panel);
        this._panels[modalKey].push(copy);

        return this;
    }

    /**
     * Retrieves all panels registered under a key.
     * @param {string} modalKey - panel key.
     * @returns {Array<object>} array of panel definitions (shallow-copied entries).
     */
    get(modalKey) {
        // validate key
        if (typeof modalKey !== "string" || modalKey.trim() === "") {
            return [];
        }

        // return shallow copies to keep registry immutable from outside
        if (Array.isArray(this._panels[modalKey])) {
            return this._panels[modalKey].map((p) => {
                return Object.assign({}, p);
            });
        } else {
            return [];
        }
    }

    /**
     * Unregisters all panels by key.
     * @param {string} modalKey - panel key.
     * @returns {void}
     */
    unregister(modalKey) {
        // validate key
        if (typeof modalKey !== "string" || modalKey.trim() === "") {
            return;
        }

        // remove key bucket when present
        if (Object.prototype.hasOwnProperty.call(this._panels, modalKey)) {
            delete this._panels[modalKey];
        }
    }

    /**
     * Clears the entire registry. useful for tests and full resets.
     * @returns {void}
     */
    clear() {
        this._panels = {};
    }
};

/**
 * Registry for dashboard widgets.
 */
webexpress.webui.DashboardWidgets = new class {
    /**
     * Creates a new instance of the registry.
     */
    constructor() {
        this._widgets = {};
    }

    /**
     * Registers a new dashboard widget.
     * @param {string} id - The unique identifier for the widget.
     * @param {object} definition - The widget definition containing render logic.
     * @returns {this} The registry instance for chaining.
     */
    register(id, definition) {
        if (!id || !definition) {
            return this;
        }

        // store a shallow copy of the definition
        this._widgets[id] = Object.assign({ id: id }, definition);

        return this;
    }

    /**
     * Retrieves a widget definition by its id.
     * @param {string} id - The widget id.
     * @returns {object|null} The widget definition or null if not found.
     */
    get(id) {
        if (typeof id !== "string") {
            return null;
        }

        if (Object.prototype.hasOwnProperty.call(this._widgets, id)) {
            return Object.assign({}, this._widgets[id]);
        }

        return null;
    }

    /**
     * Retrieves all registered widgets.
     * @returns {Array<object>} An array of all widget definitions.
     */
    getAll() {
        const result = [];
        for (const key in this._widgets) {
            if (Object.prototype.hasOwnProperty.call(this._widgets, key)) {
                result.push(Object.assign({}, this._widgets[key]));
            }
        }
        return result;
    }
};

/**
 * Central registry for table cell templates (renderers).
 * Stores renderer functions and their default options by type key.
 */
webexpress.webui.TableTemplates = new class {
    /**
     * Creates a new instance of the class.
     */
    constructor() {
        this._templates = {};
    }

    /**
     * Registers a renderer function for a specific type.
     * Overwrites existing renderers if the same type is registered again.
     * @param {string} type - Unique template key (e.g., "date", "move", "currency").
     * @param {Function} rendererFn - function(val, table, row, cell, name, opts) => Node|String.
     * @param {object} [defaultOptions={}] - Optional default options merged with column options.
     * @returns {this} - The registry instance for chaining.
     */
    register(type, rendererFn, defaultOptions = {}) {
        // validate inputs
        if (typeof type !== "string" || type.trim() === "") {
            return this;
        }
        if (typeof rendererFn !== "function") {
            console.error(`TableTemplates: renderer for type '${type}' must be a function.`);
            return this;
        }

        // store definition
        this._templates[type] = {
            fn: rendererFn,
            options: typeof defaultOptions === "object" ? defaultOptions : {}
        };

        return this;
    }

    /**
     * Retrieves the renderer definition for a given type.
     * @param {string} type - template key.
     * @returns {{fn: Function, options: Object}|null} the renderer definition or null if not found.
     */
    get(type) {
        // validate key
        if (typeof type !== "string" || type.trim() === "") {
            return null;
        }

        // return the entry if exists
        if (Object.prototype.hasOwnProperty.call(this._templates, type)) {
            return this._templates[type];
        }

        return null;
    }

    /**
     * Checks if a renderer exists for the given type.
     * @param {string} type - template key.
     * @returns {boolean} true if registered.
     */
    has(type) {
        return Object.prototype.hasOwnProperty.call(this._templates, type);
    }

    /**
     * Unregisters a renderer by type.
     * @param {string} type - template key.
     * @returns {void}
     */
    unregister(type) {
        // validate key
        if (typeof type !== "string" || type.trim() === "") {
            return;
        }

        // remove key bucket when present
        if (Object.prototype.hasOwnProperty.call(this._templates, type)) {
            delete this._templates[type];
        }
    }

    /**
     * Clears the entire registry. useful for tests and full resets.
     * @returns {void}
     */
    clear() {
        this._templates = {};
    }
};

/**
 * Base class for Controls.
 * This abstract class provides fundamental functionalities such as initialization, rendering, updating, and destruction.
 */
webexpress.webui.Ctrl = class {
    /**
     * Creates a new instance of the Control class.
     * @param {HTMLElement} element - The DOM element associated with this control.
     */
    constructor(element) {
        if (new.target === webexpress.webui.Ctrl) {
            throw new Error("Control is an abstract class and cannot be instantiated directly.");
        }
        if (!(element instanceof HTMLElement)) {
            throw new Error("Parameter 'element' must be an instance of HTMLElement.");
        }
        this._element = element;
    }

    /**
     * Renders the control.
     * This method must be implemented in the derived class.
     */
    render() {
    }

    /**
     * Updates the control.
     * By default, this method calls the render() method.
     * Derived classes can override this method to implement specific behavior.
     */
    update() {
        this.render();
    }

    /**
     * Destroys the control.
     * This method should be overridden to remove event listeners or perform other cleanup tasks.
     */
    destroy() {
        // cleanup code, e.g., for event listeners
    }

    /**
     * Detaches an element from the DOM while preserving its event listeners.
     * Suppresses MutationObserver callbacks during the removal.
     * @param {HTMLElement} element - The element to be detached.
     * @returns {HTMLElement} - The detached element.
     */
    _detachElement(element) {
        if (!element || !element.parentNode) return null;

        // an intentional detach keeps its instances alive until reattached
        element._wxDetached = true;
        element.parentNode.removeChild(element);

        return element;
    }

    /**
    * Dispatches a custom event.
    * @param {string} type - Event type
    * @param {object} detail - Payload
    * @param {object} [options={}] - cancelable: true for an announcement a listener may veto,
    *     such as the one before a save.
    * @returns {CustomEvent} The dispatched event, whose defaultPrevented tells the veto.
    */
    _dispatch(type, detail, options = {}) {
        const event = new CustomEvent(type, {
            detail: {
                sender: this._element,
                id: this._element?.id,
                ...detail
            },
            bubbles: true,
            composed: true,
            cancelable: options.cancelable === true
        });
        this._element.dispatchEvent(event);
        return event;
    }

    /**
     * Stores one change a control has already applied on screen - a card moved, a column
     * resized - along the saving side of the control contract: the change is announced
     * cancelable beforehand, a listener may veto it or replace its payload, and a stored change
     * is announced as saved. A vetoed change never reaches the server: it is taken back and
     * answered with an abort, which a caller does not report as a failure.
     * @param {string} action - The change, named as the data error event names it.
     * @param {*} payload - What is sent.
     * @param {function(*): Promise<object>} send - Sends a payload and answers with the result.
     * @param {function(): void} [takeBack] - Takes the change back on screen after a veto.
     * @returns {Promise<object>} The normalized result { ok, status, data, error }.
     */
    async _saveAction(action, payload, send, takeBack) {
        const before = this._dispatch(webexpress.webui.Event.BEFORE_SAVE_EVENT,
            { action: action, payload: payload }, { cancelable: true });
        if (before.defaultPrevented) {
            if (typeof takeBack === "function") {
                takeBack();
            }
            return webexpress.webui.Transport.fail("abort", 0, "the save was cancelled", false);
        }

        const result = await send(before.detail && before.detail.payload !== undefined ? before.detail.payload : payload);
        if (result && result.ok) {
            this._dispatch(webexpress.webui.Event.SAVED_EVENT, { action: action, data: result.data, status: result.status });
        }
        return result;
    }

    /**
     * Writes the entries of an action map back onto an element as
     * data-wx-{prefix}-* attributes, so the Actions registry finds the same
     * payload it would find on a server-rendered element.
     *
     * The keys arrive camel-cased because they were read through the dataset
     * api; they are hyphenated again rather than lower-cased, otherwise a
     * multi-word attribute such as data-wx-primary-require-file would come
     * back as data-wx-primary-requirefile and the action would not see it.
     *
     * @param {HTMLElement} el - Target element.
     * @param {"primary"|"secondary"} prefix - Attribute prefix.
     * @param {Object|null} actionMap - The action map (key→value).
     */
    _applyActionAttrs(el, prefix, actionMap) {
        if (!actionMap) {
            return;
        }
        for (const [key, value] of Object.entries(actionMap)) {
            if (value === null || value === undefined || value === false || value === "") {
                continue;
            }
            const name = key.replace(/[A-Z]/g, (c) => "-" + c.toLowerCase());
            el.setAttribute(`data-wx-${prefix}-${name}`, value);
        }
    }

    /**
     * Returns the translated text for the specified i18n key.
     * If no translation is configured or the I18N module is unavailable,
     * the fallback text is returned.
     *
     * @param {string} key - The i18n key of the value to translate.
     * @param {string} fallback - Text to use if no translation is found.
     * @returns {string} - Translated text or the fallback.
     */
    _i18n(key, fallback) {
        if (key) {
            const text = webexpress?.webui?.I18N?.translate(key);
            // translate answers a missing key with the key itself, which would never reach the fallback
            if (text != null && text !== key) {
                return text;
            }
            return fallback ?? text;
        }
        return fallback;
    }

    /**
     * Determines whether the component is currently visible in the document.
     * @returns {boolean} - True if the element is visible; otherwise false.
     */
    _isVisible() {
        return this._element && this._element.offsetParent !== null;
    }

    /**
     * Resolves an icon reference to the css classes of the active icon set. Derived
     * controls go through here instead of writing class names, so a control keeps working
     * when the set behind the name changes.
     *
     * @param {string|null|undefined} icon - A symbolic name such as "pen", an already
     *     resolved class string, or a legacy FontAwesome class.
     * @returns {string} The CSS class string to apply to the icon element.
     */
    _iconClass(icon) {
        return webexpress.webui.IconSet.resolve(icon);
    }

    /**
     * Hands the name and the description of a form field to the element that actually
     * takes the focus. A custom input keeps the host id on a hidden field for the form
     * post, which strands the label the form rendered for that id, and a help text
     * referenced on the host never reaches the control inside it. The label is looked
     * up in the enclosing form group first, because a page may render the same sample
     * twice with identical ids.
     *
     * @param {HTMLElement} target - The focusable element that stands for the field.
     * @param {string|null} id - The host id the form addressed the field by.
     * @param {HTMLElement} [host] - The host element carrying aria-* set by the server.
     * @param {HTMLElement[]} [valueParts] - Elements whose text completes the name, such as
     *     the box showing the chosen value; they are read after the label.
     * @returns {HTMLElement|null} The label the field was named by, if one was found.
     */
    _adoptFieldLabel(target, id, host = this._element, valueParts = []) {
        if (!target) { return null; }
        const group = host?.closest?.("fieldset, .wx-form-group");
        const escaped = id && window.CSS?.escape ? CSS.escape(id) : id;
        // a field without a labelable element is captioned by a span the form gave the id
        // "{id}_label" instead of by a label pointing at it
        const selector = id ? `label[for="${escaped}"], [id="${escaped}_label"]` : null;
        const label = selector ? (group?.querySelector(selector) || document.querySelector(selector)) : null;
        if (label) { label.id ||= id + "_label"; }
        const parts = [label, ...valueParts].filter(Boolean).map((part, index) => {
            part.id ||= (id || "wx-field") + "_name" + index;
            return part.id;
        });
        if (parts.length && !target.hasAttribute("aria-label") && !target.hasAttribute("aria-labelledby")) {
            target.setAttribute("aria-labelledby", parts.join(" "));
        }
        for (const name of ["aria-describedby", "aria-required", "aria-invalid", "aria-label"]) {
            const value = host?.getAttribute?.(name);
            if (value && !target.hasAttribute(name)) { target.setAttribute(name, value); }
        }
        return label;
    }
}

/**
 * The field side of the control contract (see docs/js/contract.md): one way to read and drive
 * anything a user fills in, whether it is a native input or a control.
 *
 * A form, a bind or an application never asks a field how it happens to be built - a text
 * box, a tag input and a date picker answer here in the same shape. A control answers for
 * itself through the members it implements (value, disabled, required, validate(), dirty,
 * markPristine(), reset()), and what it leaves out is answered from its host and from the
 * named input it submits through. A control therefore conforms with no more than a value
 * accessor and the change event, and gains its own rules where its presentation needs them.
 *
 * A target is a control instance, the host element of one, or a native input, select or
 * textarea.
 */
webexpress.webui.Field = new class {
    /**
     * Creates the field registry.
     */
    constructor() {
        // the value each field is compared against to tell whether it was edited
        this._baselines = new WeakMap();
        // errors set from outside a field, such as a refusal of the server
        this._errors = new WeakMap();
        // the listeners waiting for the change that clears such an error
        this._clearers = new WeakMap();
        // the inner elements a disable switched off, the only ones it switches on again
        this._locked = new WeakMap();
        // the validity each field reported last, so only a turn is announced
        this._reported = new WeakMap();
    }

    /**
     * Resolves what a call addresses: the control living on a host element, or the element.
     * @param {webexpress.webui.Ctrl|HTMLElement|null} target - The field.
     * @returns {webexpress.webui.Ctrl|HTMLElement|null} The control or the native element.
     */
    resolve(target) {
        if (!target) {
            return null;
        }
        if (target instanceof webexpress.webui.Ctrl) {
            return target;
        }
        return webexpress.webui.Controller.getInstanceByElement(target) || target;
    }

    /**
     * Tells whether a target holds a value a user edits: a control whose value can be written,
     * or a native input, select or textarea. A control that exposes its value read only reports
     * data it loads and stores itself (a comment list, the watchers) and is no field.
     * @param {webexpress.webui.Ctrl|HTMLElement|null} target - The candidate.
     * @returns {boolean} True for a field.
     */
    isField(target) {
        const field = this.resolve(target);
        if (field instanceof webexpress.webui.Ctrl) {
            return "value" in field && this._hasSetter(field, "value");
        }
        return this._isNative(field);
    }

    /**
     * Records the current value of a field as its baseline. The controller calls this for every
     * control it creates, so a field is pristine when it appears; a control that settles its
     * initial value later, or a form that loads its fields, calls markPristine itself.
     * @param {webexpress.webui.Ctrl} instance - The control the controller just created.
     */
    adopt(instance) {
        if (!(instance instanceof webexpress.webui.Ctrl) || !this.isField(instance) || this._baselines.has(instance)) {
            return;
        }
        try {
            this.markPristine(instance);
        } catch (error) {
            // a value that cannot be read yet leaves the field without a baseline, which the
            // first dirty check then takes
        }
    }

    /**
     * Returns the value of a field.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     * @returns {*} The value: what the control's accessor returns, a boolean for a checkbox,
     *     an array for a multiple select and the text otherwise.
     */
    getValue(target) {
        const field = this.resolve(target);
        if (field instanceof webexpress.webui.Ctrl) {
            return field.value;
        }
        return this._isNative(field) ? this._nativeValue(field) : null;
    }

    /**
     * Sets the value of a field. A field announces the change like one the user made, so a
     * native field, which stays silent on a write in code, fires change when its value moved.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     * @param {*} value - The new value.
     */
    setValue(target, value) {
        const field = this.resolve(target);
        if (field instanceof webexpress.webui.Ctrl) {
            field.value = value;
            return;
        }
        if (!this._isNative(field)) {
            return;
        }
        const before = this._key(this._nativeValue(field));
        this._writeNative(field, value);
        if (this._key(this._nativeValue(field)) !== before) {
            field.dispatchEvent(new CustomEvent("change", { bubbles: true }));
        }
    }

    /**
     * Tells whether a field is disabled: by its own say, by a disabled host or fieldset, or by
     * the disabled input it submits through.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     * @returns {boolean} True when the field takes no input.
     */
    isDisabled(target) {
        const field = this.resolve(target);
        if (field instanceof webexpress.webui.Ctrl) {
            if (typeof field.disabled === "boolean") {
                return field.disabled;
            }
            const host = field._element;
            return this._markedDisabled(host) || this._namedInputs(host).some((el) => el.disabled === true);
        }
        return !!field && (field.disabled === true || this._markedDisabled(field));
    }

    /**
     * Enables or disables a field. A control with a disabled setter decides itself how it
     * shows the state; for every other one the host is marked and the inputs and buttons
     * inside it are switched off, and only those are switched on again.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     * @param {boolean} disabled - True to disable.
     */
    setDisabled(target, disabled) {
        const field = this.resolve(target);
        const flag = disabled === true;
        if (!field) {
            return;
        }
        if (field instanceof webexpress.webui.Ctrl && this._hasSetter(field, "disabled")) {
            field.disabled = flag;
            return;
        }
        if (this._isNative(field)) {
            field.disabled = flag;
            return;
        }
        const host = field._element;
        const locked = this._locked.get(field) || new Set();
        if (flag) {
            host.setAttribute("aria-disabled", "true");
            for (const el of Array.from(host.querySelectorAll("input, select, textarea, button"))) {
                if (!el.disabled) {
                    el.disabled = true;
                    locked.add(el);
                }
            }
            this._locked.set(field, locked);
        } else {
            host.removeAttribute("aria-disabled");
            for (const el of locked) {
                el.disabled = false;
            }
            this._locked.delete(field);
        }
    }

    /**
     * Tells whether a field must not stay empty. A control that keeps its value in a hidden
     * input is barred from native constraint validation, so besides the required attribute
     * the markers aria-required, data-required on the host and data-wx-required on the
     * submitted input count.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     * @returns {boolean} True when a value is required.
     */
    isRequired(target) {
        const field = this.resolve(target);
        if (!field) {
            return false;
        }
        if (field instanceof webexpress.webui.Ctrl && typeof field.required === "boolean") {
            return field.required;
        }
        const host = this._host(field);
        const marked = (el) => el.hasAttribute("required")
            || el.getAttribute("aria-required") === "true"
            || el.getAttribute("data-required") === "true"
            || el.getAttribute("data-wx-required") === "true"
            // a control that builds its hidden input in code may set the marker through the dataset only
            || el.dataset?.wxRequired === "true";
        if (marked(host)) {
            return true;
        }
        // a native field is its own submitted input; a control submits through the inputs inside its host
        return field instanceof webexpress.webui.Ctrl && this._namedInputs(host).some(marked);
    }

    /**
     * Validates a field without presenting anything. The outcome is the list of what is wrong,
     * empty for a valid field, in the shape of the server side ValidationResult: { type, text,
     * source }, where type is "error" or "warning" and source tells which rule spoke - an
     * external error, the required rule, the control's own validate() or the native
     * constraints. A disabled field is not validated, as on the server.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     * @returns {Array<{type: string, text: string, source: string}>} The results.
     */
    validate(target) {
        const field = this.resolve(target);
        if (!field || this.isDisabled(field)) {
            return [];
        }

        const results = [];
        const external = this._errors.get(field);
        if (external) {
            results.push({ type: "error", text: external, source: "external" });
        }

        if (this.isRequired(field) && this._isMissing(field)) {
            results.push({ type: "error", text: this._text("webexpress.webui:field.required", "This field is required."), source: "required" });
        } else if (field instanceof webexpress.webui.Ctrl) {
            if (typeof field.validate === "function") {
                results.push(...this._normalize(field.validate()));
            }
        } else if (field.validity && field.validity.valid === false) {
            results.push({ type: "error", text: field.validationMessage || this._text("webexpress.webui:field.invalid", "Invalid value."), source: "native" });
        }

        return results;
    }

    /**
     * Validates a field and shows the outcome on it: aria-invalid on the host or the native
     * element, and the change validity event when the field turned valid or invalid. A form
     * that presents the errors of its fields itself validates through validate instead.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     * @returns {boolean} True when the field has no error.
     */
    report(target) {
        const field = this.resolve(target);
        if (!field) {
            return true;
        }
        const results = this.validate(field);
        const valid = !results.some((result) => result.type === "error");
        const host = this._host(field);

        if (valid) {
            host.removeAttribute("aria-invalid");
        } else {
            host.setAttribute("aria-invalid", "true");
        }

        if (this._reported.has(field) ? this._reported.get(field) !== valid : !valid) {
            host.dispatchEvent(new CustomEvent(webexpress.webui.Event.CHANGE_VALIDITY_EVENT, {
                detail: { sender: host, id: host.id, valid: valid, results: results },
                bubbles: true
            }));
        }
        this._reported.set(field, valid);

        return valid;
    }

    /**
     * Sets an error that comes from outside the field, typically the server refusing a value,
     * or clears it with null. The error holds until the value changes, so the user sees it
     * until they act on it, and it takes part in validate like any rule of the field.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     * @param {string|null} text - The message, or null to clear.
     */
    setError(target, text) {
        const field = this.resolve(target);
        if (!field) {
            return;
        }

        this._stopClearing(field);
        if (text) {
            this._errors.set(field, String(text));
            this._clearOnChange(field);
        } else {
            this._errors.delete(field);
        }
        this.report(field);
    }

    /**
     * Clears the external error of a field on its next change, whether the field announces it
     * as a control or as a native input.
     * @param {webexpress.webui.Ctrl|HTMLElement} field - The resolved field.
     */
    _clearOnChange(field) {
        const host = this._host(field);
        const types = [webexpress.webui.Event.CHANGE_VALUE_EVENT, "input", "change"];
        const clear = () => this.setError(field, null);
        for (const type of types) {
            host.addEventListener(type, clear);
        }
        this._clearers.set(field, () => {
            for (const type of types) {
                host.removeEventListener(type, clear);
            }
        });
    }

    /**
     * Stops waiting for the change that clears the external error of a field.
     * @param {webexpress.webui.Ctrl|HTMLElement} field - The resolved field.
     */
    _stopClearing(field) {
        const stop = this._clearers.get(field);
        if (stop) {
            stop();
            this._clearers.delete(field);
        }
    }

    /**
     * Takes the current value of a field as its baseline: after it appeared, was loaded or was
     * saved. A control with a markPristine of its own decides itself what its baseline is.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     */
    markPristine(target) {
        const field = this.resolve(target);
        if (!field) {
            return;
        }
        if (field instanceof webexpress.webui.Ctrl && typeof field.markPristine === "function") {
            field.markPristine();
            return;
        }
        const value = this.getValue(field);
        this._baselines.set(field, { key: this._key(value), value: this._copy(value) });
    }

    /**
     * Tells whether a field holds something else than its baseline. A field without a baseline
     * takes the current value as one, so it is pristine until the next change.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     * @returns {boolean} True when the value differs from the baseline.
     */
    isDirty(target) {
        const field = this.resolve(target);
        if (!field) {
            return false;
        }
        if (field instanceof webexpress.webui.Ctrl && typeof field.dirty === "boolean") {
            return field.dirty;
        }
        const baseline = this._baselines.get(field);
        if (!baseline) {
            this.markPristine(field);
            return false;
        }
        return this._key(this.getValue(field)) !== baseline.key;
    }

    /**
     * Sets a field back to its baseline and drops an external error. A control with a reset of
     * its own decides itself what going back means.
     * @param {webexpress.webui.Ctrl|HTMLElement} target - The field.
     */
    reset(target) {
        const field = this.resolve(target);
        if (!field) {
            return;
        }
        if (field instanceof webexpress.webui.Ctrl && typeof field.reset === "function") {
            field.reset();
            return;
        }
        if (this._errors.has(field)) {
            this.setError(field, null);
        }
        const baseline = this._baselines.get(field);
        if (baseline) {
            this.setValue(field, this._copy(baseline.value));
        }
    }

    /**
     * Turns what a control's own validate returned into results. Older controls answer with a
     * boolean, a message or a list of messages; all of them count.
     * @param {*} outcome - The return value of validate().
     * @returns {Array<{type: string, text: string, source: string}>} The results.
     */
    _normalize(outcome) {
        if (outcome === false) {
            return [{ type: "error", text: this._text("webexpress.webui:field.invalid", "Invalid value."), source: "control" }];
        }
        if (typeof outcome === "string") {
            return outcome ? [{ type: "error", text: outcome, source: "control" }] : [];
        }
        if (!Array.isArray(outcome)) {
            return [];
        }
        return outcome.filter(Boolean).map((entry) => typeof entry === "string"
            ? { type: "error", text: entry, source: "control" }
            : {
                type: String(entry.type || "").toLowerCase() === "warning" ? "warning" : "error",
                text: String(entry.text ?? entry.message ?? ""),
                source: "control"
            });
    }

    /**
     * Tells whether nothing was entered into a field. A control whose empty state is a
     * particular value - a rating of zero, a traffic light that is off - says so through its
     * empty member, as its input does on the server.
     * @param {webexpress.webui.Ctrl|HTMLElement} field - The resolved field.
     * @returns {boolean} True when the required rule finds nothing.
     */
    _isMissing(field) {
        if (field instanceof webexpress.webui.Ctrl && typeof field.empty === "boolean") {
            return field.empty;
        }
        return this._isEmpty(this.getValue(field));
    }

    /**
     * Tells whether a value counts as missing for the required rule.
     * @param {*} value - The value.
     * @returns {boolean} True for nothing, an empty or blank text, an empty list or an
     *     unchecked checkbox.
     */
    _isEmpty(value) {
        if (value === null || value === undefined || value === false) {
            return true;
        }
        if (Array.isArray(value)) {
            return value.length === 0;
        }
        return typeof value === "string" && value.trim() === "";
    }

    /**
     * Gets the element that carries the marks of a field.
     * @param {webexpress.webui.Ctrl|HTMLElement} field - The resolved field.
     * @returns {HTMLElement} The host of a control or the native element.
     */
    _host(field) {
        return field instanceof webexpress.webui.Ctrl ? field._element : field;
    }

    /**
     * Tells whether an element is disabled by its markup or by a disabled fieldset around it.
     * @param {HTMLElement} el - The element.
     * @returns {boolean} True when it is marked disabled.
     */
    _markedDisabled(el) {
        return !!el && (el.hasAttribute("disabled")
            || el.getAttribute("aria-disabled") === "true"
            // a custom input the server rendered disabled carries the class on its host
            || el.classList?.contains("disabled") === true
            || !!el.closest?.("fieldset[disabled]"));
    }

    /**
     * Gets the named inputs inside a host, which are what the field submits through.
     * @param {HTMLElement} host - The host.
     * @returns {HTMLElement[]} The named inputs.
     */
    _namedInputs(host) {
        return host && typeof host.querySelectorAll === "function"
            ? Array.from(host.querySelectorAll("input[name], select[name], textarea[name]"))
            : [];
    }

    /**
     * Tells whether a property of an object is written through a setter. A plain data property
     * of the same name would take the write without the control showing anything of it.
     * @param {object} obj - The object.
     * @param {string} name - The property.
     * @returns {boolean} True when a setter exists along the prototype chain.
     */
    _hasSetter(obj, name) {
        for (let proto = obj; proto; proto = Object.getPrototypeOf(proto)) {
            const descriptor = Object.getOwnPropertyDescriptor(proto, name);
            if (descriptor) {
                return typeof descriptor.set === "function";
            }
        }
        return false;
    }

    /**
     * Tells whether an element is a native field.
     * @param {*} el - The candidate.
     * @returns {boolean} True for an input, select or textarea.
     */
    _isNative(el) {
        return !!el && typeof el.tagName === "string" && ["INPUT", "SELECT", "TEXTAREA"].includes(el.tagName.toUpperCase());
    }

    /**
     * Reads the value of a native field.
     * @param {HTMLElement} el - The native field.
     * @returns {*} A boolean for a checkbox, an array for a multiple select, the text otherwise.
     */
    _nativeValue(el) {
        if (el.type === "checkbox") {
            return !!el.checked;
        }
        if (el.tagName.toUpperCase() === "SELECT" && el.multiple) {
            return Array.from(el.options || []).filter((option) => option.selected).map((option) => option.value);
        }
        return el.value;
    }

    /**
     * Writes the value of a native field. A list goes into a text field in the semicolon
     * separated form the server reads lists in.
     * @param {HTMLElement} el - The native field.
     * @param {*} value - The value.
     */
    _writeNative(el, value) {
        if (el.type === "checkbox") {
            el.checked = !!value;
        } else if (el.tagName.toUpperCase() === "SELECT" && el.multiple) {
            const values = (Array.isArray(value) ? value : [value]).map(String);
            Array.from(el.options || []).forEach((option) => { option.selected = values.includes(option.value); });
        } else {
            el.value = value == null ? "" : (Array.isArray(value) ? value.join(";") : String(value));
        }
    }

    /**
     * Serializes a value for comparison.
     * @param {*} value - The value.
     * @returns {string} The comparison key.
     */
    _key(value) {
        try {
            return JSON.stringify(value === undefined ? null : value);
        } catch (error) {
            return String(value);
        }
    }

    /**
     * Copies a value, so a baseline is not changed through the object the field still holds.
     * @param {*} value - The value.
     * @returns {*} The copy.
     */
    _copy(value) {
        if (value === null || typeof value !== "object") {
            return value;
        }
        try {
            return JSON.parse(JSON.stringify(value));
        } catch (error) {
            return value;
        }
    }

    /**
     * Translates a message of the field contract.
     * @param {string} key - The full i18n key.
     * @param {string} fallback - The text without a catalogue.
     * @returns {string} The message.
     */
    _text(key, fallback) {
        const text = webexpress.webui.I18N?.translate(key);
        // translate answers a missing key with the key itself
        return text && text !== key ? text : fallback;
    }
};

/**
 * The built-in transport adapter: fetch for requests, XMLHttpRequest for uploads, because
 * only the latter reports upload progress. It normalises every outcome and announces the
 * failures on the document.
 */
webexpress.webui.FetchTransport = class {
    /**
     * The event the built-in adapter announces a non-abort failure with.
     */
    static ERROR_EVENT = "webexpress.webui.transport.error";

    /**
     * Performs a request with fetch. The body is read by content type, as json for
     * application/json and as { text } otherwise, on success and failure alike, so a caller
     * can show a server's answer to a refused submission.
     * @param {string} url - The request url.
     * @param {object} [init={}] - The fetch init.
     * @returns {Promise<object>} The normalised result.
     */
    async request(url, init = {}) {
        try {
            const response = await fetch(url, Object.assign({ credentials: "same-origin" }, init));
            const contentType = (response.headers && typeof response.headers.get === "function"
                ? response.headers.get("content-type")
                : "") || "";

            let data = null;

            if (response.status !== 204) {
                try {
                    data = contentType.includes("application/json") ? await response.json() : { text: await response.text() };
                } catch (parseError) {
                    // the body stream fails as well when the request is aborted after the
                    // headers arrived; that is a cancellation, not an unreadable answer
                    if (this._aborted(init, parseError)) {
                        return webexpress.webui.Transport.fail("abort", 0, "request was aborted", false);
                    }
                    return this._report(this._result(false, response, contentType, null, "parse", "response could not be read", false), init);
                }
            }

            if (!response.ok) {
                const message = response.statusText || ("request failed with status " + response.status);
                return this._report(this._result(false, response, contentType, data, "http", message, response.status >= 500), init);
            }

            return this._result(true, response, contentType, data, null, "", false);
        } catch (networkError) {
            const aborted = this._aborted(init, networkError);
            const result = webexpress.webui.Transport.fail(aborted ? "abort" : "network", 0, networkError ? networkError.message : "network error", !aborted);

            return aborted ? result : this._report(result, init);
        }
    }

    /**
     * Tells whether a request ended because it was aborted. The signal is the authority on
     * why it ended: an abort with a reason rejects with that reason rather than with an
     * AbortError.
     * @param {object} init - The request init carrying the signal.
     * @param {*} error - The rejection.
     * @returns {boolean} True for an abort.
     */
    _aborted(init, error) {
        return !!((init && init.signal && init.signal.aborted) || (error && error.name === "AbortError"));
    }

    /**
     * Uploads a body with XMLHttpRequest, so the progress of the upload can be reported.
     * @param {string} url - The request url.
     * @param {FormData|Blob} body - The body.
     * @param {object} [options={}] - method (default POST), onProgress(percent), signal, and
     *     report: false for an adapter that wraps this upload and announces the failure itself.
     * @returns {Promise<object>} The normalised result.
     */
    upload(url, body, options = {}) {
        return new Promise((resolve) => {
            const xhr = new XMLHttpRequest();
            const method = options.method || "POST";
            const settle = (result) => resolve(result.ok || result.error.kind === "abort" || options.report === false ? result : this._report(result, { method: method }));

            xhr.open(method, url, true);
            xhr.withCredentials = options.credentials === "include";

            if (typeof options.onProgress === "function") {
                xhr.upload.onprogress = (e) => {
                    if (e.lengthComputable) {
                        options.onProgress(Math.round((e.loaded / e.total) * 100), e);
                    }
                };
            }

            xhr.onload = () => {
                const contentType = xhr.getResponseHeader("content-type") || "";
                let data = null;

                if (xhr.status !== 204 && xhr.responseText) {
                    try {
                        data = contentType.includes("application/json") ? JSON.parse(xhr.responseText) : { text: xhr.responseText };
                    } catch (parseError) {
                        settle(this._result(false, xhr, contentType, null, "parse", "response could not be read", false));
                        return;
                    }
                }

                if (xhr.status >= 200 && xhr.status < 300) {
                    settle(this._result(true, xhr, contentType, data, null, "", false));
                } else {
                    settle(this._result(false, xhr, contentType, data, "http", xhr.statusText || ("request failed with status " + xhr.status), xhr.status >= 500));
                }
            };
            xhr.onerror = () => settle(webexpress.webui.Transport.fail("network", 0, "network error", true));
            xhr.onabort = () => settle(webexpress.webui.Transport.fail("abort", 0, "request was aborted", false));

            if (options.signal) {
                if (options.signal.aborted) {
                    xhr.onabort();
                    return;
                }
                options.signal.addEventListener("abort", () => xhr.abort(), { once: true });
            }

            xhr.send(body);
        });
    }

    /**
     * Builds a result around a response.
     * @param {boolean} ok - Whether the request succeeded.
     * @param {Response|XMLHttpRequest} response - The response the result came from.
     * @param {string} contentType - The content type of the body.
     * @param {*} data - The parsed body.
     * @param {string|null} kind - The failure kind, null on success.
     * @param {string} message - The failure message.
     * @param {boolean} retriable - Whether a retry may succeed.
     * @returns {object} The normalised result.
     */
    _result(ok, response, contentType, data, kind, message, retriable) {
        return {
            ok: ok,
            status: response.status,
            data: data,
            error: ok ? null : { kind: kind, status: response.status, message: message, retriable: !!retriable },
            response: response,
            contentType: contentType
        };
    }

    /**
     * Announces a failure on the document and hands the result back unchanged.
     * @param {object} result - The failed result.
     * @param {object} init - The request init, for the operation name.
     * @returns {object} The same result.
     */
    _report(result, init) {
        // a challenge is answered by the confirmation prompt and is no failure to announce
        if (webexpress.webui.Elevation && webexpress.webui.Elevation.isChallenge(result)) {
            return result;
        }

        document.dispatchEvent(new CustomEvent(webexpress.webui.FetchTransport.ERROR_EVENT, {
            detail: Object.assign({ operation: (init && init.method) || "GET", result: result }, result.error)
        }));

        return result;
    }
};

/**
 * The one door of the WebUI controls to the network.
 *
 * A control that talks to a server - the frame loading a page, the dialog submitting a form,
 * the inline editor storing a value, the upload - never calls fetch itself. It asks the
 * transport, and the transport answers with one result shape whatever happened:
 * { ok, status, data, error, response, contentType }, where error is null on success and
 * { kind, status, message, retriable } on failure, with kind one of "http", "network",
 * "parse" or "abort". A request never rejects, so a control has one path to write and an
 * abort is a result like any other rather than an exception to catch.
 *
 * The built-in adapter is plain fetch. An application replaces it through use(), which is
 * how WebExpress.WebApp routes every WebUI request through its service layer and its error
 * channel without the WebUI knowing that layer exists. The built-in adapter announces its
 * non-abort failures on the document as "webexpress.webui.transport.error", so a page that
 * has no service layer still sees them in one place.
 *
 * Between a control and the adapter sit the middlewares installed through intercept(): a
 * concern that answers some responses by asking the user and sending the request again - the
 * confirmation of a privileged action - lives there once, whichever adapter is installed and
 * whichever control asked.
 */
webexpress.webui.Transport = new class {
    /**
     * Creates the transport with the built-in adapter installed.
     */
    constructor() {
        this._adapter = null;
        this._builtIn = new webexpress.webui.FetchTransport();
        this._middlewares = [];
    }

    /**
     * Returns the built-in adapter, for an installed adapter that wraps rather than
     * replaces it.
     * @returns {webexpress.webui.FetchTransport} The built-in adapter.
     */
    get builtIn() {
        return this._builtIn;
    }

    /**
     * Installs an adapter. An adapter answers request(url, init) with the result shape
     * described above; upload(url, body, options) is optional and falls back to the
     * built-in one. Passing null restores the built-in adapter.
     * @param {object|null} adapter - The adapter.
     * @returns {this} The transport for chaining.
     */
    use(adapter) {
        this._adapter = adapter && typeof adapter.request === "function" ? adapter : null;
        return this;
    }

    /**
     * Installs a middleware around every request. A middleware is called as
     * middleware(next, url, init) and answers with the result shape; next(url, init) hands the
     * request on - to the next middleware, finally to the adapter - and may be called more
     * than once to send the request again. The first installed middleware is the outermost.
     * @param {function} middleware - The middleware.
     * @returns {this} The transport for chaining.
     */
    intercept(middleware) {
        if (typeof middleware === "function" && !this._middlewares.includes(middleware)) {
            this._middlewares.push(middleware);
        }
        return this;
    }

    /**
     * Performs a request.
     * @param {string} url - The request url.
     * @param {object} [init={}] - The fetch init: method, headers, body, signal, credentials.
     * @returns {Promise<object>} The normalised result; the promise never rejects.
     */
    request(url, init = {}) {
        const adapter = this._adapter || this._builtIn;

        // an adapter that is a network layer of its own runs the middlewares around every
        // request it sends, its own included; running them here as well would ask twice
        if (adapter.intercepts) {
            return adapter.request(url, init);
        }

        return this.through(url, init, (nextUrl, nextInit) => adapter.request(nextUrl, nextInit));
    }

    /**
     * Sends a request through the installed middlewares. A network layer that does not go
     * through request() - the service layer of an application, sending what its data
     * controls ask for - hands its sending here, so a middleware sees every request of the
     * page and not only those of the WebUI controls.
     * @param {string} url - The request url.
     * @param {object} init - The fetch init.
     * @param {function} send - Sends the request and answers with the result shape.
     * @returns {Promise<object>} The normalised result; the promise never rejects.
     */
    through(url, init, send) {
        const middlewares = this._middlewares.slice();

        if (middlewares.length === 0) {
            return send(url, init || {});
        }

        // a middleware or a sender that throws must not break the promise that never rejects
        const failed = (error) => this.fail("network", 0, error ? error.message : "request failed", false);
        // dispatched synchronously, so the request leaves in the same turn it would leave
        // without middlewares
        const dispatch = (index, nextUrl, nextInit) => {
            try {
                const result = index >= middlewares.length
                    ? send(nextUrl, nextInit || {})
                    : middlewares[index]((u, i) => dispatch(index + 1, u, i), nextUrl, nextInit || {});
                return Promise.resolve(result).catch(failed);
            } catch (error) {
                return Promise.resolve(failed(error));
            }
        };
        return dispatch(0, url, init || {});
    }

    /**
     * Uploads a body, reporting progress on the way.
     * @param {string} url - The request url.
     * @param {FormData|Blob} body - The body.
     * @param {object} [options={}] - method (default POST), onProgress(percent), signal.
     * @returns {Promise<object>} The normalised result; the promise never rejects.
     */
    upload(url, body, options = {}) {
        const adapter = this._adapter && typeof this._adapter.upload === "function" ? this._adapter : this._builtIn;
        return adapter.upload(url, body, options);
    }

    /**
     * Builds a failed result.
     * @param {string} kind - One of "http", "network", "parse", "abort".
     * @param {number} status - The http status, 0 when there is none.
     * @param {string} message - What went wrong, for a log or a reader.
     * @param {boolean} retriable - Whether a retry may succeed.
     * @returns {object} The normalised failure result.
     */
    fail(kind, status, message, retriable) {
        return {
            ok: false,
            status: status,
            data: null,
            error: { kind: kind, status: status, message: message, retriable: !!retriable },
            response: null,
            contentType: ""
        };
    }
};

/**
 * Picks the text color that reads on a fill an author chose at run time. A control that
 * paints an element in a color it only learns from data cannot have a stylesheet rule for
 * it, so it asks here whether black or white keeps the better contrast on that fill.
 */
webexpress.webui.ContrastColor = class {
    /**
     * Parses a css color in hex or rgb notation into its channels.
     * @param {string} raw The color as written.
     * @returns {number[]|null} The [r, g, b] triple, or null when the notation is not one of the two.
     */
    static parse(raw) {
        const value = String(raw || "").trim();
        const rgb = value.match(/^rgba?\(\s*(\d+)[\s,]+(\d+)[\s,]+(\d+)/i);
        if (rgb) {
            return [Number(rgb[1]), Number(rgb[2]), Number(rgb[3])];
        }
        let hex = value.charAt(0) === "#" ? value.slice(1) : "";
        if (hex.length === 3 || hex.length === 4) {
            hex = hex.slice(0, 3).split("").map(c => c + c).join("");
        } else if (hex.length === 8) {
            hex = hex.slice(0, 6);
        }
        if (hex.length !== 6 || /[^0-9a-f]/i.test(hex)) {
            return null;
        }
        return [parseInt(hex.slice(0, 2), 16), parseInt(hex.slice(2, 4), 16), parseInt(hex.slice(4, 6), 16)];
    }

    /**
     * Returns the relative luminance as WCAG defines it.
     * @param {number[]} rgb The [r, g, b] triple.
     * @returns {number} The luminance between 0 and 1.
     */
    static luminance(rgb) {
        const [r, g, b] = rgb.map(c => {
            const s = c / 255;
            return s <= 0.03928 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
        });
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    /**
     * Resolves any css color the browser understands into its channels: the two notations are
     * read directly, everything else - a named color, hsl - is asked of the browser.
     * @param {string} raw The color as written.
     * @returns {number[]|null} The [r, g, b] triple, or null when the browser rejects the color too.
     */
    static resolve(raw) {
        const direct = this.parse(raw);
        if (direct || typeof document === "undefined" || !document.body || typeof getComputedStyle !== "function") {
            return direct;
        }
        // a list asks for the same few colors again and again; only a variable can change its value
        this._resolved ??= new Map();
        if (this._resolved.has(raw)) {
            return this._resolved.get(raw);
        }
        const probe = document.createElement("span");
        probe.style.color = raw;
        // a value the browser refuses leaves the property empty
        if (!probe.style.color) {
            return null;
        }
        document.body.appendChild(probe);
        const computed = getComputedStyle(probe).color;
        probe.remove();
        const rgb = this.parse(computed);
        if (!/var\(|currentcolor/i.test(raw)) {
            this._resolved.set(raw, rgb);
        }
        return rgb;
    }

    /**
     * Picks black or white, whichever keeps the higher contrast ratio on the fill.
     * @param {string} fill The fill color as written.
     * @returns {string|null} "#000" or "#fff", or null when the fill cannot be resolved.
     */
    static on(fill) {
        const rgb = this.resolve(fill);
        if (!rgb) {
            return null;
        }
        const l = this.luminance(rgb);
        // (l + 0.05) / 0.05 is the ratio against black, 1.05 / (l + 0.05) the one against white
        return (l + 0.05) / 0.05 >= 1.05 / (l + 0.05) ? "#000" : "#fff";
    }

    /**
     * Describes the fill of an element together with the text color that reads on it.
     * @param {string|null} fill The fill color, or nothing to leave both to the stylesheet.
     * @returns {object} The style declarations.
     */
    static style(fill) {
        const color = fill ? this.on(fill) : null;
        return !fill ? {} : color ? { background: fill, color } : { background: fill };
    }

    /**
     * Reads the background a style declaration paints, when it paints one.
     * @param {string} cssText The declarations, as they would sit in a style attribute.
     * @returns {string|null} The background color, or null when the declarations set none.
     */
    static background(cssText) {
        const m = String(cssText || "").match(/(?:^|;)\s*background(?:-color)?\s*:\s*([^;]+)/i);
        return m ? m[1].trim() : null;
    }

    /**
     * Paints an element with the declarations an author supplied and, when they fill it without
     * saying what reads on the fill, adds the text color that does.
     * @param {HTMLElement} element The element to paint.
     * @param {string} cssText The declarations, as they would sit in a style attribute.
     */
    static paint(element, cssText) {
        element.style.cssText = cssText || "";
        const fill = this.background(cssText);
        if (!fill || this.setsColor(cssText)) {
            return;
        }
        const text = this.on(fill);
        if (text) {
            element.style.color = text;
        }
    }

    /**
     * Tells whether a style declaration sets the text color itself.
     * @param {string} cssText The declarations.
     * @returns {boolean}
     */
    static setsColor(cssText) {
        return /(?:^|;)\s*color\s*:/i.test(String(cssText || ""));
    }

    /**
     * Turns a single color value that came as data (a tag's color from a REST answer) into the
     * declaration that fills an element with it. Only a plain color is accepted - a hex value, a
     * color name or an rgb/hsl function - so a value cannot carry further declarations along.
     * @param {string} color The color value.
     * @returns {string|null} The declaration, or null when the value is no plain color.
     */
    static fill(color) {
        const value = String(color || "").trim();
        if (!/^(#[0-9a-f]{3,8}|[a-z]+|(rgb|hsl)a?\([\d\s.,%/+-]+\))$/i.test(value)) {
            return null;
        }
        return `background-color: ${value}`;
    }
};

/**
 * Connects top-layer menus to their invokers while CSS owns all placement decisions.
 */
webexpress.webui.NativeMenu = class {
    static _nextId = 0;
    static _sources = new WeakMap();

    /**
     * Gives each menu an independent anchor, including menus nested inside dialogs.
     */
    static bind(anchor, menu, invoker = anchor) {
        this._sources.set(menu, invoker || anchor);
        const id = "wx-menu-" + (++this._nextId);
        menu.id ||= id;
        menu.setAttribute("popover", "auto");
        menu.classList.add("wx-native-menu");
        const anchors = anchor.style.getPropertyValue("anchor-name");
        anchor.style.setProperty("anchor-name", [anchors, "--" + id].filter(Boolean).join(", "));
        menu.style.setProperty("position-anchor", "--" + id);
        if (invoker?.tagName === "BUTTON") {
            invoker.type = "button";
            invoker.setAttribute("popovertarget", menu.id);
            if (invoker.classList.contains("dropdown-toggle") && !invoker.querySelector(".wx-dropdown-caret")) {
                const caret = document.createElement("i");
                caret.className = webexpress.webui.IconSet.resolve("angle-down") + " wx-dropdown-caret";
                invoker.appendChild(caret);
            }
        }
        // popovertarget implies the popup state only for buttons and only in browsers that map
        // it; a link or a widget row invoking a menu says nothing, so the state is written out.
        // the kind is read at toggle time because a control assigns the menu role after binding
        if (invoker?.matches("button, a, [role], [tabindex]")) {
            const kinds = ["menu", "listbox", "tree", "grid", "dialog"];
            const describe = () => {
                const role = menu.getAttribute("role");
                invoker.setAttribute("aria-haspopup", kinds.includes(role) ? role : "true");
                invoker.setAttribute("aria-expanded", menu.matches(":popover-open") ? "true" : "false");
            };
            invoker.setAttribute("aria-controls", menu.id);
            describe();
            menu.addEventListener("toggle", (event) => { if (event.target === menu) { describe(); } });
        }
        // tabbing out of a menu leaves it open behind the focus otherwise; a null relatedTarget
        // is a click on a non-focusable spot inside the menu, not a departure. Neither is a
        // focus change a press inside the menu caused: a click on its scrollbar or on a header
        // hands the focus to the nearest focusable ancestor of the spot - which, for a menu in a
        // tab pane (tabindex 0) or another focusable container, lies outside the menu. The mark
        // lasts the task of the press, which is where the browser moves the focus
        let pressed = false;
        menu.addEventListener("pointerdown", () => {
            pressed = true;
            setTimeout(() => { pressed = false; });
        });
        menu.addEventListener("focusout", (event) => {
            const next = event.relatedTarget;
            if (pressed) { return; }
            if (next && !menu.contains(next) && next !== invoker && !invoker?.contains(next)) { this.hide(menu); }
        });
        menu.addEventListener("click", (event) => {
            const item = event.target.closest(".dropdown-item");
            if (item && !item.classList.contains("disabled") && !menu.hasAttribute("data-wx-keep-open")) {
                this.hide(menu);
            }
        });
        // keyboard navigation belongs to the menu; dismissal and focus restoration belong to the browser
        const navigate = (event) => {
            if (!["ArrowDown", "ArrowUp", "Home", "End"].includes(event.key)) { return; }
            if (event.defaultPrevented || event.target.matches("input, textarea, select") ||
                (event.currentTarget === menu && event.target.closest("[popover]") !== menu)) { return; }
            event.preventDefault();
            this.show(menu);
            const items = [...menu.querySelectorAll("button:not(:disabled), a[href], [tabindex]")]
                .filter(item => !item.hidden && !item.closest("[hidden], .disabled") && item.closest("[popover]") === menu);
            let index = items.indexOf(document.activeElement);
            index = event.key === "Home" ? 0 : event.key === "End" ? items.length - 1
                : (index + (event.key === "ArrowUp" ? -1 : 1) + items.length) % items.length;
            items[index]?.focus({ preventScroll: true });
            // the page must not jump, but an entry inside the menu's own scroll region has to
            // come into view, or the focus walks on below the visible part of the list
            items[index]?.closest(".wx-dropdown-scroll") && items[index].scrollIntoView?.({ block: "nearest" });
        };
        invoker?.addEventListener("keydown", navigate);
        menu.addEventListener("keydown", navigate);
    }

    /**
     * Typeahead and keyboard interactions can enter the same native menu as its button.
     */
    static show(menu) {
        if (menu.isConnected && !menu.matches(":popover-open")) { menu.showPopover({ source: this._sources.get(menu) }); }
    }

    /**
     * Selection commits close only a menu that still owns a top-layer entry.
     */
    static hide(menu) {
        if (menu.matches(":popover-open")) { menu.hidePopover(); }
    }

    /**
     * Gives a menu the server rendered the arrow keys of a menu a control built. The browser
     * opens such a menu without a script, so nothing else would bind it.
     * @param {HTMLElement} menu - The menu about to open.
     */
    static adopt(menu) {
        if (this._sources.has(menu) || !menu.id || !menu.classList?.contains("dropdown-menu")) { return; }
        const invoker = this._buttonOf(menu);
        if (invoker) { this.bind(invoker, menu); }
    }

    /**
     * Finds the button whose markup names a menu as its popover.
     * @param {HTMLElement} menu - The menu.
     * @returns {HTMLElement|null} The button.
     */
    static _buttonOf(menu) {
        const id = window.CSS?.escape ? CSS.escape(menu.id) : menu.id;
        return id ? document.querySelector(`[popovertarget="${id}"]`) : null;
    }

    /**
     * Finds the visible control that leads back to an entry of a closed menu, so the focus has
     * a place to return to after what the entry opened is gone.
     * @param {HTMLElement|null} element - The entry.
     * @returns {HTMLElement|null} The invoker, or null when the element stands in no closed menu.
     */
    static invokerOf(element) {
        let invoker = null;
        let menu = element?.closest?.("[popover]");
        while (menu && !menu.matches(":popover-open")) {
            invoker = this._sources.get(menu) ?? this._buttonOf(menu);
            menu = invoker?.closest("[popover]");
        }
        return invoker;
    }
};

/**
 * Puts the focus where a reader starts in a region whose content arrives piece by piece: a
 * dialog that loads its form, a step of a wizard. The browser focuses what is there at the
 * moment of opening - a window button, or nothing at all - and drops the focus to the page when
 * the focused element is replaced or locked, which leaves a keyboard user outside the region.
 *
 * The reader starts at the first field, and without one at the control the owner names. Fields
 * that arrive later still take the focus until the reader acts; after that the focus stays
 * where the reader put it.
 */
webexpress.webui.FocusEntry = class {
    /**
     * The controls a reader fills in, native ones and the ones the framework builds.
     */
    static FIELD_SELECTOR = [
        "input:not([type='hidden']):not([disabled])",
        "select:not([disabled])",
        "textarea:not([disabled])",
        "[contenteditable='true']",
        ".wx-selection-trigger:not([disabled])",
        "[role='combobox']",
        "[role='option'][tabindex='0']",
        "[role='radio'][tabindex='0']"
    ].join(", ");

    /**
     * Creates the entry of a region.
     * @param {HTMLElement} region - The region the reader enters.
     * @param {function(): HTMLElement|null} fallback - Names the start of a region without a
     *     field; null while there is none yet, which leaves the focus where it is.
     * @param {boolean} [hold=false] - Whether the region keeps the focus until end() is called,
     *     as a dialog does; otherwise the entry is over with the first act of the reader.
     */
    constructor(region, fallback, hold = false) {
        this._region = region;
        this._fallback = fallback;
        this._hold = hold;
        this._onAct = (event) => this._act(event);
        this._onFocus = (event) => this._remember(event.target);
        this._observer = null;
    }

    /**
     * Lets the reader in.
     * @param {boolean} [place=true] - False when something in the region has already been given
     *     the focus on purpose.
     */
    begin(place = true) {
        this.end();
        this._placed = null;
        this._last = place ? null : document.activeElement;
        this._released = false;
        this._observer = new MutationObserver(() => this._follow());
        this._observer.observe(this._region, { childList: true, subtree: true, attributes: true, attributeFilter: ["disabled", "inert"] });
        document.addEventListener("keydown", this._onAct, true);
        document.addEventListener("pointerdown", this._onAct, true);
        this._region.addEventListener("focusin", this._onFocus);
        if (place) { this._place(); }
    }

    /**
     * Stops caring for the focus.
     */
    end() {
        this._observer?.disconnect();
        this._observer = null;
        document.removeEventListener("keydown", this._onAct, true);
        document.removeEventListener("pointerdown", this._onAct, true);
        this._region.removeEventListener("focusin", this._onFocus);
    }

    /**
     * Notes that the reader has taken over.
     * @param {Event} event - The key or the press.
     */
    _act(event) {
        if (!this._hold) {
            this.end();
            return;
        }
        this._placed = null;
        // a press beside every control takes the focus away on purpose
        this._released = event.type === "pointerdown";
    }

    /**
     * Remembers what has the focus, to return to it after it was locked for a moment.
     * @param {HTMLElement} element - The focused element.
     */
    _remember(element) {
        this._last = element;
        this._released = false;
        if (element !== this._placed) { this._placed = null; }
    }

    /**
     * Looks after the focus when the content of the region has changed.
     */
    _follow() {
        const active = document.activeElement;
        const lost = !active || active === document.body;
        if (this._placed) {
            // the reader has not acted yet, so the start is judged anew with all that arrives
            if (lost || active === this._placed) { this._place(); }
            return;
        }
        if (this._released || !lost) { return; }

        if (this._last?.isConnected && this._region.contains(this._last)) {
            // busy, not gone: a form locks its buttons while it saves
            if (this._last.disabled) { return; }
            if (webexpress.webui.FocusEntry._isVisible(this._last)) {
                this._last.focus({ preventScroll: true });
                return;
            }
        }
        this._place();
    }

    /**
     * Puts the focus on the start of the region as it is now.
     */
    _place() {
        const field = Array.from(this._region.querySelectorAll(webexpress.webui.FocusEntry.FIELD_SELECTOR))
            .find((element) => webexpress.webui.FocusEntry._isVisible(element)
                && !element.closest(".modal-footer, [inert], fieldset[disabled]"));
        const target = field ?? this._fallback?.() ?? null;
        if (!target) { return; }

        this._placed = target;
        if (target !== document.activeElement) { target.focus({ preventScroll: this._hold }); }
        // a control that refused the focus is tried again with the next change
        if (this._region.contains(document.activeElement)) { this._placed = document.activeElement; }
    }

    /**
     * Checks whether an element can be seen, and with it whether it can take the focus.
     * @param {HTMLElement} element - The element.
     * @returns {boolean} True when it is rendered and not hidden.
     */
    static _isVisible(element) {
        return typeof element.checkVisibility !== "function" || element.checkVisibility({ visibilityProperty: true });
    }
};

/**
 * Shares native menu lifecycle notifications with selection and suggestion controls.
 */
webexpress.webui.MenuCtrl = class extends webexpress.webui.Ctrl {
    /**
     * Keeps component events in sync with native light dismissal and Escape.
     */
    _initializeMenu(anchor, menu, invoker = anchor) {
        webexpress.webui.NativeMenu.bind(anchor, menu, invoker);
        menu.setAttribute("data-wx-keep-open", "");
        menu.classList.add("wx-native-menu-field");
        menu.addEventListener("beforetoggle", (event) => {
            if (event.target !== menu) { return; }
            this._dispatch(event.newState === "open" ? webexpress.webui.Event.DROPDOWN_SHOW_EVENT
                : webexpress.webui.Event.DROPDOWN_HIDDEN_EVENT, {});
        });
    }
};

/**
 * A utility class for defining and managing event names within the WebExpress UI framework.
 */
webexpress.webui.Event = class {
    /**
     * Announces an applied cookie notice or consent decision.
     */
    static COOKIE_CHANGE_EVENT = "webexpress.webui.cookie.change";

    // Event triggered when the visibility of an element changes.
    static CHANGE_VISIBILITY_EVENT = "webexpress.webui.change.visibility";
    // Event triggered when an element is clicked.
    static CLICK_EVENT = "webexpress.webui.click";
    static CONFIRM_EVENT = "webexpress.webui.confirm";
    // Event triggered when an element is double-clicked.
    static DOUBLE_CLICK_EVENT = "webexpress.webui.dbclick";
    // Event triggered when a filter changes, typically in search or filter controls.
    static CHANGE_FILTER_EVENT = "webexpress.webui.change.filter";
    // Event triggered when a filter definition is added, changed or removed.
    static CHANGE_FILTER_DEFINITION_EVENT = "webexpress.webui.change.filter.definition";
    // Event triggered when the sort, grouping or hierarchy of a quickbar scope changes.
    static CHANGE_ARRANGE_EVENT = "webexpress.webui.change.arrange";
    // Event triggered when a list's own sort button changes its order.
    static SORT_CHANGE_EVENT = "webexpress.webui.list.sorted";
    // Event triggered when a dropdown menu is shown.
    static DROPDOWN_SHOW_EVENT = "webexpress.webui.dropdown.show";
    // Event triggered when a dropdown menu is hidden.
    static DROPDOWN_HIDDEN_EVENT = "webexpress.webui.dropdown.hidden";
    // Event triggered when a favorite changes.
    static CHANGE_FAVORITE_EVENT = "webexpress.webui.change.favorite";
    // Event triggered when columns are reordered in a table control.
    static COLUMN_REORDER_EVENT = "webexpress.webui.table.column.reorder";
    // Event triggered when a search/filter is applied to a column.
    static COLUMN_SEARCH_EVENT = "webexpress.webui.table.column.search"
    // Event triggered when rows are reordered in a table control.
    static ROW_REORDER_EVENT = "webexpress.webui.table.row.reorder";
    // Event triggered when an row is selected.
    static SELECT_ROW_EVENT = "webexpress.webui.table.select.row";
    // Event triggered when the set of chosen items of a multi-selection changes; the detail
    // carries { ids }.
    static SELECTION_CHANGED_EVENT = "webexpress.webui.selection.changed";
    // Event triggered when a table is sorted.
    static TABLE_SORT_EVENT = "webexpress.webui.table.sorted";
    // Event triggered when the value of an input or control changes.
    static CHANGE_VALUE_EVENT = "webexpress.webui.change.value";
    // Event triggered when a field or a form turns from valid to invalid or back.
    static CHANGE_VALIDITY_EVENT = "webexpress.webui.change.validity";
    // Event triggered before a control saves; a listener may cancel it or replace the payload.
    static BEFORE_SAVE_EVENT = "webexpress.webui.save.before";
    // Event triggered when a control has saved and taken what it saved as its new baseline.
    static SAVED_EVENT = "webexpress.webui.saved";
    // Event triggered when a control taking part in a shared document made a local change; the
    // detail carries the transformation steps (see webexpress.webui.ot.js).
    static COLLABORATION_STEPS_EVENT = "webexpress.webui.collaboration.steps";
    // Event triggered when a item is moved.
    static MOVE_EVENT = "webexpress.webui.move";
    // Event triggered when items of the drag-and-drop protocol were dropped on a target; the detail
    // carries { sources, target, effect } (see webexpress.webui.dragdrop.js).
    static DROP_EVENT = "webexpress.webui.drop";
    // Cancelable event that asks a target whether it takes the dragged items; preventing it refuses.
    static DROP_CHECK_EVENT = "webexpress.webui.drop.check";
    // Event triggered when the page changes in a pagination control.
    static CHANGE_PAGE_EVENT = "webexpress.webui.change.page";
    // Event triggered when a modal is shown.
    static MODAL_SHOW_EVENT = "webexpress.webui.modal.show";
    // Event triggered when a modal is hidden.
    static MODAL_HIDE_EVENT = "webexpress.webui.modal.hide";
    // Event triggered when data is requested.
    static DATA_REQUESTED_EVENT = "webexpress.webui.data.requested";
    // Event triggered when data has arrived.
    static DATA_ARRIVED_EVENT = "webexpress.webui.data.arrived";
    // Event triggered when data could not be loaded or persisted.
    static DATA_ERROR_EVENT = "webexpress.webui.data.error";
    // Event triggered when a task starts.
    static TASK_START_EVENT = "webexpress.webui.task.start";
    // Event triggered when a task is updated.
    static TASK_UPDATE_EVENT = "webexpress.webui.task.update";
    // Event triggered when a task is finished.
    static TASK_FINISH_EVENT = "webexpress.webui.task.finish";
    // Event triggered when the size changes.
    static SIZE_CHANGE_EVENT = "webexpress.webui.size.change";
    // Event triggered when an element is hidden.
    static HIDE_EVENT = "webexpress.webui.hide";
    // Event triggered when an element is shown.
    static SHOW_EVENT = "webexpress.webui.show";
    // Event triggered when an element is updated.
    static UPDATED_EVENT = "webexpress.webui.updated";
    // Event triggered when an item is added.
    static ADD_EVENT = "webexpress.webui.add";
    // Event triggered when an item is removed.
    static REMOVE_EVENT = "webexpress.webui.remove";
    // Event triggered when inline editing starts.
    static START_INLINE_EDIT_EVENT = "webexpress.webui.inlineedit.start";
    // Event triggered when inline editing is saved.
    static SAVE_INLINE_EDIT_EVENT = "webexpress.webui.inlineedit.save";
    // Event triggered when inline editing ends (regardless if saved or canceled).
    static END_INLINE_EDIT_EVENT = "webexpress.webui.inlineedit.end";
    // Event triggered when a file is selected.
    static FILE_SELECTED_EVENT = "webexpress.webui.file.selected";
    // Event triggered when a file upload completes successfully.
    static UPLOAD_SUCCESS_EVENT = "webexpress.webui.upload.success";
    // Event triggered when a file upload fails.
    static UPLOAD_ERROR_EVENT = "webexpress.webui.upload.error";
    // Event triggered to indicate upload progress.
    static UPLOAD_PROGRESS_EVENT = "webexpress.webui.upload.progress";
    // Event triggered when a tile search operation is performed.
    static TILE_SEARCH_EVENT = "webexpress.webui.tile.search";
    // Event triggered when tiles are sorted by a specific criterion.
    static TILE_SORT_EVENT = "webexpress.webui.tile.sort";
    // Event triggered when a responsive layout breakpoint changes.
    static BREAKPOINT_CHANGE_EVENT = "webexpress.webui.breakpoint.change";
    // Event triggered when a WebSocket connection is opened.
    static WS_OPEN_EVENT = "webexpress.webui.websocket.open";
    // Event triggered when a WebSocket receives a message.
    static WS_MESSAGE_EVENT = "webexpress.webui.websocket.message";
    // Event triggered when a WebSocket connection is closed.
    static WS_CLOSE_EVENT = "webexpress.webui.websocket.close";
    // Event triggered when a WebSocket error occurs.
    static WS_ERROR_EVENT = "webexpress.webui.websocket.error";
    // Event triggered when an item is selected.
    static SELECT_ITEM_EVENT = "webexpress.webui.select.item";
    // Event triggered to notify external pagination controls about current page/total.
    static UPDATE_PAGINATION_EVENT = "webexpress.webui.update.pagination";
    // Event triggered when a tab is selected.
    static SELECTED_TAB_EVENT = "webexpress.webui.tab.selected";
    // Event triggered when dark mode is toggled.
    static CHANGE_DARKMODE_EVENT = "webexpress.webui.change.darkmode";
    // Event triggered when a service level agreement changes its status.
    static SLA_STATUS_CHANGE_EVENT = "webexpress.webui.sla.status.change";
    // Event triggered when a service level agreement is paused, resumed or settled.
    static SLA_ACTION_EVENT = "webexpress.webui.sla.action";
    // Event triggered when a periodic service level agreement starts its next cycle.
    static SLA_CYCLE_EVENT = "webexpress.webui.sla.cycle";
    // Event triggered when the selection or the active cell of a spreadsheet changes.
    static SPREADSHEET_SELECTION_CHANGED_EVENT = "webexpress.webui.spreadsheet.selection.changed";
    // Event triggered when cells of a spreadsheet changed: by the user, the api, undo, redo or another user.
    static SPREADSHEET_CELL_CHANGED_EVENT = "webexpress.webui.spreadsheet.cell.changed";
    // Event triggered when formulas of a spreadsheet were entered, changed or removed.
    static SPREADSHEET_FORMULA_CHANGED_EVENT = "webexpress.webui.spreadsheet.formula.changed";
    // Event triggered when a recalculation changed results of spreadsheet formulas.
    static SPREADSHEET_CALCULATED_EVENT = "webexpress.webui.spreadsheet.calculated";
    // Event triggered when a sheet was added to a spreadsheet.
    static SPREADSHEET_SHEET_CREATED_EVENT = "webexpress.webui.spreadsheet.sheet.created";
    // Event triggered when a sheet was removed from a spreadsheet.
    static SPREADSHEET_SHEET_DELETED_EVENT = "webexpress.webui.spreadsheet.sheet.deleted";
    // Event triggered when a sheet of a spreadsheet was renamed.
    static SPREADSHEET_SHEET_RENAMED_EVENT = "webexpress.webui.spreadsheet.sheet.renamed";
    // Event triggered when a sheet of a spreadsheet moved to another tab position.
    static SPREADSHEET_SHEET_MOVED_EVENT = "webexpress.webui.spreadsheet.sheet.moved";
    // Event triggered when another sheet of a spreadsheet became the active one.
    static SPREADSHEET_SHEET_ACTIVATED_EVENT = "webexpress.webui.spreadsheet.sheet.activated";
    // Event triggered when rows were inserted into a spreadsheet.
    static SPREADSHEET_ROW_ADDED_EVENT = "webexpress.webui.spreadsheet.row.added";
    // Event triggered when rows were deleted from a spreadsheet.
    static SPREADSHEET_ROW_REMOVED_EVENT = "webexpress.webui.spreadsheet.row.removed";
    // Event triggered when columns were inserted into a spreadsheet.
    static SPREADSHEET_COLUMN_ADDED_EVENT = "webexpress.webui.spreadsheet.column.added";
    // Event triggered when columns were deleted from a spreadsheet.
    static SPREADSHEET_COLUMN_REMOVED_EVENT = "webexpress.webui.spreadsheet.column.removed";
    // Event triggered when a spreadsheet undid a change.
    static SPREADSHEET_UNDO_EVENT = "webexpress.webui.spreadsheet.undo";
    // Event triggered when a spreadsheet redid a change.
    static SPREADSHEET_REDO_EVENT = "webexpress.webui.spreadsheet.redo";
    // Event triggered when editing a spreadsheet cell starts.
    static SPREADSHEET_EDIT_STARTED_EVENT = "webexpress.webui.spreadsheet.edit.started";
    // Event triggered when editing a spreadsheet cell ends, committed or cancelled.
    static SPREADSHEET_EDIT_ENDED_EVENT = "webexpress.webui.spreadsheet.edit.ended";
    // Event triggered when another user of a shared spreadsheet moved their selection.
    static SPREADSHEET_PRESENCE_EVENT = "webexpress.webui.spreadsheet.presence";
    // Event triggered when a change of a shared spreadsheet collided with someone else's.
    static SPREADSHEET_CONFLICT_EVENT = "webexpress.webui.spreadsheet.conflict";
}