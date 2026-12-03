/**
 * Slots, the client side counterpart of the sections fragments are rendered into.
 *
 * A fragment fills a section while the server renders the page; a control fills a slot
 * once it lives in the browser, with a node it built itself (a view switch, a pager, a
 * toolbar), which a fragment could not carry. A slot is any element marked with
 * data-wx-slot="<name>", named after the section it stands for where there is one; a
 * control that renders its DOM from state marks the slot keep, so the nodes placed in it
 * survive the next render.
 *
 * A contribution is addressed by a target:
 * - slot:<name>  the slot of that name the nearest enclosing scope offers. A scope is an
 *                element marked data-wx-slot-scope (a tab control is one); slots outside
 *                every scope belong to the document. So a view inside a tab reaches the
 *                header of that tab, and a view in a nested tab the innermost one, without
 *                knowing any id.
 * - any other    a css selector, resolved in the document, such as #page-tools.
 *
 * A contribution is shown while its source is: the source keeps its place in the
 * layout, and once it has no box (its tab pane is not the active one, its dialog is
 * closed, its section is collapsed) the contribution is hidden with it. The slot is
 * marked data-wx-slot-occupied while it shows at least one contribution. Several
 * contributions stand in the order given, then in the document order of their sources.
 */
webexpress.webui.Slot = new class {

    // the contributions placed, by their wrapper
    _contributions = new Map();

    // one observer for every source; it reports a box that appears or disappears
    _observer = typeof ResizeObserver === "function"
        ? new ResizeObserver((entries) => this._onResize(entries))
        : null;

    /**
     * Creates the registry. Besides the boxes it follows the announced changes of
     * visibility, which also catch a source that had no size before it was hidden.
     */
    constructor() {
        const refresh = () => this.refresh();

        document.addEventListener(webexpress.webui.Event.SELECTED_TAB_EVENT, refresh);
        document.addEventListener(webexpress.webui.Event.CHANGE_VISIBILITY_EVENT, refresh);
    }

    /**
     * Shows or hides every contribution with its source again and releases those whose
     * source left the document.
     */
    refresh() {
        for (const entry of Array.from(this._contributions.values())) {
            if (!entry.source.isConnected) {
                this._release(entry.wrapper);
            } else {
                this._update(entry);
            }
        }
    }

    /**
     * Resolves a target from a source.
     * @param {HTMLElement} source - The element the contribution belongs to.
     * @param {string} target - slot:<name>, or a css selector.
     * @returns {HTMLElement|null} The target element, or null when there is none.
     */
    resolve(source, target) {
        const value = (target || "").trim();
        if (value === "") {
            return null;
        }

        if (!value.startsWith("slot:")) {
            try {
                return document.querySelector(value);
            } catch {
                return null;
            }
        }

        const name = value.substring(5).trim();
        if (name === "" || !source) {
            return null;
        }

        const selector = `[data-wx-slot="${CSS.escape(name)}"]`;
        const owns = (scope) => (slot) => slot.closest("[data-wx-slot-scope]") === scope && !source.contains(slot);

        // the nearest scope offering the slot wins
        for (let scope = source.parentElement ? source.parentElement.closest("[data-wx-slot-scope]") : null;
            scope !== null;
            scope = scope.parentElement ? scope.parentElement.closest("[data-wx-slot-scope]") : null) {
            const slot = Array.from(scope.querySelectorAll(selector)).find(owns(scope));
            if (slot) {
                return slot;
            }
        }

        // then the slots of the document, which lie outside every scope
        return Array.from(document.querySelectorAll(selector)).find(owns(null)) || null;
    }

    /**
     * Places a node into a target. The node is moved, so its listeners and the control
     * behind it stay with it.
     * @param {HTMLElement} source - The element the contribution belongs to; the
     *     contribution is shown while the source is.
     * @param {string} target - slot:<name>, or a css selector.
     * @param {Node} node - The node to place.
     * @param {object} [options] - order: a number that ranks the contribution among the
     *     others of the slot, lower first (default 0).
     * @returns {object|null} The handle { slot, element, release() }, or null when the
     *     target does not exist, in which case the node is left where it is.
     */
    contribute(source, target, node, options = {}) {
        const slot = this.resolve(source, target);
        if (!slot || !node) {
            return null;
        }

        const wrapper = document.createElement("div");
        wrapper.className = "wx-slot-item";
        const order = Number(options.order);
        wrapper.dataset.wxSlotOrder = String(Number.isFinite(order) ? order : 0);
        wrapper.appendChild(node);

        const entry = { source: source, slot: slot, wrapper: wrapper };
        this._contributions.set(wrapper, entry);
        this._insert(entry);
        this._update(entry);

        if (this._observer) {
            this._observer.observe(source);
        }

        return {
            slot: slot,
            element: wrapper,
            release: () => this._release(wrapper)
        };
    }

    /**
     * Inserts the wrapper of a contribution at its place among the others of its slot.
     * @param {object} entry - The contribution.
     */
    _insert(entry) {
        const order = Number(entry.wrapper.dataset.wxSlotOrder);
        const next = Array.from(entry.slot.children).find((child) => {
            const other = this._contributions.get(child);
            if (!other || other === entry) {
                return false;
            }
            const otherOrder = Number(child.dataset.wxSlotOrder);
            if (otherOrder !== order) {
                return otherOrder > order;
            }
            // equal rank: the source that comes later in the document stands later
            return (entry.source.compareDocumentPosition(other.source) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0;
        });

        entry.slot.insertBefore(entry.wrapper, next || null);
    }

    /**
     * Takes a contribution out of its slot.
     * @param {HTMLElement} wrapper - The wrapper of the contribution.
     */
    _release(wrapper) {
        const entry = this._contributions.get(wrapper);
        if (!entry) {
            return;
        }

        this._contributions.delete(wrapper);
        if (wrapper.parentNode) {
            wrapper.parentNode.removeChild(wrapper);
        }

        if (this._observer && !Array.from(this._contributions.values()).some((other) => other.source === entry.source)) {
            this._observer.unobserve(entry.source);
        }

        this._mark(entry.slot);
    }

    /**
     * Follows the boxes of the sources: a contribution whose source left the document
     * is released, the others are shown or hidden with their source.
     * @param {Array<ResizeObserverEntry>} entries - The observed changes.
     */
    _onResize(entries) {
        const sources = new Set(entries.map((e) => e.target));

        for (const entry of Array.from(this._contributions.values())) {
            if (!sources.has(entry.source)) {
                continue;
            }
            if (!entry.source.isConnected) {
                this._release(entry.wrapper);
            } else {
                this._update(entry);
            }
        }
    }

    /**
     * Shows or hides a contribution with its source.
     * @param {object} entry - The contribution.
     */
    _update(entry) {
        // an element without a box (display: none on itself or an ancestor) has no client rects
        entry.wrapper.hidden = entry.source.getClientRects().length === 0;

        this._mark(entry.slot);
    }

    /**
     * Marks a slot as occupied while it shows at least one contribution.
     * @param {HTMLElement} slot - The slot.
     */
    _mark(slot) {
        const occupied = Array.from(slot.children).some((child) => this._contributions.has(child) && !child.hidden);

        slot.toggleAttribute("data-wx-slot-occupied", occupied);
    }
};
