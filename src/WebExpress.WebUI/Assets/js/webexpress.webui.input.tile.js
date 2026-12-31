/**
 * A form field for selecting one or multiple tiles as styled tile cards.
 * Stores the selected tile id(s) as a semicolon-separated string in a hidden input.
 * Triggers:
 *  - webexpress.webui.Event.CLICK_EVENT
 *  - webexpress.webui.Event.CHANGE_VALUE_EVENT
 */
webexpress.webui.InputTileCtrl = class extends webexpress.webui.Ctrl {
    /**
     * The counter behind the ids of the search fields; a field without id or name is flagged
     * by the browser's autofill, and a name would post the search text with the form.
     */
    static _nextId = 0;
    _tiles = [];
    _value = null;
    _hidden = null;
    _tileList = null;
    _multiselect = false;
    _toggleOnClick = false;
    _anchorId = null;
    _largeIcon = false;
    _searchable = false;
    _searchPlaceholder = "";
    _searchTerm = "";
    _searchInput = null;
    _columns = 0;
    _filterSource = null;
    _filterValue = null;
    _emptyText = "";
    _emptyElement = null;
    _lockedHeight = null;
    _required = false;
    _autoSelected = false;

    /**
     * Constructs the tile picker input field.
     * @param {HTMLElement} element - The root element of the picker.
     */
    constructor(element) {
        super(element);
        const id = element.getAttribute("id");
        const name = element.getAttribute("name") || element.id;

        // check for multiselect option
        this._multiselect = element.dataset.multiselect === "true";

        // a plain click toggles a tile in a multiple selection instead of replacing it
        this._toggleOnClick = element.dataset.toggleOnClick === "true";

        // check for large icon option
        this._largeIcon = element.dataset.largeIcon === "true";

        // search, grid and filter options
        this._searchable = element.dataset.searchable === "true";
        this._searchPlaceholder = element.dataset.searchPlaceholder || "";
        this._columns = parseInt(element.dataset.columns, 10) || 0;
        this._filterSource = element.dataset.filterSource || null;
        this._emptyText = element.dataset.emptyText || "";

        this._hidden = this._createHiddenInput();
        if (id) {
            this._hidden.setAttribute("id", id);
        }
        if (name) {
            this._hidden.setAttribute("name", name);
        }
        // a hidden input is barred from native constraint validation, so a required
        // picker declares itself to the form controller instead
        this._required = element.dataset.required === "true";
        if (this._required) {
            this._hidden.dataset.wxRequired = "true";
        }

        // load tile data
        this._tiles = this._parseTiles(element.querySelectorAll(".wx-tile-card"));

        // initialize value (single: string; multi: array)
        const value = element.dataset.value || null;
        // element layout vorbereiten (tileList & hidden input setzen)
        this._tileList = document.createElement("div");
        this._tileList.className = "wx-tile-picker-tiles";
        // the cards are the options of one field: a list box named by the field label
        this._tileList.setAttribute("role", "listbox");
        if (this._multiselect) {
            this._tileList.setAttribute("aria-multiselectable", "true");
        }
        if (this._required) {
            this._tileList.setAttribute("aria-required", "true");
        }
        this._adoptFieldLabel(this._tileList, id, element);
        if (!this._tileList.hasAttribute("aria-labelledby") && !this._tileList.hasAttribute("aria-label")) {
            this._tileList.setAttribute("aria-label", this._searchPlaceholder || this._i18n("webexpress.webui:tile.picker", "Tiles"));
        }
        element.replaceChildren();
        element.removeAttribute("id");
        element.removeAttribute("name");
        element.removeAttribute("data-value");

        if (this._searchable) {
            element.appendChild(this._createSearchBox());
        }

        element.appendChild(this._tileList);

        this._emptyElement = document.createElement("div");
        this._emptyElement.className = "wx-tile-picker-empty";
        this._emptyElement.textContent = this._emptyText;
        this._emptyElement.style.display = "none";
        element.appendChild(this._emptyElement);

        if (name || id) {
            element.appendChild(this._hidden);
        }
        element.classList.add("wx-tile-picker");

        if (this._largeIcon) {
            element.classList.add("wx-tile-picker-largeicon");
        } else {
            element.classList.remove("wx-tile-picker-largeicon");
        }

        if (this._multiselect) {
            this._value = [];
            if (value) {
                this.value = value;
            }
        } else {
            this._value = null;
            if (value) {
                this.value = value;
            }
        }

        this._attachFilterSource();
        this._selectSoleChoice();
        this.render();
    }

    /**
     * Returns whether multi-selection mode is enabled.
     * @returns {boolean} True if multi-selection is enabled.
     */
    get multiselect() {
        return this._multiselect;
    }

    /**
     * Sets the multi-selection mode.
     * Converts value if mode changes.
     * @param {boolean} val - Enable or disable multi-selection.
     */
    set multiselect(val) {
        const next = !!val;
        if (next !== this._multiselect) {
            this._multiselect = next;
            // re-initialize value based on mode
            this._value = next ? [] : null;
            this.render();
        }
    }

    /**
     * Returns whether a plain click toggles a tile in a multiple selection.
     * @returns {boolean} True if a plain click toggles.
     */
    get toggleOnClick() {
        return this._toggleOnClick;
    }

    /**
     * Sets whether a plain click toggles a tile in a multiple selection. Without it a
     * plain click selects the clicked tile alone and Ctrl+click toggles.
     * @param {boolean} val - Enable or disable toggling on a plain click.
     */
    set toggleOnClick(val) {
        this._toggleOnClick = !!val;
    }

    /**
     * Indicates whether large‑icon mode is enabled.
     * @returns {boolean} True if large icons are used.
     */
    get largeIcon() {
        return this._largeIcon;
    }

    /**
     * Enables or disables the large‑icon option.
     * @param {boolean} val - True for large icons, false for the standard size.
     */
    set largeIcon(val) {
        const next = !!val;
        if (next !== this._largeIcon) {
            this._largeIcon = next;

            if (this._tileList && this._tileList.parentElement) {
                if (this._largeIcon) {
                    this._tileList.parentElement.classList.add("wx-tile-picker-largeicon");
                } else {
                    this._tileList.parentElement.classList.remove("wx-tile-picker-largeicon");
                }
            }

            this.render();
        }
    }

    /**
     * Creates a hidden input field for storing the value.
     * @returns {HTMLInputElement} The hidden input element.
     */
    _createHiddenInput() {
        const input = document.createElement("input");
        input.setAttribute("type", "hidden");
        return input;
    }

    /**
     * Creates the search box shown above the tiles.
     * @returns {HTMLElement} The search box wrapper.
     */
    _createSearchBox() {
        const wrapper = document.createElement("div");
        wrapper.className = "wx-tile-picker-search";

        const icon = document.createElement("i");
        icon.className = this._iconClass("search");
        wrapper.appendChild(icon);

        this._searchInput = document.createElement("input");
        this._searchInput.type = "search";
        this._searchInput.id = "wx-tile-search-" + (++webexpress.webui.InputTileCtrl._nextId);
        this._searchInput.className = "form-control";
        this._searchInput.autocomplete = "off";
        this._searchInput.placeholder = this._searchPlaceholder;
        this._searchInput.setAttribute("aria-label", this._searchPlaceholder);
        this._searchInput.addEventListener("input", () => {
            const term = this._searchInput.value.trim().toLowerCase();
            this._lockHeight(term);
            this._searchTerm = term;
            this.render();
        });

        // a search box inside a form must not submit it when enter is pressed
        this._searchInput.addEventListener("keydown", (e) => {
            if (e.key === "Enter") {
                e.preventDefault();
            }
        });

        wrapper.appendChild(this._searchInput);

        return wrapper;
    }

    /**
     * Keeps the height the picker has with every tile shown while a search term narrows the
     * tiles, so the surrounding dialog does not shrink when fewer or no tiles match. The
     * height is measured when a search starts and released when the term is cleared.
     * @param {string} term - The search term about to be applied.
     */
    _lockHeight(term) {
        if (term && this._lockedHeight === null) {
            const height = this._element.getBoundingClientRect().height;
            if (height > 0) {
                this._lockedHeight = height;
                this._element.style.minHeight = height + "px";
            }
        } else if (!term && this._lockedHeight !== null) {
            this._lockedHeight = null;
            this._element.style.minHeight = "";
        }
    }

    /**
     * Returns copies of the supplied nodes, so a tile can be drawn on every render without
     * moving its authored content out of the parsed template.
     * @param {Node[]|null} nodes - The nodes of a tile part.
     * @returns {Node[]} The copies.
     */
    _cloneNodes(nodes) {
        return (nodes || []).map(node => node.cloneNode(true));
    }

    /**
     * Parses tile data from DOM nodes with the .wx-tile-card class.
     * @param {NodeList} tileNodes - Collection of tile DOM nodes.
     * @returns {Array<Object>} Array of normalized tile objects.
     */
    _parseTiles(tileNodes) {
        const tiles = [];
        tileNodes.forEach(div => {
            const id = div.dataset.id || div.id || "";
            let label = div.dataset.label || "";
            if (!label && div.querySelector(".card-title")) {
                label = div.querySelector(".card-title").textContent.trim();
            }

            // the footer is authored as a child of the card, but is rendered after
            // the body, so it is taken out of the nodes that become the body
            const source = div.cloneNode(true);
            const footerElement = source.querySelector(".wx-tile-card-footer");
            const footer = footerElement ? Array.from(footerElement.childNodes) : null;
            if (footerElement) {
                footerElement.remove();
            }

            tiles.push({
                id,
                label: label || id,
                badge: div.dataset.badge || null,
                badgeColorCss: div.dataset.badgeColorCss || null,
                badgeColorStyle: div.dataset.badgeColorStyle || null,
                chip: div.dataset.chip || null,
                content: Array.from(source.childNodes),
                footer: footer,
                class: div.dataset.class || "",
                icon: div.dataset.icon || null,
                image: div.dataset.image || null,
                colorCss: div.dataset.colorCss || div.dataset.color || null,
                colorStyle: div.dataset.colorStyle || null,
                filterValue: div.dataset.filterValue || null,
                alwaysVisible: div.dataset.alwaysVisible === "true",

                // values the tile projects into the surrounding form when selected
                bindings: Object.fromEntries(Object.entries(div.dataset)
                    .filter(([k]) => k.startsWith("wxBind"))
                    .map(([k, v]) => [k.slice(6).toLowerCase(), v])
                ),

                // parse action attributes
                primaryAction: div.dataset.wxPrimaryAction || null,
                primaryTarget: div.dataset.wxPrimaryTarget || null,
                primaryUri: div.dataset.wxPrimaryUri || null,
                secondaryAction: div.dataset.wxSecondaryAction || null,
                secondaryTarget: div.dataset.wxSecondaryTarget || null,
                secondaryUri: div.dataset.wxSecondaryUri || null,

                // lowercase haystack, built once, for the search box
                search: [label, div.dataset.badge, div.dataset.chip, source.textContent]
                    .filter(Boolean)
                    .join(" ")
                    .toLowerCase()
            });
        });
        return tiles;
    }

    /**
     * Sets the tile array and re-renders the picker.
     * @param {Array<Object>} tiles - Array of tile objects.
     */
    set tiles(tiles) {
        this._tiles = tiles;
        this.render();
    }

    /**
     * Gets the current tile array.
     * @returns {Array<Object>} Current tiles.
     */
    get tiles() {
        return this._tiles;
    }

    /**
     * Gets the currently selected value(s).
     * For multi-selection returns a semicolon-separated string. Otherwise a string or "".
     * @returns {string} Current value as string.
     */
    get value() {
        if (this._multiselect) {
            return Array.isArray(this._value) ? this._value.join(";") : "";
        }
        return this._value || "";
    }

    /**
     * Sets the selected value(s).
     * Accepts a single id, an array of ids, or a semicolon-separated string.
     * Dispatches the value change event if applicable.
     * @param {string|Array} input - The value(s) to set.
     */
    set value(input) {
        if (this._multiselect) {
            let arr = [];
            if (Array.isArray(input)) {
                arr = input.map(x => String(x).trim()).filter(Boolean);
            } else if (typeof input === "string") {
                arr = input.split(";").map(x => x.trim()).filter(Boolean);
            } else if (input != null) {
                arr = [String(input).trim()];
            }
            const validIds = new Set(this._tiles.map(t => t.id));
            arr = arr.filter((id, i) => validIds.has(id) && arr.indexOf(id) === i);
            const prev = (this._value || []).join(";");
            const next = arr.join(";");
            if (prev === next) {
                return;
            }
            this._value = arr;
            if (this._hidden) {
                this._hidden.value = arr.join(";");
            }
            this.render();
            this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: arr.join(";") });
        } else {
            const id = typeof input === "string" ? input : (input && input.id) || "";
            if (id === this._value) {
                return;
            }
            const exist = this._tiles.find(t => t.id === id);
            if (exist) {
                this._value = id;
                this._autoSelected = false;
                if (this._hidden) {
                    this._hidden.value = id;
                }
                this._applyBindings(exist);
                this.render();
                this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: id });
            }
        }
    }

    /**
     * Returns the form the picker lives in, or the document when it stands alone.
     * @returns {HTMLElement|Document} The scope bound targets are looked up in.
     */
    _scope() {
        return this._element.closest("form") || document;
    }

    /**
     * Looks up a form control by name. A binding key arrives through the dataset api,
     * which lower-cases it, so the exact match is followed by a case-insensitive scan
     * rather than requiring the author to spell the target name in lower case.
     * @param {HTMLElement|Document} scope - The scope to look in.
     * @param {string} name - The name of the control.
     * @returns {HTMLElement|null} The control, or null when none carries the name.
     */
    _findNamedControl(scope, name) {
        const exact = scope.querySelector(`[name="${name}"]`);
        if (exact) {
            return exact;
        }

        const lower = name.toLowerCase();
        return Array.from(scope.querySelectorAll("[name]"))
            .find(el => el.getAttribute("name").toLowerCase() === lower) || null;
    }

    /**
     * Projects the values a tile carries into the surrounding form: a form control of
     * the bound name receives the value, an element carrying data-wx-bind-text of that
     * name receives it as its text, and an element carrying data-wx-bind-visible of
     * that name is shown only while the value is present. Clearing the selection
     * (tile === null) resets all three.
     * @param {Object|null} tile - The selected tile, or null when nothing is selected.
     */
    _applyBindings(tile) {
        const names = new Set();
        for (const t of this._tiles) {
            Object.keys(t.bindings || {}).forEach(k => names.add(k));
        }
        if (!names.size) {
            return;
        }

        const scope = this._scope();

        for (const name of names) {
            const value = (tile && tile.bindings && tile.bindings[name]) || "";

            scope.querySelectorAll(`[data-wx-bind-text="${name}"]`).forEach(el => {
                el.textContent = value;
            });

            scope.querySelectorAll(`[data-wx-bind-visible="${name}"]`).forEach(el => {
                el.style.display = value ? "" : "none";
            });
        }

        // the targets are written twice: a control that narrows its own options to the
        // value of another one (a priority to its class) rejects a value that is not
        // offered yet, and only the first pass puts that other value in place
        this._writeBindingTargets(scope, names, tile);
        this._writeBindingTargets(scope, names, tile);
    }

    /**
     * Writes the bound values into the form controls that carry the bound names.
     * @param {HTMLElement|Document} scope - The scope the targets are looked up in.
     * @param {Set<string>} names - The bound names.
     * @param {Object|null} tile - The selected tile, or null when nothing is selected.
     */
    _writeBindingTargets(scope, names, tile) {
        for (const name of names) {
            const value = (tile && tile.bindings && tile.bindings[name]) || "";
            const input = this._findNamedControl(scope, name);

            if (!input) {
                continue;
            }

            // a control is registered against its root element, not against the hidden
            // input it submits through, so the lookup walks up from the input
            const ctrl = webexpress.webui.Controller.getClosestInstance(input);

            if (ctrl && typeof ctrl.value !== "undefined") {
                ctrl.value = value;
            } else if (input.value !== value) {
                input.value = value;
                input.dispatchEvent(new CustomEvent("change", { bubbles: true }));
            }
        }
    }

    /**
     * Binds the picker to the input its visible tiles are filtered by. The bound input
     * is usually written programmatically by another control, which does not raise a
     * native change event, so the bubbling value change event is listened for as well.
     */
    _attachFilterSource() {
        if (!this._filterSource) {
            return;
        }

        const scope = this._scope();
        const read = () => {
            const source = this._findNamedControl(scope, this._filterSource);
            const ctrl = source ? webexpress.webui.Controller.getClosestInstance(source) : null;
            const next = source
                ? ((ctrl && typeof ctrl.value !== "undefined") ? ctrl.value : source.value) || null
                : null;

            if (next === this._filterValue) {
                return;
            }

            this._filterValue = next;
            this._dropSelectionOutsideFilter();
            this._selectSoleChoice();
            this.render();
        };

        scope.addEventListener("change", read);
        scope.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, read);

        read();
    }

    /**
     * Clears the selection when the tile it points at is no longer visible, so a
     * choice made before the filter changed cannot be submitted unseen.
     */
    _dropSelectionOutsideFilter() {
        if (this._multiselect) {
            const kept = (this._value || []).filter(id => {
                const tile = this._tiles.find(t => t.id === id);
                return tile && this._matchesFilter(tile);
            });
            if (kept.length !== (this._value || []).length) {
                this._value = kept;
                if (this._hidden) {
                    this._hidden.value = kept.join(";");
                }
                this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: kept.join(";") });
            }
            return;
        }

        const selected = this._tiles.find(t => t.id === this._value);
        if (this._value && (!selected || !this._matchesFilter(selected))) {
            this._value = null;
            if (this._hidden) {
                this._hidden.value = "";
            }
            this._applyBindings(null);
            this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: "" });
        }
    }

    /**
     * Answers a required single choice that has only one answer left. A picker that
     * demands a selection and offers a single tile after the bound filter has done its
     * work is not asking a question, so the tile is selected instead of waiting for a
     * click that can only land on it. The selection is remembered as automatic and is
     * taken back the moment the filter reopens the choice, so a decision the user never
     * made is not carried into a step where there is something to decide. A choice the
     * user made stays, whatever the filter does around it - and so does a picker that
     * is not required, because "nothing" is a legitimate answer there. The search box
     * does not take part: a term narrowing the list to one card is the user looking,
     * not the form deciding.
     */
    _selectSoleChoice() {
        if (this._multiselect || !this._required) {
            return;
        }

        const offered = this._tiles.filter(t => this._matchesFilter(t));

        if (offered.length === 1 && !this._value) {
            const sole = offered[0];
            this._value = sole.id;
            this._autoSelected = true;
            if (this._hidden) {
                this._hidden.value = sole.id;
            }
            this._applyBindings(sole);
            this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: sole.id });
            return;
        }

        if (offered.length > 1 && this._autoSelected) {
            this._autoSelected = false;
            this._value = null;
            if (this._hidden) {
                this._hidden.value = "";
            }
            this._applyBindings(null);
            this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: "" });
        }
    }

    /**
     * Checks a tile against the bound filter. A tile without a filter value is
     * always shown, so an entry that applies everywhere needs no marking, and a
     * tile marked as always visible passes unconditionally.
     * @param {Object} tile - The tile to check.
     * @returns {boolean} True when the tile passes the filter.
     */
    _matchesFilter(tile) {
        if (tile.alwaysVisible || !this._filterSource || !this._filterValue) {
            return true;
        }
        return !tile.filterValue || tile.filterValue === this._filterValue;
    }

    /**
     * Checks a tile against the current search term. A tile marked as always visible
     * is not something the user searches for and stays regardless of the term.
     * @param {Object} tile - The tile to check.
     * @returns {boolean} True when the tile matches.
     */
    _matchesSearch(tile) {
        return tile.alwaysVisible || !this._searchTerm || (tile.search || "").includes(this._searchTerm);
    }

    /**
     * Constructs a tile card element with selection highlighting and event listeners.
     * The card is laid out as kicker, title, body and footer, so the kind a card
     * belongs to reads before its name and its metadata after its description.
     * @param {Object} tile - The tile data.
     * @returns {HTMLDivElement} The complete tile card element.
     */
    _createTileCard(tile) {
        const card = document.createElement("div");
        card.className = "wx-tile-card";
        if (tile.id) {
            card.dataset.tileId = tile.id;
        }
        if (tile.class) {
            card.classList.add(...tile.class.split(/\s+/).filter(Boolean));
        }
        if (tile.colorCss) {
            card.classList.add(...tile.colorCss.split(/\s+/).filter(Boolean));
        }
        if (tile.colorStyle) {
            card.style.cssText = tile.colorStyle;
        }
        card.setAttribute("role", "option");
        card.tabIndex = 0;

        // apply action attributes
        if (tile.primaryAction) card.dataset.wxPrimaryAction = tile.primaryAction;
        if (tile.primaryTarget) card.dataset.wxPrimaryTarget = tile.primaryTarget;
        if (tile.primaryUri) card.dataset.wxPrimaryUri = tile.primaryUri;
        if (tile.secondaryAction) card.dataset.wxSecondaryAction = tile.secondaryAction;
        if (tile.secondaryTarget) card.dataset.wxSecondaryTarget = tile.secondaryTarget;
        if (tile.secondaryUri) card.dataset.wxSecondaryUri = tile.secondaryUri;

        // remove all possible bg-* classes before (re-)applying selection
        const removeBackgroundClasses = () => {
            for (const cls of Array.from(card.classList)) {
                if (/^bg-/.test(cls)) {
                    card.classList.remove(cls);
                }
            }
        };

        // check if tile is selected (multi or single mode)
        let isSelected = false;
        if (this._multiselect) {
            isSelected = (Array.isArray(this._value) && this._value.includes(tile.id));
        } else {
            isSelected = this._value === tile.id;
        }
        if (isSelected) {
            removeBackgroundClasses();
            card.classList.add("wx-tile-card-selected");
        } else {
            removeBackgroundClasses();
            if (tile.colorCss) {
                card.classList.add(...tile.colorCss.split(/\s+/).filter(Boolean));
            }
            card.classList.remove("wx-tile-card-selected");
        }
        card.setAttribute("aria-selected", isSelected ? "true" : "false");

        // the selection is marked by a check badge as well as by the frame, so it
        // reads without relying on colour alone
        if (isSelected) {
            const check = document.createElement("span");
            check.className = "wx-tile-card-check";
            check.setAttribute("aria-hidden", "true");
            const checkIcon = document.createElement("i");
            checkIcon.className = this._iconClass("check");
            check.appendChild(checkIcon);
            card.appendChild(check);
        }

        // add the kicker row carrying the kind of the card and its qualifier
        if (tile.badge || tile.chip) {
            const kicker = document.createElement("div");
            kicker.className = "wx-tile-card-kicker";

            if (tile.badge) {
                const badge = document.createElement("span");
                badge.className = "wx-tile-card-badge";

                const dot = document.createElement("span");
                dot.className = "wx-tile-card-badge-dot";
                if (tile.badgeColorCss) {
                    dot.classList.add(...tile.badgeColorCss.split(/\s+/).filter(Boolean));
                }
                if (tile.badgeColorStyle) {
                    dot.style.cssText = tile.badgeColorStyle;
                }
                badge.appendChild(dot);
                badge.append(document.createTextNode(tile.badge));
                kicker.appendChild(badge);
            }

            if (tile.chip) {
                const chip = document.createElement("span");
                chip.className = "wx-tile-card-chip";
                chip.textContent = tile.chip;
                kicker.appendChild(chip);
            }

            card.appendChild(kicker);
        }

        // add card header with optional icon/image and label
        if (tile.label || tile.icon || tile.image) {
            // a card with a picture but no words has nothing to head: a heading with no text is
            // an empty entry in the outline, so the picture goes into a plain title row
            const header = document.createElement(tile.label ? "h5" : "div");
            header.className = "card-title";
            if (tile.icon) {
                const icon = document.createElement("i");
                icon.className = tile.icon;

                if (this._largeIcon) {
                    icon.classList.add("wx-tile-icon-large");
                }

                header.appendChild(icon);
                header.append(document.createTextNode(" "));
            }
            if (tile.image) {
                const img = document.createElement("img");
                img.className = "wx-icon";

                if (this._largeIcon) {
                    img.classList.add("wx-tile-icon-large");
                }

                img.src = tile.image;
                img.alt = "";
                header.appendChild(img);
                header.append(document.createTextNode(" "));
            }
            header.append(document.createTextNode(tile.label ?? ""));
            card.appendChild(header);
        }
        // add card body (the content nodes of the tile)
        const body = document.createElement("div");
        body.className = "card-body";
        body.append(...this._cloneNodes(tile.content));
        card.appendChild(body);

        // add the metadata footer
        if (tile.footer && tile.footer.length) {
            const footer = document.createElement("div");
            footer.className = "wx-tile-card-footer";
            footer.append(...this._cloneNodes(tile.footer));
            card.appendChild(footer);
        }

        // handle click and keyboard selection (support for Ctrl and Shift)
        card.addEventListener("click", (e) => {
            if (this._multiselect) {
                let arr = Array.isArray(this._value) ? this._value.slice() : [];
                const range = e.shiftKey && arr.length > 0;
                if (e.ctrlKey || e.metaKey || (this._toggleOnClick && !range)) {
                    // toggle current tile
                    const pos = arr.indexOf(tile.id);
                    if (pos === -1) {
                        arr.push(tile.id);
                    } else {
                        arr.splice(pos, 1);
                    }
                    this._anchorId = tile.id;
                } else if (range) {
                    arr = Array.from(new Set([...arr, ...this._rangeTo(tile)]));
                } else {
                    // select only this tile
                    arr = [tile.id];
                    this._anchorId = tile.id;
                }
                this.value = arr;
                this._dispatch(webexpress.webui.Event.CLICK_EVENT, { item: tile, selected: arr.includes(tile.id) });
            } else {
                // a click on the tile the picker chose by itself turns it into the user's
                // own choice, which the filter no longer takes back
                this._autoSelected = false;
                if (this._value !== tile.id) {
                    this.value = tile.id;
                    this._dispatch(webexpress.webui.Event.CLICK_EVENT, { item: tile });
                }
            }
        });
        card.addEventListener("keyup", e => {
            if (e.key === " " || e.key === "Enter") {
                if (this._multiselect) {
                    let arr = Array.isArray(this._value) ? this._value.slice() : [];
                    const pos = arr.indexOf(tile.id);
                    if (pos === -1) {
                        arr.push(tile.id);
                    } else {
                        arr.splice(pos, 1);
                    }
                    this._anchorId = tile.id;
                    this.value = arr;
                    this._dispatch(webexpress.webui.Event.CLICK_EVENT, { item: tile, selected: arr.includes(tile.id) });
                } else {
                    this._autoSelected = false;
                    if (this._value !== tile.id) {
                        this.value = tile.id;
                        this._dispatch(webexpress.webui.Event.CLICK_EVENT, { item: tile });
                    }
                }
            }
        });

        return card;
    }

    /**
     * Returns the ids of the tiles from the anchor up to the given tile. The anchor is kept
     * as an id rather than a position, so it survives the tiles being replaced or reloaded,
     * and it stays where it is, so successive Shift+clicks extend from the same tile as in
     * a file list. Only the tiles on screen count: a range never takes in a tile that a
     * search or a filter hides, since the user cannot see that it was selected.
     * @param {Object} tile - The tile clicked with Shift.
     * @returns {string[]} The ids of the shown tiles in the range.
     */
    _rangeTo(tile) {
        const to = this._tiles.indexOf(tile);
        let from = this._tiles.findIndex(t => t.id === this._anchorId);
        if (from === -1) {
            from = to;
            this._anchorId = tile.id;
        }
        return this._tiles
            .slice(Math.min(from, to), Math.max(from, to) + 1)
            .filter(t => this._matchesFilter(t) && this._matchesSearch(t))
            .map(t => t.id);
    }

    /**
     * Renders the tiles into the picker list container.
     * Rebuilds and replaces all child nodes.
     */
    render() {
        // choosing a tile replaces the card that was chosen, and the focus with it
        const focused = this._tileList.contains(document.activeElement)
            ? document.activeElement.closest(".wx-tile-card") : null;
        const position = focused ? Array.from(focused.parentElement.children).indexOf(focused) : -1;
        const focusedId = focused?.dataset.tileId;

        while (this._tileList.firstChild) {
            this._tileList.removeChild(this._tileList.firstChild);
        }
        const container = document.createElement("div");
        container.className = "wx-tile-container";

        if (this._columns > 0) {
            container.classList.add("wx-tile-container-grid");
            container.style.setProperty("--wx-tile-columns", this._columns);
        }

        let visible = 0;
        this._tiles.forEach((tile) => {
            if (!this._matchesFilter(tile) || !this._matchesSearch(tile)) {
                return;
            }
            container.appendChild(this._createTileCard(tile));
            visible++;
        });
        this._tileList.appendChild(container);

        if (focused) {
            const cards = Array.from(container.children);
            (cards.find((card) => card.dataset.tileId === focusedId) ?? cards[position])?.focus({ preventScroll: true });
        }

        if (this._emptyElement) {
            this._emptyElement.style.display = (visible === 0 && this._emptyText) ? "" : "none";
        }
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-webui-input-tile", webexpress.webui.InputTileCtrl);
