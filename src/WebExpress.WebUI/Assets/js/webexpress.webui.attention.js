/**
 * Draws the eye to another control: rings, a thin and a thick one in turn, run outwards from its
 * center until they have run often enough or the user has reached the control.
 * The host lies in the top layer, anchored to the target, so neither the markup nor the layout of
 * the target changes and no scrolling ancestor cuts the rings off.
 * The following events are triggered:
 * - webexpress.webui.Event.SHOW_EVENT
 * - webexpress.webui.Event.HIDE_EVENT
 */
webexpress.webui.AttentionCtrl = class extends webexpress.webui.Ctrl {
    static DEFAULT_RINGS = 3;
    static MAX_RINGS = 5;
    static DEFAULT_DURATION = 1200;
    static DEFAULT_REPEAT = 3;

    static _nextId = 0;

    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element associated with the instance.
     */
    constructor(element) {
        super(element);

        const ctrl = webexpress.webui.AttentionCtrl;

        this._selector = element.dataset.target || "";
        this._rings = Math.min(Math.floor(this._positive(element.dataset.rings, ctrl.DEFAULT_RINGS)) || 1, ctrl.MAX_RINGS);
        this._duration = this._positive(element.dataset.duration, ctrl.DEFAULT_DURATION);
        // zero is a value of its own here: the rings run until the target is reached
        this._repeat = element.dataset.repeat === "0"
            ? 0
            : Math.ceil(this._positive(element.dataset.repeat, ctrl.DEFAULT_REPEAT));
        const initialHidden = element.dataset.initialHidden === "true";

        ["data-target", "data-rings", "data-duration", "data-repeat", "data-initial-hidden"]
            .forEach((attr) => element.removeAttribute(attr));

        this._anchorName = "--wx-attention-" + (++ctrl._nextId);
        this._target = null;
        this._observer = null;
        this._timer = null;
        this._visible = false;
        this._onReached = () => this.hide();
        this._onKeyDown = (e) => {
            // a target that had the focus from the start is reached by typing into it
            if (e.key === "Escape" || this._target.contains(e.target)) {
                this.hide();
            }
        };

        element.classList.add("wx-attention");
        element.classList.toggle("wx-attention-odd", this._rings % 2 === 1);
        element.setAttribute("aria-hidden", "true");
        // manual, because an open menu must survive the rings and the rings a click elsewhere
        element.setAttribute("popover", "manual");
        element.style.setProperty("position-anchor", this._anchorName);
        element.style.setProperty("--wx-attention-rings", String(this._rings));
        element.style.setProperty("--wx-attention-duration", `${this._duration}ms`);
        element.style.setProperty("--wx-attention-repeat", this._repeat === 0 ? "infinite" : String(this._repeat));
        element.replaceChildren(...Array.from({ length: this._rings }, (_, index) => this._createRing(index)));

        if (!initialHidden) {
            this.show();
        }
    }

    /**
     * Returns whether the rings are running. They are not while they wait for a target that is
     * out of sight.
     * @returns {boolean} True while the rings run.
     */
    get isVisible() {
        return this._visible;
    }

    /**
     * Draws the eye to the target, from the first ring on if the rings are running already.
     * The target is looked up on every call, because a control may have been built or replaced
     * since the last one. Without a target nothing happens.
     */
    show() {
        this.hide();

        const target = this._selector ? document.querySelector(this._selector) : null;
        if (!target) {
            return;
        }

        this._target = target;
        const anchors = target.style.getPropertyValue("anchor-name");
        target.style.setProperty("anchor-name", [anchors, this._anchorName].filter(Boolean).join(", "));

        // rings that ran while the target was scrolled away or in a closed tab would be lost
        const observer = new IntersectionObserver((entries) => {
            // a report queued before the observer was disconnected still arrives
            if (this._observer === observer && entries.some((entry) => entry.isIntersecting)) {
                this._run();
            }
        });
        this._observer = observer;
        observer.observe(target);
    }

    /**
     * Stops the rings, or the wait for the target to come into sight.
     */
    hide() {
        if (this._stop()) {
            this._dispatch(webexpress.webui.Event.HIDE_EVENT, {});
        }
    }

    /**
     * Stops the rings if they run or wait for the target, and starts them otherwise.
     */
    toggle() {
        this._target ? this.hide() : this.show();
    }

    /**
     * Releases the target and everything that watches it.
     */
    destroy() {
        this._stop();
        super.destroy();
    }

    /**
     * Starts the rings once the target is in sight.
     */
    _run() {
        this._observer.disconnect();
        this._observer = null;

        // the host may have left the page while the target was out of sight
        if (!this._element.isConnected) {
            this._stop();
            return;
        }

        this._element.showPopover();
        this._visible = true;
        // not before the rings run: a dialog that opens focuses its first control by itself, which
        // is no sign that the user has reached it. capture, so a control that keeps its events to
        // itself still counts as reached
        this._target.addEventListener("click", this._onReached, true);
        this._target.addEventListener("focusin", this._onReached, true);
        document.addEventListener("keydown", this._onKeyDown, true);
        if (this._repeat > 0) {
            // a timer rather than animationend, which reduced motion never raises; the last
            // ring starts later than the first one and has to run out as well
            const lag = this._duration * (this._rings - 1) / this._rings;
            this._timer = setTimeout(() => this.hide(), this._duration * this._repeat + lag);
        }
        this._dispatch(webexpress.webui.Event.SHOW_EVENT, {});
    }

    /**
     * Takes back everything show() has set up.
     * @returns {boolean} True if the rings were running.
     */
    _stop() {
        const visible = this._visible;

        clearTimeout(this._timer);
        this._timer = null;
        this._observer?.disconnect();
        this._observer = null;
        this._visible = false;
        document.removeEventListener("keydown", this._onKeyDown, true);

        if (this._target) {
            this._target.removeEventListener("click", this._onReached, true);
            this._target.removeEventListener("focusin", this._onReached, true);
            this._releaseAnchor(this._target);
            this._target = null;
        }
        if (this._element.matches(":popover-open")) {
            this._element.hidePopover();
        }

        return visible;
    }

    /**
     * Removes the own anchor name only, because menus and tooltips anchor to the same element.
     * @param {HTMLElement} target - The target the rings ran around.
     */
    _releaseAnchor(target) {
        const anchors = target.style.getPropertyValue("anchor-name")
            .split(",")
            .map((name) => name.trim())
            .filter((name) => name && name !== this._anchorName);

        if (anchors.length > 0) {
            target.style.setProperty("anchor-name", anchors.join(", "));
        } else {
            target.style.removeProperty("anchor-name");
        }
    }

    /**
     * Creates a ring that knows its place in the sequence, from which the stylesheet derives
     * when it starts.
     * @param {number} index - The position of the ring, starting at zero.
     * @returns {HTMLElement} The ring.
     */
    _createRing(index) {
        const ring = document.createElement("span");
        ring.className = "wx-attention-ring";
        ring.classList.toggle("wx-attention-ring-thick", index % 2 === 1);
        ring.style.setProperty("--wx-attention-index", String(index));
        return ring;
    }

    /**
     * Reads a number from an attribute, which may be missing or malformed.
     * @param {string} value - The attribute value.
     * @param {number} fallback - The number to use instead.
     * @returns {number} A positive number.
     */
    _positive(value, fallback) {
        const number = Number(value);
        return number > 0 && Number.isFinite(number) ? number : fallback;
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-webui-attention", webexpress.webui.AttentionCtrl);
