/**
 * ViewCtrl - Multi-View Switcher.
 * The layout decides how the views are offered:
 * - default:     the title and description of the active view, with a dropdown
 *                beside them to switch.
 * - togglegroup: the shared presentation switch (webexpress.webui.ViewSwitcher)
 *                alone, so it looks and behaves the same as on every other
 *                surface that offers several views of one subject.
 * data-switch-target places the toolbar with the switch elsewhere instead of in the
 * first row of the view, for example slot:tab-toolbar into the header of the enclosing
 * tab (webexpress.webui.Slot); it is shown there while the view is.
 *
 * The following events are triggered:
 * - webexpress.webui.Event.CHANGE_VISIBILITY_EVENT
 */
webexpress.webui.ViewCtrl = class extends webexpress.webui.Ctrl {

    // core state
    _viewsConfig = [];
    _activeViewIndex = -1;
    _storageKey = "";
    _layout = "default";

    // dropdown control instance and host element (default layout only)
    _viewDropdownCtrl = null;
    _viewDropdownHost = null;

    // the shared presentation switch (togglegroup layout only)
    _switcher = null;

    // the target the toolbar with the switch is placed into, and the handle of the
    // placed toolbar (webexpress.webui.Slot)
    _switchTarget = "";
    _switchSlot = null;

    // mutation observers for header/footer
    _headerObserver = null;
    _footerObserver = null;

    // ui references
    _views = {
        toolbar: null,
        statusbar: null,
        masterPane: null,
        bodyWrapper: null,
        header: null,
        footer: null,
        headerNodes: [],
        footerNodes: []
    };

    _ctrls = {
        activeMaster: null
    };

    _elements = {
        title: null,
        desc: null,
        icon: null
    };

    /**
     * Construct controller.
     * @param {HTMLElement} element - The Host element.
     */
    constructor(element) {
        super(element);

        // generate storage key based on element id or fallback
        this._storageKey = element.dataset.persistKey || (element.id ? `wx_view_state_${element.id}` : null);

        // resolve layout (default | togglegroup)
        const rawLayout = (element.dataset.layout || "default").trim().toLowerCase();
        this._layout = rawLayout === "togglegroup" ? "togglegroup" : "default";

        // where the switch is placed: its own row (empty), or a target such as the
        // header of the enclosing tab (slot:tab-toolbar), see webexpress.webui.Slot
        this._switchTarget = (element.dataset.switchTarget || "").trim();

        this._parseViews(element);
        this._buildLayout(element);
        this._initSubViews();

        // a target rendered by a control created after this one is looked up once more
        // before the first view is shown
        const placed = this._placeSwitch();

        // determine initial view: saved state > first view
        let initialIndex = 0;
        const savedIndex = webexpress.webui.LocalStorage.getItem(this._storageKey);
        if (savedIndex !== null) {
            const idx = Number(savedIndex);
            if (Number.isInteger(idx) && idx >= 0) {
                initialIndex = idx;
            }
        }

        // use requestAnimationFrame to ensure dom is ready before switching
        requestAnimationFrame(() => {
            if (!placed && this._views.toolbar) {
                this._placeSwitch();
            }
            if (this._viewsConfig.length > 0) {
                if (initialIndex >= this._viewsConfig.length) {
                    initialIndex = 0;
                }
                this.switchView(initialIndex);
            }
        });
    }

    /**
     * Cleanup resources when controller is destroyed.
     */
    dispose() {
        if (this._switchSlot) {
            this._switchSlot.release();
            this._switchSlot = null;
        }
        if (this._headerObserver) {
            this._headerObserver.disconnect();
            this._headerObserver = null;
        }
        if (this._footerObserver) {
            this._footerObserver.disconnect();
            this._footerObserver = null;
        }

        if (this._viewDropdownCtrl && typeof this._viewDropdownCtrl.destroy === "function") {
            this._viewDropdownCtrl.destroy();
        }

        this._viewDropdownCtrl = null;
        this._viewDropdownHost = null;
        this._switcher = null;
        this._viewsConfig = [];
        this._views = {};
        this._ctrls = {};
        this._elements = {};

        super.dispose && super.dispose();
    }

    /**
     * Parse child view configurations and import header/footer nodes if present.
     * @param {HTMLElement} host - The Host element.
     */
    _parseViews(host) {
        const directChildren = Array.from(host.children);

        this._views.headerNodes = directChildren
            .filter(node => node.matches && node.matches(".wx-view-header"));

        this._views.footerNodes = directChildren
            .filter(node => node.matches && node.matches(".wx-view-footer"));

        if (this._views.headerNodes.length > 0) {
            this._views.header = this._views.headerNodes[0];
        }

        if (this._views.footerNodes.length > 0) {
            this._views.footer = this._views.footerNodes[0];
        }

        const viewNodes = Array.from(host.querySelectorAll(":scope > .wx-view"));

        viewNodes.forEach((node, index) => {
            const wrapper = document.createElement("div");
            wrapper.className = "wx-view-content";

            const fragment = document.createDocumentFragment();
            while (node.firstChild) {
                fragment.appendChild(node.firstChild);
            }
            wrapper.appendChild(fragment);

            const ds = node.dataset;
            const title = ds.title || ds.label || `View ${index + 1}`;
            const description = ds.description || ds.desc || "";
            const iconCss = ds.iconCss || ds.icon || null;
            const iconImg = ds.iconImg || ds.image || null;

            const config = {
                index: index,
                title: title,
                description: description,
                iconCss: iconCss,
                iconImg: iconImg,
                contentNode: wrapper,
                container: null,
                controller: null
            };

            if (config.contentNode && config.contentNode.removeAttribute) {
                config.contentNode.removeAttribute("data-uri");
            }

            this._viewsConfig.push(config);
        });

        host.innerHTML = "";
    }

    /**
     * Build layout scaffolding.
     * @param {HTMLElement} host - The Host element.
     */
    _buildLayout(host) {
        host.classList.add("wx-view");

        if (this._layout === "togglegroup") {
            this._buildToggleBar(host);
        } else {
            this._buildToolbar(host);
        }

        if (this._views.headerNodes.length > 0) {
            this._views.headerNodes.forEach(node => host.appendChild(node));
        } else {
            const headerRow = document.createElement("div");
            headerRow.className = "wx-view-header";
            this._views.header = headerRow;
            this._views.headerNodes = [headerRow];
            host.appendChild(headerRow);
        }

        this._views.bodyWrapper = document.createElement("div");
        this._views.bodyWrapper.className = "wx-view-body";
        host.appendChild(this._views.bodyWrapper);

        this._views.masterPane = document.createElement("div");
        this._views.masterPane.className = "wx-main-pane";
        this._views.bodyWrapper.appendChild(this._views.masterPane);

        this._buildStatusbar(host);
        this._observeHeaderFooter();
    }

    /**
     * Build the default toolbar, which names the active view and offers the
     * others through a dropdown.
     * @param {HTMLElement} host - The Host element.
     */
    _buildToolbar(host) {
        const tb = document.createElement("div");
        tb.className = "wx-view-toolbar";

        const titleGroup = document.createElement("div");
        titleGroup.className = "d-flex align-items-center me-auto overflow-hidden";

        this._elements.icon = document.createElement("span");
        this._elements.icon.className = "me-2 text-primary d-flex align-items-center";
        titleGroup.appendChild(this._elements.icon);

        const titleWrapper = document.createElement("div");
        titleWrapper.className = "d-flex flex-column text-truncate";

        this._elements.title = document.createElement("h5");
        this._elements.title.className = "mb-0 text-truncate";
        titleWrapper.appendChild(this._elements.title);

        this._elements.desc = document.createElement("small");
        this._elements.desc.className = "text-muted text-truncate";
        titleWrapper.appendChild(this._elements.desc);

        titleGroup.appendChild(titleWrapper);
        tb.appendChild(titleGroup);

        const dropdownHost = document.createElement("div");
        dropdownHost.dataset.icon = webexpress.webui.IconSet.resolve("layers");
        // the switch shows an icon alone, so it says what it opens
        dropdownHost.title = this._i18n("webexpress.webui:view.switch", "Switch view");
        this._viewDropdownHost = dropdownHost;
        tb.appendChild(dropdownHost);

        host.appendChild(tb);
        this._views.toolbar = tb;
    }

    /**
     * Build the toggle bar used by the togglegroup layout, which is the switch
     * alone.
     * @param {HTMLElement} host - The Host element.
     */
    _buildToggleBar(host) {
        const tb = document.createElement("div");
        tb.className = "wx-view-toolbar wx-view-togglegroup";

        host.appendChild(tb);

        this._views.toolbar = tb;
    }

    /**
     * Places the toolbar with the switch into the switch target, where one is given and
     * exists. The toolbar is moved, so the switch keeps its listeners; it is shown while
     * this view is, so the header of a tab shows the switch of the active pane only.
     * Without a target, or while it does not exist, the toolbar stays the first row of
     * the view.
     * @returns {boolean} True when the toolbar stands in the target.
     */
    _placeSwitch() {
        if (this._switchSlot) {
            return true;
        }
        if (this._switchTarget === "" || !this._views.toolbar || !webexpress.webui.Slot) {
            return false;
        }

        this._switchSlot = webexpress.webui.Slot.contribute(this._element, this._switchTarget, this._views.toolbar);

        return this._switchSlot !== null;
    }

    /**
     * Build status bar (footer).
     * @param {HTMLElement} host - The Host element.
     */
    _buildStatusbar(host) {
        if (this._views.footerNodes.length > 0) {
            this._views.footerNodes.forEach(node => host.appendChild(node));
            this._views.footer = this._views.footerNodes[0];
            return;
        }

        const sb = document.createElement("div");
        sb.className = "wx-view-statusbar d-flex align-items-center p-1 small px-3";

        const footerRight = document.createElement("div");
        footerRight.className = "wx-view-footer-right d-flex align-items-center gap-2";
        sb.appendChild(footerRight);

        host.appendChild(sb);
        this._views.footer = sb;
        this._views.footerNodes = [sb];
    }

    /**
     * Initialize sub-views and the switch the layout asks for.
     */
    _initSubViews() {
        this._viewsConfig.forEach(cfg => {
            const container = document.createElement("div");
            container.className = "wx-view-container d-none";

            if (cfg.contentNode) {
                container.appendChild(cfg.contentNode);
            }
            this._views.masterPane.appendChild(container);
            cfg.container = container;

            if (cfg.contentNode && cfg.contentNode.controller) {
                cfg.controller = cfg.contentNode.controller;
            }
        });

        if (this._layout === "togglegroup") {
            this._initSwitcher();
        } else {
            this._initDropdown();
        }

        this._updateHeaderFooterBorders();
    }

    /**
     * Populates the dropdown of the default layout. The views are addressed by
     * position, so the item uri carries the index the menu reports back. The
     * click is taken on the host rather than on the items, because the dropdown
     * rebuilds them from the parsed data and a listener on an item would not
     * survive that.
     */
    _initDropdown() {
        const fragment = document.createDocumentFragment();

        this._viewsConfig.forEach(cfg => {
            const itemEl = document.createElement("a");
            itemEl.className = "wx-dropdown-item";
            itemEl.href = "#";
            itemEl.dataset.uri = `wx-switch:${cfg.index}`;
            if (cfg.iconCss) {
                itemEl.dataset.icon = cfg.iconCss;
            }
            itemEl.textContent = cfg.title;
            fragment.appendChild(itemEl);
        });

        if (this._viewDropdownHost) {
            this._viewDropdownHost.appendChild(fragment);
        }

        this._viewDropdownCtrl = new webexpress.webui.DropdownCtrl(this._viewDropdownHost);

        this._viewDropdownHost.addEventListener(webexpress.webui.Event.CLICK_EVENT, (ev) => {
            ev.preventDefault();
            ev.stopPropagation();

            const detail = ev.detail || {};
            if (detail && detail.sender === this._viewDropdownHost && detail.item && detail.item.uri) {
                const uri = detail.item.uri;
                if (typeof uri === "string" && uri.indexOf("wx-switch:") === 0) {
                    const idx = parseInt(uri.split(":")[1], 10);
                    if (!Number.isNaN(idx)) {
                        this.switchView(idx);
                    }
                }
            }
        });
    }

    /**
     * Builds the presentation switch of the togglegroup layout, the same one
     * every control that offers several views of one subject uses, so a user who
     * learned it on one surface recognises it on the next.
     */
    _initSwitcher() {
        this._switcher = new webexpress.webui.ViewSwitcher({
            views: this._viewsConfig.map(cfg => ({
                // the views of this control are addressed by position, so the
                // index is the name the switch reports back
                name: String(cfg.index),
                label: cfg.title,
                icon: cfg.iconCss,
                image: cfg.iconImg
            })),
            onSelect: (name) => this.switchView(parseInt(name, 10))
        });

        if (this._views.toolbar) {
            this._views.toolbar.appendChild(this._switcher.element);
        }
    }

    /**
     * Observe header and footer for content changes.
     */
    _observeHeaderFooter() {
        if (this._headerObserver || this._footerObserver) {
            return;
        }

        const observerCallback = () => {
            this._updateHeaderFooterBorders();
        };

        const config = { childList: true, subtree: true, characterData: true };

        const headers = this._views.headerNodes && this._views.headerNodes.length > 0
            ? this._views.headerNodes
            : (this._views.header ? [this._views.header] : []);

        const footers = this._views.footerNodes && this._views.footerNodes.length > 0
            ? this._views.footerNodes
            : (this._views.footer ? [this._views.footer] : []);

        if (headers.length > 0) {
            this._headerObserver = new MutationObserver(observerCallback);
            headers.forEach(node => this._headerObserver.observe(node, config));
        }

        if (footers.length > 0) {
            this._footerObserver = new MutationObserver(observerCallback);
            footers.forEach(node => this._footerObserver.observe(node, config));
        }
    }

    /**
     * Update header/footer border classes.
     */
    _updateHeaderFooterBorders() {
        const resetBorder = (el, className) => {
            if (el) {
                el.classList.remove(className);
            }
        };

        const applyBorder = (el, className) => {
            if (!el) {
                return;
            }

            if (this._hasVisibleContent(el)) {
                el.classList.add(className);
            }
        };

        const headers = this._views.headerNodes && this._views.headerNodes.length > 0
            ? this._views.headerNodes
            : (this._views.header ? [this._views.header] : []);

        const footers = this._views.footerNodes && this._views.footerNodes.length > 0
            ? this._views.footerNodes
            : (this._views.footer ? [this._views.footer] : []);

        headers.forEach(node => resetBorder(node, "border-bottom"));
        footers.forEach(node => resetBorder(node, "border-top"));

        const lastVisibleHeader = headers
            .filter(node => this._hasVisibleContent(node))
            .at(-1) || null;

        const firstVisibleFooter = footers
            .filter(node => this._hasVisibleContent(node))[0] || null;

        applyBorder(lastVisibleHeader, "border-bottom");
        applyBorder(firstVisibleFooter, "border-top");
    }

    /**
     * Check if element contains content.
     * @param {HTMLElement} el
     * @returns {boolean}
     */
    _hasVisibleContent(el) {
        if (!el) {
            return false;
        }
        if (el.children.length > 0) {
            return true;
        }
        return (el.textContent || "").trim().length > 0;
    }

    /**
     * Switch active view and save state.
     * @param {number} index - Target view index
     */
    switchView(index) {
        if (!Number.isInteger(index) || index < 0 || index >= this._viewsConfig.length) {
            return;
        }

        webexpress.webui.LocalStorage.setItem(this._storageKey, String(index));

        // the views are built before this control wraps them into hidden containers, so the
        // control of the first view shown has loaded itself already, or waits for the
        // visibility event below; refreshing it here only queried the same data again
        const initial = this._activeViewIndex < 0;

        if (this._activeViewIndex >= 0) {
            const oldCfg = this._viewsConfig[this._activeViewIndex];
            if (oldCfg.container) {
                oldCfg.container.classList.add("d-none");
            }

            this._dispatch(webexpress.webui.Event.CHANGE_VISIBILITY_EVENT, {
                visible: false,
                index: this._activeViewIndex
            });
        }

        this._activeViewIndex = index;
        const cfg = this._viewsConfig[index];

        if (cfg.container) {
            cfg.container.classList.remove("d-none");
        }
        this._ctrls.activeMaster = cfg.controller;

        if (this._switcher) {
            this._switcher.active = String(index);
        }

        if (this._layout !== "togglegroup") {
            this._updateToolbarMetadata(cfg);
        }

        if (!initial && cfg.contentNode && cfg.contentNode.children.length > 0) {
            const element = cfg.contentNode.children[0];
            const obj = webexpress.webui.Controller.getInstanceByElement(element);
            if (obj && typeof obj.update === "function") {
                obj.update();
            }
        }

        this._dispatch(webexpress.webui.Event.CHANGE_VISIBILITY_EVENT, {
            visible: true,
            index: index
        });
    }

    /**
     * Update title, description and icon shown in the default toolbar.
     * @param {Object} cfg - Active view configuration.
     */
    _updateToolbarMetadata(cfg) {
        if (this._elements.title) {
            this._elements.title.textContent = cfg.title;
        }
        if (this._elements.desc) {
            this._elements.desc.textContent = cfg.description;
        }
        if (this._elements.icon) {
            this._elements.icon.innerHTML = "";
            if (cfg.iconCss) {
                const i = document.createElement("i");
                i.className = `${cfg.iconCss} fa-lg`;
                this._elements.icon.appendChild(i);
            } else if (cfg.iconImg) {
                const img = document.createElement("img");
                img.src = cfg.iconImg;
                img.style.height = "24px";
                img.style.width = "auto";
                this._elements.icon.appendChild(img);
            }
        }
    }

};

// register the class with the controller
webexpress.webui.Controller.registerClass("wx-webui-view", webexpress.webui.ViewCtrl);
