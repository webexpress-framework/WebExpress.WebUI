/**
 * Keeps how the records of a quickbar scope are arranged: their order (sort), the
 * sections they fall into (group) and the tree they form (hierarchy). It is the
 * sibling of the filter registry, which keeps which records are visible; a quickbar
 * writes both, and every table or list bound to the scope follows them.
 *
 * A scope's arrangement is one option per facet, chosen from the options its bar
 * defined. Options are view configuration only - a hierarchy option names the field
 * that holds the parent, not a relation of the data model - so the same records can
 * be rearranged without the data knowing.
 */
webexpress.webui.ArrangeRegistry = new class ArrangeRegistry {
    static FACETS = ["sort", "group", "hierarchy"];

    /** @type {Map<string, ArrangeRegistry>} The registries shared by controls in each scope. */
    _scopes = new Map();

    /**
     * Creates a registry with an independent persistence key.
     * @param {string} [scope=""] The scope associated with this registry.
     */
    constructor(scope = "") {
        this.scope = scope;
        this._options = { sort: new Map(), group: new Map(), hierarchy: new Map() };
        this._state = { sort: null, group: null, hierarchy: null };
        // the option a bar activates on the first visit, before the user chose anything
        this._defaults = { sort: null, group: null, hierarchy: null };
        // the option chosen last, which a toggle brings back after lifting the facet
        this._last = { sort: null, group: null, hierarchy: null };
        // the facets the user decided - none included - which a default no longer overrides
        this._chosen = new Set();
        // the options the user marked as favorites per facet, read from the storage on first use
        this._favorites = null;
        this._storageKey = scope ? `wx_quickbar:${scope}` : "wx_quickbar";
        this._saveTimer = null;
        this._debounceTime = 300;
    }

    /**
     * Resolves the registry of the scope an element carries or inherits, the same rule
     * the filter registry follows, so a bar and its readers always share both registries.
     * @param {HTMLElement} element - The bar, action or bound control.
     * @returns {ArrangeRegistry} The registry of the scope or the document-wide one.
     */
    forElement(element) {
        const scope = element?.closest?.("[data-wx-quickbar-scope]")?.getAttribute("data-wx-quickbar-scope") || "";

        if (!scope) {
            return this;
        }

        if (!this._scopes.has(scope)) {
            this._scopes.set(scope, new ArrangeRegistry(scope));
        }

        return this._scopes.get(scope);
    }

    /**
     * Adds options a bar offers for one facet. An option is
     * { id, label, icon, field, dir } for sort, { id, label, icon, field } for group and
     * { id, label, icon, parent } for hierarchy, where parent names the field holding the
     * parent id(s).
     * @param {string} facet - "sort", "group" or "hierarchy".
     * @param {Array<object>} options - The options.
     */
    defineOptions(facet, options) {
        const known = this._options[facet];

        if (!known || !Array.isArray(options)) {
            return;
        }

        for (const option of options) {
            if (option && option.id) {
                known.set(String(option.id), this._normalize(facet, option));
            }
        }
    }

    /**
     * Drops options of a facet a bar no longer offers, for example a hierarchy the user
     * deleted. An active option that is dropped is lifted.
     * @param {string} facet - "sort", "group" or "hierarchy".
     * @param {Array<string>} ids - The ids of the options to drop.
     */
    removeOptions(facet, ids) {
        const known = this._options[facet];

        if (!known || !Array.isArray(ids)) {
            return;
        }

        for (const id of ids) {
            known.delete(String(id));
        }

        if (this._state[facet] && !known.has(this._state[facet].id)) {
            this.set(facet, null);
        }
    }

    /**
     * Names the option a facet takes on the first visit. It applies once the option is known
     * and only while the user has not chosen for the facet; choosing none counts as a choice.
     * @param {string} facet - "sort", "group" or "hierarchy".
     * @param {string|null} id - The option id, or null for no default.
     */
    setDefault(facet, id) {
        if (facet in this._defaults) {
            this._defaults[facet] = id ? String(id) : null;
        }
    }

    /**
     * Switches a facet off, remembering its option, or on again with the option chosen last,
     * else the default, else the first option offered.
     * @param {string} facet - "sort", "group" or "hierarchy".
     */
    toggle(facet) {
        const known = this._options[facet];

        if (!known) {
            return;
        }

        if (this._state[facet]) {
            this.set(facet, null);
            return;
        }

        const candidates = [this._last[facet], this._defaults[facet], known.keys().next().value];
        const id = candidates.find((x) => x && known.has(x) && !known.get(x).adhoc);

        if (id) {
            this.set(facet, id);
        }
    }

    /**
     * Returns the option a toggle would bring back.
     * @param {string} facet - The facet.
     * @returns {string|null} The option id.
     */
    getLast(facet) {
        return this._last[facet] ?? null;
    }

    /**
     * Returns the options of a facet in the order they were defined.
     * @param {string} facet - The facet.
     * @returns {Array<object>} The options.
     */
    getOptions(facet) {
        return Array.from(this._options[facet]?.values() || []);
    }

    /**
     * Returns the active option of a facet, resolved against its definition and, for
     * sort, carrying the chosen direction.
     * @param {string} facet - The facet.
     * @returns {object|null} The active option or null.
     */
    get(facet) {
        const active = this._state[facet];

        if (!active) {
            return null;
        }

        const option = this._options[facet].get(active.id);

        if (!option) {
            return null;
        }

        return facet === "sort" ? { ...option, dir: active.dir } : { ...option };
    }

    /**
     * Returns the active option of every facet.
     * @returns {{sort: object|null, group: object|null, hierarchy: object|null}} The arrangement.
     */
    getState() {
        return { sort: this.get("sort"), group: this.get("group"), hierarchy: this.get("hierarchy") };
    }

    /**
     * Chooses the option of a facet, or none with a null id. A sort a table header asks
     * for has no option of the bar, so an option object is accepted and defined on the
     * fly; it is not restored on the next visit, because the bar does not offer it.
     * @param {string} facet - The facet.
     * @param {string|object|null} option - The option id, an ad-hoc option or null.
     * @param {string} [dir] - For sort: "asc" or "desc"; the option's default otherwise.
     */
    set(facet, option, dir) {
        if (!this._options[facet]) {
            return;
        }

        let id = option;

        if (option && typeof option === "object") {
            id = String(option.id);

            if (!this._options[facet].has(id)) {
                this._options[facet].set(id, { ...this._normalize(facet, option), adhoc: true });
            }
        }

        let next = null;

        if (id != null && id !== "" && this._options[facet].has(String(id))) {
            id = String(id);
            next = facet === "sort"
                ? { id, dir: this._direction(dir ?? this._options.sort.get(id).dir) }
                : { id };
        }

        // an explicit choice - none included - is remembered as one, so a default the bar
        // names does not come back on the next visit; an ad-hoc header sort is not a choice
        // of the bar and leaves the default of the facet alone
        if (!(next && this._options[facet].get(next.id)?.adhoc)) {
            this._chosen.add(facet);
        }

        if (next && !this._options[facet].get(next.id)?.adhoc) {
            this._last[facet] = next.id;
        }

        if (this._same(this._state[facet], next)) {
            this._scheduleSave();
            return;
        }

        this._state[facet] = next;
        this._scheduleSave();
        this._notify(facet);
    }

    /**
     * Clears every facet, which leaves the records in their source order, flat and ungrouped.
     */
    clear() {
        for (const facet of ArrangeRegistry.FACETS) {
            this.set(facet, null);
        }
    }

    /**
     * Restores the remembered arrangement once the bar has defined its options. Only
     * options the bar still offers come back, so a removed or tampered entry falls back
     * to none; the change is announced only when the restore changed anything, because
     * every announcement rearranges or re-queries each bound control.
     */
    init() {
        const saved = this._readState();
        const changed = [];
        const last = saved.last && typeof saved.last === "object" ? saved.last : {};

        for (const facet of ArrangeRegistry.FACETS) {
            if (typeof last[facet] === "string" && !this._last[facet]) {
                this._last[facet] = last[facet];
            }

            // a facet the user switched off is stored as null: a decision, not an absence
            if (Object.prototype.hasOwnProperty.call(saved, facet)) {
                this._chosen.add(facet);
            }

            const entry = saved[facet];
            const id = typeof entry === "string" ? entry : entry && typeof entry.id === "string" ? entry.id : null;
            const option = id ? this._options[facet].get(id) : null;

            if (!option || option.adhoc) {
                // without a decision of the user the bar's default applies, once it is offered
                const fallback = this._defaults[facet];

                if (!this._chosen.has(facet) && !this._state[facet] && fallback && this._options[facet].has(fallback)) {
                    this._state[facet] = facet === "sort"
                        ? { id: fallback, dir: this._options.sort.get(fallback).dir }
                        : { id: fallback };
                    this._last[facet] = this._last[facet] || fallback;
                    changed.push(facet);
                }

                continue;
            }

            const next = facet === "sort" ? { id, dir: this._direction(entry.dir ?? option.dir) } : { id };
            this._last[facet] = this._last[facet] || id;

            if (!this._same(this._state[facet], next)) {
                this._state[facet] = next;
                changed.push(facet);
            }
        }

        for (const facet of changed) {
            this._notify(facet);
        }
    }

    /**
     * Makes a bound control follow the arrangement of its scope: each change calls the
     * control's setter for the facet, and an arrangement that is already chosen is applied
     * once on the next microtask, after the control has finished constructing.
     * @param {HTMLElement} element - The bound control's host.
     * @param {Function} resolve - Returns the control instance, or null while there is none.
     * @returns {Function} Removes the subscription.
     */
    follow(element, resolve) {
        const registry = this.forElement(element);
        const setters = { sort: "setSort", group: "setGroup", hierarchy: "setHierarchy" };

        const apply = (facet) => {
            const instance = element.isConnected === false ? null : resolve();
            const setter = instance && instance[setters[facet]];

            if (typeof setter === "function") {
                setter.call(instance, registry.get(facet));
            }
        };

        const onChange = (event) => {
            if ((event.detail?.scope || "") !== registry.scope || !setters[event.detail.facet]) {
                return;
            }

            // a refresh keeps the choice, so the setter would find nothing to change; the
            // control re-queries instead
            const instance = event.detail.refresh && element.isConnected !== false ? resolve() : null;

            if (instance && typeof instance.load === "function") {
                instance.load();
            } else {
                apply(event.detail.facet);
            }
        };

        document.addEventListener(webexpress.webui.Event.CHANGE_ARRANGE_EVENT, onChange);

        const active = ArrangeRegistry.FACETS.filter((facet) => registry._state[facet]);

        if (active.length) {
            queueMicrotask(() => active.forEach(apply));
        }

        return () => document.removeEventListener(webexpress.webui.Event.CHANGE_ARRANGE_EVENT, onChange);
    }

    /**
     * Answers whether the user marked an option as favorite.
     * @param {string} facet - "sort", "group" or "hierarchy".
     * @param {string} id - The option id.
     * @returns {boolean} True when the option is a favorite.
     */
    isFavorite(facet, id) {
        return this._favoritesOf(facet).has(String(id));
    }

    /**
     * Returns the ids of the user's favorite options, in the order they were marked. An id
     * the bar no longer offers stays remembered and is simply not listed.
     * @param {string} facet - "sort", "group" or "hierarchy".
     * @returns {Array<string>} The ids.
     */
    getFavorites(facet) {
        return Array.from(this._favoritesOf(facet));
    }

    /**
     * Marks an option as favorite or removes it from the favorites, and remembers the choice
     * across visits. A favorite changes how a menu lists the option, not the arrangement, so no
     * change is announced.
     * @param {string} facet - "sort", "group" or "hierarchy".
     * @param {string} id - The option id.
     * @returns {boolean} Whether the option is a favorite now.
     */
    toggleFavorite(facet, id) {
        const favorites = this._favoritesOf(facet);
        const key = String(id);

        if (favorites.has(key)) {
            favorites.delete(key);
        } else {
            favorites.add(key);
        }

        this._scheduleSave();

        return favorites.has(key);
    }

    /**
     * Returns the favorite ids of a facet, reading every facet's from the storage once.
     * Preferences saved before the favorites were named so are read from `starred`.
     * @param {string} facet - The facet.
     * @returns {Set<string>} The favorite ids.
     */
    _favoritesOf(facet) {
        if (!this._favorites) {
            const state = this._readState();
            const saved = state.favorites || state.starred;
            this._favorites = {};

            for (const name of ArrangeRegistry.FACETS) {
                const ids = saved && Array.isArray(saved[name]) ? saved[name] : [];
                this._favorites[name] = new Set(ids.filter((x) => typeof x === "string"));
            }
        }

        return this._favorites[facet] || new Set();
    }

    /**
     * Normalizes an option so the facets read the same shape whatever the source.
     * @param {string} facet - The facet.
     * @param {object} option - The option as authored.
     * @returns {object} The normalized option.
     */
    _normalize(facet, option) {
        return {
            id: String(option.id),
            label: option.label || option.name || option.text || String(option.id),
            icon: option.icon || null,
            field: option.field || (facet === "hierarchy" ? null : String(option.id)),
            dir: facet === "sort" ? this._direction(option.dir) : undefined,
            parent: facet === "hierarchy" ? option.parent || option.field || null : undefined,
            // an option the user defined, which the bar offers to edit
            custom: option.custom === true || option.custom === "true",
            // the heading the option is listed under in a menu, or null
            section: option.section || null
        };
    }

    /**
     * Reads a direction, defaulting to ascending.
     * @param {string} dir - The direction as given.
     * @returns {string} "asc" or "desc".
     */
    _direction(dir) {
        return String(dir).toLowerCase() === "desc" ? "desc" : "asc";
    }

    /**
     * Compares two facet states.
     * @param {object|null} a - The one state.
     * @param {object|null} b - The other state.
     * @returns {boolean} True when both choose the same option and direction.
     */
    _same(a, b) {
        return (a?.id ?? null) === (b?.id ?? null) && (a?.dir ?? null) === (b?.dir ?? null);
    }

    /**
     * Announces a facet again although its choice is unchanged, so every reader re-queries:
     * the chosen option kept its id while the server changed what it stands for (a stored
     * hierarchy path that was edited). The event carries <c>refresh: true</c>; a quickbar
     * re-queries its ViewState as on any change, and a control that follows the scope loads
     * anew instead of calling its setter.
     * @param {string} facet - "sort", "group" or "hierarchy".
     */
    refresh(facet) {
        if (!this._options[facet]) {
            return;
        }

        this._notify(facet, true);
    }

    /**
     * Announces the change of one facet. The full arrangement travels along, so a reader
     * that re-queries a server can send every facet at once.
     * @param {string} facet - The facet that changed.
     * @param {boolean} [refresh] - Whether the choice is unchanged and only to be applied anew.
     */
    _notify(facet, refresh = false) {
        document.dispatchEvent(new CustomEvent(webexpress.webui.Event.CHANGE_ARRANGE_EVENT, {
            detail: { scope: this.scope, facet, arrange: this.getState(), refresh },
            bubbles: true
        }));
    }

    /**
     * Debounces changes to avoid repeated synchronous storage writes.
     */
    _scheduleSave() {
        clearTimeout(this._saveTimer);
        this._saveTimer = setTimeout(() => this._persistState(), this._debounceTime);
    }

    /**
     * Remembers the arrangement across visits without sending it with HTTP requests. An
     * ad-hoc sort is left out, because no bar offers it on the next visit.
     */
    _persistState() {
        const state = {};
        const last = {};

        for (const facet of ArrangeRegistry.FACETS) {
            const active = this._state[facet];

            if (active && !this._options[facet].get(active.id)?.adhoc) {
                state[facet] = active;
            } else if (this._chosen.has(facet) && !active) {
                // switched off by the user: kept as a decision so no default returns
                state[facet] = null;
            }

            if (this._last[facet]) {
                last[facet] = this._last[facet];
            }
        }

        if (Object.keys(last).length) {
            state.last = last;
        }

        // the favorites are read before they are written, so a save never drops them
        const favorites = {};

        for (const facet of ArrangeRegistry.FACETS) {
            const ids = Array.from(this._favoritesOf(facet));

            if (ids.length) {
                favorites[facet] = ids;
            }
        }

        if (Object.keys(favorites).length) {
            state.favorites = favorites;
        }

        webexpress.webui.LocalStorage.setJson(this._storageKey, state);
    }

    /**
     * Ignores damaged preferences so the arrangement starts from none.
     * @returns {object} The remembered arrangement.
     */
    _readState() {
        const value = webexpress.webui.LocalStorage.getJson(this._storageKey);

        return value && typeof value === "object" && !Array.isArray(value) ? value : {};
    }
}();

/**
 * Arranges records for display: builds a hierarchy from parent links, orders each level
 * and splits the top level into groups. The functions are pure and work on view nodes
 * { item, children, context, seq }, never on the records, so a control can rebuild its
 * view from the unchanged source whenever the arrangement or the data changes.
 */
webexpress.webui.Arrange = class {
    // a dependency graph expanded into a tree can grow quickly; past this depth the
    // chain is cut rather than rendered
    static MAX_DEPTH = 64;

    static _collator = new Intl.Collator(undefined, { numeric: true, sensitivity: "base" });

    /**
     * Wraps records into view nodes, following their authored nesting.
     * @param {Array<object>} items - The records in source order.
     * @param {Function} [childrenOf] - Returns the authored children of a record.
     * @returns {Array<object>} The view nodes.
     */
    static nodes(items, childrenOf) {
        let seq = 0;

        const wrap = (item) => ({
            item,
            seq: seq++,
            context: false,
            children: (childrenOf ? childrenOf(item) || [] : []).map(wrap)
        });

        return (items || []).map(wrap);
    }

    /**
     * Builds a forest from flat records and their parent links. Records that match are
     * shown together with every ancestor, an ancestor that does not match marked as
     * context, so the path to a match stays visible when a filter hides the parent.
     * A record with several parents appears under each of them, and a cycle is cut where
     * it would return to a record already on the path.
     * @param {Array<object>} items - All records, matching or not, in source order.
     * @param {object} spec - { idOf, parentsOf, matches }.
     * @returns {Array<object>} The roots as view nodes.
     */
    static hierarchy(items, spec) {
        const idOf = spec.idOf;
        const parentsOf = (item) => this._list(spec.parentsOf(item));
        const matches = spec.matches || (() => true);
        const byId = new Map();
        const order = new Map();

        (items || []).forEach((item, index) => {
            const id = String(idOf(item));

            if (!byId.has(id)) {
                byId.set(id, item);
                order.set(id, index);
            }
        });

        const included = new Set();
        const pending = [];

        for (const [id, item] of byId) {
            if (matches(item)) {
                included.add(id);
                pending.push(id);
            }
        }

        while (pending.length) {
            for (const parent of parentsOf(byId.get(pending.pop()))) {
                if (byId.has(parent) && !included.has(parent)) {
                    included.add(parent);
                    pending.push(parent);
                }
            }
        }

        const children = new Map();
        const roots = [];

        for (const id of byId.keys()) {
            if (!included.has(id)) {
                continue;
            }

            const parents = parentsOf(byId.get(id)).filter((p) => p !== id && included.has(p));

            if (!parents.length) {
                roots.push(id);
            }

            for (const parent of parents) {
                if (!children.has(parent)) {
                    children.set(parent, []);
                }

                children.get(parent).push(id);
            }
        }

        const reached = new Set();

        const build = (id, path) => {
            reached.add(id);
            const next = new Set(path).add(id);
            const item = byId.get(id);

            return {
                item,
                seq: order.get(id),
                context: !matches(item),
                children: next.size > this.MAX_DEPTH
                    ? []
                    : (children.get(id) || []).filter((c) => !next.has(c)).map((c) => build(c, next))
            };
        };

        const forest = roots.map((id) => build(id, new Set()));

        // records that only reach each other through a cycle have no root; the first of
        // each such ring becomes one, so no match disappears
        for (const id of byId.keys()) {
            if (included.has(id) && !reached.has(id)) {
                forest.push(build(id, new Set()));
            }
        }

        return forest.sort((a, b) => a.seq - b.seq);
    }

    /**
     * Orders every level of a forest by a field. Without a field or direction the source
     * order is restored, which is why each node keeps its sequence number. Records
     * without a value come last in either direction.
     * @param {Array<object>} nodes - The view nodes.
     * @param {object|null} spec - { field, dir } or null.
     * @param {Function} valueOf - Reads a field of a record.
     * @returns {Array<object>} New view nodes, ordered.
     */
    static sort(nodes, spec, valueOf) {
        const field = spec && spec.field;
        const factor = spec && String(spec.dir).toLowerCase() === "desc" ? -1 : 1;

        const compare = (a, b) => {
            if (!field) {
                return a.seq - b.seq;
            }

            const x = this._text(valueOf(a.item, field));
            const y = this._text(valueOf(b.item, field));

            if (x === "" || y === "") {
                return x === y ? a.seq - b.seq : x === "" ? 1 : -1;
            }

            return factor * this._collator.compare(x, y) || a.seq - b.seq;
        };

        const order = (list) => list
            .map((node) => ({ ...node, children: order(node.children || []) }))
            .sort(compare);

        return order(nodes || []);
    }

    /**
     * Splits the top level into groups by a field, keeping the order of the nodes within
     * each group. A field with several values puts the node into each group; nodes
     * without a value are collected in a last group with an empty key.
     * @param {Array<object>} nodes - The view nodes, already ordered.
     * @param {string} field - The field to group by.
     * @param {Function} valueOf - Reads a field of a record.
     * @returns {Array<{key: string, label: string, count: number, nodes: Array<object>}>} The groups.
     */
    static group(nodes, field, valueOf) {
        const groups = new Map();

        for (const node of nodes || []) {
            const keys = this._list(valueOf(node.item, field));

            for (const key of keys.length ? keys : [""]) {
                if (!groups.has(key)) {
                    groups.set(key, { key, label: key, count: 0, nodes: [] });
                }

                const group = groups.get(key);
                group.nodes.push(node);
                group.count++;
            }
        }

        return Array.from(groups.values()).sort((a, b) => {
            if (a.key === "" || b.key === "") {
                return a.key === "" ? 1 : -1;
            }

            return this._collator.compare(a.label, b.label);
        });
    }

    /**
     * Flattens a forest in display order, as the rows of a table or list are laid out.
     * @param {Array<object>} nodes - The view nodes.
     * @param {Function} [expanded] - Tells whether a node's children are shown.
     * @returns {Array<{node: object, depth: number}>} The visible nodes with their depth.
     */
    static flatten(nodes, expanded) {
        const rows = [];

        const walk = (list, depth) => {
            for (const node of list) {
                rows.push({ node, depth });

                if (node.children.length && (!expanded || expanded(node))) {
                    walk(node.children, depth + 1);
                }
            }
        };

        walk(nodes || [], 0);

        return rows;
    }

    /**
     * Reads a field value as a comparable text.
     * @param {*} value - The value.
     * @returns {string} The text, empty for no value.
     */
    static _text(value) {
        if (Array.isArray(value)) {
            return value.map((v) => this._text(v)).filter(Boolean).join(", ");
        }

        return value == null ? "" : String(value).trim();
    }

    /**
     * Reads a value that may hold several entries, as an array or comma-separated text.
     * @param {*} value - The value.
     * @returns {Array<string>} The non-empty entries.
     */
    static _list(value) {
        const list = Array.isArray(value) ? value : value == null ? [] : String(value).split(",");

        return list.map((v) => (v == null ? "" : String(v).trim())).filter(Boolean);
    }
};
