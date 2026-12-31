/**
 * The quickbar: one bar from which the user reshapes a table or list in a click.
 * Its filter items - one-click buttons, avatar toggles, single-choice and
 * multi-select dropdowns - decide which records are visible and are rebuilt from
 * the filter registry whenever the active filter set changes; loose chips show
 * the remaining active filters. Its quicksort, quickgroup and quickhierarchy
 * items decide the order, the sections and the tree of the records through the
 * arrange registry of the same scope. Dropdown options may also be loaded from a
 * remote endpoint through the _fetchOptions hook, which a subclass overrides.
 */
webexpress.webui.QuickbarCtrl = class extends webexpress.webui.Ctrl {

    // the chip classes a rebuilt item carries, so every item matches the look of
    // a one-click button chip (the button controller adds the same pair)
    static CHIP_CLASS = "wx-quickfilter-btn-chip btn wx-button";

    // the item kind that arranges each facet of the arrange registry
    static ARRANGE_KINDS = { sort: "quicksort", group: "quickgroup", hierarchy: "quickhierarchy" };

    // the icon a chip of each facet shows when the item names none
    static ARRANGE_ICONS = { sort: "arrow-down-wide-short", group: "layers", hierarchy: "sitemap" };

    /**
     * Initializes the quick filter control element.
     * @param {HTMLElement} element - the root element.
     */
    constructor(element) {
        super(element);
        element.classList.add("wx-quickbar");

        // ensure registry is loaded and available
        this._registry = webexpress.webui.FilterRegistry?.forElement(element) || null;
        if (!this._registry) {
            throw new Error("QuickbarCtrl: filterRegistry singleton not found!");
        }

        // the id of the dropdown whose menu is open, preserved across re-renders
        // so a multi-select keeps its menu open while several values are picked
        this._openMenuId = null;

        // capture the authored items in document order so a mixed bar renders
        // exactly as authored; the buttons are also kept in _staticButtonConfigs,
        // because the REST subclass only knows buttons and replaces that list
        this._staticButtonConfigs = [];
        this._items = [];
        for (const child of Array.from(element.children)) {
            const classes = child.classList;
            if (!classes) {
                continue;
            }
            if (classes.contains("wx-quickfilter-edit-action")) {
                // the authored edit action belongs to every user-defined chip,
                // which only exists on the client, so it is captured once here
                this._editAction = { ...child.dataset };
            } else if (classes.contains("wx-quickfilter-button")) {
                const config = this._captureButtonConfig(child);
                this._staticButtonConfigs.push(config);
                this._items.push({ kind: "button", config: config });
            } else if (classes.contains("wx-quickfilter-add")) {
                this._items.push({ kind: "add", config: this._captureButtonConfig(child) });
            } else if (classes.contains("wx-quickfilter-avatar")) {
                this._items.push({ kind: "avatar", template: child.cloneNode(true) });
            } else if (classes.contains("wx-quickfilter-multiselect")) {
                this._items.push({ kind: "multiselect", template: child.cloneNode(true) });
            } else if (classes.contains("wx-quickfilter-dropdown")) {
                this._items.push({ kind: "dropdown", template: child.cloneNode(true) });
            } else {
                const facet = Object.keys(webexpress.webui.QuickbarCtrl.ARRANGE_KINDS)
                    .find((f) => classes.contains("wx-" + webexpress.webui.QuickbarCtrl.ARRANGE_KINDS[f]));
                if (facet) {
                    this._items.push(this._captureArrangeItem(child, facet));
                }
            }
        }

        // the arrangement is restored only once the options it may name are known
        this._arrange = webexpress.webui.ArrangeRegistry.forElement(element);
        if (this._items.some((item) => item.kind === "arrange")) {
            this._arrange.init();
        }

        this._bindEvents();
        if (this._registry.scope && this._staticButtonConfigs.length) {
            this._registry.registerFilters(this._staticButtonConfigs.map(config => ({
                id: config.id,
                name: config.label,
                group: config.primaryAction.group,
                exclusive: config.primaryAction.exclusive,
                reset: config.primaryAction.reset,
                field: config.primaryAction.field,
                value: config.primaryAction.value
            })));
            this._registry.init();
        }

        // only render if filters known; otherwise show nothing
        if (typeof this._registry.getActiveFilters === "function") {
            this.render();
        }
    }

    /**
     * Captures the configuration of a static one-click filter button, including
     * its primary and secondary action attributes, so the button can be rebuilt
     * on each render.
     * @param {HTMLElement} btn - the authored button element.
     * @returns {Object} the captured button configuration.
     */
    _captureButtonConfig(btn) {
        return {
            id: btn.id,
            label: btn.dataset.text || btn.textContent,
            title: btn.title || null,
            icon: btn.dataset.icon,
            color: btn.dataset.color,
            colorValue: btn.dataset.colorValue || null,
            action: btn.dataset.wxPrimaryAction,
            class: btn.className,
            size: btn.dataset.size || null,
            image: btn.dataset.image || null,
            badge: btn.dataset.badge || null,
            badgeColor: btn.dataset.badgeColor || null,
            badgeStyle: btn.dataset.badgeStyle || null,
            primaryAction: Object.fromEntries(Object.entries(btn.dataset)
                .filter(([k]) => k.startsWith("wxPrimary"))
                .map(([k, v]) => [k.slice(9).replace(/^./, (c) => c.toLowerCase()), v === "true" ? true : v === "false" ? false : v])),
            secondaryAction: Object.fromEntries(Object.entries(btn.dataset)
                .filter(([k]) => k.startsWith("wxSecondary"))
                .map(([k, v]) => [k.slice(11).replace(/^./, (c) => c.toLowerCase()), v === "true" ? true : v === "false" ? false : v]))
        };
    }

    /**
     * Attaches global event listeners to respond to state changes in the filter
     * registry and to close any open dropdown menu on an outside click.
     */
    _bindEvents() {
        this._listenDocument(webexpress.webui.Event.CHANGE_FILTER_EVENT, (event) => {
            if (this._element.isConnected && (event.detail?.scope || "") === this._registry.scope) {
                this.render();
            }
        });
        this._listenDocument(webexpress.webui.Event.CHANGE_ARRANGE_EVENT, (event) => {
            if (this._element.isConnected && (event.detail?.scope || "") === this._arrange.scope) {
                this.render();
            }
        });
    }

    /**
     * Captures a quicksort, quickgroup or quickhierarchy item and offers its options in the
     * arrange registry of the scope, which is where the bound controls read them from.
     * @param {HTMLElement} child - The authored item.
     * @param {string} facet - "sort", "group" or "hierarchy".
     * @returns {object} The captured item.
     */
    _captureArrangeItem(child, facet) {
        const kind = webexpress.webui.QuickbarCtrl.ARRANGE_KINDS[facet];
        const options = Array.from(child.querySelectorAll(".wx-" + kind + "-option")).map((option) => ({
            id: option.getAttribute("data-id"),
            label: option.textContent.trim(),
            icon: option.getAttribute("data-icon"),
            field: option.getAttribute("data-field"),
            dir: option.getAttribute("data-dir"),
            parent: option.getAttribute("data-parent"),
            section: option.getAttribute("data-section")
        })).filter((option) => option.id);

        const registry = webexpress.webui.ArrangeRegistry.forElement(this._element);
        registry.defineOptions(facet, options);

        // the actions that create and change options the user defines; the entries running
        // them exist only on the client, so their attributes are copied from the prototypes
        const prototype = (css) => {
            const node = Array.from(child.children).find((x) => x.classList.contains(css));
            return node ? { ...node.dataset } : null;
        };

        const item = {
            kind: "arrange",
            facet,
            id: child.id || "",
            text: child.getAttribute("data-text") || "",
            icon: child.getAttribute("data-icon") || webexpress.webui.QuickbarCtrl.ARRANGE_ICONS[facet],
            optionIds: options.map((option) => option.id),
            toggle: child.getAttribute("data-toggle") === "true",
            addAction: prototype("wx-quickbar-arrange-add"),
            editAction: prototype("wx-quickbar-arrange-edit"),
            manageAction: prototype("wx-quickbar-arrange-manage"),
            searchable: child.getAttribute("data-searchable") === "true",
            allowFavorites: child.getAttribute("data-allow-favorites") === "true",
            restUri: child.getAttribute("data-rest-uri") || null
        };

        const fallback = child.getAttribute("data-default");

        if (fallback) {
            registry.setDefault(facet, fallback);
        }

        if (item.restUri) {
            this._loadArrangeOptions(item, item.restUri);
        }

        return item;
    }

    /**
     * Loads the options of the arrange items of a facet again, for example after the
     * application's dialog created, changed or deleted an option the user defined, and
     * optionally makes one of them the active one. Options the endpoint no longer offers
     * are dropped, so a deleted option disappears from the chip at once.
     * @param {string} facet - "sort", "group" or "hierarchy".
     * @param {string|null} [activateId] - The option to activate once loaded.
     * @returns {Promise<void>} Settles once the options are reloaded.
     */
    reloadArrange(facet, activateId) {
        const lists = { sort: "sorts", group: "groupings", hierarchy: "hierarchies" };
        const items = this._items.filter((item) => item.kind === "arrange" && item.facet === facet && item.restUri);
        const registry = webexpress.webui.ArrangeRegistry.forElement(this._element);

        return Promise.all(items.map((item) => this._fetchArrangeOptions(item.restUri).then((definitions) => {
            const options = Array.isArray(definitions?.[lists[facet]]) ? definitions[lists[facet]] : [];
            const ids = options.map((option) => String(option.id));
            const authored = item.authoredIds || item.optionIds.filter((id) => !item.loadedIds?.includes(id));

            registry.removeOptions(facet, (item.loadedIds || []).filter((id) => !ids.includes(id) && !authored.includes(id)));
            registry.defineOptions(facet, options);

            item.authoredIds = authored;
            item.loadedIds = ids;
            item.optionIds = authored.concat(ids.filter((id) => !authored.includes(id)));
        }))).then(() => {
            if (activateId) {
                registry.set(facet, String(activateId));
            }

            if (this._element.isConnected) {
                this.render();
            }
        });
    }

    /**
     * Loads the options of an arrange item from the endpoint that serves the records, which
     * declares its orders, groupings and hierarchies once; the bar then needs no copy of them.
     * The remembered arrangement is restored once they are known, because it may name them.
     * @param {object} item - The captured item.
     * @param {string} uri - The endpoint.
     */
    _loadArrangeOptions(item, uri) {
        const lists = { sort: "sorts", group: "groupings", hierarchy: "hierarchies" };

        this._fetchArrangeOptions(uri).then((definitions) => {
            const options = Array.isArray(definitions?.[lists[item.facet]]) ? definitions[lists[item.facet]] : [];
            const registry = webexpress.webui.ArrangeRegistry.forElement(this._element);

            registry.defineOptions(item.facet, options);
            item.authoredIds = item.optionIds.slice();
            item.loadedIds = options.map((option) => String(option.id));
            item.optionIds = item.optionIds.concat(item.loadedIds);
            registry.init();

            if (this._element.isConnected) {
                this.render();
            }
        });
    }

    /**
     * Loads the arrangements an endpoint offers. The base has no service layer and offers
     * none; the REST subclass asks the endpoint.
     * @param {string} uri - The endpoint.
     * @returns {Promise<object|null>} The definitions { sorts, groupings, hierarchies }.
     */
    _fetchArrangeOptions(uri) {
        return Promise.resolve(null);
    }

    /**
     * Renders an arrange item as a dropdown chip. The chip names the active option, the menu
     * offers every option plus the way back to none, and the chip of an active sort carries a
     * button that reverses the direction without opening the menu. The options are listed
     * under the sections they name; an item may add a search field narrowing them, favorite
     * toggles that list the favorite options first, and the actions creating or managing
     * options below.
     * @param {object} item - The captured item.
     * @param {HTMLElement} container - The container receiving the chip.
     */
    _renderArrangeChip(item, container) {
        const facet = item.facet;
        const kind = webexpress.webui.QuickbarCtrl.ARRANGE_KINDS[facet];
        const active = this._arrange.get(facet);
        const current = active && item.optionIds.includes(active.id) ? active : null;
        const options = this._arrange.getOptions(facet).filter((option) => item.optionIds.includes(option.id));

        const wrap = document.createElement("div");
        wrap.className = "wx-" + kind + " dropdown";

        const toggle = document.createElement("button");
        toggle.type = "button";
        toggle.className = webexpress.webui.QuickbarCtrl.CHIP_CLASS + " wx-quickfilter-dropdown-toggle" + (current ? " active" : "");
        toggle.appendChild(webexpress.webui.Icon.create(item.icon));

        const base = item.text || this._i18n("webexpress.webui:quickbar." + facet, facet);
        const label = document.createElement("span");
        label.textContent = " " + (current ? base + ": " + current.label : base);
        toggle.appendChild(label);
        toggle.appendChild(webexpress.webui.Icon.create("angle-down", "wx-quickfilter-dropdown-caret"));

        if (current) {
            toggle.setAttribute("aria-pressed", "true");
        }

        const menu = document.createElement("div");
        menu.className = "wx-quickfilter-dropdown-menu dropdown-menu wx-quickbar-arrange-menu";

        // the search narrows the options by their label; it is the menu's, so it survives a
        // refill of the list below it
        let query = "";

        if (item.searchable) {
            const searchWrap = document.createElement("div");
            searchWrap.className = "wx-quickfilter-dropdown-search";
            const search = document.createElement("input");
            search.type = "search";
            search.className = "form-control form-control-sm";
            search.placeholder = this._i18n("webexpress.webui:search", "Search");
            search.setAttribute("aria-label", search.placeholder);
            search.addEventListener("click", (e) => e.stopPropagation());
            search.addEventListener("keydown", (e) => e.stopPropagation());
            search.addEventListener("input", () => {
                query = search.value;
                fill();
            });
            searchWrap.appendChild(search);
            menu.appendChild(searchWrap);
        }

        // only the list scrolls: the search above it and the actions below it stay in place
        const list = document.createElement("div");
        list.className = "wx-quickfilter-dropdown-list wx-dropdown-scroll";
        menu.appendChild(list);

        const entry = (text, icon, selected, choose) => {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "dropdown-item" + (selected ? " active" : "");
            if (icon) {
                button.appendChild(webexpress.webui.Icon.create(icon));
            }
            button.appendChild(document.createTextNode(" " + text));
            button.addEventListener("click", (e) => {
                e.stopPropagation();
                webexpress.webui.NativeMenu.hide(menu);
                choose();
            });
            return button;
        };

        // a favorite toggle is no entry: it marks the option and keeps the menu open, refilled
        // with the option moved into or out of the favorites section
        const favorite = (option) => {
            const on = this._arrange.isFavorite(facet, option.id);
            const button = document.createElement("button");
            button.type = "button";
            button.className = "wx-quickbar-arrange-favorite btn btn-sm" + (on ? " active" : "");
            button.title = on
                ? this._i18n("webexpress.webui:quickbar.favorite.remove", "Remove from favorites")
                : this._i18n("webexpress.webui:quickbar.favorite.add", "Add to favorites");
            button.setAttribute("aria-label", button.title);
            button.setAttribute("aria-pressed", on ? "true" : "false");
            button.appendChild(webexpress.webui.Icon.create("star"));
            button.addEventListener("click", (e) => {
                e.stopPropagation();
                this._arrange.toggleFavorite(facet, option.id);
                fill();
                Array.from(list.querySelectorAll(".wx-quickbar-arrange-favorite")).find((x) => x.dataset.option === option.id)?.focus({ preventScroll: true });
            });
            button.dataset.option = option.id;
            return button;
        };

        const row = (option) => {
            // choosing the active order again keeps its direction; reversing is the chip's own button
            const chooser = entry(option.label, option.icon, current?.id === option.id,
                () => this._arrange.set(facet, option.id, current?.id === option.id ? current.dir : option.dir));

            // a button holds no buttons, so the entry and its favorite toggle or edit button share a row
            const extras = [];

            if (item.allowFavorites) {
                extras.push(favorite(option));
            }

            // an option the user defined can be changed in the application's own dialog
            if (option.custom && item.editAction) {
                extras.push(this._arrangeActionButton(item.editAction, "pen",
                    this._i18n("webexpress.webui:edit", "Edit"), menu, option.id));
            }

            if (!extras.length) {
                return chooser;
            }

            const wrapper = document.createElement("div");
            wrapper.className = "wx-quickbar-arrange-row" + (option.custom ? " wx-quickbar-arrange-custom" : "");
            wrapper.append(chooser, ...extras);
            return wrapper;
        };

        const header = (text) => {
            const node = document.createElement("h6");
            node.className = "dropdown-header wx-quickbar-arrange-section";
            node.textContent = text;
            return node;
        };

        // the favorite options first, under a section of their own, then the others under the
        // sections the endpoint names, in the order the first of each appears
        const fill = () => {
            const needle = query.trim().toLocaleLowerCase();
            const matches = (option) => !needle || option.label.toLocaleLowerCase().includes(needle);
            const favorites = item.allowFavorites ? options.filter((option) => this._arrange.isFavorite(facet, option.id)) : [];
            const sections = [];

            if (favorites.length) {
                sections.push({ label: this._i18n("webexpress.webui:quickbar.favorites", "Favorites"), options: favorites });
            }

            for (const option of options) {
                if (favorites.includes(option)) {
                    continue;
                }

                const label = option.section || null;
                // the favorites section has no key, so no option falls into it by its section
                let section = sections.find((x) => x.key !== undefined && x.key === label);

                if (!section) {
                    section = { key: label, label, options: [] };
                    sections.push(section);
                }

                section.options.push(option);
            }

            const nodes = [];

            // the way back to none is no option a search looks for
            if (!needle) {
                nodes.push(entry(this._i18n("webexpress.webui:quickbar." + facet + ".none", "None"), null, !current, () => this._arrange.set(facet, null)));
            }

            for (const section of sections) {
                const shown = section.options.filter(matches);

                if (!shown.length) {
                    continue;
                }

                if (section.label) {
                    nodes.push(header(section.label));
                }

                nodes.push(...shown.map(row));
            }

            if (needle && nodes.length === 0) {
                const empty = document.createElement("span");
                empty.className = "dropdown-item-text text-body-secondary wx-quickbar-arrange-empty";
                empty.textContent = this._i18n("webexpress.webui:quickbar.nomatch", "No matches");
                nodes.push(empty);
            }

            list.replaceChildren(...nodes);
        };

        fill();

        // the actions stay below the list, whatever the search narrowed it to
        const actions = [];

        if (item.addAction) {
            const add = this._arrangeActionButton(item.addAction, "plus",
                this._i18n("webexpress.webui:quickbar." + facet + ".add", "New…"), menu, null);
            add.className = "dropdown-item wx-quickbar-arrange-add-entry";
            add.appendChild(document.createTextNode(" " + this._i18n("webexpress.webui:quickbar." + facet + ".add", "New…")));
            actions.push(add);
        }

        if (item.manageAction) {
            // the dialog opens on the active option when it is one the user defined
            const active = current ? options.find((option) => option.id === current.id) : null;
            const label = this._i18n("webexpress.webui:quickbar." + facet + ".manage", "Manage…");
            const manage = this._arrangeActionButton(item.manageAction, "gear", label, menu, active?.custom ? active.id : null);
            manage.className = "dropdown-item wx-quickbar-arrange-manage-entry";
            manage.appendChild(document.createTextNode(" " + label));
            actions.push(manage);
        }

        if (actions.length) {
            const divider = document.createElement("div");
            divider.className = "dropdown-divider";
            menu.append(divider, ...actions);
        }

        // the switch lifts the arrangement and brings the last one back, so a user can
        // return to the flat result and back again without opening the menu
        if (item.toggle) {
            const on = !!current;
            const switcher = document.createElement("button");
            switcher.type = "button";
            switcher.className = webexpress.webui.QuickbarCtrl.CHIP_CLASS + " wx-quickbar-arrange-switch" + (on ? " active" : "");
            switcher.setAttribute("role", "switch");
            switcher.setAttribute("aria-checked", on ? "true" : "false");
            switcher.title = this._i18n("webexpress.webui:quickbar." + facet + ".toggle", "On/off");
            switcher.setAttribute("aria-label", switcher.title);
            switcher.appendChild(webexpress.webui.Icon.create(on ? "toggle-on" : "toggle-off"));
            switcher.addEventListener("click", () => this._arrange.toggle(facet));
            wrap.appendChild(switcher);
        }

        webexpress.webui.NativeMenu.bind(toggle, menu);
        wrap.appendChild(toggle);

        if (facet === "sort" && current) {
            const reverse = document.createElement("button");
            reverse.type = "button";
            reverse.className = webexpress.webui.QuickbarCtrl.CHIP_CLASS + " wx-quicksort-dir active";
            reverse.title = this._i18n("webexpress.webui:quickbar.sort.reverse", "Reverse order");
            reverse.setAttribute("aria-label", this._i18n("webexpress.webui:quickbar.sort." + current.dir, current.dir));
            reverse.appendChild(webexpress.webui.Icon.create(current.dir === "desc" ? "arrow-down-wide-short" : "arrow-up-short-wide"));
            reverse.addEventListener("click", () => this._arrange.set("sort", current.id, current.dir === "asc" ? "desc" : "asc"));
            wrap.appendChild(reverse);
        }

        wrap.appendChild(menu);
        container.appendChild(wrap);
    }

    /**
     * Builds a button that runs an authored action of an arrange item - creating an option or
     * changing the one it sits beside. The action attributes are copied from the prototype;
     * the id of the option is appended to the action uri and repeated as an attribute, so the
     * application's dialog knows which option it opens on.
     * @param {object} action - The captured action attributes.
     * @param {string} icon - The icon of the button.
     * @param {string} label - The accessible label.
     * @param {HTMLElement} menu - The menu the button sits in, closed when it runs.
     * @param {string|null} optionId - The option the action addresses, or null.
     * @returns {HTMLElement} The button.
     */
    _arrangeActionButton(action, icon, label, menu, optionId) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "wx-quickbar-arrange-action btn btn-sm";
        button.title = label;
        button.setAttribute("aria-label", label);
        button.appendChild(webexpress.webui.Icon.create(icon));

        for (const [key, value] of Object.entries(action)) {
            button.dataset[key] = value;
        }

        if (optionId && action.wxPrimaryUri) {
            const separator = action.wxPrimaryUri.indexOf("?") >= 0 ? "&" : "?";
            button.dataset.wxPrimaryUri = `${action.wxPrimaryUri}${separator}id=${encodeURIComponent(optionId)}`;
            button.dataset.wxOption = optionId;
        }

        // the menu closes before the action's own handler opens the dialog. the click must not
        // be stopped here: a browser runs the capturing and the bubbling listeners of the
        // target in two passes, and a stop in the first skips the second - the one that runs
        // the action. the button sits beside the entry it edits, not in it, so the click
        // chooses no option on its way up
        button.addEventListener("click", () => {
            webexpress.webui.NativeMenu.hide(menu);
        }, true);

        webexpress.webui.Controller._registerWxEvents(button);

        return button;
    }

    /**
     * Subscribes to an event of the document for the lifetime of the control. The document
     * outlives a filter bar that is rebuilt with its view or frame, so every subscription is
     * recorded and dropped again in destroy().
     * @param {string} type The event type.
     * @param {Function} handler The handler.
     */
    _listenDocument(type, handler) {
        (this._documentListeners = this._documentListeners || []).push([type, handler]);
        document.addEventListener(type, handler);
    }

    /**
     * Drops the subscriptions on the document.
     */
    destroy() {
        for (const [type, handler] of this._documentListeners || []) {
            document.removeEventListener(type, handler);
        }
        this._documentListeners = [];
        super.destroy();
    }

    /**
     * Gives scoped chips unique DOM identities while retaining their REST filter identifiers.
     * @param {HTMLButtonElement} button The chip element.
     * @param {string} id The logical filter identifier.
     */
    _identifyFilterChip(button, id) {
        if (this._registry.scope && id) {
            button.id = `${this._element.id}-filter-${id}`;
            button.dataset.wxFilterId = id;
        } else if (id) {
            button.id = id;
        }
    }

    /**
     * Renders the control showing the authored items and chips for the remaining
     * active filters.
     */
    render() {
        const el = this._element;
        el.innerHTML = "";

        // do not render if registry is not available
        if (!this._registry || typeof this._registry.getActiveFilters !== "function") {
            return;
        }

        const activeIds = this._registry.getActiveFilters();
        const container = document.createElement("div");

        const itemFilterIds = this._renderItems(activeIds, container);

        // render chips for active filters not represented by an item
        for (let i = 0; i < activeIds.length; i++) {
            const filterId = activeIds[i];
            if (!itemFilterIds.includes(filterId)) {
                const config = this._registry.getFilterConfig(filterId);
                if (config) {
                    container.appendChild(this._createFilterChip(config));
                }
            }
        }

        this._renderAddChips(container);

        el.appendChild(container);
    }

    /**
     * Renders the authored items into the container and returns the filter ids
     * they represent, so callers can skip them when rendering loose chips.
     * @param {Array} activeIds - the currently active filter ids.
     * @param {HTMLElement} container - the container receiving the items.
     * @returns {Array} the represented filter ids.
     */
    _renderItems(activeIds, container) {
        const itemFilterIds = [];
        for (const item of this._items) {
            // an add chip is not a filter and trails the whole bar, so it is
            // rendered separately once everything else is placed
            if (item.kind === "add") {
                continue;
            }
            if (item.kind === "button") {
                const id = this._renderButtonChip(item.config, activeIds, container);
                if (id) {
                    itemFilterIds.push(id);
                }
            } else if (item.kind === "avatar") {
                itemFilterIds.push(...this._renderAvatar(item.template, activeIds, container));
            } else if (item.kind === "dropdown" || item.kind === "multiselect") {
                itemFilterIds.push(...this._renderDropdown(item.template, activeIds, container, item.kind === "multiselect"));
            } else if (item.kind === "arrange") {
                this._renderArrangeChip(item, container);
            }
        }
        return itemFilterIds;
    }

    /**
     * Rebuilds a single one-click filter button as a chip and returns its filter
     * id. A reset button is shown active while its group is empty.
     * @param {Object} btnCfg - the captured button configuration.
     * @param {Array} activeIds - the currently active filter ids.
     * @param {HTMLElement} container - the container receiving the chip.
     * @returns {string|null} the button's filter id.
     */
    _renderButtonChip(btnCfg, activeIds, container) {
        const btnElem = document.createElement("button");
        this._identifyFilterChip(btnElem, btnCfg.id);
        btnElem.className = "wx-quickfilter-btn-chip";
        btnElem.textContent = btnCfg.label;

        this._applyActionAttributes(btnElem, btnCfg);

        // map icon, color, size, image as required
        if (btnCfg.icon) {
            btnElem.dataset.icon = btnCfg.icon;
        }
        if (btnCfg.color) {
            btnElem.dataset.color = btnCfg.color;
        }
        if (btnCfg.size) {
            btnElem.dataset.size = btnCfg.size;
        }
        if (btnCfg.image) {
            btnElem.dataset.image = btnCfg.image;
        }

        // check active state and fallback to button config if registry is incomplete
        const filterId = btnCfg.id || btnCfg.primaryAction.target;
        let isActive = activeIds.includes(filterId);
        const filterConfig = this._registry.getFilterConfig(filterId);

        // evaluate reset status considering both registry and button configuration
        const isReset = (filterConfig && filterConfig.reset) || btnCfg.primaryAction.reset;
        const groupName = (filterConfig && filterConfig.group) || btnCfg.primaryAction.group;

        // if it is a reset filter, check if the group is completely empty
        if (isReset && groupName) {
            let groupHasActive = false;
            for (let j = 0; j < activeIds.length; j++) {
                const activeConfig = this._registry.getFilterConfig(activeIds[j]);
                if (activeConfig && activeConfig.group === groupName) {
                    groupHasActive = true;
                    break;
                }
            }
            if (!groupHasActive) {
                isActive = true;
            }
        }

        if (isActive) {
            btnElem.classList.add("active");
            btnElem.setAttribute("aria-pressed", "true");
        }

        // instantiate buttonctrl for consistent webexpress behaviour
        webexpress.webui.Controller.createInstanceByClassType("wx-webui-button", btnElem);

        // a user-defined color feeds the chip accent directly; a system color
        // arrived as a btn-<color> class through data-color and swaps the
        // accent in css
        if (btnCfg.colorValue) {
            btnElem.style.setProperty("--wx-quickfilter-accent", btnCfg.colorValue);
        }

        // appended after the button controller ran, because it rebuilds the
        // chip content and would drop an earlier badge
        this._appendBadge(btnElem, btnCfg.badge, btnCfg.badgeColor, btnCfg.badgeStyle);
        container.appendChild(this._withCustomMenu(btnElem, btnCfg));

        return filterId;
    }

    /**
     * Gives a user-defined chip its options menu, offering to change and to
     * delete the filter. A filter the application defined carries no menu,
     * because only the user's own filters are hers to manage. The menu cannot
     * live inside the chip - a button holds no buttons - so the chip moves into
     * a wrapper that carries both and positions the menu.
     * @param {HTMLElement} element - the chip element.
     * @param {Object} config - the chip configuration.
     * @returns {HTMLElement} the node to place in the bar: the chip, or its wrapper.
     */
    _withCustomMenu(element, config) {
        if (!config || config.custom !== true) {
            return element;
        }

        const toggle = document.createElement("button");
        toggle.type = "button";
        toggle.className = "wx-quickfilter-menu-toggle";
        toggle.setAttribute("role", "button");
        toggle.setAttribute("tabindex", "0");
        toggle.setAttribute("aria-haspopup", "true");
        toggle.setAttribute("aria-label", this._i18n("webexpress.webui:quickbar.options", "Filter options"));
        toggle.appendChild(webexpress.webui.Icon.create("more"));

        const menu = document.createElement("div");
        menu.className = "wx-quickfilter-menu dropdown-menu";

        // the edit entry runs the authored action, so the dialog behind it is the
        // application's; without an authored action there is nothing to edit with
        if (this._editAction) {
            menu.appendChild(this._editMenuItem(config));
        }
        menu.appendChild(this._menuItem("trash", "webexpress.webui:remove", "Remove", () => this._confirmDeleteFilter(config)));

        const wrapper = document.createElement("span");
        wrapper.className = "wx-quickfilter-chip-wrap";

        wrapper.appendChild(element);
        wrapper.appendChild(toggle);
        wrapper.appendChild(menu);
        webexpress.webui.NativeMenu.bind(toggle, menu);

        return wrapper;
    }

    /**
     * Builds a single entry of the options menu.
     * @param {string} icon - the icon reference of the entry.
     * @param {string} key - the i18n key of the label.
     * @param {string} fallback - the label used when no translation exists.
     * @param {Function} action - the action invoked on click.
     * @returns {HTMLElement} the menu entry.
     */
    _menuItem(icon, key, fallback, action) {
        const item = document.createElement("button");
        item.type = "button";
        item.className = "dropdown-item";
        item.appendChild(webexpress.webui.Icon.create(icon));
        item.appendChild(document.createTextNode(" " + this._i18n(key, fallback)));
        item.addEventListener("click", (e) => {
            e.stopPropagation();
            e.preventDefault();
            webexpress.webui.NativeMenu.hide(item.closest(".wx-quickfilter-menu"));
            action();
        });
        return item;
    }

    /**
     * Builds the entry that edits a user-defined filter. It carries the authored
     * edit action, so the framework's action mechanism opens the application's
     * dialog; the id of the filter is appended to the action uri and repeated as
     * an attribute, so the dialog knows which filter it edits.
     * @param {Object} config - the filter the chip stands for.
     * @returns {HTMLElement} the menu entry.
     */
    _editMenuItem(config) {
        const item = this._menuItem("pen", "webexpress.webui:edit", "Edit", () => { });

        for (const [key, value] of Object.entries(this._editAction)) {
            item.dataset[key] = value;
        }

        if (this._editAction.wxPrimaryUri) {
            const separator = this._editAction.wxPrimaryUri.indexOf("?") >= 0 ? "&" : "?";
            item.dataset.wxPrimaryUri = `${this._editAction.wxPrimaryUri}${separator}id=${encodeURIComponent(config.id)}`;
        }

        item.dataset.wxFilter = config.id;

        // the entry is built after the initial binding pass, so its action is
        // wired explicitly rather than waiting for a mutation
        webexpress.webui.Controller._registerWxEvents(item);

        return item;
    }

    /**
     * Persists a created or changed user-defined filter and shows it at once.
     * The application calls this from its own editor.
     * @param {Object} values - the values of the filter: id, name, icon, color, criteria.
     */
    saveFilter(values) {
        this._saveFilter(values);
    }

    /**
     * Removes a user-defined filter and drops it from the bar at once. The
     * application may call this instead of using the chip's options menu.
     * @param {string} id - the id of the filter.
     */
    removeFilter(id) {
        this._removeFilter({ id: id });
    }

    /**
     * Asks before removing a user-defined filter, because the deletion cannot be
     * undone from the bar.
     * @param {Object} config - the filter to remove.
     */
    _confirmDeleteFilter(config) {
        this._confirm = this._confirm || new webexpress.webui.ModalConfirm();
        this._confirm.confirmation(
            "webexpress.webui:quickbar.remove.title",
            this._i18n("webexpress.webui:quickbar.remove.message", "Remove this filter?"),
            () => this._removeFilter(config),
            { icon: "trash" }
        );
        this._confirm.show();
    }

    /**
     * Persists a created or changed user-defined filter. The base control has no
     * data service and does nothing; a REST-enabled subclass overrides this.
     * @param {Object} values - the values entered in the dialog.
     */
    _saveFilter(values) {
    }

    /**
     * Removes a user-defined filter. The base control has no data service and
     * does nothing; a REST-enabled subclass overrides this.
     * @param {Object} config - the filter to remove.
     */
    _removeFilter(config) {
    }

    /**
     * Copies the captured primary and secondary action attributes onto a rebuilt
     * element, so the framework action mechanism wires the click exactly as it
     * would have on the authored element.
     * @param {HTMLElement} element - the rebuilt element.
     * @param {Object} config - the captured configuration.
     */
    _applyActionAttributes(element, config) {
        for (const [k, v] of Object.entries(config.primaryAction)) {
            if (v !== null && v !== undefined) {
                element.dataset["wxPrimary" + k.charAt(0).toUpperCase() + k.slice(1)] = v;
            }
        }
        for (const [k, v] of Object.entries(config.secondaryAction)) {
            if (v !== null && v !== undefined) {
                element.dataset["wxSecondary" + k.charAt(0).toUpperCase() + k.slice(1)] = v;
            }
        }
    }

    /**
     * Rebuilds the chips that create a new filter and appends them to the end of
     * the bar. Unlike every other item they carry no filter, so nothing is
     * registered and they never show active; the authored action alone decides
     * what creating a filter means.
     * @param {HTMLElement} container - the container receiving the chips.
     */
    _renderAddChips(container) {
        for (const item of this._items) {
            if (item.kind === "add") {
                container.appendChild(this._createAddChip(item.config));
            }
        }
    }

    /**
     * Builds a single chip that creates a new filter.
     * @param {Object} config - the captured chip configuration.
     * @returns {HTMLElement} the chip element.
     */
    _createAddChip(config) {
        const btnElem = document.createElement("button");
        btnElem.type = "button";
        btnElem.id = config.id;
        btnElem.className = "wx-quickfilter-btn-chip wx-quickfilter-add";
        btnElem.textContent = config.label || "";

        this._applyActionAttributes(btnElem, config);

        // the chip is recognized by its plus sign rather than by a label, so one
        // is drawn even when the author supplied no icon; an authored icon already
        // arrives resolved for the active theme, this fallback does not
        btnElem.dataset.icon = config.icon || webexpress.webui.IconSet.resolve("plus");
        if (config.image) {
            btnElem.dataset.image = config.image;
        }
        if (config.title) {
            btnElem.title = config.title;
        }

        // an icon-only chip has no text to announce, so the tooltip - or the
        // translated default - names the action for assistive technology
        if (!config.label) {
            btnElem.setAttribute("aria-label", config.title || this._i18n("webexpress.webui:quickbar.add", "Add filter"));
        }

        webexpress.webui.Controller.createInstanceByClassType("wx-webui-button", btnElem);

        // the chip is rebuilt on every render, so its authored action - the
        // application's filter dialog - is wired explicitly each time
        webexpress.webui.Controller._registerWxEvents(btnElem);

        return btnElem;
    }

    /**
     * Builds the small trailing badge of a chip or option, showing a count or
     * similar short fact next to the label. The color class targets a framework
     * badge color, the style carries a bespoke background.
     * @param {string} badge - the badge text.
     * @param {string|null} [colorCss] - the badge color css class(es).
     * @param {string|null} [colorStyle] - the inline badge style.
     * @returns {HTMLElement} the badge element.
     */
    _createBadge(badge, colorCss, colorStyle) {
        const span = document.createElement("span");
        span.className = "wx-quickfilter-badge";
        if (colorCss) {
            span.classList.add(...String(colorCss).split(/\s+/).filter(Boolean));
        }
        if (colorStyle) {
            span.style.cssText = colorStyle;
        }
        span.textContent = badge;
        return span;
    }

    /**
     * Appends the badge to a chip or option element. Nothing is appended when
     * no badge text is given, so an item without a count stays unchanged.
     * @param {HTMLElement} element - the chip or option element.
     * @param {string|null} badge - the badge text.
     * @param {string|null} [colorCss] - the badge color css class(es).
     * @param {string|null} [colorStyle] - the inline badge style.
     */
    _appendBadge(element, badge, colorCss, colorStyle) {
        if (!badge) {
            return;
        }
        element.appendChild(this._createBadge(badge, colorCss, colorStyle));
    }

    /**
     * Rebuilds an avatar filter toggle from its captured template, drawing the
     * image when one is supplied, otherwise the icon, otherwise the initials on
     * the person's color. The cloned element keeps its data-wx action attributes,
     * so the click is wired to the filter exactly like a button chip.
     * @param {HTMLElement} template - the authored avatar element (cloned).
     * @param {Array} activeIds - the currently active filter ids.
     * @param {HTMLElement} container - the container receiving the avatar.
     * @returns {Array} the avatar's filter id, in an array.
     */
    _renderAvatar(template, activeIds, container) {
        const el = template.cloneNode(true);
        const id = el.id;
        this._registerFromElement(el);

        el.className = "wx-quickfilter-avatar " + webexpress.webui.QuickbarCtrl.CHIP_CLASS;
        // drop the name text used for registration; the visual replaces it
        el.replaceChildren();

        const bubble = document.createElement("span");
        bubble.className = "wx-quickfilter-avatar-bubble";
        if (el.dataset.image) {
            const img = document.createElement("img");
            img.src = el.dataset.image;
            img.alt = el.dataset.name || "";
            bubble.appendChild(img);
        } else if (el.dataset.icon) {
            bubble.appendChild(webexpress.webui.Icon.create(el.dataset.icon));
            if (el.dataset.color) {
                bubble.style.background = el.dataset.color;
            }
        } else {
            bubble.textContent = el.dataset.initials || (el.dataset.name || "?").slice(0, 2).toUpperCase();
            if (el.dataset.color) {
                bubble.style.background = el.dataset.color;
            }
        }
        el.appendChild(bubble);

        if (el.dataset.name) {
            const name = document.createElement("span");
            name.className = "wx-quickfilter-avatar-name";
            name.textContent = el.dataset.name;
            el.appendChild(name);
            el.title = el.dataset.name;
        }

        if (id && activeIds.includes(id)) {
            el.classList.add("active");
            el.setAttribute("aria-pressed", "true");
        }

        container.appendChild(el);

        return id ? [id] : [];
    }

    /**
     * Rebuilds an option dropdown from its captured template. A single-choice
     * dropdown shows the active option's label and closes on select; a
     * multi-select keeps its menu open and shows the number of active options.
     * Options come from the static children and from any remotely loaded options.
     * @param {HTMLElement} template - the authored dropdown element (cloned).
     * @param {Array} activeIds - the currently active filter ids.
     * @param {HTMLElement} container - the container receiving the dropdown.
     * @param {boolean} multi - whether multiple options may be active at once.
     * @returns {Array} the option filter ids.
     */
    _renderDropdown(template, activeIds, container, multi) {
        const menuId = template.id || "";
        const restUri = template.dataset.restUri;

        const wrap = document.createElement("div");
        wrap.className = (multi ? "wx-quickfilter-multiselect" : "wx-quickfilter-dropdown") + " dropdown";

        const toggle = document.createElement("button");
        toggle.type = "button";
        toggle.className = webexpress.webui.QuickbarCtrl.CHIP_CLASS + " wx-quickfilter-dropdown-toggle";
        if (template.dataset.icon) {
            toggle.appendChild(webexpress.webui.Icon.create(template.dataset.icon));
        }
        const label = document.createElement("span");
        toggle.appendChild(label);
        const caret = webexpress.webui.Icon.create("angle-down", "wx-quickfilter-dropdown-caret");
        toggle.appendChild(caret);

        const menu = document.createElement("div");
        menu.className = "wx-quickfilter-dropdown-menu dropdown-menu";
        menu.dataset.menuId = menuId;

        // a REST dropdown gets a search box so huge option sets can be queried on
        // the server instead of loaded in full; typing re-queries and rebuilds the
        // option list in place, keeping the menu open and the box focused
        if (restUri) {
            const searchWrap = document.createElement("div");
            searchWrap.className = "wx-quickfilter-dropdown-search";
            const search = document.createElement("input");
            search.type = "search";
            search.className = "form-control form-control-sm";
            search.placeholder = this._i18n("webexpress.webui:search", "Search");
            search.value = template._searchQuery || "";
            search.addEventListener("click", (e) => e.stopPropagation());
            search.addEventListener("keydown", (e) => e.stopPropagation());
            search.addEventListener("input", () => {
                template._searchQuery = search.value;
                clearTimeout(template._searchTimer);
                template._searchTimer = setTimeout(() => {
                    this._fetchOptions(restUri, template._searchQuery).then((options) => {
                        template._remoteOptions = Array.isArray(options) ? options : [];
                        populate();
                    });
                }, 300);
            });
            searchWrap.appendChild(search);
            menu.appendChild(searchWrap);
        }

        const list = document.createElement("div");
        list.className = "wx-quickfilter-dropdown-list";
        menu.appendChild(list);

        // rebuilds the option list and the toggle from the current options and the
        // live active set; runs on first render and on each search result
        const populate = () => {
            const liveActive = this._registry.getActiveFilters();
            const options = this._dropdownOptions(template);
            list.replaceChildren();

            let activeCount = 0;
            let activeLabel = null;

            for (const option of options) {
                this._registry.registerFilters([option]);

                const isActive = option.id && liveActive.includes(option.id);
                if (isActive) {
                    activeCount++;
                    activeLabel = option.name;
                }

                const item = document.createElement("button");
                item.type = "button";
                // a multi-select shows its selection through the colored checkbox,
                // not a highlighted row, so it carries no active class
                item.className = "dropdown-item" + (!multi && isActive ? " active" : "");

                if (multi) {
                    const check = webexpress.webui.Icon.create(isActive ? "square-check" : "card", "wx-quickfilter-multiselect-check");
                    if (check) {
                        if (isActive) {
                            check.classList.add("wx-checked");
                        }
                        item.appendChild(check);
                    }
                } else if (option.icon) {
                    item.appendChild(webexpress.webui.Icon.create(option.icon));
                }
                item.appendChild(document.createTextNode(" " + (option.name || "")));
                this._appendBadge(item, option.badge, option.badgeColor, option.badgeStyle);

                item.addEventListener("click", (e) => {
                    e.stopPropagation();
                    // keep a multi-select open across the re-render, close a single one
                    this._openMenuId = multi ? menuId : null;
                    if (!multi) {
                        webexpress.webui.NativeMenu.hide(menu);
                    }
                    this._registry.toggle(option.id);
                });
                list.appendChild(item);
            }

            const baseText = template.dataset.text || "";
            label.textContent = multi
                ? (template.dataset.icon ? " " : "") + baseText
                : (template.dataset.icon ? " " : "") + (activeLabel || baseText);

            // the multi-select shows its selection count as a badge between the
            // label and the caret; populate re-runs on each search result, so a
            // stale badge is dropped before the fresh count is applied
            const staleBadge = toggle.querySelector(".wx-quickfilter-badge");
            if (staleBadge) {
                staleBadge.remove();
            }
            if (multi && activeCount > 0) {
                toggle.insertBefore(this._createBadge(String(activeCount)), caret);
            }

            toggle.classList.toggle("active", activeCount > 0);
            if (activeCount > 0) {
                toggle.setAttribute("aria-pressed", "true");
            } else {
                toggle.removeAttribute("aria-pressed");
            }
        };

        // load the remote options once; the following full re-render then includes
        // their ids so the active ones are not also shown as loose chips
        if (restUri && !template._optionsLoaded) {
            template._optionsLoaded = true;
            this._fetchOptions(restUri, template._searchQuery || "").then((options) => {
                template._remoteOptions = Array.isArray(options) ? options : [];
                this.render();
            });
        }

        populate();

        webexpress.webui.NativeMenu.bind(toggle, menu);
        if (multi) { menu.setAttribute("data-wx-keep-open", ""); }
        menu.addEventListener("toggle", () => {
            if (!menu.isConnected) { return; }
            const open = menu.matches(":popover-open");
            this._openMenuId = open ? menuId : null;
            if (open) { menu.querySelector("input")?.focus({ preventScroll: true }); }
        });
        if (menuId && this._openMenuId === menuId) {
            queueMicrotask(() => webexpress.webui.NativeMenu.show(menu));
        }

        wrap.appendChild(toggle);
        wrap.appendChild(menu);
        container.appendChild(wrap);

        return this._dropdownOptions(template).map((o) => o.id).filter(Boolean);
    }

    /**
     * Collects the option descriptors of a dropdown from its static children and
     * its remotely loaded options, normalised to the registry's filter shape.
     * @param {HTMLElement} template - the dropdown element.
     * @returns {Array} the option descriptors.
     */
    _dropdownOptions(template) {
        const fromStatic = Array.from(template.querySelectorAll(".wx-quickfilter-dropdown-option")).map((opt) => ({
            id: opt.id,
            name: opt.dataset.text || opt.textContent || opt.id,
            icon: opt.dataset.icon || opt.dataset.image || null,
            badge: opt.dataset.badge || null,
            badgeColor: opt.dataset.badgeColor || null,
            badgeStyle: opt.dataset.badgeStyle || null,
            group: opt.dataset.wxPrimaryGroup || null,
            exclusive: opt.dataset.wxPrimaryExclusive === "true",
            reset: opt.dataset.wxPrimaryReset === "true"
        }));

        // remote options share the dropdown's group (its data-group, or its id as
        // a fallback) so a single-choice REST dropdown is exclusive within it,
        // while a multi-select stays non-exclusive
        const multi = template.classList.contains("wx-quickfilter-multiselect");
        const group = template.dataset.group || template.id || null;
        const fromRemote = (template._remoteOptions || []).map((o) => ({
            id: o.id,
            name: o.name || o.id,
            icon: o.icon || null,
            badge: o.badge != null ? String(o.badge) : null,
            badgeColor: o.badgeColor || null,
            badgeStyle: o.badgeStyle || null,
            group: o.group || group,
            exclusive: o.exclusive === true || !multi,
            reset: o.reset === true
        }));

        return fromStatic.concat(fromRemote);
    }

    /**
     * Loads the dropdown options from a remote endpoint, optionally narrowed by a
     * search query. The base control has no data service and returns nothing; a
     * REST-enabled subclass overrides this to fetch through the service layer.
     * @param {string} uri - the endpoint uri.
     * @param {string} [query] - the search query for large option sets.
     * @returns {Promise<Array>} the loaded option descriptors.
     */
    _fetchOptions(uri, query) {
        return Promise.resolve([]);
    }

    /**
     * Registers the filter a quick-filter element represents in the global
     * registry, so it is known regardless of when the element is added.
     * @param {HTMLElement} el - the filter-trigger element.
     */
    _registerFromElement(el) {
        if (!el || !el.id) {
            return;
        }
        this._registry.registerFilters([{
            id: el.id,
            name: (el.dataset.name || el.dataset.text || el.textContent || el.id).trim(),
            group: el.dataset.wxPrimaryGroup || null,
            exclusive: el.dataset.wxPrimaryExclusive === "true",
            reset: el.dataset.wxPrimaryReset === "true"
        }]);
    }

    /**
     * Creates a single visual chip for an active filter.
     * @param {Object} config - the filter configuration.
     * @returns {HTMLElement} - the constructed chip element.
     */
    _createFilterChip(config) {
        const chip = document.createElement("div");
        // rely on css for padding and exact sizes instead of inline styles
        chip.className = "wx-quickfilter-btn-chip btn wx-button active";

        const label = document.createElement("span");
        label.textContent = config.name;

        const removeBtn = document.createElement("button");
        removeBtn.className = "btn-close";
        removeBtn.setAttribute("aria-label", this._i18n("webexpress.webui:remove", "Remove"));

        // directly invoke the action mechanism via action attribute conventions
        removeBtn.dataset.wxPrimaryAction = "deactivate_quickfilter";
        removeBtn.dataset.wxPrimaryTarget = config.id;

        removeBtn.addEventListener("click", () => {
            this._registry.deactivate(config.id);
        });

        chip.appendChild(label);
        chip.appendChild(removeBtn);

        return chip;
    }
};

// register the class in the controller registry
webexpress.webui.Controller.registerClass("wx-webui-quickbar", webexpress.webui.QuickbarCtrl);
