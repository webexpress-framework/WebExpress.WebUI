/**
 * Kanban board control using a dashboard-style CSS grid layout.
 * Supports optional swimlanes, pixel-perfect drag & drop, icons, images, and wx-actions.
 *
 * Card selection mirrors the list and the backlog: a click marks the card active and
 * announces the selection, so a board can drive a master-detail view the same way those
 * controls do. Selection survives a re-render, because the card element is rebuilt from
 * the retained selected id rather than from the dom.
 *
 * Cards are dragged through the shared drag-and-drop protocol (webexpress.webui.DragDrop): a card
 * is a source of the kind "kanban-card" and lands above or below another card, a cell takes it at
 * its end. Items of another kind - a row of a table, a tree node - may be dropped onto a card or
 * a cell; the board leaves those drops to the page, which receives the protocol's DROP_EVENT with
 * the card or cell as target, and can refuse a target through DROP_CHECK_EVENT like any other.
 *
 * The following events are triggered:
 * - webexpress.webui.Event.MOVE_EVENT
 * - webexpress.webui.Event.CHANGE_VALUE_EVENT
 * - webexpress.webui.Event.SELECT_ITEM_EVENT
 */
webexpress.webui.KanbanCtrl = class extends webexpress.webui.Ctrl {

    static ACTIVE_CLASS = "wx-kanban-card-active";

    // the kinds of the drag-and-drop protocol a card and a cell carry
    static CARD_KIND = "kanban-card";
    static CELL_KIND = "kanban-cell";

    // the interactive parts of a card and its surroundings. a click on one of them
    // operates that control instead of selecting the card
    static NON_SELECTING = "button, a, input, textarea, select, [contenteditable='true'], "
        + ".wx-kanban-card-menu, .wx-kanban-grip";

    // the narrowest a column can be dragged. it is the floor of the grid tracks as
    // well: below it the board scrolls sideways instead of squeezing the cards, so a
    // narrower drag would change nothing on screen. the pixel width rules where the
    // row can be measured, the weight (a part of an average column) where it cannot
    static MIN_WIDTH = 280;
    static MIN_WEIGHT = 0.25;

    _columns = [];
    _swimlanes = [];
    _cards = [];

    // card selection
    _selectable = true;
    _selectedCardId = null;

    // column header editing / reordering / deleting
    _editableColumn = false;
    _movableColumn = false;
    _deletableColumn = false;
    _dragColumnIndex = null;
    // aborts the inline column rename in progress, or null
    _activeColumnEdit = null;

    // board "…" menu (settings / add column / add swimlane) and swimlane menu
    _addableColumn = false;
    _addableSwimlane = false;
    _editableSwimlane = false;
    _deletableSwimlane = false;
    _movableSwimlane = false;
    _configurableBoard = false;
    _configurableSwimlane = false;

    // the wql filter of the board settings; edited through the settings dialog and
    // seeded from the loaded board (REST) or the static data-filter attribute
    _filter = "";
    _settingsDialog = null;
    // the wql service ({ baseUri }) the filter prompts of the settings dialogs ask for
    // suggestions; set by the data-bound board, null leaves the prompt highlighting only
    _filterService = null;
    // aborts the inline swimlane rename in progress, or null
    _activeSwimlaneEdit = null;

    // the delete confirmation; owned dialog outside the host, created on first use
    _confirm = null;

    // where the board "…" menu is placed (data-menu-target: slot:<name> or a selector),
    // and the handle of its contribution while it stands there
    _menuTarget = "";
    _menuSlot = null;

    /**
     * Initializes the kanban control.
     * @param {HTMLElement} element - The root element for the kanban board.
     */
    constructor(element) {
        super(element);
        element.classList.add("wx-kanban");

        // column capabilities (the REST host element carries these attributes,
        // so they apply to both the dom-driven and the rest-driven path)
        this._editableColumn = element.dataset.editableColumn === "true";
        this._movableColumn = element.dataset.movableColumn === "true";
        this._deletableColumn = element.dataset.deletableColumn === "true";

        // board and swimlane capabilities
        this._addableColumn = element.dataset.addableColumn === "true";
        this._addableSwimlane = element.dataset.addableSwimlane === "true";
        this._editableSwimlane = element.dataset.editableSwimlane === "true";
        this._deletableSwimlane = element.dataset.deletableSwimlane === "true";
        this._movableSwimlane = element.dataset.movableSwimlane === "true";
        this._configurableBoard = element.dataset.configurableBoard === "true";
        this._configurableSwimlane = element.dataset.configurableSwimlane === "true";

        this._filter = element.dataset.filter || "";

        // card selection is on unless the host opts out, matching the list, whose
        // selectable default is what a board embedded in a master-detail needs
        this._selectable = element.dataset.selectable !== "false";

        // delegated, because render() rebuilds every card: a listener on the host
        // survives that, per-card listeners would have to be re-bound each time
        element.addEventListener("click", (e) => this._onCardClick(e));
        element.addEventListener(webexpress.webui.Event.DROP_CHECK_EVENT, (e) => this._onDropCheck(e));
        element.addEventListener(webexpress.webui.Event.DROP_EVENT, (e) => this._onDrop(e));

        // the board "…" menu may stand elsewhere, for example in the header of the tab
        this._menuTarget = (element.dataset.menuTarget || "").trim();

        this._parseStaticConfig();
        this.render();
    }

    /**
     * Releases the separately owned confirmation dialog, which does not go away
     * with the host element.
     */
    destroy() {
        this._menuSlot?.release();
        this._menuSlot = null;
        this._confirm?.destroy();
        this._confirm = null;
        super.destroy();
    }

    /**
     * Gets the id of the currently selected card.
     * @returns {string|null} The selected card id.
     */
    get selectedId() {
        return this._selectedCardId;
    }

    /**
     * Selects the card with the given id, or clears the selection for null.
     * @param {string|null} value - The card id.
     */
    set selectedId(value) {
        this.selectCard(value, null);
    }

    /**
     * Selects a card and announces the change. This is the single entry point for
     * every selection channel, so the state transition is identical no matter
     * whether a click or a programmatic call triggered it.
     * @param {string|null} id - The card id, or null to clear the selection.
     * @param {Event} [originalEvent=null] - The dom event that triggered the selection.
     * @param {boolean} [dispatch=true] - Whether to fire the selection event.
     */
    selectCard(id, originalEvent = null, dispatch = true) {
        const next = id != null ? String(id) : null;

        if (next === this._selectedCardId) {
            return;
        }

        this._selectedCardId = next;
        this._applySelectionClasses();

        if (dispatch) {
            this._dispatch(webexpress.webui.Event.SELECT_ITEM_EVENT, {
                itemId: this._selectedCardId,
                originalEvent: originalEvent
            });
        }
    }

    /**
     * Clears the card selection.
     */
    clearSelection() {
        this.selectCard(null);
    }

    /**
     * Selects the card a click landed on. Clicks on the interactive parts of a card
     * are left to those controls, and a click outside every card leaves the
     * selection alone rather than clearing it, so the detail of a master-detail
     * does not close on an incidental click on the board background.
     * @param {MouseEvent} e - The click event.
     */
    _onCardClick(e) {
        if (!this._selectable) {
            return;
        }

        const target = e.target;
        if (!target || typeof target.closest !== "function") {
            return;
        }

        if (target.closest(webexpress.webui.KanbanCtrl.NON_SELECTING)) {
            return;
        }

        const cardEl = target.closest(".wx-kanban-card");
        if (!cardEl || !this._element.contains(cardEl)) {
            return;
        }

        this.selectCard(cardEl.dataset.cardId, e);
    }

    /**
     * Reflects the selection on the rendered cards, so exactly one card carries the
     * active marker.
     */
    _applySelectionClasses() {
        for (const cardEl of this._element.querySelectorAll(".wx-kanban-card")) {
            const active = this._selectedCardId != null
                && cardEl.dataset.cardId === this._selectedCardId;

            cardEl.classList.toggle(webexpress.webui.KanbanCtrl.ACTIVE_CLASS, active);
            cardEl.classList.toggle("active", active);
            cardEl.setAttribute("aria-pressed", active ? "true" : "false");
        }
    }

    /**
     * Parses columns, swimlanes, and cards from the static dom attributes.
     */
    _parseStaticConfig() {
        const el = this._element;
        let columns = [];
        let swimlanes = [];
        let cards = [];

        // extract columns from elements or dataset
        const columnNodes = el.querySelectorAll(".wx-column");
        if (columnNodes.length > 0) {
            columnNodes.forEach((node) => {
                columns.push({
                    id: node.id || node.dataset.id,
                    label: node.dataset.label || node.id || "column",
                    size: node.dataset.size || "1fr",
                    color: node.dataset.color || null,
                    badge: node.dataset.badge || null,
                    badgeColor: node.dataset.badgeColor || null,
                    badgeStyle: node.dataset.badgeStyle || null
                });
            });
        } else {
            let colIds = [];
            let colTitles = [];

            if (el.dataset.columns) {
                colIds = String(el.dataset.columns).split(",").map((s) => {
                    return s.trim();
                });
            }
            if (el.dataset.columnTitles) {
                colTitles = String(el.dataset.columnTitles).split(",").map((s) => {
                    return s.trim();
                });
            }

            const maxCols = Math.max(colIds.length, colTitles.length);

            for (let i = 0; i < maxCols; i++) {
                columns.push({
                    id: colIds[i] || `col_${i}`,
                    label: colTitles[i] || colIds[i] || `column ${i + 1}`,
                    size: "1fr",
                    color: null
                });
            }
        }

        // extract swimlanes from child elements or dataset
        const swimlaneNodes = el.querySelectorAll(".wx-swimlane");
        if (swimlaneNodes.length > 0) {
            swimlaneNodes.forEach((node) => {
                swimlanes.push({
                    id: node.id || node.dataset.id,
                    label: node.dataset.label || node.id,
                    expanded: node.dataset.expanded !== "false",
                    filter: node.dataset.filter || "",
                    color: node.dataset.color || null,
                    badge: node.dataset.badge || null,
                    badgeColor: node.dataset.badgeColor || null,
                    badgeStyle: node.dataset.badgeStyle || null
                });
            });
        } else if (el.dataset.swimlanes) {
            swimlanes = String(el.dataset.swimlanes).split(",").map((s) => {
                return {
                    id: s.trim(),
                    label: s.trim(),
                    expanded: true,
                    filter: ""
                };
            });
        }

        // note: the board column template (--wx-board-cols / --wx-board-template)
        // is applied centrally in render(), so it is consistent for both the
        // DOM-driven and the REST-driven paths.

        // extract card configurations from dom nodes
        const cardNodes = el.querySelectorAll(".wx-kanban-card, [data-card-id]");
        cardNodes.forEach((cardEl, idx) => {
            const cardData = {
                // a server-rendered card carries its id as the element id; the
                // positional fallback is only for markup that names no card at all
                id: cardEl.dataset.cardId || cardEl.id || "c_" + idx,
                columnId: cardEl.dataset.columnId || null,
                swimlaneId: cardEl.dataset.swimlaneId || null,
                label: cardEl.dataset.label || cardEl.querySelector(".card-title")?.textContent || "",
                html: cardEl.dataset.html || cardEl.querySelector(".card-text")?.innerHTML || cardEl.innerHTML,
                color: cardEl.dataset.color || null,
                colorCss: cardEl.dataset.colorCss || "",
                icon: cardEl.dataset.icon || null,
                image: cardEl.dataset.image || null,

                // assignee avatar (initials badge or image like the scrum backlog rows)
                assigneeId: cardEl.dataset.assigneeId || null,
                assigneeName: cardEl.dataset.assigneeName || null,
                assigneeInitials: cardEl.dataset.assigneeInitials || null,
                assigneeColor: cardEl.dataset.assigneeColor || null,
                assigneeImage: cardEl.dataset.assigneeImage || null,

                // optional trailing badge in the card header
                badge: cardEl.dataset.badge || null,
                badgeColor: cardEl.dataset.badgeColor || null,
                badgeStyle: cardEl.dataset.badgeStyle || null,

                // optional application-defined info chips (priority, story points, …)
                footer: this._parseFooterSpec(cardEl.dataset.footer),

                // primary actions
                primaryAction: {
                    action: cardEl.dataset.wxPrimaryAction || null,
                    target: cardEl.dataset.wxPrimaryTarget || null,
                    uri: cardEl.dataset.wxPrimaryUri || null,
                    size: cardEl.dataset.wxPrimarySize || null
                },

                // secondary actions
                secondaryAction: {
                    action: cardEl.dataset.wxSecondaryAction || null,
                    target: cardEl.dataset.wxSecondaryTarget || null,
                    uri: cardEl.dataset.wxSecondaryUri || null,
                    size: cardEl.dataset.wxSecondarySize || null
                }
            };
            cards.push(cardData);
        });

        this._columns = columns;
        this._swimlanes = swimlanes;
        this._cards = cards;
    }

    /**
     * Parses the optional footer spec of a card node. The attribute carries a
     * JSON array so a card can transport an arbitrary, application-defined set
     * of chips (priority, story points, …); a malformed spec degrades to an
     * empty footer instead of breaking the board. A chip color arrives either
     * as a CSS class (system color) or an inline style (user-defined color).
     * @param {string} raw - The raw data-footer attribute value.
     * @returns {Array<object>} The normalized footer chips.
     */
    _parseFooterSpec(raw) {
        if (!raw) {
            return [];
        }
        try {
            const list = JSON.parse(raw);
            return (Array.isArray(list) ? list : [])
                .map((chip) => ({
                    label: (chip && chip.label) || "",
                    icon: (chip && chip.icon) || null,
                    colorCss: (chip && chip.colorCss) || "",
                    colorStyle: (chip && chip.colorStyle) || "",
                    title: (chip && chip.title) || ""
                }))
                .filter((chip) => chip.label || chip.icon);
        } catch (err) {
            return [];
        }
    }

    /**
     * Renders the kanban board structure based on the internal state.
     */
    render() {
        const el = this._element;

        // a rebuild drops a header that is being renamed. its input must not commit
        // into the rebuilt board (chromium blurs it on removal, in the middle of this
        // render), and since firefox does not blur it at all, the guard is released
        // here instead of waiting for an event that may never come
        this._activeColumnEdit?.();
        this._activeSwimlaneEdit?.();
        this._activeColumnEdit = null;
        this._activeSwimlaneEdit = null;

        el.innerHTML = "";

        // the board "…" menu (settings / add column / add swimlane) sits above the
        // columns; it is skipped for boards that offer none of these affordances
        const menuBar = this._buildBoardMenu();
        this._placeBoardMenu(menuBar);

        // pin a shared column template on the host element so the header row and
        // every swimlane row use identical column tracks. without this each row
        // is an independent grid that sizes its columns to its own content, so
        // the columns of the swimlanes do not line up. this runs on every render
        // and therefore also covers the REST path, which populates the columns
        // directly (updateData) without going through setData.
        const weights = this._columnWeights();
        if (this._columns.length > 0) {
            el.style.setProperty("--wx-board-cols", String(this._columns.length));
            el.style.setProperty("--wx-board-template", this._template(weights));
        } else {
            el.style.removeProperty("--wx-board-cols");
            el.style.removeProperty("--wx-board-template");
        }

        const hasSwimlanes = this._swimlanes.length > 0;

        // bucket the cards once by column (and swimlane) so each cell is a map
        // lookup instead of filtering the full card list once per cell
        // (avoids the O(swimlanes × columns × cards) cost of the old approach).
        const cardBuckets = new Map();
        for (let i = 0; i < this._cards.length; i++) {
            const card = this._cards[i];
            const key = card.columnId + "|" + (hasSwimlanes ? (card.swimlaneId ?? "") : "");
            let bucket = cardBuckets.get(key);
            if (!bucket) {
                bucket = [];
                cardBuckets.set(key, bucket);
            }
            bucket.push(card);
        }

        // render global column headers at the top if swimlanes are active
        if (hasSwimlanes) {
            const headerRow = document.createElement("div");
            headerRow.className = "wx-kanban-row wx-kanban-headers";

            for (let c = 0; c < this._columns.length; c++) {
                const header = this._createColumnHeader(this._columns[c], c);
                // the header row carries the divider the keyboard reaches; the lanes below
                // repeat it for the pointer only, so it is announced once per pair
                if (this._hasResizer(c)) {
                    header.appendChild(this._buildResizer(c, weights, true));
                }
                headerRow.appendChild(header);
            }

            el.appendChild(headerRow);
        }

        const swimlanesToRender = hasSwimlanes ? this._swimlanes : [{ id: null, label: "", expanded: true }];

        for (let s = 0; s < swimlanesToRender.length; s++) {
            const lane = swimlanesToRender[s];
            const laneWrapper = document.createElement("div");
            laneWrapper.className = "wx-kanban-swimlane";

            // setup section parameters if swimlanes are configured. the header label
            // deliberately opts out of the WebExpress text-primary default, whose !important
            // would beat the inline accent color of a colored lane. a lane name is a name, so
            // it keeps its spelling instead of taking the upper case of a structural label, and
            // the board owns the collapsed state, so the section does not remember one of its
            // own
            if (hasSwimlanes) {
                laneWrapper.classList.add("wx-section-verbatim");
                laneWrapper.dataset.header = lane.label;
                laneWrapper.dataset.labelCss = "wx-kanban-swimlane-header";
                laneWrapper.dataset.expanded = lane.expanded ? "true" : "false";
                laneWrapper.dataset.guide = "false";
                laneWrapper.dataset.persist = "false";
            }

            // create the grid row for the drop zones
            const row = document.createElement("div");
            row.className = "wx-kanban-row";

            for (let c = 0; c < this._columns.length; c++) {
                const col = this._columns[c];
                const colWrapper = document.createElement("div");
                colWrapper.className = "wx-kanban-col";

                // integrate header directly into the column if no swimlanes are active
                if (!hasSwimlanes) {
                    const header = this._createColumnHeader(col, c);
                    header.style.marginBottom = "0.75rem";
                    colWrapper.appendChild(header);
                }

                const cell = document.createElement("div");
                cell.className = "wx-kanban-cell";
                cell.dataset.colId = col.id;

                if (lane.id) {
                    cell.dataset.swimlaneId = lane.id;
                }

                // the free space of a cell takes a card at the end of the cell
                webexpress.webui.DragDrop?.decorate(cell, col.id + "|" + (lane.id ?? ""), {
                    dropKind: webexpress.webui.KanbanCtrl.CELL_KIND
                });

                // render cards belonging to this cell (from the prebuilt buckets)
                const cellKey = col.id + "|" + (hasSwimlanes ? (lane.id ?? "") : "");
                const cellCards = cardBuckets.get(cellKey) || [];

                for (let k = 0; k < cellCards.length; k++) {
                    const cardEl = this._buildCardElement(cellCards[k], col.id, lane.id);
                    cell.appendChild(cardEl);
                }

                colWrapper.appendChild(cell);

                // the divider sits between a column and its right neighbour, so the last
                // column has none: the outer edges of the board are not movable. it follows
                // the cell so the keyboard reaches it after the column's cards
                if (this._hasResizer(c)) {
                    colWrapper.appendChild(this._buildResizer(c, weights, !hasSwimlanes));
                }

                row.appendChild(colWrapper);
            }
            laneWrapper.appendChild(row);
            el.appendChild(laneWrapper);

            // convert lane wrapper into a collapsible section and sync state
            if (hasSwimlanes) {
                const laneCtrl = new webexpress.webui.SectionCtrl(laneWrapper);
                this._appendSwimlaneBadge(laneCtrl, lane);
                this._applySwimlaneColor(laneCtrl, lane);
                this._decorateSwimlaneHeader(laneCtrl, s);
                laneWrapper.addEventListener(webexpress.webui.Event.CHANGE_VISIBILITY_EVENT, (e) => {
                    if (e && e.detail !== undefined) {
                        lane.expanded = e.detail.value;
                    }
                });
            }
        }
    }

    /**
     * Builds a column header carrying the label, the optional accent color and
     * the reorder / "…" affordances. Shared by the swimlane header row and the
     * per-column header of a board without swimlanes.
     * @param {object} col - The column data object.
     * @param {number} index - The column index in this._columns.
     * @returns {HTMLElement} The header element.
     */
    _createColumnHeader(col, index) {
        const header = document.createElement("div");
        header.className = "wx-kanban-column-header";

        const titleText = document.createElement("span");
        titleText.className = "wx-board-col-title";
        titleText.textContent = col.label ?? col.title ?? "";
        header.appendChild(titleText);

        // optional trailing badge (e.g. the card count), coloured by a css class
        // (system color) or an inline style, mirroring the tab header badge
        const colBadge = this._makeBadge(col, "wx-board-col-badge");
        if (colBadge) {
            header.appendChild(colBadge);
        }

        // the column color tints the header underline so the column reads as a
        // labelled, colored lane, mirroring the dashboard
        if (col.color) {
            header.style.borderBottomColor = col.color;
            header.classList.add("wx-board-col-has-color");
        }

        this._decorateColumnHeader(header, index);

        return header;
    }

    /**
     * Builds an optional trailing badge from a data object carrying badge,
     * badgeColor and badgeStyle (columns, swimlanes and cards all share it). The
     * color arrives either as a css class (system color) or an inline style
     * (user-defined color). Returns null when the data carries no badge.
     * @param {object} data - The data object with badge fields.
     * @param {string} className - The element class distinguishing the badge kind.
     * @returns {HTMLElement|null} The badge element, or null.
     */
    _makeBadge(data, className) {
        if (!data || data.badge == null || data.badge === "") {
            return null;
        }

        const badge = document.createElement("span");
        badge.className = className + " badge";
        if (data.badgeColor) {
            badge.classList.add(...String(data.badgeColor).split(/\s+/).filter(Boolean));
        }
        if (data.badgeStyle) {
            badge.style.cssText = data.badgeStyle;
        }
        badge.textContent = data.badge;
        return badge;
    }

    // ---- board "…" menu -------------------------------------------------------

    /**
     * Builds the board "…" menu bar carrying the settings (wql filter), the
     * add-column and the add-swimlane entries. Returns null when none of these
     * affordances is enabled, so read-only boards stay unchanged.
     * @returns {HTMLElement|null} The menu bar, or null when no menu is offered.
     */
    _buildBoardMenu() {
        if (!this._configurableBoard && !this._addableColumn && !this._addableSwimlane) {
            return null;
        }

        const bar = document.createElement("div");
        bar.className = "wx-kanban-toolbar";

        const container = document.createElement("div");
        container.className = "wx-kanban-menu";

        const button = this._buildMenuButton(this._i18n("webexpress.webui:kanban.menu", "Options"));

        const menu = document.createElement("ul");
        menu.className = "dropdown-menu dropdown-menu-end";

        if (this._configurableBoard) {
            menu.appendChild(this._buildMenuEntry(
                this._iconClass("gear"),
                this._i18n("webexpress.webui:kanban.board.settings", "Settings"),
                null,
                () => this._openBoardSettings()
            ));
        }

        if (this._addableColumn || this._addableSwimlane) {
            if (this._configurableBoard) {
                const divider = document.createElement("li");
                divider.innerHTML = "<hr class=\"dropdown-divider\">";
                menu.appendChild(divider);
            }

            if (this._addableColumn) {
                menu.appendChild(this._buildMenuEntry(
                    this._iconClass("table-columns"),
                    this._i18n("webexpress.webui:kanban.column.add", "New column"),
                    null,
                    () => this._addColumn()
                ));
            }

            if (this._addableSwimlane) {
                menu.appendChild(this._buildMenuEntry(
                    this._iconClass("bars"),
                    this._i18n("webexpress.webui:kanban.swimlane.add", "New swimlane"),
                    null,
                    () => this._addSwimlane()
                ));
            }
        }

        this._attachMenu(container, button, menu);
        bar.appendChild(container);

        return bar;
    }

    /**
     * Places the board "…" menu: into its target where one is named and exists, so the
     * row above the columns is dropped and the menu is shown while the board is; else
     * as the first row of the board. A target that is built after the board (the header
     * of the enclosing tab) is tried once more on the next frame, with the row held back
     * meanwhile, so a menu that moves does not first take a row of its own.
     * @param {HTMLElement|null} bar - The menu bar, or null when no menu is offered.
     */
    _placeBoardMenu(bar) {
        if (this._menuSlot) {
            this._menuSlot.release();
            this._menuSlot = null;
        }
        if (!bar) {
            return;
        }

        this._element.appendChild(bar);
        if (this._menuTarget === "" || !webexpress.webui.Slot) {
            return;
        }

        const place = () => {
            this._menuSlot = webexpress.webui.Slot.contribute(this._element, this._menuTarget, bar, { order: 1 });
            return this._menuSlot !== null;
        };

        if (!place()) {
            bar.classList.add("wx-board-menu-pending");
            requestAnimationFrame(() => {
                if (bar.parentNode === this._element && !place()) {
                    bar.classList.remove("wx-board-menu-pending");
                }
            });
        }
    }

    /**
     * Returns the first "…" trigger of the board, the board menu's included wherever it
     * stands, to take the focus when the trigger that opened a dialog is gone.
     * @returns {HTMLElement|null} The trigger, or null.
     */
    _firstMenuButton() {
        return this._menuSlot?.element.querySelector(".wx-kanban-menu-btn")
            || this._element.querySelector(".wx-kanban-menu-btn");
    }

    /**
     * Builds the "…" trigger shared by the board, column and swimlane menus.
     * @param {string} label - The accessible name and tooltip of the trigger.
     * @returns {HTMLButtonElement} The trigger button.
     */
    _buildMenuButton(label) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "wx-kanban-menu-btn";
        button.title = label;
        button.setAttribute("aria-label", label);
        button.innerHTML = `<i class="${this._iconClass("more")}"></i>`;

        return button;
    }

    /**
     * Mounts a menu as a native popover under its trigger. The browser owns the
     * toggle, the placement and the light dismissal, and the top layer escapes
     * the clip of the board scroller (.wx-kanban) without any fixed positioning.
     * The control only mirrors the open state onto the container so a hover-only
     * trigger stays visible while its menu is open, even once the pointer leaves
     * the header.
     * @param {HTMLElement} container - The menu container holding trigger and menu.
     * @param {HTMLButtonElement} button - The trigger button.
     * @param {HTMLElement} menu - The dropdown menu element.
     */
    _attachMenu(container, button, menu) {
        container.appendChild(button);
        container.appendChild(menu);

        webexpress.webui.NativeMenu.bind(button, menu);

        // the column and swimlane menus drill down in place, so a click on one of
        // their entries must not close them; every entry that leaves the menu
        // closes it itself
        menu.setAttribute("data-wx-keep-open", "");

        // the trigger sits inside a header that acts on click (the swimlane header
        // folds its lane), and the menu is a child of the same container even while
        // it is shown in the top layer; neither the trigger nor an entry is a click
        // on that header. the popover itself opens through the trigger's own
        // activation, which does not depend on the click bubbling.
        container.addEventListener("click", (e) => e.stopPropagation());

        menu.addEventListener("toggle", (e) => {
            container.classList.toggle("wx-menu-open", e.newState === "open");
        });
    }

    /**
     * Builds a single dropdown entry with an optional icon, a title and an
     * optional description line.
     * @param {string|null} iconClass - The resolved icon class, or null.
     * @param {string} title - The entry title.
     * @param {string|null} description - The optional description line.
     * @param {Function} onClick - The click handler.
     * @returns {HTMLElement} The list item element.
     */
    _buildMenuEntry(iconClass, title, description, onClick) {
        const li = document.createElement("li");

        const button = document.createElement("button");
        button.type = "button";
        button.className = "dropdown-item";

        const titleLine = document.createElement("div");
        titleLine.className = "fw-semibold";
        if (iconClass) {
            const icon = document.createElement("i");
            icon.className = iconClass + " me-2";
            titleLine.appendChild(icon);
        }
        titleLine.appendChild(document.createTextNode(title));
        button.appendChild(titleLine);

        if (description) {
            const descLine = document.createElement("small");
            descLine.className = "d-block text-muted";
            descLine.textContent = description;
            button.appendChild(descLine);
        }

        button.addEventListener("click", (e) => {
            e.preventDefault();
            e.stopPropagation();
            this._closeAllMenus();
            onClick();
        });

        li.appendChild(button);

        return li;
    }

    /**
     * Builds a menu entry with a leading check mark reflecting the active state.
     * @param {string} label - The entry label.
     * @param {boolean} active - Whether the entry is the current selection.
     * @param {Function} onClick - The click handler.
     * @returns {HTMLElement} The list item element.
     */
    _buildMenuCheckEntry(label, active, onClick) {
        const li = document.createElement("li");

        const button = document.createElement("button");
        button.type = "button";
        button.className = "dropdown-item d-flex align-items-center";
        if (active) {
            button.classList.add("active");
        }

        const check = document.createElement("i");
        check.className = active ? this._iconClass("check") : "";
        check.style.width = "1.25em";
        button.appendChild(check);
        button.appendChild(document.createTextNode(label));

        button.addEventListener("click", (e) => {
            e.preventDefault();
            e.stopPropagation();
            this._closeAllMenus();
            onClick();
        });

        li.appendChild(button);

        return li;
    }

    /**
     * Closes every open board, column or swimlane dropdown of this board.
     */
    _closeAllMenus() {
        const menus = Array.from(this._element.querySelectorAll(".wx-kanban-menu > .dropdown-menu"));
        // the board menu may stand outside the board, in its slot
        if (this._menuSlot) {
            menus.push(...this._menuSlot.element.querySelectorAll(".wx-kanban-menu > .dropdown-menu"));
        }
        for (let i = 0; i < menus.length; i++) {
            webexpress.webui.NativeMenu.hide(menus[i]);
        }
    }

    /**
     * Appends a new empty column and persists the new column layout.
     */
    _addColumn() {
        const label = this._i18n("webexpress.webui:kanban.column.new", "New column");
        const weights = this._columnWeights();
        this._columns.push({
            id: "col_" + Date.now().toString(36) + Math.random().toString(36).slice(2, 6),
            label: label,
            title: label,
            size: "1fr",
            color: null
        });

        // a percentage would keep its share and leave the new column a sliver, so the
        // board moves to weights first; the columns keep their proportions and the new
        // one gets the width of an average column
        this._applyWeights([...weights, 1]);

        this.render();
        this._dispatchColumnChange();
    }

    /**
     * Appends a new swimlane and persists the new swimlane layout. When the
     * board had no swimlane yet, every card is moved into the new lane so it stays
     * visible once the board switches into the swimlane layout; a lane a card may
     * still name is not shown on a board without lanes, so it does not count.
     *
     * The board only sees the cards its filter lets through, so the server applies
     * the same rule to all cards when it stores the first lane; the local move
     * merely shows its outcome without a reload.
     */
    _addSwimlane() {
        const label = this._i18n("webexpress.webui:kanban.swimlane.new", "New swimlane");
        const id = "lane_" + Date.now().toString(36) + Math.random().toString(36).slice(2, 6);

        const wasEmpty = this._swimlanes.length === 0;

        this._swimlanes.push({ id: id, label: label, expanded: true, filter: "", color: null });

        if (wasEmpty) {
            for (let i = 0; i < this._cards.length; i++) {
                this._cards[i].swimlaneId = id;
            }
        }

        this.render();
        this._dispatchSwimlaneChange();
    }

    // ---- column "…" menu ------------------------------------------------------

    /**
     * Decorates a column header with the ⠿ reorder grip and the "…" menu
     * (rename, color, delete), depending on the enabled column flags. The
     * grip and menu trigger reveal on hover; an inline rename is started from the
     * menu rather than a pencil or double-click.
     * @param {HTMLElement} headerEl - The column header element.
     * @param {number} index - The column index in this._columns.
     */
    _decorateColumnHeader(headerEl, index) {
        const hasMenu = this._editableColumn || this._deletableColumn;
        if (!this._movableColumn && !hasMenu) {
            return;
        }

        headerEl.classList.add("wx-board-col-header");

        if (this._movableColumn) {
            headerEl.classList.add("wx-board-col-movable");
            this._addColumnGrip(headerEl, index);
        }

        if (hasMenu) {
            headerEl.appendChild(this._buildColumnMenu(headerEl, index));
        }
    }

    /**
     * Adds the ⠿ reorder grip and wires the column drag and drop, including the
     * before/after drop indicators that visualise where the dragged column would
     * land - the same affordance the tabs use.
     * @param {HTMLElement} headerEl - The column header element.
     * @param {number} index - The column index.
     */
    _addColumnGrip(headerEl, index) {
        const grip = document.createElement("span");
        grip.className = "wx-board-col-grip";
        grip.textContent = "⠿";
        grip.title = this._i18n("webexpress.webui:kanban.column.move", "Reorder column");
        grip.setAttribute("aria-label", grip.title);
        grip.draggable = true;
        grip.addEventListener("click", (e) => e.stopPropagation());
        grip.addEventListener("dragstart", (e) => {
            this._dragColumnIndex = index;
            headerEl.classList.add("wx-board-col-dragging");
            if (e.dataTransfer) {
                e.dataTransfer.effectAllowed = "move";
                try { e.dataTransfer.setData("text/plain", String(index)); } catch (err) { /* noop */ }
            }
        });
        grip.addEventListener("dragend", () => {
            headerEl.classList.remove("wx-board-col-dragging");
            this._clearColumnDropIndicators();
            this._dragColumnIndex = null;
        });
        headerEl.insertBefore(grip, headerEl.firstChild);

        headerEl.addEventListener("dragover", (e) => {
            if (this._dragColumnIndex === null) {
                return;
            }
            e.preventDefault();
            if (e.dataTransfer) {
                e.dataTransfer.dropEffect = "move";
            }
            const rect = headerEl.getBoundingClientRect();
            const after = e.clientX > rect.left + rect.width / 2;
            this._clearColumnDropIndicators();
            headerEl.classList.add(after ? "wx-board-col-drop-after" : "wx-board-col-drop-before");
        });
        headerEl.addEventListener("dragleave", () => {
            headerEl.classList.remove("wx-board-col-drop-before", "wx-board-col-drop-after");
        });
        headerEl.addEventListener("drop", (e) => {
            if (this._dragColumnIndex === null) {
                return;
            }
            e.preventDefault();
            e.stopPropagation();
            const rect = headerEl.getBoundingClientRect();
            const after = e.clientX > rect.left + rect.width / 2;
            this._clearColumnDropIndicators();
            this._moveColumn(this._dragColumnIndex, index, after);
        });
    }

    /**
     * Builds the column "…" menu offering rename, color and delete. The widths
     * are dragged at the dividers between the columns instead. The color entry
     * drills down into the same dropdown so no nested flyout positioning is
     * needed.
     * @param {HTMLElement} headerEl - The column header element.
     * @param {number} index - The column index.
     * @returns {HTMLElement} The menu container element.
     */
    _buildColumnMenu(headerEl, index) {
        const container = document.createElement("span");
        container.className = "wx-kanban-menu wx-board-col-menu";

        const button = this._buildMenuButton(this._i18n("webexpress.webui:kanban.column.menu", "Column options"));

        const menu = document.createElement("ul");
        menu.className = "dropdown-menu dropdown-menu-end";

        this._populateColumnMenuRoot(menu, headerEl, index);

        // a re-opened menu always starts at the top level
        menu.addEventListener("beforetoggle", (e) => {
            if (e.newState === "open") {
                this._populateColumnMenuRoot(menu, headerEl, index);
            }
        });

        this._attachMenu(container, button, menu);

        return container;
    }

    /**
     * Populates the column menu with its top-level entries.
     * @param {HTMLElement} menu - The dropdown menu element.
     * @param {HTMLElement} headerEl - The column header element.
     * @param {number} index - The column index.
     */
    _populateColumnMenuRoot(menu, headerEl, index) {
        menu.replaceChildren();

        if (this._editableColumn) {
            menu.appendChild(this._buildMenuEntry(
                this._iconClass("pen"),
                this._i18n("webexpress.webui:kanban.column.edit", "Rename column"),
                null,
                () => this._startColumnEdit(headerEl, index)
            ));
            menu.appendChild(this._buildSubmenuEntry(
                this._iconClass("palette"),
                this._i18n("webexpress.webui:kanban.column.color", "Color"),
                (m) => this._populateColumnMenuColors(m, headerEl, index)
            ));
        }

        if (this._deletableColumn) {
            if (this._editableColumn) {
                const divider = document.createElement("li");
                divider.innerHTML = "<hr class=\"dropdown-divider\">";
                menu.appendChild(divider);
            }
            menu.appendChild(this._buildMenuEntry(
                this._iconClass("trash"),
                this._i18n("webexpress.webui:kanban.column.delete", "Delete column"),
                null,
                () => this._deleteColumn(index)
            ));
        }
    }

    /**
     * Builds a drill-down entry that repopulates the menu in place with a
     * sub-level, keeping the dropdown open. Shared by the column and swimlane
     * menus.
     * @param {string|null} iconClass - The resolved icon class.
     * @param {string} label - The entry label.
     * @param {Function} populate - Repopulates the menu; receives the menu element.
     * @returns {HTMLElement} The list item element.
     */
    _buildSubmenuEntry(iconClass, label, populate) {
        const li = document.createElement("li");

        const button = document.createElement("button");
        button.type = "button";
        button.className = "dropdown-item d-flex align-items-center";

        if (iconClass) {
            const icon = document.createElement("i");
            icon.className = iconClass + " me-2";
            button.appendChild(icon);
        }
        button.appendChild(document.createTextNode(label));

        const chevron = document.createElement("i");
        chevron.className = this._iconClass("chevron-right") + " ms-auto ps-3";
        button.appendChild(chevron);

        button.addEventListener("click", (e) => {
            e.preventDefault();
            e.stopPropagation();
            populate(li.closest(".dropdown-menu"));
        });

        li.appendChild(button);

        return li;
    }

    /**
     * Builds the "back" entry that returns a drilled-down menu to its root.
     * Shared by the column and swimlane menus.
     * @param {Function} onBack - Repopulates the menu with its root entries.
     * @returns {HTMLElement} The list item element.
     */
    _buildMenuBackEntry(onBack) {
        const li = document.createElement("li");

        const button = document.createElement("button");
        button.type = "button";
        button.className = "dropdown-item text-muted d-flex align-items-center";
        button.innerHTML = `<i class="${this._iconClass("chevron-left")} me-2"></i>`;
        button.appendChild(document.createTextNode(this._i18n("webexpress.webui:kanban.back", "Back")));
        button.addEventListener("click", (e) => {
            e.preventDefault();
            e.stopPropagation();
            onBack();
        });

        li.appendChild(button);

        return li;
    }

    /**
     * Populates the column menu with the color palette and a "none" option.
     * @param {HTMLElement} menu - The dropdown menu element.
     * @param {HTMLElement} headerEl - The column header element.
     * @param {number} index - The column index.
     */
    _populateColumnMenuColors(menu, headerEl, index) {
        menu.replaceChildren();
        menu.appendChild(this._buildMenuBackEntry(() => this._populateColumnMenuRoot(menu, headerEl, index)));

        const col = this._columns[index];

        menu.appendChild(this._buildMenuCheckEntry(
            this._i18n("webexpress.webui:kanban.column.color.none", "None"),
            col && !col.color,
            () => this._setColumnColor(index, null)
        ));

        const li = document.createElement("li");
        const grid = document.createElement("div");
        grid.className = "wx-board-col-color-grid";

        const palette = this._colorPalette();
        for (let i = 0; i < palette.length; i++) {
            const color = palette[i];
            const swatch = document.createElement("button");
            swatch.type = "button";
            swatch.className = "wx-board-col-swatch";
            swatch.style.backgroundColor = color;
            swatch.title = color;
            if (col && col.color && col.color.toLowerCase() === color.toLowerCase()) {
                swatch.classList.add("active");
            }
            swatch.addEventListener("click", (e) => {
                e.preventDefault();
                e.stopPropagation();
                this._closeAllMenus();
                this._setColumnColor(index, color);
            });
            grid.appendChild(swatch);
        }

        li.appendChild(grid);
        menu.appendChild(li);
    }

    /**
     * The column color palette offered in the column menu.
     * @returns {Array<string>} The hex colors.
     */
    _colorPalette() {
        return [
            "#0d6efd", "#6610f2", "#6f42c1", "#d63384", "#dc3545", "#fd7e14",
            "#ffc107", "#198754", "#20c997", "#0dcaf0", "#6c757d", "#343a40"
        ];
    }

    // ---- column widths ---------------------------------------------------------

    /**
     * Reads the column widths as relative weights, scaled so that an average
     * column weighs 1. Weights share the row among themselves, so the board
     * always fills the row exactly, whatever the user sets; percentages could not
     * promise that, since each column claimed its share regardless of the others
     * and three columns at 75 % ran far past the edge. Percentages from the
     * server or from a board stored before are converted in proportion: a board
     * that fitted keeps its look, an overfull one is scaled down until it fits.
     * @returns {Array<number>} One weight per column.
     */
    _columnWeights() {
        const parsed = this._columns.map((c) => {
            const size = String(c.size ?? "").trim();
            const percent = /^(\d+(?:\.\d+)?)%$/.exec(size);
            if (percent) {
                return { percent: parseFloat(percent[1]) };
            }
            const fraction = /^(\d+(?:\.\d+)?)fr$/.exec(size);
            // "*", "auto" and any size without a share count as one average column
            return { fraction: fraction ? parseFloat(fraction[1]) : 1 };
        });

        const percents = parsed.filter((p) => p.percent !== undefined);
        const percentSum = percents.reduce((sum, p) => sum + p.percent, 0);
        const fractionSum = parsed.reduce((sum, p) => sum + (p.fraction ?? 0), 0);

        // the fractions share what the percentages leave of the row; when the
        // percentages already claim all of it, a fraction is worth an average
        // percentage column instead of nothing
        let fractionShare = 100 - percentSum;
        if (fractionShare <= 0 && percents.length > 0) {
            fractionShare = percentSum / percents.length * fractionSum;
        }

        const raw = parsed.map((p) => p.percent ?? (fractionSum > 0 ? fractionShare * p.fraction / fractionSum : 0));
        const total = raw.reduce((sum, w) => sum + w, 0);
        if (!(total > 0)) {
            return parsed.map(() => 1);
        }

        // a column without width would vanish, and with it the divider to pull it back
        return raw.map((w) => Math.max(w * parsed.length / total, webexpress.webui.KanbanCtrl.MIN_WEIGHT));
    }

    /**
     * Builds the grid template from the column weights. The fixed floor keeps a
     * column from growing with a long word, as a bare fr track would, and lets
     * the board scroll sideways once the row is too narrow for every column.
     * @param {Array<number>} weights - One weight per column.
     * @returns {string} The grid-template-columns value.
     */
    _template(weights) {
        return weights
            .map((w) => `minmax(${webexpress.webui.KanbanCtrl.MIN_WIDTH}px, ${this._roundWeight(w)}fr)`)
            .join(" ");
    }

    /**
     * Rounds a weight to the precision it is stored and rendered with.
     * @param {number} weight - The weight.
     * @returns {number} The rounded weight.
     */
    _roundWeight(weight) {
        return Math.round(weight * 1000) / 1000;
    }

    /**
     * Stores the weights as the column sizes. From then on the board is kept as
     * weights, including any column that still came as a percentage.
     * @param {Array<number>} weights - One weight per column.
     */
    _applyWeights(weights) {
        for (let i = 0; i < this._columns.length; i++) {
            this._columns[i].size = this._roundWeight(weights[i]) + "fr";
        }
    }

    /**
     * Moves width between a column and its right neighbour. Only the pair
     * changes, so every other column keeps its width and the board keeps filling
     * the row; neither of the two shrinks below the minimum.
     * @param {Array<number>} weights - The weights to start from.
     * @param {number} index - The index of the left column of the pair.
     * @param {number} delta - The part of the pair's width the left column gains (negative: loses).
     * @param {number} [span] - The width of the pair in pixels, when it could be measured.
     * @returns {Array<number>} The new weights.
     */
    _resizePair(weights, index, delta, span) {
        const pair = weights[index] + weights[index + 1];
        const minWidth = span > 0 ? pair * webexpress.webui.KanbanCtrl.MIN_WIDTH / span : 0;
        const min = Math.min(Math.max(webexpress.webui.KanbanCtrl.MIN_WEIGHT, minWidth), pair / 2);
        const left = Math.min(Math.max(weights[index] + delta * pair, min), pair - min);

        const next = weights.slice();
        next[index] = left;
        next[index + 1] = pair - left;
        return next;
    }

    /**
     * Shows weights on the rendered board without rebuilding it, so a drag stays
     * smooth and the divider keeps the pointer capture and the focus. The header
     * row and every lane read the template from the host, so they follow at once.
     * @param {Array<number>} weights - One weight per column.
     */
    _showWeights(weights) {
        this._element.style.setProperty("--wx-board-template", this._template(weights));

        // a column between two dividers belongs to both pairs, so every divider is updated
        for (const resizer of this._element.querySelectorAll(".wx-kanban-col-resizer")) {
            const index = parseInt(resizer.getAttribute("data-col-index"), 10);
            resizer.setAttribute("aria-valuenow", String(this._pairShare(weights, index)));
        }
    }

    /**
     * The share of a pair's width the left column takes, in percent; the value a
     * divider announces.
     * @param {Array<number>} weights - One weight per column.
     * @param {number} index - The index of the left column of the pair.
     * @returns {number} The share in whole percent.
     */
    _pairShare(weights, index) {
        return Math.round(100 * weights[index] / (weights[index] + weights[index + 1]));
    }

    /**
     * Whether a divider follows the given column: only an editable board offers
     * one, and only between two columns.
     * @param {number} index - The column index.
     * @returns {boolean} True when the column gets a divider on its right edge.
     */
    _hasResizer(index) {
        return this._editableColumn && index < this._columns.length - 1;
    }

    /**
     * Builds the divider between a column and its right neighbour. Dragging it
     * moves width from one of the two to the other, the arrow keys do the same in
     * steps, and a double click splits the pair evenly again.
     *
     * A board with swimlanes repeats the divider in every lane, so the pair can be
     * grabbed anywhere down the board; only the one in the header row is a
     * separator the keyboard and a screen reader meet.
     * @param {number} index - The index of the column left of the divider.
     * @param {Array<number>} weights - The weights the board is rendered with.
     * @param {boolean} accessible - Whether this is the focusable, announced divider of the pair.
     * @returns {HTMLElement} The divider.
     */
    _buildResizer(index, weights, accessible) {
        const name = (col) => col.label ?? col.title ?? "";
        const resizer = document.createElement("div");
        resizer.className = "wx-kanban-col-resizer";
        resizer.setAttribute("data-col-index", String(index));
        resizer.title = this._i18n("webexpress.webui:kanban.column.resize.hint", "Drag to change the widths, double-click to split them evenly");

        if (accessible) {
            resizer.tabIndex = 0;
            resizer.setAttribute("role", "separator");
            resizer.setAttribute("aria-orientation", "vertical");
            resizer.setAttribute("aria-valuemin", "0");
            resizer.setAttribute("aria-valuemax", "100");
            resizer.setAttribute("aria-label", this._i18n("webexpress.webui:kanban.column.resize", "Width of “{left}” and “{right}”")
                .replace("{left}", () => name(this._columns[index]))
                .replace("{right}", () => name(this._columns[index + 1])));
        } else {
            resizer.setAttribute("aria-hidden", "true");
        }
        resizer.setAttribute("aria-valuenow", String(this._pairShare(weights, index)));

        const commit = (next) => {
            this._showWeights(next);
            this._applyWeights(next);
            this._dispatchColumnChange();
        };

        // the pixel width of the pair, 0 where nothing is laid out. the divider sits in
        // a grid item of its row, whose items line up with the columns
        const measure = () => {
            const items = resizer.parentElement?.parentElement?.children ?? [];
            const leftEl = items[index];
            const rightEl = items[index + 1];
            return leftEl && rightEl
                ? leftEl.getBoundingClientRect().width + rightEl.getBoundingClientRect().width
                : 0;
        };

        resizer.addEventListener("pointerdown", (e) => {
            if (e.button > 0) {
                return;
            }

            const span = measure();
            if (!(span > 0)) {
                return;
            }
            e.preventDefault();

            // the weights are read when the drag starts, not when the board was rendered:
            // the neighbouring divider may have moved the shared column since
            const start = this._columnWeights();
            const startX = e.clientX;
            let current = start;

            resizer.setPointerCapture?.(e.pointerId);
            this._element.classList.add("wx-kanban-resizing");
            resizer.classList.add("wx-kanban-col-resizer-active");

            const move = (ev) => {
                current = this._resizePair(start, index, (ev.clientX - startX) / span, span);
                this._showWeights(current);
            };
            const end = (ev) => {
                resizer.removeEventListener("pointermove", move);
                resizer.removeEventListener("pointerup", end);
                resizer.removeEventListener("pointercancel", end);
                this._element.classList.remove("wx-kanban-resizing");
                resizer.classList.remove("wx-kanban-col-resizer-active");

                // a cancelled drag (the system took the pointer) leaves the board as it was
                if (ev.type === "pointercancel") {
                    this._showWeights(start);
                } else if (current !== start) {
                    commit(current);
                }
            };

            resizer.addEventListener("pointermove", move);
            resizer.addEventListener("pointerup", end);
            resizer.addEventListener("pointercancel", end);
        });

        resizer.addEventListener("keydown", (e) => {
            const step = { ArrowLeft: -0.05, ArrowRight: 0.05 }[e.key];
            if (step === undefined) {
                return;
            }
            e.preventDefault();
            commit(this._resizePair(this._columnWeights(), index, step, measure()));
        });

        resizer.addEventListener("dblclick", () => {
            const next = this._columnWeights();
            const half = (next[index] + next[index + 1]) / 2;
            next[index] = half;
            next[index + 1] = half;
            commit(next);
        });

        return resizer;
    }

    /**
     * Sets a column color and persists the new column layout.
     * @param {number} index - The column index.
     * @param {string|null} color - The color, or null to clear it.
     */
    _setColumnColor(index, color) {
        const col = this._columns[index];
        if (!col) {
            return;
        }
        col.color = color;
        this.render();
        this._dispatchColumnChange();
    }

    /**
     * Starts inline editing of a column title.
     * @param {HTMLElement} headerEl - The column header element.
     * @param {number} index - The column index.
     */
    _startColumnEdit(headerEl, index) {
        const col = this._columns[index];
        if (!col || this._activeColumnEdit) {
            return;
        }

        const current = col.label ?? col.title ?? "";

        const input = document.createElement("input");
        input.type = "text";
        input.className = "wx-board-col-input";
        input.value = current;

        let done = false;
        this._activeColumnEdit = () => {
            done = true;
        };

        headerEl.innerHTML = "";
        headerEl.appendChild(input);
        input.focus();
        input.select();

        const finish = (save) => {
            if (done) {
                return;
            }
            done = true;
            this._activeColumnEdit = null;

            const value = input.value.trim();
            if (save && value && value !== current) {
                col.label = value;
                col.title = value;
                this.render();
                this._dispatchColumnChange();
            } else {
                this.render();
            }
        };

        input.addEventListener("keydown", (e) => {
            if (e.key === "Enter") {
                e.preventDefault();
                finish(true);
            } else if (e.key === "Escape") {
                e.preventDefault();
                finish(false);
            }
        });
        input.addEventListener("blur", () => finish(true));
    }

    /**
     * Asks before a column is dropped: the deletion takes the cards with it and
     * cannot be undone, yet its entry sits next to harmless ones in the same menu.
     * @param {number} index - The column index.
     */
    _deleteColumn(index) {
        const col = this._columns[index];
        if (!col) {
            return;
        }

        this._confirm = this._confirm || new webexpress.webui.ModalConfirm();
        const accepted = this._confirm.confirmation(
            "webexpress.webui:kanban.column.delete.title",
            this._i18n("webexpress.webui:kanban.column.delete.message", "Delete column “{name}” and all of its cards? This action cannot be undone.")
                .replace("{name}", () => col.label ?? col.title ?? ""),
            () => this._removeColumn(col.id),
            {
                confirmLabel: this._i18n("webexpress.webui:kanban.column.delete.confirm", "Delete"),
                icon: "trash",
                // the trigger that opened the menu is gone with the column, so a
                // cancelled or finished dialog hands the focus to the board's first menu
                fallbackFocus: () => this._firstMenuButton()
            }
        );
        if (accepted) {
            this._confirm.show();
        }
    }

    /**
     * Removes a confirmed column together with its cards and persists the new
     * column layout. The column is looked up by id, because a reload while the
     * dialog was open may have reordered the columns or dropped this one.
     *
     * Only the column list goes out; the server drops the cards of a column the
     * list no longer names, including those the board's filter hides.
     * @param {string} id - The column id.
     */
    _removeColumn(id) {
        const index = this._columns.findIndex((column) => column.id === id);
        if (index < 0) {
            return;
        }

        this._columns.splice(index, 1);
        this._cards = this._cards.filter((card) => card.columnId !== id);

        this.render();
        this._dispatchColumnChange();
    }

    /**
     * Moves a column to a new position and persists the new column order.
     * @param {number} from - The source column index.
     * @param {number} to - The target column index.
     * @param {boolean} after - Whether to insert after the target.
     */
    _moveColumn(from, to, after) {
        if (from === to || from < 0 || from >= this._columns.length) {
            return;
        }

        const [moved] = this._columns.splice(from, 1);
        let target = from < to ? to - 1 : to;
        if (after) {
            target += 1;
        }
        target = Math.max(0, Math.min(target, this._columns.length));
        this._columns.splice(target, 0, moved);

        this.render();
        this._flashMovedColumn(target);
        this._dispatchColumnChange();
    }

    /**
     * Removes the column insertion indicators from every header, used when a
     * drag ends, is cancelled or a drop is handled.
     */
    _clearColumnDropIndicators() {
        this._element.querySelectorAll(".wx-board-col-drop-before, .wx-board-col-drop-after").forEach((el) => {
            el.classList.remove("wx-board-col-drop-before", "wx-board-col-drop-after");
        });
    }

    /**
     * Briefly highlights a column header after a reorder so the user sees where
     * the column landed. The headers are re-created by render(), so the flash
     * targets the header at the new index.
     * @param {number} index - The new column index.
     */
    _flashMovedColumn(index) {
        const header = this._element.querySelectorAll(".wx-kanban-column-header")[index];
        if (!header) {
            return;
        }
        header.classList.add("wx-board-col-moved");
        setTimeout(() => header.classList.remove("wx-board-col-moved"), 800);
    }

    /**
     * Dispatches a column-layout change so the REST layer can persist it.
     */
    _dispatchColumnChange() {
        const columns = this._columns.map((c) => {
            return { id: c.id, title: c.label ?? c.title ?? "", size: c.size, color: c.color ?? null };
        });

        this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, {
            id: this._element ? this._element.id : null,
            action: "columns",
            columns: columns
        });
    }

    // ---- swimlane "…" menu ----------------------------------------------------

    /**
     * Appends the optional trailing badge to a swimlane header, at the end of the
     * header row.
     *
     * The badge is built by the shared _makeBadge, which columns, cards and lanes
     * all use, so it carries the kanban badge classes rather than the plain text
     * pill the section offers of its own.
     * @param {object} laneCtrl - The SectionCtrl of the swimlane.
     * @param {object} lane - The swimlane data object.
     */
    _appendSwimlaneBadge(laneCtrl, lane) {
        const badge = this._makeBadge(lane, "wx-kanban-swimlane-badge");
        if (!badge) {
            return;
        }

        const header = laneCtrl && laneCtrl.headerElement;
        if (header) {
            header.appendChild(badge);
        }
    }

    /**
     * Tints a swimlane header with its optional accent color, so a colored lane
     * reads as a labelled group the same way a colored column reads as a
     * labelled stage.
     * @param {object} laneCtrl - The SectionCtrl of the swimlane.
     * @param {object} lane - The swimlane data object.
     */
    _applySwimlaneColor(laneCtrl, lane) {
        const label = laneCtrl && laneCtrl.titleElement;
        if (!label || !lane.color) {
            return;
        }
        label.style.color = lane.color;
        if (laneCtrl.headerElement) {
            laneCtrl.headerElement.classList.add("wx-kanban-swimlane-has-color");
        }
    }

    /**
     * Decorates a swimlane header with a "…" menu offering rename, color,
     * settings, move and delete, depending on the enabled swimlane flags. The
     * menu is appended to the header row so it flows with the label; color
     * drills into the same dropdown so no nested flyout positioning is needed.
     * @param {object} laneCtrl - The SectionCtrl of the swimlane.
     * @param {number} index - The swimlane index in this._swimlanes.
     */
    _decorateSwimlaneHeader(laneCtrl, index) {
        if (!this._editableSwimlane && !this._deletableSwimlane && !this._movableSwimlane && !this._configurableSwimlane) {
            return;
        }

        const headerSpan = laneCtrl && laneCtrl.titleElement;
        const header = laneCtrl && laneCtrl.headerElement;
        if (!headerSpan || !header) {
            return;
        }

        header.classList.add("wx-kanban-swimlane-configurable");

        const container = document.createElement("span");
        container.className = "wx-kanban-menu wx-kanban-swimlane-menu";

        const button = this._buildMenuButton(this._i18n("webexpress.webui:kanban.swimlane.menu", "Swimlane options"));

        const menu = document.createElement("ul");
        menu.className = "dropdown-menu dropdown-menu-end";

        this._populateSwimlaneMenuRoot(menu, headerSpan, index);

        // a re-opened menu always starts at the top level
        menu.addEventListener("beforetoggle", (e) => {
            if (e.newState === "open") {
                this._populateSwimlaneMenuRoot(menu, headerSpan, index);
            }
        });

        this._attachMenu(container, button, menu);

        // place the menu at the end of the header row, after the label and any badge
        header.appendChild(container);
    }

    /**
     * Populates the swimlane menu with its top-level entries.
     * @param {HTMLElement} menu - The dropdown menu element.
     * @param {HTMLElement} headerSpan - The swimlane header label element.
     * @param {number} index - The swimlane index.
     */
    _populateSwimlaneMenuRoot(menu, headerSpan, index) {
        menu.replaceChildren();

        if (this._editableSwimlane) {
            menu.appendChild(this._buildMenuEntry(
                this._iconClass("pen"),
                this._i18n("webexpress.webui:kanban.swimlane.edit", "Rename swimlane"),
                null,
                () => this._startSwimlaneEdit(headerSpan, index)
            ));
            menu.appendChild(this._buildSubmenuEntry(
                this._iconClass("palette"),
                this._i18n("webexpress.webui:kanban.swimlane.color", "Color"),
                (m) => this._populateSwimlaneMenuColors(m, headerSpan, index)
            ));
        }

        if (this._configurableSwimlane) {
            menu.appendChild(this._buildMenuEntry(
                this._iconClass("gear"),
                this._i18n("webexpress.webui:kanban.swimlane.settings", "Settings"),
                null,
                () => this._openSwimlaneSettings(index)
            ));
        }

        if (this._movableSwimlane) {
            // only offer the direction that has room, so the menu never carries a
            // dead entry at the first or last lane
            if (index > 0) {
                menu.appendChild(this._buildMenuEntry(
                    this._iconClass("arrow-up"),
                    this._i18n("webexpress.webui:kanban.swimlane.moveup", "Move up"),
                    null,
                    () => this._moveSwimlane(index, -1)
                ));
            }
            if (index < this._swimlanes.length - 1) {
                menu.appendChild(this._buildMenuEntry(
                    this._iconClass("arrow-down"),
                    this._i18n("webexpress.webui:kanban.swimlane.movedown", "Move down"),
                    null,
                    () => this._moveSwimlane(index, 1)
                ));
            }
        }

        if (this._deletableSwimlane) {
            if (this._editableSwimlane || this._configurableSwimlane || this._movableSwimlane) {
                const divider = document.createElement("li");
                divider.innerHTML = "<hr class=\"dropdown-divider\">";
                menu.appendChild(divider);
            }
            menu.appendChild(this._buildMenuEntry(
                this._iconClass("trash"),
                this._i18n("webexpress.webui:kanban.swimlane.delete", "Delete swimlane"),
                null,
                () => this._deleteSwimlane(index)
            ));
        }
    }

    /**
     * Populates the swimlane menu with the color palette and a "none" option.
     * @param {HTMLElement} menu - The dropdown menu element.
     * @param {HTMLElement} headerSpan - The swimlane header label element.
     * @param {number} index - The swimlane index.
     */
    _populateSwimlaneMenuColors(menu, headerSpan, index) {
        menu.replaceChildren();
        menu.appendChild(this._buildMenuBackEntry(() => this._populateSwimlaneMenuRoot(menu, headerSpan, index)));

        const lane = this._swimlanes[index];

        menu.appendChild(this._buildMenuCheckEntry(
            this._i18n("webexpress.webui:kanban.swimlane.color.none", "None"),
            lane && !lane.color,
            () => this._setSwimlaneColor(index, null)
        ));

        const li = document.createElement("li");
        const grid = document.createElement("div");
        grid.className = "wx-board-col-color-grid";

        const palette = this._colorPalette();
        for (let i = 0; i < palette.length; i++) {
            const color = palette[i];
            const swatch = document.createElement("button");
            swatch.type = "button";
            swatch.className = "wx-board-col-swatch";
            swatch.style.backgroundColor = color;
            swatch.title = color;
            if (lane && lane.color && lane.color.toLowerCase() === color.toLowerCase()) {
                swatch.classList.add("active");
            }
            swatch.addEventListener("click", (e) => {
                e.preventDefault();
                e.stopPropagation();
                this._closeAllMenus();
                this._setSwimlaneColor(index, color);
            });
            grid.appendChild(swatch);
        }

        li.appendChild(grid);
        menu.appendChild(li);
    }

    /**
     * Sets a swimlane accent color and persists the new swimlane layout.
     * @param {number} index - The swimlane index.
     * @param {string|null} color - The color, or null to clear it.
     */
    _setSwimlaneColor(index, color) {
        const lane = this._swimlanes[index];
        if (!lane) {
            return;
        }
        lane.color = color;
        this.render();
        this._dispatchSwimlaneChange();
    }

    /**
     * Starts inline editing of a swimlane title in place of the header label.
     * @param {HTMLElement} headerSpan - The swimlane header label element.
     * @param {number} index - The swimlane index.
     */
    _startSwimlaneEdit(headerSpan, index) {
        const lane = this._swimlanes[index];
        if (!lane || this._activeSwimlaneEdit) {
            return;
        }

        const current = lane.label ?? "";

        const input = document.createElement("input");
        input.type = "text";
        input.className = "wx-board-col-input";
        input.value = current;
        // the header label toggles the lane on click; stop the input from doing so
        input.addEventListener("click", (e) => e.stopPropagation());

        let done = false;
        this._activeSwimlaneEdit = () => {
            done = true;
        };

        headerSpan.innerHTML = "";
        headerSpan.appendChild(input);
        input.focus();
        input.select();

        const finish = (save) => {
            if (done) {
                return;
            }
            done = true;
            this._activeSwimlaneEdit = null;

            const value = input.value.trim();
            if (save && value && value !== current) {
                lane.label = value;
                this.render();
                this._dispatchSwimlaneChange();
            } else {
                this.render();
            }
        };

        input.addEventListener("keydown", (e) => {
            if (e.key === "Enter") {
                e.preventDefault();
                finish(true);
            } else if (e.key === "Escape") {
                e.preventDefault();
                finish(false);
            }
        });
        input.addEventListener("blur", () => finish(true));
    }

    /**
     * Moves a swimlane one position up or down and persists the new order.
     * @param {number} index - The swimlane index.
     * @param {number} delta - The move direction: -1 for up, 1 for down.
     */
    _moveSwimlane(index, delta) {
        const target = index + delta;
        if (index < 0 || index >= this._swimlanes.length || target < 0 || target >= this._swimlanes.length) {
            return;
        }

        const [moved] = this._swimlanes.splice(index, 1);
        this._swimlanes.splice(target, 0, moved);

        this.render();
        this._dispatchSwimlaneChange();
    }

    /**
     * Asks before a swimlane is dropped: the deletion takes the cards with it and
     * cannot be undone, yet its entry sits next to harmless ones in the same menu.
     * @param {number} index - The swimlane index.
     */
    _deleteSwimlane(index) {
        const lane = this._swimlanes[index];
        if (!lane) {
            return;
        }

        this._confirm = this._confirm || new webexpress.webui.ModalConfirm();
        const accepted = this._confirm.confirmation(
            "webexpress.webui:kanban.swimlane.delete.title",
            this._i18n("webexpress.webui:kanban.swimlane.delete.message", "Delete swimlane “{name}” and all of its cards? This action cannot be undone.")
                .replace("{name}", () => lane.label ?? ""),
            () => this._removeSwimlane(lane.id),
            {
                confirmLabel: this._i18n("webexpress.webui:kanban.swimlane.delete.confirm", "Delete"),
                icon: "trash",
                // the trigger that opened the menu is gone with the lane, so a
                // cancelled or finished dialog hands the focus to the board's first menu
                fallbackFocus: () => this._firstMenuButton()
            }
        );
        if (accepted) {
            this._confirm.show();
        }
    }

    /**
     * Removes a confirmed swimlane together with its cards and persists the new
     * swimlane layout. The lane is looked up by id, because a reload while the
     * dialog was open may have reordered the lanes or dropped this one.
     *
     * Only the swimlane list goes out; the server drops the cards of a lane the
     * list no longer names, including those the board's filter hides.
     * @param {string} id - The swimlane id.
     */
    _removeSwimlane(id) {
        const index = this._swimlanes.findIndex((lane) => lane.id === id);
        if (index < 0) {
            return;
        }

        this._swimlanes.splice(index, 1);
        this._cards = this._cards.filter((card) => card.swimlaneId !== id);

        this.render();
        this._dispatchSwimlaneChange();
    }

    /**
     * Opens the swimlane settings dialog seeded with the lane's current wql
     * filter. On save the filter is stored on the lane and the swimlane change is
     * persisted.
     * @param {number} index - The swimlane index.
     */
    _openSwimlaneSettings(index) {
        const lane = this._swimlanes[index];
        if (!lane) {
            return;
        }

        if (!this._settingsDialog) {
            this._settingsDialog = new webexpress.webui.KanbanBoardSettings();
        }

        const settings = { filter: lane.filter || "" };
        this._settingsDialog.open(
            settings,
            () => {
                // a reload while the dialog was open replaces the lane objects, so
                // the filter goes onto the lane that carries this id now
                const current = this._swimlanes.find((item) => item.id === lane.id);
                if (!current) {
                    return;
                }
                current.filter = settings.filter;
                this._dispatchSwimlaneChange();
            },
            this._i18n("webexpress.webui:kanban.settings.swimlane.title", "Swimlane settings"),
            this._filterService
        );
    }

    /**
     * Dispatches a swimlane-layout change so the REST layer can persist it. Each
     * swimlane carries its title, its wql filter and its accent color.
     */
    _dispatchSwimlaneChange() {
        const swimlanes = this._swimlanes.map((s) => {
            return { id: s.id, title: s.label ?? "", filter: s.filter ?? "", color: s.color ?? null };
        });

        this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, {
            id: this._element ? this._element.id : null,
            action: "swimlanes",
            swimlanes: swimlanes
        });
    }

    // ---- board settings (wql filter) ------------------------------------------

    /**
     * Opens the board settings dialog seeded with the current wql filter. On
     * save the filter is stored and the change is persisted so the next load
     * applies it.
     */
    _openBoardSettings() {
        if (!this._settingsDialog) {
            this._settingsDialog = new webexpress.webui.KanbanBoardSettings();
        }

        const settings = { filter: this._filter || "" };
        this._settingsDialog.open(settings, () => {
            this._filter = settings.filter;
            this._dispatchBoardSettings();
        }, null, this._filterService);
    }

    /**
     * Dispatches a board-settings change so the REST layer can persist the wql
     * filter and re-query the board.
     */
    _dispatchBoardSettings() {
        this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, {
            id: this._element ? this._element.id : null,
            action: "settings",
            filter: this._filter || ""
        });
    }

    /**
     * Builds the dom element for a single card.
     * @param {Object} card - The card data object.
     * @param {string} colId - The column id.
     * @param {string} swimlaneId - The swimlane id.
     * @returns {HTMLElement} - The fully constructed card element.
     */
    _buildCardElement(card, colId, swimlaneId) {
        const cardEl = document.createElement("div");
        cardEl.className = "wx-kanban-card";
        cardEl.dataset.cardId = card.id;
        cardEl.setAttribute("draggable", "true");
        webexpress.webui.DragDrop?.decorate(cardEl, card.id, {
            dragKind: webexpress.webui.KanbanCtrl.CARD_KIND,
            dropKind: webexpress.webui.KanbanCtrl.CARD_KIND
        });
        cardEl.setAttribute("data-wx-drop-position", "edges");
        cardEl.setAttribute("data-wx-drop-into", "other");
        // the card is reached by the keyboard: enter and space select it, alt with an arrow
        // key moves it, because a drag is a pointer gesture only
        cardEl.setAttribute("tabindex", "0");
        cardEl.setAttribute("aria-label", card.label || "");
        if (this._selectable) {
            cardEl.setAttribute("role", "button");
            cardEl.setAttribute("aria-pressed", "false");
        }
        cardEl.addEventListener("keydown", (e) => this._onCardKeyDown(e, card, cardEl));

        // restore the selection state: render() rebuilds every card, so the active
        // marker has to come from the retained id rather than from the old element
        if (this._selectable && this._selectedCardId != null && String(card.id) === this._selectedCardId) {
            cardEl.classList.add("active", webexpress.webui.KanbanCtrl.ACTIVE_CLASS);
            cardEl.setAttribute("aria-pressed", "true");
        }

        // the global action wiring binds by attribute, and the card element is
        // rebuilt on every render, so the attributes go onto each new element
        for (const kind of ["primary", "secondary"]) {
            const action = card[kind + "Action"];
            if (!action || !action.action) {
                continue;
            }
            for (const [key, value] of Object.entries(action)) {
                if (value) {
                    cardEl.setAttribute(`data-wx-${kind}-${key.toLowerCase()}`, value);
                }
            }
        }

        cardEl.style.setProperty("--kanban-color", card.color || this._cardColorFromCss(card.colorCss));

        // build card header
        const header = document.createElement("div");
        header.className = "card-header";

        if (card.image) {
            const img = document.createElement("img");
            img.src = card.image;
            img.alt = "";
            img.className = "card-image";
            header.appendChild(img);
        } else if (card.icon) {
            const icon = webexpress.webui.Icon.create(card.icon);
            if (icon) {
                const iconWrapper = document.createElement("div");
                iconWrapper.className = "card-icon";
                iconWrapper.appendChild(icon);
                header.appendChild(iconWrapper);
            }
        }

        const title = document.createElement("div");
        title.className = "card-title";
        title.textContent = card.label;
        header.appendChild(title);

        // optional trailing badge in the card header (e.g. a ticket number or an
        // age), coloured by a css class or an inline style
        const cardBadge = this._makeBadge(card, "wx-kanban-card-badge");
        if (cardBadge) {
            header.appendChild(cardBadge);
        }

        // assignee avatar at the header end, matching the backlog row look:
        // a photo when available, otherwise a colored initials badge; unassigned
        // cards render no badge so plain boards stay unchanged
        if (card.assigneeId || card.assigneeName || card.assigneeInitials || card.assigneeImage) {
            let assignee;
            if (card.assigneeImage) {
                assignee = document.createElement("img");
                assignee.src = card.assigneeImage;
                assignee.alt = card.assigneeName || "";
            } else {
                assignee = document.createElement("span");
                Object.assign(assignee.style, webexpress.webui.ContrastColor.style(card.assigneeColor));
                assignee.textContent = card.assigneeInitials || (card.assigneeName || "?").slice(0, 2).toUpperCase();
            }
            assignee.className = "card-assignee";
            assignee.title = card.assigneeName || "";
            header.appendChild(assignee);
        }

        cardEl.appendChild(header);

        // build card content: a key and a text are shown as they are written, only an
        // application that needs markup of its own sends html
        if (card.key || card.text) {
            const content = document.createElement("div");
            content.className = "card-text";
            for (const [tag, value] of [["strong", card.key], ["div", card.text]]) {
                if (value) {
                    const part = document.createElement(tag);
                    part.textContent = value;
                    content.appendChild(part);
                }
            }
            cardEl.appendChild(content);
        } else if (card.html) {
            const content = document.createElement("div");
            content.className = "card-text";
            // the html arrives as data an application wrote from user input
            content.innerHTML = webexpress.webui.Html.sanitize(card.html);
            cardEl.appendChild(content);
        }

        // optional footer: application-defined chips such as the priority or
        // the story points; cards without a footer keep their compact layout
        if (Array.isArray(card.footer) && card.footer.length > 0) {
            const footer = document.createElement("div");
            footer.className = "card-footer";
            for (const info of card.footer) {
                const chip = document.createElement("span");
                chip.className = "card-footer-chip" + (info.colorCss ? " " + info.colorCss : "");
                // a user-defined color arrives as an inline style declaration
                if (!info.colorCss && info.colorStyle) {
                    chip.style.cssText += ";" + info.colorStyle;
                }
                if (info.title) {
                    chip.title = info.title;
                }
                const icon = webexpress.webui.Icon.create(info.icon);
                if (icon) {
                    chip.appendChild(icon);
                }
                if (info.label) {
                    chip.appendChild(document.createTextNode(info.label));
                }
                footer.appendChild(chip);
            }
            cardEl.appendChild(footer);
        }

        return cardEl;
    }

    /**
     * Maps the system color class a REST card carries to the accent of its top
     * border; the class itself would color the whole card.
     * @param {string} colorCss - The color class of the card.
     * @returns {string} The accent color.
     */
    _cardColorFromCss(colorCss) {
        const css = colorCss || "";

        if (css.includes("success")) {
            return "#198754";
        } else if (css.includes("warning")) {
            return "#ffc107";
        } else if (css.includes("danger")) {
            return "#dc3545";
        } else if (css.includes("info") || css.includes("primary")) {
            return "#0d6efd";
        }

        return "transparent";
    }

    /**
     * Selects or moves a card from the keyboard. Enter and space select it; alt with left
     * or right moves it to the neighbouring column, alt with up or down one place among the
     * cards of its cell. The focus follows the card through the re-render.
     * @param {KeyboardEvent} e - The key event on the card.
     * @param {Object} card - The card model.
     * @param {HTMLElement} cardEl - The card element.
     */
    _onCardKeyDown(e, card, cardEl) {
        if ((e.key === "Enter" || e.key === " ") && this._selectable && e.target === cardEl) {
            e.preventDefault();
            this.selectCard(cardEl.dataset.cardId, e);
            return;
        }
        if (!e.altKey || !["ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown"].includes(e.key)) {
            return;
        }
        e.preventDefault();

        // without swimlanes render() ignores the lane a card still carries, so the
        // neighbours on screen are those of the column alone, and a move lands in
        // no lane, the same as a drop does
        const ignoreLane = this._swimlanes.length === 0;
        const swimlaneId = ignoreLane ? null : card.swimlaneId;

        if (e.key === "ArrowLeft" || e.key === "ArrowRight") {
            const target = this._columns.findIndex((column) => column.id === card.columnId)
                + (e.key === "ArrowLeft" ? -1 : 1);
            if (target >= 0 && target < this._columns.length) {
                this._moveCard(card, this._columns[target].id, swimlaneId);
            }
        } else {
            const siblings = this._cards.filter((item) => item.columnId === card.columnId
                && (ignoreLane || item.swimlaneId === card.swimlaneId));
            const position = siblings.indexOf(card) + (e.key === "ArrowUp" ? -1 : 1);
            if (position >= 0 && position < siblings.length) {
                this._moveCard(card, card.columnId, swimlaneId, siblings[position], e.key === "ArrowUp");
            }
        }
    }

    /**
     * Refuses a column the dragged card cannot enter, so the protocol draws the target as
     * refused and the browser keeps the no-drop cursor instead of offering an empty choice
     * after the drop.
     * @param {CustomEvent} e - The check event of the drag-and-drop protocol.
     */
    _onDropCheck(e) {
        const move = this._ownMove(e.detail);
        if (move && !this._canDrop(move.card, move.colId)) {
            e.preventDefault();
        }
    }

    /**
     * Moves a card of this board that was dropped on one of its cards or cells, through the
     * same boundary as a keyboard move. Every other drop is left to bubble to the page.
     * @param {CustomEvent} e - The drop event of the drag-and-drop protocol.
     */
    _onDrop(e) {
        const move = this._ownMove(e.detail);
        if (!move) {
            return;
        }
        e.stopPropagation();
        this._moveCard(move.card, move.colId, move.swimlaneId, move.anchor, move.before);
    }

    /**
     * Reads a drag of the protocol as a move of one of this board's cards. A card of another
     * board carries the same kind and maybe the same id, so the origin decides whose it is.
     * @param {object} detail - The detail of a check or drop event.
     * @returns {object|null} The card, its destination column and lane, the anchor card and
     * whether it lands before the anchor; null for a drag the board does not own.
     */
    _ownMove(detail) {
        const { sources, origin, target, effect } = detail || {};
        const kanban = webexpress.webui.KanbanCtrl;
        if (effect === "copy" || !origin || !this._element.contains(origin) || !target?.element
            || !this._element.contains(target.element) || !Array.isArray(sources) || sources.length !== 1
            || sources[0].kind !== kanban.CARD_KIND
            || (target.kind !== kanban.CARD_KIND && target.kind !== kanban.CELL_KIND)) {
            return null;
        }

        const byId = (id) => this._cards.find((item) => String(item.id) === String(id)) || null;
        const card = byId(sources[0].id);
        const cell = target.element.closest(".wx-kanban-cell");
        if (!card || !cell) {
            return null;
        }

        const anchor = target.kind === kanban.CARD_KIND ? byId(target.id) : null;
        if (target.kind === kanban.CARD_KIND && !anchor) {
            return null;
        }

        return {
            card: card,
            colId: cell.dataset.colId,
            swimlaneId: cell.dataset.swimlaneId ?? null,
            anchor: anchor,
            before: target.position === "above"
        };
    }

    /**
     * Commits a move after derived controls have resolved application constraints.
     * @param {object} card - The current card instance.
     * @param {string} colId - The destination column identifier.
     * @param {string|null} swimlaneId - The destination swimlane identifier.
     * @param {object|null} [targetCard=null] - The insertion anchor, or null to append.
     * @param {boolean} [before=true] - Whether to insert before the anchor.
     */
    _moveCard(card, colId, swimlaneId, targetCard = null, before = true) {
        const sourceIndex = this._cards.indexOf(card);
        if (sourceIndex < 0 || !this._columns.some((column) => column.id === colId)
            || (targetCard && (targetCard === card || !this._cards.includes(targetCard)))) {
            return;
        }
        const oldColId = card.columnId;
        const oldSwimlaneId = card.swimlaneId;
        this._cards.splice(sourceIndex, 1);
        card.columnId = colId;
        card.swimlaneId = swimlaneId;
        const targetIndex = targetCard ? this._cards.indexOf(targetCard) + (before ? 0 : 1) : this._cards.length;
        this._cards.splice(targetIndex, 0, card);
        this._dispatchMoveEvent(card, oldColId, oldSwimlaneId, colId, swimlaneId, targetIndex);
        this.render();
        Array.from(this._element.querySelectorAll(".wx-kanban-card"))
            .find((element) => element.dataset.cardId === String(card.id))?.focus({ preventScroll: true });
    }

    /**
     * Tells whether a card may be dropped into a column. The plain board accepts every
     * column; a board that ties columns to rules refuses the ones the card cannot enter.
     * @param {object} card - The dragged card.
     * @param {string} colId - The column under the pointer.
     * @returns {boolean} Whether the drop is accepted.
     */
    _canDrop(card, colId) {
        return true;
    }

    /**
     * Announces the committed position and optional workflow status to persistence listeners.
     * @param {object} card - The moved card.
     * @param {string} oldColId - The previous column identifier.
     * @param {string|null} oldSwimlaneId - The previous swimlane identifier.
     * @param {string} newColId - The committed column identifier.
     * @param {string|null} newSwimlaneId - The committed swimlane identifier.
     * @param {number} newIndex - The committed position in board order.
     */
    _dispatchMoveEvent(card, oldColId, oldSwimlaneId, newColId, newSwimlaneId, newIndex) {
        const layout = this._cards.map((c) => {
            return {
                id: c.id,
                columnId: c.columnId,
                swimlaneId: c.swimlaneId
            };
        });

        this._dispatch(webexpress.webui.Event.MOVE_EVENT, {
            cardId: card.id,
            ...(card.statusId !== undefined ? { statusId: card.statusId } : {}),
            oldColumnId: oldColId,
            oldSwimlaneId: oldSwimlaneId,
            columnId: newColId,
            swimlaneId: newSwimlaneId,
            index: newIndex,
            layout: layout
        });
    }
};

// register the class in the controller registry
webexpress.webui.Controller.registerClass("wx-webui-kanban", webexpress.webui.KanbanCtrl);
