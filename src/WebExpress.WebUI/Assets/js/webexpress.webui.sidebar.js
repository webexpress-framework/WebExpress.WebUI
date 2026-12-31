/**
 * Sidebar controller for responsive sidebars using WX-prefixed classes and CSS anchors for overlays.
 * Element types: .wx-sidebar-link, .wx-sidebar-separator, .wx-sidebar-header, .wx-sidebar-panel, .wx-sidebar-icon.
 * Compact mode is controlled via data-mode: "hide", "overlay" or, for links, "icon"
 * (the link stays in the rail as its icon, named by a tooltip).
 *
 * When collapsed to its rail, resting the pointer on the sidebar reveals the full
 * content as an offcanvas flyout until the pointer leaves. The flyout opens and
 * closes with a short delay, so a pointer that only crosses the rail does not make
 * it flicker, and it stays shut while the pointer rests on an icon of the rail,
 * which is a destination of its own. The first active item is scrolled into view
 * (expanding its ancestor groups) so the current location stays visible.
 *
 * A sidebar with an id remembers the groups the reader opened or closed with their
 * caret, by the id of the group's row, in the local storage, and builds them that
 * way again on the next page: the links of a tree are navigations, and a branch
 * opened by hand would otherwise close with every one of them. A group the reader
 * never touched keeps the state the server rendered (data-expanded), and the branch
 * holding the active row is still opened. data-persist-expanded="false" turns the
 * memory off.
 *
 * The following events are triggered:
 * - webexpress.webui.Event.REMOVE_EVENT
 * - webexpress.webui.Event.SHOW_EVENT
 * - webexpress.webui.Event.HIDE_EVENT
 * - webexpress.webui.Event.BREAKPOINT_CHANGE_EVENT
 * - webexpress.webui.Event.ICON_EDIT_EVENT
 */
webexpress.webui.SidebarCtrl = class extends webexpress.webui.MenuCtrl {
    static _nextGroupId = 0;

    /**
     * The time in milliseconds the pointer has to rest on the rail before the flyout opens.
     */
    static HOVER_OPEN_DELAY = 300;

    /**
     * The time in milliseconds the flyout stays open after the pointer has left it, so a
     * pointer that overshoots the edge for a moment does not close it.
     */
    static HOVER_CLOSE_DELAY = 250;

    /**
     * The most group states a sidebar remembers; the ones touched longest ago are forgotten first.
     */
    static EXPANDED_LIMIT = 500;

    _items = [];
    _expandedKey = null;
    _expandedStates = {};
    _resizeObserver = null;
    _hoverExpanded = false;
    _hoverOpenTimer = null;
    _hoverCloseTimer = null;
    _pointerOnRailEntry = false;

    /**
     * Initializes the sidebar control, parses content, and sets up layout.
     * @param {HTMLElement} element - The root element of the sidebar.
     */
    constructor(element) {
        super(element);
        this._element = element;
        this._isReduced = false;
        this._manualOverride = false;
        this._toolbarElement = null;

        // set breakpoint to a sensible default if not present
        this._breakpoint = parseInt(element.getAttribute("data-breakpoint"), 10) || 100;

        // both behaviors are opt-out: the server emits the attribute only to
        // disable them, so an absent attribute keeps the default enabled
        this._hoverExpandEnabled = element.getAttribute("data-hover-expanded") !== "false";
        this._scrollActiveEnabled = element.getAttribute("data-scroll-active") !== "false";

        // the open and closed groups are remembered per sidebar, so a sidebar needs an id
        // to have a memory; the server emits the attribute only to disable it
        this._expandedKey = element.id && element.getAttribute("data-persist-expanded") !== "false"
            ? `wx-sidebar-expanded-${element.id}`
            : null;
        this._expandedStates = this._loadExpandedStates();

        // parse structure before clearing html
        this._items = this._parseItems(element.children);

        // clean up the dom and remove all data attributes
        [...element.attributes]
            .filter(attr => attr.name.startsWith("data-"))
            .forEach(attr => element.removeAttribute(attr.name));

        element.classList.add("wx-sidebar");
        element.innerHTML = "";

        this._sidebarWrapper = document.createElement("div");
        this._sidebarWrapper.className = "wx-sidebar-wrapper";
        this._element.appendChild(this._sidebarWrapper);

        this._buildSidebar();
        this._buildFooter();
        this._setupResizeHandling();
        this._setupHoverFlyout();

        // set initial reduced state depending on window size
        this._isReduced = this._element.offsetWidth < this._breakpoint;
        this._updateView();
        this._scrollActiveIntoView();
    }

    /**
     * Parses all sidebar children and creates item descriptors.
     * @param {HTMLCollection} children - The original sidebar children.
     * @returns {Array} List of item descriptors.
     */
    _parseItems(children) {
        const items = [];
        const nodes = Array.from(children);

        for (let i = 0; i < nodes.length; i++) {
            const el = nodes[i];
            const dataset = el.dataset;
            const commonProps = {
                id: el.id || null,
                index: i,
                label: dataset.label || el.textContent.trim(),
                iconClass: dataset.icon,
                iconImg: dataset.image,
                mode: dataset.mode || "hide", // "hide" or "overlay"
                // action attributes
                primaryAction: Object.fromEntries(Object.entries(dataset)
                    .filter(([k]) => k.startsWith("wxPrimary"))
                    .map(([k, v]) => [
                        k.slice(9).replace(/^./, c => c.toLowerCase()),
                        v === "true" ? true : v === "false" ? false : v
                    ])
                ),
                secondaryAction: Object.fromEntries(Object.entries(dataset)
                    .filter(([k]) => k.startsWith("wxSecondary"))
                    .map(([k, v]) => [
                        k.slice(11).replace(/^./, c => c.toLowerCase()),
                        v === "true" ? true : v === "false" ? false : v
                    ])
                )
            };

            if (el.classList.contains("wx-sidebar-header")) {
                const header = {
                    ...commonProps,
                    type: "header",
                    badge: dataset.badge != null ? dataset.badge : null,
                    badgeColor: dataset.badgeColor || null,
                    badgeStyle: dataset.badgeStyle || null
                };
                header.element = this._createHeaderElement(header.label, header);
                items.push(header);
            } else if (el.classList.contains("wx-sidebar-separator")) {
                items.push({
                    ...commonProps,
                    type: "divider",
                    element: this._createDividerElement()
                });
            } else if (el.classList.contains("wx-sidebar-link")) {
                const isActive = dataset.active === "active";
                const isDisabled = dataset.active === "disabled";

                // a nested container holds the child links of a hierarchical
                // group; parsing it recursively turns a subtree of any depth
                // into nested item descriptors
                const childrenContainer = Array.from(el.children)
                    .find(child => child.classList && child.classList.contains("wx-sidebar-children"));
                const children = childrenContainer ? this._parseItems(childrenContainer.children) : [];

                // an optional container carries the entries of the trailing
                // "..." menu; it is a sibling of the children container so a
                // group can own both a subtree and its own options
                const optionsContainer = Array.from(el.children)
                    .find(child => child.classList && child.classList.contains("wx-sidebar-options"));
                const options = optionsContainer ? this._parseOptions(optionsContainer) : [];

                items.push({
                    ...commonProps,
                    type: "item",
                    link: dataset.uri || null,
                    tooltip: dataset.tooltip || dataset.title || null,
                    target: dataset.target || null,
                    isRemoveable: dataset.removeable === "true",
                    active: isActive,
                    disabled: isDisabled,
                    badge: dataset.badge != null ? dataset.badge : null,
                    badgeColor: dataset.badgeColor || null,
                    badgeStyle: dataset.badgeStyle || null,
                    colorCss: dataset.colorCss || null,
                    colorStyle: dataset.colorStyle || null,
                    backgroundColorCss: dataset.backgroundColorCss || null,
                    backgroundColorStyle: dataset.backgroundColorStyle || null,
                    expanded: dataset.expanded === "true",
                    children: children,
                    options: options,
                    element: null // created in _buildItemElement
                });
            } else if (el.classList.contains("wx-sidebar-control")) {
                items.push({
                    ...commonProps,
                    type: "panel",
                    content: el.firstElementChild ? this._detachElement(el.firstElementChild) : null,
                    element: null // created in _buildPanelElement
                });
            } else if (el.classList.contains("wx-sidebar-toolbar")) {
                el.classList.remove("wx-sidebar-toolbar");
                items.push({
                    index: i,
                    element: el,
                    type: "toolbar"
                });
            } else if (el.classList.contains("wx-sidebar-icon")) {
                items.push({
                    ...commonProps,
                    type: "icon",
                    uri: dataset.uri || dataset.wxUri || null,
                    iconEdit: dataset.iconEdit === "true",
                    iconText: dataset.iconText || null,
                    element: null,
                    // action attributes
                    primaryAction: {
                        action: dataset.wxPrimaryAction || null,
                        target: dataset.wxPrimaryTarget || null,
                        uri: dataset.wxPrimaryUri || null,
                        size: dataset.wxPrimarySize || null
                    },
                    secondaryAction: {
                        action: dataset.wxSecondaryAction || null,
                        target: dataset.wxSecondaryTarget || null,
                        uri: dataset.wxSecondaryUri || null,
                        size: dataset.wxSecondarySize || null
                    }
                });
            }
        }
        return items;
    }

    /**
     * Parses a "..." options container into dropdown descriptors, mirroring the
     * table and list option format so the shared DropdownCtrl can render them.
     * Both label fields are filled: the menu reads "text", while the sibling
     * controls use "content", so neither path renders an empty entry.
     * @param {HTMLElement} optionsContainer - The .wx-sidebar-options element.
     * @returns {Array} The parsed option descriptors.
     */
    _parseOptions(optionsContainer) {
        const options = [];
        for (const el of optionsContainer.children) {
            const cls = el.classList;
            if (cls.contains("wx-dropdown-divider") || cls.contains("wx-dropdownbutton-divider")) {
                options.push({ type: "divider" });
                continue;
            }
            if (cls.contains("wx-dropdown-header") || cls.contains("wx-dropdownbutton-header")) {
                const label = el.textContent.trim();
                options.push({ type: "header", text: label, content: label, icon: el.dataset.icon || null });
                continue;
            }

            const ds = el.dataset;
            const label = el.textContent.trim() || null;
            options.push({
                id: el.id || null,
                text: label,
                content: label,
                icon: ds.icon || null,
                image: ds.image || null,
                uri: ds.uri || ds.url || null,
                target: ds.target || null,
                tooltip: ds.tooltip || null,
                color: ds.color || null,
                disabled: el.hasAttribute("disabled"),
                primaryAction: Object.fromEntries(Object.entries(ds)
                    .filter(([k]) => k.startsWith("wxPrimary"))
                    .map(([k, v]) => [
                        k.slice(9).replace(/^./, c => c.toLowerCase()),
                        v === "true" ? true : v === "false" ? false : v
                    ])
                ),
                secondaryAction: Object.fromEntries(Object.entries(ds)
                    .filter(([k]) => k.startsWith("wxSecondary"))
                    .map(([k, v]) => [
                        k.slice(11).replace(/^./, c => c.toLowerCase()),
                        v === "true" ? true : v === "false" ? false : v
                    ])
                ),
                bind: { source: ds.wxSource || null }
            });
        }
        return options;
    }

    /**
     * Creates a header DOM element. A badge, when the header carries one, follows the
     * text as a small pill (for example a state of what the header names).
     * @param {string} text - The header text.
     * @param {Object} [item] - The header descriptor, read for badge, badgeColor and badgeStyle.
     * @returns {HTMLElement} The created header element.
     */
    _createHeaderElement(text, item = null) {
        const header = document.createElement("div");
        header.className = "wx-sidebar-header";
        header.textContent = text;

        if (item && item.badge != null && item.badge !== "") {
            const badge = document.createElement("span");
            badge.className = "wx-sidebar-header-badge badge";
            if (item.badgeColor) {
                badge.classList.add(...String(item.badgeColor).split(/\s+/).filter(Boolean));
            }
            if (item.badgeStyle) {
                badge.style.cssText = item.badgeStyle;
            }
            badge.textContent = String(item.badge);
            header.appendChild(badge);
        }

        return header;
    }

    /**
     * Creates a divider DOM element.
     * @returns {HTMLElement} The created divider element.
     */
    _createDividerElement() {
        const divider = document.createElement("div");
        divider.className = "wx-sidebar-divider";
        return divider;
    }

    /**
     * Builds the main DOM structure for items and panels.
     */
    _buildSidebar() {
        // a leaf needs the marker slot only where it has to line up with a
        // caret, and only against the rows it actually sits among
        const hierarchical = this._sectionHierarchy(this._items);

        for (let index = 0; index < this._items.length; index++) {
            const item = this._items[index];
            if (item.type === "toolbar") {
                continue;
            }

            // a descriptor without a pre-built element (the REST path, or a
            // rebuild through setItems) is materialised here; header and divider
            // elements already parsed from the dom carry their element and stay
            if (item.type === "item" || item.type === "panel" || item.type === "icon" || !item.element) {
                item.element = this._buildItem(item, hierarchical[index]);
            }

            if (item.element) {
                this._sidebarWrapper.appendChild(item.element);
            }
        }
    }

    /**
     * Determines whether a run of rows forms a hierarchical structure, which is
     * the case as soon as a single row of it owns children.
     * @param {Array<Object>} items - The descriptors of one run.
     * @returns {boolean} True when the run is a tree rather than a flat list.
     */
    _isHierarchical(items) {
        return (items || []).some(x => x && x.type === "item" && x.children && x.children.length);
    }

    /**
     * Decides, for every entry of the top level, whether the structure it
     * belongs to is hierarchical.
     * @remarks
     * The question is asked per <i>section</i> rather than for the sidebar as a
     * whole, because a section is the structure a row actually belongs to:
     * headers and dividers separate them, and the block of navigation links
     * above a document tree must not grow bullets just because the tree below
     * it has branches. Within a section it is all or nothing - the point of the
     * marker is that the rows of one structure line up with each other.
     * @param {Array<Object>} items - The descriptors of the top level.
     * @returns {Array<boolean>} One flag per entry, in the same order.
     */
    _sectionHierarchy(items) {
        const entries = items || [];
        const flags = new Array(entries.length).fill(false);
        let start = 0;

        const close = (end) => {
            if (this._isHierarchical(entries.slice(start, end))) {
                for (let i = start; i < end; i++) {
                    flags[i] = true;
                }
            }

            start = end + 1;
        };

        for (let i = 0; i < entries.length; i++) {
            const type = entries[i] && entries[i].type;

            if (type === "header" || type === "divider") {
                close(i);
            }
        }

        close(entries.length);

        return flags;
    }

    /**
     * Builds the DOM element for an item descriptor by dispatching on its type,
     * so the constructor path, the setItems path and the nested-children path
     * all share a single build routine.
     * @param {Object} item - The item descriptor.
     * @param {boolean} [hierarchical] - Whether the row belongs to a tree and therefore
     * carries the marker slot that lines it up with the carets of its group siblings.
     * @returns {HTMLElement|null} The built element, or null for an unknown type.
     */
    _buildItem(item, hierarchical = false) {
        switch (item.type) {
            case "header": return this._createHeaderElement(item.label, item);
            case "divider": return this._createDividerElement();
            case "item": return this._buildItemElement(item, hierarchical);
            case "panel": return this._buildPanelElement(item);
            case "icon": return this._buildIconElement(item);
            default: return null;
        }
    }

    /**
     * Replaces the sidebar items with a new set of descriptors and rebuilds the
     * item area, keeping the footer and the responsive machinery intact. An
     * async control (for example the REST sidebar) calls this once its data
     * arrives; the shape of a descriptor matches what _parseItems produces.
     * @param {Array<Object>} descriptors - The new item descriptors.
     */
    setItems(descriptors) {
        this._items = Array.isArray(descriptors) ? descriptors : [];
        this._sidebarWrapper.innerHTML = "";
        this._buildSidebar();

        // an open flyout has widened the element, so its offsetWidth no longer
        // reflects the collapsed rail; leave the reduced state untouched then
        if (!this._hoverExpanded) {
            this._isReduced = this._element.offsetWidth < this._breakpoint;
        }
        this._updateView();
        this._scrollActiveIntoView();
    }

    /**
     * Constructs the DOM for a navigation item (link).
     * @param {Object} item - The item descriptor.
     * @param {boolean} [hierarchical] - Whether the row belongs to a tree and therefore
     * carries the marker slot that lines it up with the carets of its group siblings.
     * @returns {HTMLElement} The constructed item element.
     */
    _buildItemElement(item, hierarchical = false) {
        const wrapper = document.createElement("div");
        if (item.id) {
            wrapper.id = item.id;
        }
        wrapper.className = "wx-sidebar-link";
        if (item.active) {
            wrapper.classList.add("active");
        }

        if (item.disabled) {
            wrapper.classList.add("disabled");
        }

        // apply the optional text and background colors; each arrives either as
        // a framework css class or as an inline style, mirroring the server-side
        // color pair, so a row can be tinted without extra css
        const colorClasses = [item.colorCss, item.backgroundColorCss]
            .filter(Boolean)
            .flatMap(value => value.split(/\s+/).filter(Boolean));
        if (colorClasses.length) {
            wrapper.classList.add(...colorClasses);
        }
        // the fill first: it brings a text color of its own, which a text color the author set
        // must be able to override
        const colorStyle = [item.backgroundColorStyle, item.colorStyle].filter(Boolean).join(" ");
        if (colorStyle) {
            wrapper.style.cssText = colorStyle;
        }

        // apply action attributes
        if (item.primaryAction) {
            for (const [key, value] of Object.entries(item.primaryAction)) {
                if (value) {
                    const htmlName = `data-wx-primary-${key.toLowerCase()}`;
                    wrapper.setAttribute(htmlName, value);
                }
            }
        }

        if (item.secondaryAction) {
            for (const [key, value] of Object.entries(item.secondaryAction)) {
                if (value) {
                    const htmlName = `data-wx-secondary-${key.toLowerCase()}`;
                    wrapper.setAttribute(htmlName, value);
                }
            }
        }

        const link = document.createElement("a");
        link.className = "wx-link";
        if (item.link) {
            webexpress.webui.Url.link(link, item.link);
        }
        if (item.target) {
            link.target = item.target;
        }
        if (item.tooltip) {
            link.title = item.tooltip;
        }
        // the rail names the link by a tooltip when its label is folded away
        item.anchor = link;

        // icon container
        const iconSpan = document.createElement("span");
        iconSpan.className = "wx-icon-container";

        if (item.iconClass) {
            const icon = document.createElement("i");
            icon.className = item.iconClass;
            iconSpan.appendChild(icon);
        } else if (item.iconImg) {
            const img = document.createElement("img");
            img.className = "wx-icon";
            img.src = item.iconImg;
            img.alt = "";
            iconSpan.appendChild(img);
        } else if (item.label) {
            // a link without an icon shows its first letter in the rail, so it still has a face
            // there; the stylesheet draws the letter only while the label is folded away
            iconSpan.dataset.initial = String(item.label).trim().charAt(0).toUpperCase();
        }
        link.appendChild(iconSpan);

        // label
        const label = document.createElement("span");
        label.className = "wx-label";
        label.textContent = item.label;
        link.appendChild(label);

        wrapper.appendChild(link);

        // badge sits at the trailing edge of the row, ahead of the remove button
        if (item.badge != null && item.badge !== "") {
            const badge = document.createElement("span");
            badge.className = "wx-sidebar-badge badge";
            if (item.badgeColor) {
                badge.classList.add(...String(item.badgeColor).split(/\s+/).filter(Boolean));
            }
            if (item.badgeStyle) {
                badge.style.cssText = item.badgeStyle;
            }
            badge.textContent = String(item.badge);
            wrapper.appendChild(badge);
        }

        // remove button
        if (item.isRemoveable) {
            const removeBtn = document.createElement("button");
            removeBtn.className = "btn wx-button-close";
            removeBtn.title = this._i18n ? this._i18n("webexpress.webui:remove", "Remove") : "Remove";
            removeBtn.innerHTML = `<i class="${this._iconClass("xmark")}"></i>`;
            removeBtn.addEventListener("click", (e) => {
                e.preventDefault();
                e.stopPropagation();
                if (wrapper.parentElement) {
                    wrapper.parentElement.removeChild(wrapper);
                }
                this._dispatch(webexpress.webui.Event.REMOVE_EVENT, { label: item.label });
            });
            wrapper.appendChild(removeBtn);
        }

        // trailing "..." menu; reuses the shared dropdown control and is
        // revealed on hover through css, like the removable button. it applies
        // to leaves and groups alike, so a tree node can expand and still offer
        // its own actions
        if (item.options && item.options.length) {
            const options = document.createElement("div");
            options.className = "wx-sidebar-options";
            options.dataset.icon = this._iconClass("more");
            options.dataset.size = "btn-sm";
            options.dataset.border = "false";
            options.title = this._i18n("webexpress.webui:table.options.label", "Options");
            wrapper.appendChild(options);
            new webexpress.webui.DropdownCtrl(options).items = item.options;
        }

        // a leaf that belongs to a hierarchical structure gets a bullet in the
        // caret's slot: it aligns the row with the group rows beside it and
        // reads as a terminal node. That is every row inside a group, and also
        // a root row of a section that holds one - a tree whose roots sat
        // further left than its branches read as two lists. A flat section owns
        // no carets to line up with and stays unmarked. A group instead nests
        // its children under the row so the subtree collapses as a unit
        if (!item.children || item.children.length === 0) {
            if (hierarchical) {
                // the dot of the icon set, the same glyph the tree marks its leaves with, so a
                // sidebar link and a sidebar tree read alike and follow the set the page carries
                const bullet = document.createElement("span");
                bullet.className = "wx-sidebar-bullet";
                bullet.setAttribute("aria-hidden", "true");
                const glyph = document.createElement("i");
                glyph.className = this._iconClass("dot");
                bullet.appendChild(glyph);
                wrapper.prepend(bullet);
            }
            return wrapper;
        }

        return this._wrapAsGroup(item, wrapper);
    }

    /**
     * Wraps a link row that owns children into a collapsible group: a caret in
     * the row toggles a children container built recursively from the item's
     * descriptors. The caret stops the click from following the link, so a
     * parent can both navigate and expand.
     * @param {Object} item - The item descriptor carrying the children.
     * @param {HTMLElement} row - The already built link row.
     * @returns {HTMLElement} The group element.
     */
    _wrapAsGroup(item, row) {
        const group = document.createElement("div");
        group.className = "wx-sidebar-group";

        // what the reader chose for this group on an earlier page wins over the server's default
        const remembered = this._rememberedExpanded(item.id);
        const expanded = remembered ?? item.expanded;
        if (expanded) {
            group.classList.add("wx-expanded");
        }

        const caret = document.createElement("button");
        caret.type = "button";
        caret.className = "wx-sidebar-caret btn";
        // named after its group; whether that is open is said by the expanded state
        caret.setAttribute("aria-label", item.label || this._i18n("webexpress.webui:sidebar.toggle", "Toggle"));
        caret.innerHTML = `<i class="${this._iconClass("chevron-right")}"></i>`;
        // the caret says whether the group it opens is open, and which one that is
        caret.setAttribute("aria-expanded", expanded ? "true" : "false");
        caret.addEventListener("click", (e) => {
            e.preventDefault();
            e.stopPropagation();
            const open = group.classList.toggle("wx-expanded");
            caret.setAttribute("aria-expanded", open ? "true" : "false");
            this._rememberExpanded(item.id, open);
        });
        row.prepend(caret);

        // a group that leads nowhere of its own opens with its whole row, not only with the caret
        const leadsSomewhere = item.link || Object.values(item.primaryAction || {}).some(Boolean);
        if (!leadsSomewhere) {
            row.querySelector(":scope > .wx-link")?.addEventListener("click", (e) => {
                // like the caret: opening a group is no choice of destination, the flyout stays
                e.preventDefault();
                e.stopPropagation();
                caret.click();
            });
        }

        const childrenWrap = document.createElement("div");
        childrenWrap.className = "wx-sidebar-children";
        childrenWrap.id = "wx-sidebar-group-" + (++webexpress.webui.SidebarCtrl._nextGroupId);
        caret.setAttribute("aria-controls", childrenWrap.id);
        for (const child of item.children) {
            // every row below a group is inside the tree by construction, so it
            // is marked whether or not its own level holds a further group
            const childElement = this._buildItem(child, true);
            if (childElement) {
                childrenWrap.appendChild(childElement);
            }
        }

        group.appendChild(row);
        group.appendChild(childrenWrap);

        return group;
    }

    /**
     * Reads the remembered group states of this sidebar.
     * @returns {Object<string, number>} The states by row id: 1 open, 0 closed. Empty when the
     * sidebar has no memory or the stored value is unreadable.
     */
    _loadExpandedStates() {
        const states = webexpress.webui.LocalStorage.getJson(this._expandedKey);

        return states && typeof states === "object" && !Array.isArray(states) ? states : {};
    }

    /**
     * Answers what the reader last chose for a group.
     * @param {string|null} id - The id of the group's row.
     * @returns {boolean|null} True when opened, false when closed, null when never touched (or
     * the sidebar has no memory).
     */
    _rememberedExpanded(id) {
        if (!id || !this._expandedKey || !Object.prototype.hasOwnProperty.call(this._expandedStates, id)) {
            return null;
        }

        return this._expandedStates[id] === 1;
    }

    /**
     * Remembers the reader's choice for a group, as the one touched last. The states are read
     * again first, so a choice made meanwhile on another page of the same sidebar is kept.
     * @param {string|null} id - The id of the group's row; a group without one is not remembered.
     * @param {boolean} expanded - Whether the group is open now.
     */
    _rememberExpanded(id, expanded) {
        if (!id || !this._expandedKey) {
            return;
        }

        const states = this._loadExpandedStates();

        delete states[id];
        states[id] = expanded ? 1 : 0;

        const ids = Object.keys(states);
        for (let i = 0; i < ids.length - webexpress.webui.SidebarCtrl.EXPANDED_LIMIT; i++) {
            delete states[ids[i]];
        }

        this._expandedStates = states;
        webexpress.webui.LocalStorage.setJson(this._expandedKey, states);
    }

    /**
     * Constructs the DOM for a sidebar icon item.
     * @param {Object} item - The icon item descriptor.
     * @returns {HTMLElement} The constructed icon element.
     */
    _buildIconElement(item) {
        // the wrapper is not a control: the edit button inside it is what takes the focus
        const iconWrapper = document.createElement("div");
        iconWrapper.className = "wx-sidebar-icon";

        // icon presentation
        let iconEl = null;
        if (item.iconClass) {
            iconEl = document.createElement("i");
            iconEl.className = "wx-sidebar-icon-graphic " + item.iconClass;
        } else if (item.iconImg) {
            iconEl = document.createElement("img");
            iconEl.className = "wx-sidebar-icon-graphic wx-icon";
            iconEl.src = item.iconImg;
            // the picture stands for the entry when no text is shown beside it
            iconEl.alt = item.iconText ? "" : (item.label || "");
        }
        if (iconEl) {
            iconWrapper.appendChild(iconEl);
        }

        // optional text below the icon
        if (item.iconText) {
            const text = document.createElement("div");
            text.className = "wx-sidebar-icon-text";
            text.textContent = item.iconText;
            iconWrapper.appendChild(text);
        }

        // edit button
        if (item.iconEdit) {
            const editBtn = document.createElement("button");
            editBtn.type = "button";
            editBtn.className = "wx-sidebar-icon-edit";
            editBtn.title = this._i18n("webexpress.webui:edit", "Edit");
            editBtn.innerHTML = `<i class="${this._iconClass("pen")}"></i>`;
            if (item.uri) {
                editBtn.setAttribute("data-wx-uri", item.uri);
            }

            // apply action attributes
            if (item.primaryAction) {
                for (const [key, value] of Object.entries(item.primaryAction)) {
                    if (value) {
                        const htmlName = `data-wx-primary-${key.toLowerCase()}`;
                        editBtn.setAttribute(htmlName, value);
                    }
                }
            }

            if (item.secondaryAction) {
                for (const [key, value] of Object.entries(item.secondaryAction)) {
                    if (value) {
                        const htmlName = `data-wx-secondary-${key.toLowerCase()}`;
                        editBtn.setAttribute(htmlName, value);
                    }
                }
            }

            iconWrapper.appendChild(editBtn);
        }

        return iconWrapper;
    }

    /**
     * Constructs the DOM for a panel control.
     * @param {Object} item - The panel item descriptor.
     * @returns {HTMLElement} The constructed panel element.
     */
    _buildPanelElement(item) {
        const panel = document.createElement("div");
        panel.className = "wx-sidebar-panel";

        // trigger/icon area for reduced mode
        const trigger = document.createElement("div");
        trigger.className = "wx-sidebar-panel-trigger";

        if (item.iconClass) {
            const icon = document.createElement("i");
            icon.className = item.iconClass;
            trigger.appendChild(icon);
        } else if (item.iconImg) {
            const img = document.createElement("img");
            img.className = "wx-icon";
            img.src = item.iconImg;
            img.alt = "";
            trigger.appendChild(img);
        }

        // content area
        const contentContainer = document.createElement("div");
        contentContainer.className = "wx-sidebar-panel-content";
        if (item.content) {
            contentContainer.appendChild(item.content);
        }

        panel.appendChild(trigger);
        panel.appendChild(contentContainer);

        // bind click for overlay mode; the trigger is a button to the keyboard as well
        if (item.mode === "overlay") {
            trigger.setAttribute("role", "button");
            trigger.setAttribute("tabindex", "0");
            trigger.setAttribute("aria-haspopup", "dialog");
            if (item.label) { trigger.setAttribute("aria-label", item.label); }
            const open = () => {
                if (this._isReduced && item.content) {
                    this._showPanelOverlay(item, trigger);
                }
            };
            trigger.addEventListener("click", open);
            trigger.addEventListener("keydown", (e) => {
                if (e.key === "Enter" || e.key === " ") {
                    e.preventDefault();
                    open();
                }
            });
        }

        return panel;
    }

    /**
     * Builds a toolbar at the footer of the sidebar, if available.
     * Defines controller property as non-enumerable to prevent circular JSON error.
     */
    _buildFooter() {
        for (const item of this._items) {
            if (item.type === "toolbar") {
                this._toolbarElement = item.element;

                if (!this._toolbarElement._toolbarCtrl) {
                    // define as non-enumerable to prevent JSON.stringify circular reference issues
                    Object.defineProperty(this._toolbarElement, "_toolbarCtrl", {
                        value: new webexpress.webui.ToolbarCtrl(this._toolbarElement),
                        writable: true,
                        configurable: true,
                        enumerable: false
                    });
                }

                this._element.appendChild(this._toolbarElement);
                break;
            }
        }
    }

    /**
     * Sets up resize handling using ResizeObserver.
     */
    _setupResizeHandling() {
        // resize callback
        const onResize = () => {
            // only trigger resize logic if no manual override and no open flyout;
            // a flyout temporarily widens the element and would otherwise be
            // measured as "expanded" and flip the reduced state
            if (!this._manualOverride && !this._hoverExpanded) {
                const reduced = this._element.offsetWidth < this._breakpoint;
                if (reduced !== this._isReduced) {
                    this._isReduced = reduced;
                    this._updateView();
                    this._dispatch(webexpress.webui.Event.BREAKPOINT_CHANGE_EVENT, { reduced: this._isReduced });
                }
            }
        };

        // debounce wrapper
        let timeout;
        const debouncedResize = () => {
            if (timeout) {
                clearTimeout(timeout);
            }
            timeout = setTimeout(onResize, 70);
        };

        // observe the sidebar element for size changes
        if (typeof ResizeObserver === "function") {
            this._resizeObserver = new ResizeObserver(debouncedResize);
            this._resizeObserver.observe(this._element);
        } else {
            window.addEventListener("resize", debouncedResize);
        }
    }

    /**
     * Updates the sidebar CSS classes based on the current state.
     * Prevents DOM rebuilding to ensure performance.
     * Uses ID in event payload to avoid circular JSON errors.
     */
    _updateView() {
        if (this._isReduced) {
            this._element.classList.add("wx-sidebar-reduced");
            this._dispatch(webexpress.webui.Event.HIDE_EVENT, { sidebarId: this._element.id });
        } else {
            this._element.classList.remove("wx-sidebar-reduced");
            this._dispatch(webexpress.webui.Event.SHOW_EVENT, { sidebarId: this._element.id });
        }

        // a hover flyout keeps the reduced rail but paints the items expanded,
        // so per-item visibility follows the flyout state, not the rail state
        this._applyItemVisibility(this._isReduced && !this._hoverExpanded);
    }

    /**
     * Applies the per-item show/hide and sizing rules for either the compact
     * (rail) layout or the expanded layout. Split out from _updateView so the
     * hover flyout can render the items expanded while the element itself stays
     * in its reduced state.
     * @param {boolean} reduced - Whether to render the compact rail layout.
     */
    _applyItemVisibility(reduced) {
        for (const item of this._items) {
            if (item.type === "toolbar") {
                continue;
            }

            const el = item.element;
            const mode = item.mode;

            if (item.type === "panel") {
                const trigger = el.querySelector(".wx-sidebar-panel-trigger");
                const content = el.querySelector(".wx-sidebar-panel-content");

                if (reduced) {
                    if (mode === "hide") {
                        el.style.display = "none";
                    } else {
                        el.style.display = "";
                        if (mode === "overlay") {
                            el.classList.add("wx-mode-overlay");
                            if (trigger) { trigger.style.display = ""; }
                            if (content) { content.style.display = "none"; }
                        }
                    }
                } else {
                    el.style.display = "";
                    el.classList.remove("wx-mode-overlay");

                    if (trigger) { trigger.style.display = "none"; }
                    if (content) { content.style.display = ""; }
                }
            } else if (item.type === "icon") {
                if (el) {
                    if (reduced) {
                        el.classList.add("wx-sidebar-icon-small");
                        el.classList.remove("wx-sidebar-icon-large");
                    } else {
                        el.classList.remove("wx-sidebar-icon-small");
                        el.classList.add("wx-sidebar-icon-large");
                    }
                    el.style.display = "";
                }
            } else if (item.type === "item") {
                // a link in icon mode stays in the rail as its icon; every other link leaves it
                const rail = reduced && mode === "icon";
                el.style.display = reduced && !rail ? "none" : "";
                el.classList.toggle("wx-sidebar-rail", rail);
                this._applyRailName(item, rail);
            } else {
                if (reduced && mode === "hide") {
                    el.style.display = "none";
                } else {
                    el.style.display = "";
                }
            }
        }
    }

    /**
     * Names a link of the rail by a tooltip: its label is folded away there, so the pointer
     * needs the word the expanded row shows. A tooltip of the link's own wins and stays.
     * @param {Object} item - The item descriptor.
     * @param {boolean} rail - Whether the link is shown as an icon of the rail.
     */
    _applyRailName(item, rail) {
        const anchor = item.anchor;
        if (!anchor || item.tooltip) {
            return;
        }

        if (rail && item.label) {
            anchor.title = item.label;
        } else {
            anchor.removeAttribute("title");
        }
    }

    /**
     * Wires the hover flyout: while the sidebar is reduced to its rail, resting
     * the pointer on the item area reveals the full content as an overlay, and
     * leaving the sidebar collapses it back to the rail. Both happen after a
     * short delay (HOVER_OPEN_DELAY, HOVER_CLOSE_DELAY), so a pointer on its way
     * to the content does not open the flyout and one that overshoots its edge
     * for a moment does not close it. Opening is bound to the item area alone
     * so hovering the footer toolbar (a sibling of the wrapper) never triggers
     * the flyout; closing stays on the whole element so moving between the
     * items and the toolbar within an open flyout keeps it open until the
     * pointer leaves the sidebar entirely. An icon of the rail is a destination
     * of its own: resting on it shows its name and leaves the flyout shut, and a
     * press anywhere cancels a pending open, so a click on the rail lands where
     * it was aimed. The listeners live for the controller's whole lifetime and
     * consult the reduced state at event time, so they stay correct across
     * breakpoint changes. The whole flyout is opt-out through
     * data-hover-expanded, so no listeners are wired when it is disabled.
     */
    _setupHoverFlyout() {
        if (!this._hoverExpandEnabled) {
            return;
        }

        this._sidebarWrapper.addEventListener("mouseenter", () => {
            this._cancelFlyoutClose();
            this._scheduleFlyoutOpen();
        });
        this._sidebarWrapper.addEventListener("mouseover", (e) => {
            const target = e.target && typeof e.target.closest === "function" ? e.target : null;
            this._pointerOnRailEntry = !!(target && target.closest(".wx-sidebar-rail"));
            if (this._pointerOnRailEntry) {
                this._cancelFlyoutOpen();
            } else {
                this._scheduleFlyoutOpen();
            }
        });
        this._element.addEventListener("mouseenter", () => {
            this._cancelFlyoutClose();
        });
        this._element.addEventListener("mouseleave", () => {
            this._cancelFlyoutOpen();
            this._pointerOnRailEntry = false;
            this._scheduleFlyoutClose();
        });
        this._element.addEventListener("pointerdown", () => {
            this._cancelFlyoutOpen();
        });

        // choosing a navigation entry dismisses the flyout so it does not linger
        // over the content after the user has picked a destination; the caret,
        // the "..." menu and the remove button sit outside the link and so keep
        // the flyout open for continued interaction. The split toggle widens the
        // sidebar for good, which leaves no reason for the overlay either
        this._element.addEventListener("click", (e) => {
            const target = e.target && typeof e.target.closest === "function" ? e.target : null;
            if (this._hoverExpanded && target && target.closest(".wx-link, [data-wx-primary-action='split']")) {
                this._closeFlyout();
            }
        });

        // escape puts the overlay away from the keyboard
        this._element.addEventListener("keydown", (e) => {
            if (e.key === "Escape" && this._hoverExpanded) {
                this._closeFlyout();
            }
        });
    }

    /**
     * Opens the flyout once the pointer has rested on the rail for the open delay. Nothing
     * is scheduled while the sidebar is expanded, while the flyout is already open or while
     * an open is pending, so a pointer moving across the rail does not restart the wait.
     */
    _scheduleFlyoutOpen() {
        if (!this._isReduced || this._hoverExpanded || this._hoverOpenTimer || this._pointerOnRailEntry) {
            return;
        }

        this._hoverOpenTimer = setTimeout(() => {
            this._hoverOpenTimer = null;
            if (this._isReduced && !this._pointerOnRailEntry) {
                this._openFlyout();
            }
        }, webexpress.webui.SidebarCtrl.HOVER_OPEN_DELAY);
    }

    /**
     * Drops a pending open of the flyout.
     */
    _cancelFlyoutOpen() {
        if (this._hoverOpenTimer) {
            clearTimeout(this._hoverOpenTimer);
            this._hoverOpenTimer = null;
        }
    }

    /**
     * Closes the open flyout after the close delay, unless the pointer comes back first.
     */
    _scheduleFlyoutClose() {
        if (!this._hoverExpanded || this._hoverCloseTimer) {
            return;
        }

        this._hoverCloseTimer = setTimeout(() => {
            this._hoverCloseTimer = null;
            this._closeFlyout();
        }, webexpress.webui.SidebarCtrl.HOVER_CLOSE_DELAY);
    }

    /**
     * Drops a pending close of the flyout.
     */
    _cancelFlyoutClose() {
        if (this._hoverCloseTimer) {
            clearTimeout(this._hoverCloseTimer);
            this._hoverCloseTimer = null;
        }
    }

    /**
     * Opens the hover flyout: the reduced rail is lifted into a fixed overlay
     * pinned over its current position and its items are painted expanded. Fixed
     * positioning keeps the surrounding layout untouched (the rail's slot in the
     * flow is unchanged) and works regardless of how the sidebar is embedded.
     */
    _openFlyout() {
        this._cancelFlyoutOpen();
        if (this._hoverExpanded) {
            return;
        }
        this._hoverExpanded = true;

        // pin to the rail's current viewport box before the class widens it, so
        // the overlay starts exactly where the rail sits
        const rect = this._element.getBoundingClientRect();
        this._element.style.top = `${rect.top}px`;
        this._element.style.left = `${rect.left}px`;
        this._element.style.height = `${rect.height}px`;

        this._element.classList.add("wx-sidebar-flyout");
        this._applyItemVisibility(false);
    }

    /**
     * Closes the hover flyout and returns the sidebar to its layout slot,
     * clearing the pinned position. The slot may have been widened while the
     * flyout covered it (the split toggle inside the flyout expands the pane),
     * and the resize handling skips every measurement during the flyout, so the
     * reduced state is measured afresh here rather than restored blindly.
     */
    _closeFlyout() {
        this._cancelFlyoutOpen();
        this._cancelFlyoutClose();
        if (!this._hoverExpanded) {
            return;
        }
        this._hoverExpanded = false;

        this._element.classList.remove("wx-sidebar-flyout");
        this._element.style.top = "";
        this._element.style.left = "";
        this._element.style.height = "";

        if (!this._manualOverride) {
            const reduced = this._element.offsetWidth < this._breakpoint;
            if (reduced !== this._isReduced) {
                this._isReduced = reduced;
                this._updateView();
                this._dispatch(webexpress.webui.Event.BREAKPOINT_CHANGE_EVENT, { reduced: this._isReduced });
                return;
            }
        }

        this._applyItemVisibility(this._isReduced);
    }

    /**
     * Brings the first active item into view so the current location is visible
     * without manual scrolling. Ancestor groups of a nested active row are
     * expanded first, otherwise a collapsed branch would leave it unrendered,
     * and the scroll is confined to the sidebar's own container so the
     * surrounding page never moves.
     */
    _scrollActiveIntoView() {
        if (!this._scrollActiveEnabled) {
            return;
        }

        const wrapper = this._sidebarWrapper;
        if (!wrapper) {
            return;
        }

        const active = wrapper.querySelector(".wx-sidebar-link.active");
        if (!active) {
            return;
        }

        // expand the ancestor groups synchronously so a nested active row is
        // rendered right away, independent of the deferred scroll below
        for (let ancestor = active.parentElement; ancestor && ancestor !== wrapper; ancestor = ancestor.parentElement) {
            if (ancestor.classList.contains("wx-sidebar-group")) {
                ancestor.classList.add("wx-expanded");
                ancestor.querySelector(":scope > .wx-sidebar-link > .wx-sidebar-caret")
                    ?.setAttribute("aria-expanded", "true");
            }
        }

        // defer the scroll to the next frame: on the first pass the sidebar can
        // still be laid out by an ancestor split whose panes are not sized yet
        // (controllers initialise depth-first, so this sidebar builds before its
        // enclosing split), leaving the item area non-scrollable so an immediate
        // scrollTop write would be lost. running after layout guarantees a
        // scrollable container.
        const scroll = () => {
            // re-query inside the frame: a rebuild (for example a REST setItems)
            // between scheduling and firing may have replaced the active row
            const target = wrapper.querySelector(".wx-sidebar-link.active");
            if (!target) {
                return;
            }

            const containerRect = wrapper.getBoundingClientRect();
            const activeRect = target.getBoundingClientRect();
            if (activeRect.top < containerRect.top) {
                wrapper.scrollTop -= containerRect.top - activeRect.top;
            } else if (activeRect.bottom > containerRect.bottom) {
                wrapper.scrollTop += activeRect.bottom - containerRect.bottom;
            }
        };

        if (typeof requestAnimationFrame === "function") {
            requestAnimationFrame(scroll);
        } else {
            scroll();
        }
    }

    /**
     * Opens the overlay panel for panel items in overlay mode.
     * @param {Object} item - The panel item descriptor.
     * @param {HTMLElement} triggerEl - The element triggering the overlay.
     */
    _showPanelOverlay(item, triggerEl) {
        // create overlay panel element
        const overlayPanel = document.createElement("div");
        overlayPanel.className = "wx-sidebar-panel-overlay";
        const content = document.createElement("div");
        content.className = "wx-sidebar-panelcontent";

        // clone content for overlay to avoid moving it out of sidebar structure
        // or move it temporarily if event handlers must be preserved
        // here we assume content needs to be moved to preserve state
        if (item.content) {
            content.appendChild(item.content);
        }
        overlayPanel.appendChild(content);
        this._element.appendChild(overlayPanel);

        // retain the sidebar as the theme and dialog owner of the top-layer panel
        if (typeof this._initializeMenu === "function") {
            this._initializeMenu(triggerEl, overlayPanel);
            webexpress.webui.NativeMenu.show(overlayPanel);
        }

        // avoid passing DOM element to payload to prevent potential circular reference issues
        this._dispatch(webexpress.webui.Event.SHOW_EVENT, { overlayActive: true });

        const closeOverlay = () => {
            // restore content to sidebar
            if (item.content && item.element) {
                const contentContainer = item.element.querySelector(".wx-sidebar-panel-content");
                if (contentContainer) {
                    contentContainer.appendChild(item.content);
                }
            }

            webexpress.webui.NativeMenu.hide(overlayPanel);

            if (overlayPanel.parentElement) {
                overlayPanel.parentElement.removeChild(overlayPanel);
            }
            this._dispatch(webexpress.webui.Event.HIDE_EVENT, { overlayActive: false });
        };

        overlayPanel.addEventListener("toggle", (event) => {
            if (event.newState === "closed") { closeOverlay(); }
        });
    }

    /**
     * Expands sidebar to full view.
     */
    expand() {
        this._closeFlyout();
        this._isReduced = false;
        this._manualOverride = true;
        this._updateView();
    }

    /**
     * Reduces sidebar to compact view.
     */
    reduce() {
        this._closeFlyout();
        this._isReduced = true;
        this._manualOverride = true;
        this._updateView();
    }

    /**
     * Cleans up resources.
     */
    destroy() {
        this._cancelFlyoutOpen();
        this._cancelFlyoutClose();
        if (this._resizeObserver) {
            this._resizeObserver.disconnect();
        }
        if (this._toolbarElement && this._toolbarElement.parentElement === this._element) {
            this._element.removeChild(this._toolbarElement);
        }
        this._element.innerHTML = "";
    }
};

// register controller
webexpress.webui.Controller.registerClass("wx-webui-sidebar", webexpress.webui.SidebarCtrl);