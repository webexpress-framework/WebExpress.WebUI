/**
 * A form input that edits a sequence of blocks graphically: steps with fields, containers with
 * branches (a condition with "then", "else if", "else"; a loop with its body) and conditions
 * assembled from rules. It is meant for users who should not have to learn a notation; the
 * consumer translates the tree into whatever it stores.
 *
 * The host (ControlFormItemInputBlocks) carries the types (data-types), the operands and
 * operators of conditions (data-operands, data-operators), the values a text field may insert
 * (data-insertions) and the tree (data-value). The tree model is webexpress.webui.BlocksModel.
 *
 * A block is drawn as a card: drag handle, icon, label and a summary that reads the block as a
 * sentence; a click opens it to its fields. Containers draw their branches as lanes below the
 * head. Every lane ends with a button that opens the palette, a searchable list of the types
 * by category; the buttons of a block move it, copy it, insert behind it and remove it. Blocks
 * are dragged through the framework's drag-and-drop protocol (webexpress.webui.DragDrop): onto
 * another block above or below it, or into a lane.
 *
 * The tree is submitted as JSON through one hidden input; the inputs inside carry no names, so
 * a form reads only that one. A form that loads its fields writes the value through the value
 * setter, which accepts the JSON text or the parsed list.
 *
 * The following events are triggered:
 * - webexpress.webui.Event.CHANGE_VALUE_EVENT
 */
webexpress.webui.InputBlocksCtrl = class extends webexpress.webui.Ctrl {
    /**
     * The kind the blocks carry in the drag-and-drop protocol.
     */
    static DRAG_KIND = "wx-block";

    /**
     * The kind of the lanes, which take blocks into themselves.
     */
    static LANE_KIND = "wx-block-lane";

    /**
     * Creates the block editor.
     * @param {HTMLElement} element - The host element rendered by ControlFormItemInputBlocks.
     */
    constructor(element) {
        super(element);

        const id = element.getAttribute("id");
        const name = element.getAttribute("name");
        const read = (raw, fallback) => {
            try {
                return raw ? JSON.parse(raw) : fallback;
            } catch (error) {
                return fallback;
            }
        };

        this._types = new Map(read(element.dataset.types, []).map((t) => [t.key, t]));
        this._operands = read(element.dataset.operands, []);
        this._operators = read(element.dataset.operators, []);
        this._insertions = read(element.dataset.insertions, []);
        this._accepted = read(element.dataset.accepts, []);
        this._placeholder = element.getAttribute("placeholder")
            || this._i18n("webexpress.webui:blocks.empty", "No steps yet.");
        this._disabled = element.classList.contains("disabled") || element.hasAttribute("disabled");
        this._tree = webexpress.webui.BlocksModel.parse(element.dataset.value || null);
        this._open = new Set();
        this._palette = null;
        this._context = {
            operands: new Map(this._operands.map((o) => [o.value, o])),
            operators: new Map(this._operators.map((o) => [o.value, o])),
            and: this._i18n("webexpress.webui:blocks.condition.and", "and"),
            or: this._i18n("webexpress.webui:blocks.condition.or", "or"),
            always: this._i18n("webexpress.webui:blocks.condition.always", "always"),
            yes: this._i18n("webexpress.webui:blocks.yes", "yes"),
            no: this._i18n("webexpress.webui:blocks.no", "no")
        };

        this._hidden = document.createElement("input");
        this._hidden.type = "hidden";
        this._hidden.name = name || "";
        if (id) {
            this._hidden.id = id;
        }

        this._canvas = document.createElement("div");
        this._canvas.className = "wx-blocks-canvas";
        this._canvas.setAttribute("role", "group");
        this._adoptFieldLabel(this._canvas, id, element);

        element.removeAttribute("id");
        element.removeAttribute("name");
        element.removeAttribute("placeholder");
        element.innerHTML = "";
        element.classList.add("wx-blocks");
        // a structure editor, not a value: its inner inputs are not tinted as changed fields
        element.setAttribute("data-wx-changed", "off");
        element.appendChild(this._hidden);
        element.appendChild(this._canvas);

        // a block must not be dropped into its own branches; the protocol asks before it marks
        this._onCheck = (e) => {
            const drag = (e.detail?.sources || [])[0];
            const target = e.detail?.target?.element;
            if (!drag || !target) {
                return;
            }
            const source = this._canvas.querySelector(`[data-wx-drag="${drag.id}"]`);
            if (!source || (source !== target && source.contains(target)) || !this._takes(e.detail.target.id, drag.id)) {
                e.preventDefault();
            }
        };
        this._onDrop = (e) => {
            e.stopPropagation();
            this._drop(e.detail);
        };
        element.addEventListener(webexpress.webui.Event.DROP_CHECK_EVENT, this._onCheck);
        element.addEventListener(webexpress.webui.Event.DROP_EVENT, this._onDrop);

        this._render();
        this._updateHidden();
    }

    /**
     * Gets the tree as the consumer reads it.
     * @returns {Array<object>} The tree.
     */
    get value() {
        return webexpress.webui.BlocksModel.toJson(this._tree);
    }

    /**
     * Replaces the tree, as a form does that loads its record.
     * @param {string|Array|null} value - The JSON text or the parsed list.
     */
    set value(value) {
        const tree = webexpress.webui.BlocksModel.parse(value);

        // writing back what the editor reports is no change; a form that loads its record
        // would otherwise mark the field as edited
        if (JSON.stringify(webexpress.webui.BlocksModel.toJson(tree)) === JSON.stringify(this.value)) {
            return;
        }

        this._tree = tree;
        this._open.clear();
        this._palette = null;
        this._render();
        this._changed();
    }

    /**
     * Gets the number of blocks, inner ones included.
     * @returns {number} The number of blocks.
     */
    get blockCount() {
        return webexpress.webui.BlocksModel.count(this._tree);
    }

    /**
     * Adds a block of a type at the end of the top lane, or of the lane a list names.
     * @param {string} typeKey - The key of the type.
     * @param {Array<object>} [list] - The lane; the top lane when left out.
     * @param {number} [index] - The place in the lane; its end when left out.
     * @returns {object|null} The new block, or null for a type that is unknown or that the lane
     * does not take.
     */
    add(typeKey, list = this._tree, index = list.length) {
        const type = this._types.get(typeKey);
        if (!type || this._disabled || !this._accepts(list, typeKey)) {
            return null;
        }

        const block = webexpress.webui.BlocksModel.create(type);
        list.splice(Math.max(0, Math.min(index, list.length)), 0, block);
        this._open.add(block._id);
        this._palette = null;
        this._render();
        this._changed();
        return block;
    }

    /**
     * Writes the tree into the hidden input.
     */
    _updateHidden() {
        this._hidden.value = this._tree.length > 0 ? JSON.stringify(this.value) : "";
    }

    /**
     * Adopts a change of the tree: the submitted value and the announcement.
     */
    _changed() {
        this._updateHidden();
        this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: this.value });
    }

    /**
     * Adopts a change that keeps the structure, such as a typed value: the block's summary and
     * mark are refreshed in place, so the input keeps its focus.
     * @param {object} block - The block whose value changed.
     */
    _edited(block) {
        const card = this._canvas.querySelector(`[data-wx-block="${block._id}"]`);
        if (card) {
            this._refreshHead(card, block);
        }
        this._changed();
    }

    /**
     * Applies a drop of the protocol: above or below a block, or into a lane.
     * @param {object} detail - { sources, target }.
     */
    _drop(detail) {
        const source = (detail?.sources || [])[0];
        const target = detail?.target;
        if (!source || !target || this._disabled || !this._takes(target.id, source.id)) {
            return;
        }

        let moved = false;
        if (String(target.id).startsWith("lane:")) {
            const list = this._laneOf(target.id);
            moved = list ? webexpress.webui.BlocksModel.move(this._tree, source.id, list, list.length) : false;
        } else {
            const found = webexpress.webui.BlocksModel.locate(this._tree, target.id);
            if (found && found.block._id !== source.id) {
                const index = target.position === "below" ? found.index + 1 : found.index;
                moved = webexpress.webui.BlocksModel.move(this._tree, source.id, found.list, index);
            }
        }

        if (moved) {
            this._render();
            this._changed();
        }
    }

    /**
     * Resolves the lane an id of the protocol names: "lane:root" or "lane:<block>:<branch>".
     * @param {string} id - The id.
     * @returns {Array<object>|null} The lane.
     */
    _laneOf(id) {
        const parts = String(id).split(":");
        if (parts[1] === "root") {
            return this._tree;
        }

        const found = webexpress.webui.BlocksModel.locate(this._tree, parts[1]);
        const branch = found ? found.block.branches[Number(parts[2])] : null;
        return branch ? branch.blocks : null;
    }

    /**
     * Tells whether a lane takes blocks of a type. A lane that names no types takes every one.
     * @param {Array<object>} list - The lane.
     * @param {string} typeKey - The key of the type.
     * @returns {boolean} True when the type may stand there.
     */
    _accepts(list, typeKey) {
        let accepted = this._accepted;

        if (list !== this._tree) {
            const owner = webexpress.webui.BlocksModel.owner(this._tree, list);
            const type = owner ? this._types.get(owner.block.type) : null;
            accepted = (type?.branches || []).find((b) => b.key === owner.branch.key)?.accepts;
        }

        return !Array.isArray(accepted) || accepted.length === 0 || accepted.includes(typeKey);
    }

    /**
     * Tells whether a dragged block may be dropped on a target. Within its own lane a block is
     * always moved, also one that would not be taken anew.
     * @param {string} targetId - The id of the target, a block or a lane.
     * @param {string} blockId - The id of the dragged block.
     * @returns {boolean} True when the target's lane takes the block.
     */
    _takes(targetId, blockId) {
        const dragged = webexpress.webui.BlocksModel.locate(this._tree, blockId);
        const list = String(targetId).startsWith("lane:")
            ? this._laneOf(targetId)
            : webexpress.webui.BlocksModel.locate(this._tree, targetId)?.list;

        return !dragged || !list || dragged.list === list || this._accepts(list, dragged.block.type);
    }

    /**
     * Draws the whole editor anew. A structural change redraws; a typed value does not.
     */
    _render() {
        this._canvas.innerHTML = "";
        this._canvas.appendChild(this._renderLane(this._tree, "lane:root", true));
    }

    /**
     * Draws a lane: its blocks, the hint of an empty top lane, the button that adds a block and
     * the palette when it was opened here.
     * @param {Array<object>} list - The blocks of the lane.
     * @param {string} laneId - The id of the lane in the protocol.
     * @param {boolean} top - Whether this is the top lane.
     * @returns {HTMLElement} The lane.
     */
    _renderLane(list, laneId, top) {
        const lane = document.createElement("div");
        lane.className = top ? "wx-blocks-lane wx-blocks-lane-top" : "wx-blocks-lane";

        const items = document.createElement("ol");
        items.className = "wx-blocks-list";
        items.setAttribute("role", "list");
        if (!this._disabled) {
            items.setAttribute("data-wx-drop", laneId);
            items.setAttribute("data-wx-drop-kind", webexpress.webui.InputBlocksCtrl.LANE_KIND);
            items.setAttribute("data-wx-drop-accept", webexpress.webui.InputBlocksCtrl.DRAG_KIND);
        }

        list.forEach((block, index) => items.appendChild(this._renderBlock(block, list, index)));
        lane.appendChild(items);

        if (list.length === 0) {
            const empty = document.createElement("div");
            empty.className = "wx-blocks-empty";
            empty.textContent = top ? this._placeholder : this._i18n("webexpress.webui:blocks.lane.empty", "No steps.");
            lane.appendChild(empty);
        }

        if (!this._disabled) {
            lane.appendChild(this._renderAdd(list, list.length, laneId));
        }

        return lane;
    }

    /**
     * Draws the button that opens the palette for a place, and the palette when it is open there.
     * @param {Array<object>} list - The lane.
     * @param {number} index - The place in the lane.
     * @param {string} placeId - The id of the place.
     * @returns {HTMLElement} The button with its palette.
     */
    _renderAdd(list, index, placeId) {
        const wrapper = document.createElement("div");
        wrapper.className = "wx-blocks-add";

        const button = this._button("wx-blocks-add-button", "wx-icon-light wx-icon-light-plus",
            this._i18n("webexpress.webui:blocks.add", "Add step"), true);
        button.addEventListener("click", (e) => {
            e.preventDefault();
            this._palette = this._palette && this._palette.place === placeId ? null : { place: placeId, list: list, index: index, filter: "" };
            this._render();
            const search = this._canvas.querySelector(".wx-blocks-palette-search");
            search?.focus?.();
        });
        wrapper.appendChild(button);

        if (this._palette && this._palette.place === placeId) {
            this._palette.list = list;
            this._palette.index = index;
            wrapper.appendChild(this._renderPalette());
        }

        return wrapper;
    }

    /**
     * Draws the palette: a search and the types by category, each with its icon, label and the
     * sentence telling what it does.
     * @returns {HTMLElement} The palette.
     */
    _renderPalette() {
        const palette = document.createElement("div");
        palette.className = "wx-blocks-palette";
        palette.setAttribute("role", "dialog");
        palette.setAttribute("aria-label", this._i18n("webexpress.webui:blocks.add", "Add step"));

        const head = document.createElement("div");
        head.className = "wx-blocks-palette-head";
        const search = document.createElement("input");
        search.type = "search";
        search.className = "form-control form-control-sm wx-blocks-palette-search";
        search.placeholder = this._i18n("webexpress.webui:blocks.search", "Search steps");
        search.value = this._palette.filter;
        const close = this._button("wx-blocks-palette-close", "wx-icon-light wx-icon-light-xmark",
            this._i18n("webexpress.webui:blocks.close", "Close"));
        close.addEventListener("click", (e) => {
            e.preventDefault();
            this._palette = null;
            this._render();
        });
        head.appendChild(search);
        head.appendChild(close);
        palette.appendChild(head);

        const body = document.createElement("div");
        body.className = "wx-blocks-palette-body";
        palette.appendChild(body);

        const fill = () => {
            body.innerHTML = "";
            const groups = this._paletteGroups(this._palette.filter, this._palette.list);
            if (groups.length === 0) {
                const none = document.createElement("div");
                none.className = "wx-blocks-palette-none";
                none.textContent = this._i18n("webexpress.webui:blocks.search.none", "No step matches.");
                body.appendChild(none);
                return;
            }
            groups.forEach(([category, types]) => {
                const group = document.createElement("div");
                group.className = "wx-blocks-palette-group";
                const title = document.createElement("div");
                title.className = "wx-blocks-palette-category";
                title.textContent = category;
                group.appendChild(title);
                types.forEach((type) => group.appendChild(this._renderPaletteItem(type)));
                body.appendChild(group);
            });
        };

        search.addEventListener("input", (e) => {
            this._palette.filter = e.target.value || "";
            fill();
        });
        search.addEventListener("keydown", (e) => {
            if (e.key === "Escape") {
                e.preventDefault();
                this._palette = null;
                this._render();
            }
        });

        fill();
        return palette;
    }

    /**
     * Groups the types the palette offers by category, filtered by what the lane takes and by a
     * search; types without a category come last, under "Other".
     * @param {string} filter - The search.
     * @param {Array<object>} [lane] - The lane the palette adds to; the top lane when left out.
     * @returns {Array<[string, Array<object>]>} The categories with their types.
     */
    _paletteGroups(filter, lane = this._tree) {
        const needle = String(filter || "").trim().toLowerCase();
        const other = this._i18n("webexpress.webui:blocks.category.other", "Other");
        const groups = new Map();

        for (const type of this._types.values()) {
            if (type.hidden || !this._accepts(lane, type.key)) {
                continue;
            }
            const text = `${type.label} ${type.description || ""} ${type.category || ""}`.toLowerCase();
            if (needle && !text.includes(needle)) {
                continue;
            }
            const category = type.category || other;
            if (!groups.has(category)) {
                groups.set(category, []);
            }
            groups.get(category).push(type);
        }

        const list = Array.from(groups.entries());
        return list.filter(([c]) => c !== other).concat(list.filter(([c]) => c === other));
    }

    /**
     * Draws an entry of the palette.
     * @param {object} type - The type.
     * @returns {HTMLElement} The entry.
     */
    _renderPaletteItem(type) {
        const item = document.createElement("button");
        item.type = "button";
        item.className = "wx-blocks-palette-item";
        item.setAttribute("data-wx-type", type.key);

        const icon = document.createElement("i");
        icon.className = this._iconClass(type.icon) || "wx-icon-light wx-icon-light-square";
        icon.setAttribute("aria-hidden", "true");
        const text = document.createElement("span");
        text.className = "wx-blocks-palette-text";
        const label = document.createElement("span");
        label.className = "wx-blocks-palette-label";
        label.textContent = type.label;
        text.appendChild(label);
        if (type.description) {
            const description = document.createElement("span");
            description.className = "wx-blocks-palette-description";
            description.textContent = type.description;
            text.appendChild(description);
        }

        item.appendChild(icon);
        item.appendChild(text);
        item.addEventListener("click", (e) => {
            e.preventDefault();
            const place = this._palette;
            if (place) {
                this.add(type.key, place.list, place.index);
            }
        });

        return item;
    }

    /**
     * Draws a block: its head, its fields while it is open, and its branches.
     * @param {object} block - The block.
     * @param {Array<object>} list - The lane it stands in.
     * @param {number} index - Its place in the lane.
     * @returns {HTMLElement} The block.
     */
    _renderBlock(block, list, index) {
        const type = this._types.get(block.type) || { key: block.type, label: block.type, fields: [], branches: [] };
        const open = this._open.has(block._id);
        const card = document.createElement("li");
        card.className = "wx-blocks-block";
        card.setAttribute("data-wx-block", block._id);
        card.setAttribute("role", "listitem");
        if ((type.branches || []).length > 0) {
            card.classList.add("wx-blocks-container");
        }
        if (open) {
            card.classList.add("wx-blocks-open");
        }
        if (!this._disabled) {
            card.setAttribute("draggable", "true");
            card.setAttribute("data-wx-drag", block._id);
            card.setAttribute("data-wx-drag-kind", webexpress.webui.InputBlocksCtrl.DRAG_KIND);
            card.setAttribute("data-wx-drop", block._id);
            card.setAttribute("data-wx-drop-kind", webexpress.webui.InputBlocksCtrl.DRAG_KIND);
            card.setAttribute("data-wx-drop-position", "edges");
            card.setAttribute("data-wx-drop-into", "false");
        }

        card.appendChild(this._renderHead(block, type, list, index));

        if (open && (type.fields || []).length > 0) {
            const fields = document.createElement("div");
            fields.className = "wx-blocks-fields";
            type.fields.forEach((field) => fields.appendChild(this._renderField(block, block.fields, field)));
            card.appendChild(fields);
        }

        block.branches.forEach((branch, i) => card.appendChild(this._renderBranch(block, type, branch, i)));

        const addable = this._disabled ? [] : webexpress.webui.BlocksModel.addable(type, block);
        if (addable.length > 0) {
            const bar = document.createElement("div");
            bar.className = "wx-blocks-branch-add";
            addable.forEach((definition) => {
                const button = this._button("wx-blocks-branch-add-button", "wx-icon-light wx-icon-light-plus",
                    definition.label || definition.key, true);
                button.addEventListener("click", (e) => {
                    e.preventDefault();
                    webexpress.webui.BlocksModel.addBranch(type, block, definition.key);
                    this._render();
                    this._changed();
                });
                bar.appendChild(button);
            });
            card.appendChild(bar);
        }

        this._refreshHead(card, block, type);
        return card;
    }

    /**
     * Draws the head of a block: handle, icon, label, summary, the mark of a missing value and
     * the buttons.
     * @param {object} block - The block.
     * @param {object} type - Its type.
     * @param {Array<object>} list - The lane it stands in.
     * @param {number} index - Its place in the lane.
     * @returns {HTMLElement} The head.
     */
    _renderHead(block, type, list, index) {
        const head = document.createElement("div");
        head.className = "wx-blocks-head";

        if (!this._disabled) {
            const handle = document.createElement("span");
            handle.className = "wx-blocks-handle wx-icon-light wx-icon-light-grip-vertical";
            handle.setAttribute("title", this._i18n("webexpress.webui:blocks.drag", "Drag to move"));
            handle.setAttribute("aria-hidden", "true");
            head.appendChild(handle);
        }

        const icon = document.createElement("i");
        icon.className = `wx-blocks-icon ${this._iconClass(type.icon) || "wx-icon-light wx-icon-light-square"}`;
        icon.setAttribute("aria-hidden", "true");
        head.appendChild(icon);

        const toggle = document.createElement("button");
        toggle.type = "button";
        toggle.className = "wx-blocks-title";
        toggle.setAttribute("aria-expanded", this._open.has(block._id) ? "true" : "false");
        const label = document.createElement("span");
        label.className = "wx-blocks-label";
        label.textContent = type.label;
        const summary = document.createElement("span");
        summary.className = "wx-blocks-summary";
        toggle.appendChild(label);
        toggle.appendChild(summary);
        toggle.addEventListener("click", (e) => {
            e.preventDefault();
            if (this._open.has(block._id)) {
                this._open.delete(block._id);
            } else {
                this._open.add(block._id);
            }
            this._render();
        });
        head.appendChild(toggle);

        const mark = document.createElement("span");
        mark.className = "wx-blocks-missing wx-icon-light wx-icon-light-triangle-exclamation";
        head.appendChild(mark);

        if (!this._disabled) {
            const actions = document.createElement("span");
            actions.className = "wx-blocks-actions";
            const act = (cls, icon, key, fallback, disabled, run) => {
                const button = this._button(cls, icon, this._i18n(key, fallback));
                button.disabled = !!disabled;
                button.addEventListener("click", (e) => {
                    e.preventDefault();
                    e.stopPropagation();
                    run();
                });
                actions.appendChild(button);
            };

            act("wx-blocks-up", "wx-icon-light wx-icon-light-arrow-up", "webexpress.webui:blocks.move.up", "Move up", index === 0, () => {
                if (webexpress.webui.BlocksModel.shift(this._tree, block._id, -1)) {
                    this._render();
                    this._changed();
                }
            });
            act("wx-blocks-down", "wx-icon-light wx-icon-light-arrow-down", "webexpress.webui:blocks.move.down", "Move down", index === list.length - 1, () => {
                if (webexpress.webui.BlocksModel.shift(this._tree, block._id, 1)) {
                    this._render();
                    this._changed();
                }
            });
            act("wx-blocks-insert", "wx-icon-light wx-icon-light-plus", "webexpress.webui:blocks.insert", "Insert step below", false, () => {
                const place = `after:${block._id}`;
                this._palette = this._palette && this._palette.place === place ? null : { place: place, list: list, index: index + 1, filter: "" };
                this._render();
            });
            act("wx-blocks-duplicate", "wx-icon-light wx-icon-light-copy", "webexpress.webui:blocks.duplicate", "Duplicate", false, () => {
                const copy = webexpress.webui.BlocksModel.duplicate(block);
                const found = webexpress.webui.BlocksModel.locate(this._tree, block._id);
                found.list.splice(found.index + 1, 0, copy);
                this._render();
                this._changed();
            });
            act("wx-blocks-remove", "wx-icon-light wx-icon-light-trash", "webexpress.webui:blocks.remove", "Remove", false, () => {
                webexpress.webui.BlocksModel.remove(this._tree, block._id);
                this._open.delete(block._id);
                this._render();
                this._changed();
            });
            head.appendChild(actions);
        }

        // the palette of "insert below" opens right under the head it was asked from
        if (this._palette && this._palette.place === `after:${block._id}`) {
            const wrapper = document.createElement("div");
            wrapper.className = "wx-blocks-add wx-blocks-add-after";
            this._palette.list = list;
            this._palette.index = index + 1;
            wrapper.appendChild(this._renderPalette());
            const holder = document.createElement("div");
            holder.className = "wx-blocks-head-wrap";
            holder.appendChild(head);
            holder.appendChild(wrapper);
            return holder;
        }

        return head;
    }

    /**
     * Refreshes what a value change alters in a head: the summary and the mark of a missing
     * required value.
     * @param {HTMLElement} card - The block element.
     * @param {object} block - The block.
     * @param {object} [type] - Its type.
     */
    _refreshHead(card, block, type = this._types.get(block.type)) {
        const summary = card.querySelector(".wx-blocks-summary");
        const mark = card.querySelector(".wx-blocks-missing");
        if (!type) {
            return;
        }

        if (summary) {
            summary.textContent = webexpress.webui.BlocksModel.summary(type, block, this._context);
        }

        const missing = webexpress.webui.BlocksModel.missing(type, block);
        card.classList.toggle("wx-blocks-incomplete", missing.length > 0);
        if (mark) {
            mark.setAttribute("title", missing.length > 0
                ? `${this._i18n("webexpress.webui:blocks.incomplete", "Still to fill in")}: ${missing.join(", ")}`
                : "");
            mark.setAttribute("aria-hidden", missing.length > 0 ? "false" : "true");
        }
    }

    /**
     * Draws a branch: its head with the label and the branch's fields, the button that removes
     * it where that is allowed, and its lane.
     * @param {object} block - The block.
     * @param {object} type - Its type.
     * @param {object} branch - The branch.
     * @param {number} index - Its place among the branches.
     * @returns {HTMLElement} The branch.
     */
    _renderBranch(block, type, branch, index) {
        const definition = (type.branches || []).find((d) => d.key === branch.key) || { key: branch.key, label: branch.key, fields: [] };
        const element = document.createElement("div");
        element.className = "wx-blocks-branch";
        element.setAttribute("data-wx-branch", branch.key);

        const head = document.createElement("div");
        head.className = "wx-blocks-branch-head";
        const label = document.createElement("span");
        label.className = "wx-blocks-branch-label";
        label.textContent = definition.label || definition.key;
        head.appendChild(label);

        if (!this._disabled && webexpress.webui.BlocksModel.removable(type, block, branch)) {
            const remove = this._button("wx-blocks-branch-remove", "wx-icon-light wx-icon-light-xmark",
                this._i18n("webexpress.webui:blocks.branch.remove", "Remove branch"));
            remove.addEventListener("click", (e) => {
                e.preventDefault();
                block.branches.splice(index, 1);
                this._render();
                this._changed();
            });
            head.appendChild(remove);
        }
        element.appendChild(head);

        if ((definition.fields || []).length > 0) {
            const fields = document.createElement("div");
            fields.className = "wx-blocks-fields wx-blocks-branch-fields";
            definition.fields.forEach((field) => fields.appendChild(this._renderField(block, branch.fields, field)));
            element.appendChild(fields);
        }

        element.appendChild(this._renderLane(branch.blocks, `lane:${block._id}:${index}`, false));
        return element;
    }

    /**
     * Draws a field: its label, its input by kind and its help.
     * @param {object} block - The block the field belongs to.
     * @param {object} values - The values the field writes into (the block's or a branch's).
     * @param {object} field - The field definition.
     * @returns {HTMLElement} The field.
     */
    _renderField(block, values, field) {
        const wrapper = document.createElement("div");
        wrapper.className = `wx-blocks-field wx-blocks-field-${field.kind || "text"}`;
        const inputId = `${block._id}-${field.name}-${webexpress.webui.BlocksModel.nextId()}`;

        if (field.label && field.kind !== "switch") {
            const label = document.createElement("label");
            label.className = "form-label wx-blocks-field-label";
            label.setAttribute("for", inputId);
            label.textContent = field.label;
            if (field.required) {
                const star = document.createElement("span");
                star.className = "wx-blocks-required";
                star.textContent = "*";
                label.appendChild(star);
            }
            wrapper.appendChild(label);
        }

        const write = (value) => {
            values[field.name] = value;
            this._edited(block);
        };
        const value = values[field.name];

        switch (field.kind) {
            case "select":
                wrapper.appendChild(this._renderSelect(inputId, field, value, write));
                break;
            case "switch":
                wrapper.appendChild(this._renderSwitch(inputId, field, value, write));
                break;
            case "condition":
                wrapper.appendChild(this._renderCondition(block, values, field));
                break;
            default:
                wrapper.appendChild(this._renderText(inputId, field, value, write));
                break;
        }

        if (field.help) {
            const help = document.createElement("div");
            help.className = "form-text wx-blocks-field-help";
            help.textContent = field.help;
            wrapper.appendChild(help);
        }

        return wrapper;
    }

    /**
     * Draws a text, multiline or number input, with the button for insertions where the field
     * offers them.
     * @param {string} inputId - The id of the input.
     * @param {object} field - The field definition.
     * @param {*} value - The value.
     * @param {Function} write - Writes a new value.
     * @returns {HTMLElement} The input.
     */
    _renderText(inputId, field, value, write) {
        const multiline = field.kind === "multiline";
        const input = document.createElement(multiline ? "textarea" : "input");
        input.id = inputId;
        input.className = "form-control form-control-sm";
        if (multiline) {
            input.rows = 3;
        } else {
            input.type = field.kind === "number" ? "number" : "text";
            if (field.kind === "number") {
                // a number is any number: without a step the browser refuses 2.5 and blocks the form
                input.step = "any";
            }
        }
        input.value = value ?? "";
        if (field.placeholder) {
            input.placeholder = field.placeholder;
        }
        if (this._disabled) {
            input.disabled = true;
        }
        input.addEventListener("input", (e) => write(e.target.value));
        input.addEventListener("change", (e) => {
            e.stopPropagation();
            write(e.target.value);
        });

        if (!field.insertions || this._insertions.length === 0 || this._disabled) {
            return input;
        }

        const group = document.createElement("div");
        group.className = "wx-blocks-insertable";
        group.appendChild(input);
        group.appendChild(this._renderInsertions(input, write));
        return group;
    }

    /**
     * Draws the menu of insertions next to a text input: a value is placed where the caret is,
     * so a user composes a text with computed parts without knowing their notation.
     * @param {HTMLElement} input - The text input.
     * @param {Function} write - Writes a new value.
     * @returns {HTMLElement} The menu.
     */
    _renderInsertions(input, write) {
        const caption = this._i18n("webexpress.webui:blocks.insertion", "Insert value");
        const select = webexpress.webui.InputSelectionCtrl.create({
            className: "wx-selection-sm wx-blocks-insert-value",
            label: caption,
            choices: [{ value: "", text: caption }, ...this._insertions]
        });

        select.addEventListener("change", (e) => {
            e.stopPropagation();
            const token = e.target.value;
            if (!token) {
                return;
            }
            const text = input.value || "";
            const start = typeof input.selectionStart === "number" ? input.selectionStart : text.length;
            const end = typeof input.selectionEnd === "number" ? input.selectionEnd : start;
            input.value = text.slice(0, start) + token + text.slice(end);
            e.target.value = "";
            write(input.value);
            input.focus?.();
        });

        return select;
    }

    /**
     * Draws a choice as a searchable selection. A stored value no option names is kept as an
     * option of its own, so opening a block never loses what it says.
     * @param {string} inputId - The id the label points at.
     * @param {object} field - The field definition.
     * @param {*} value - The value.
     * @param {Function} write - Writes a new value.
     * @returns {HTMLElement} The selection.
     */
    _renderSelect(inputId, field, value, write) {
        const options = (field.options || []).slice();
        const current = value === null || value === undefined ? "" : String(value);

        if (!field.required || current === "") {
            options.unshift({ value: "", text: field.placeholder || "" });
        }
        if (current !== "" && !options.some((o) => String(o.value) === current)) {
            options.push({ value: current, text: current });
        }

        const select = webexpress.webui.InputSelectionCtrl.create({
            id: inputId,
            className: "wx-selection-sm",
            choices: options,
            value: current,
            disabled: this._disabled
        });
        select.addEventListener("change", (e) => {
            e.stopPropagation();
            write(e.target.value);
        });
        return select;
    }

    /**
     * Draws a switch.
     * @param {string} inputId - The id of the checkbox.
     * @param {object} field - The field definition.
     * @param {*} value - The value.
     * @param {Function} write - Writes a new value.
     * @returns {HTMLElement} The switch.
     */
    _renderSwitch(inputId, field, value, write) {
        const wrapper = document.createElement("div");
        wrapper.className = "form-check form-switch";
        const input = document.createElement("input");
        input.id = inputId;
        input.type = "checkbox";
        input.className = "form-check-input";
        input.setAttribute("role", "switch");
        input.checked = value === true;
        if (this._disabled) {
            input.disabled = true;
        }
        input.addEventListener("change", (e) => {
            e.stopPropagation();
            write(!!e.target.checked);
        });
        const label = document.createElement("label");
        label.className = "form-check-label";
        label.setAttribute("for", inputId);
        label.textContent = field.label || "";
        wrapper.appendChild(input);
        wrapper.appendChild(label);
        return wrapper;
    }

    /**
     * Draws a condition: whether all or any rule must hold, a row per rule (operand, operator,
     * value) and the buttons to add a rule or to write the condition as a free expression - the
     * way out for what rules cannot say.
     * @param {object} block - The block the field belongs to.
     * @param {object} values - The values the field writes into.
     * @param {object} field - The field definition.
     * @returns {HTMLElement} The condition.
     */
    _renderCondition(block, values, field) {
        // drawing reads a filled copy and stores nothing: a condition the block lacks stays
        // absent until somebody changes it, so opening a block never changes its value
        const condition = webexpress.webui.BlocksModel.condition(values[field.name]);

        const element = document.createElement("div");
        element.className = "wx-blocks-condition";
        const changed = () => {
            values[field.name] = condition;
            this._edited(block);
        };
        const redraw = () => {
            values[field.name] = condition;
            const fresh = this._renderCondition(block, values, field);
            element.replaceWith(fresh);
            this._edited(block);
        };

        if (condition.mode === "expression") {
            const input = document.createElement("textarea");
            input.className = "form-control form-control-sm wx-blocks-expression";
            input.rows = 2;
            input.value = condition.expression;
            input.disabled = this._disabled;
            input.addEventListener("input", (e) => {
                condition.expression = e.target.value;
                changed();
            });
            input.addEventListener("change", (e) => e.stopPropagation());
            element.appendChild(input);

            if (!this._disabled) {
                const rules = this._button("wx-blocks-condition-rules", "wx-icon-light wx-icon-light-list-check",
                    this._i18n("webexpress.webui:blocks.condition.rules", "Assemble from rules"), true);
                rules.addEventListener("click", (e) => {
                    e.preventDefault();
                    condition.mode = "rules";
                    redraw();
                });
                element.appendChild(rules);
            }
            return element;
        }

        const intro = document.createElement("div");
        intro.className = "wx-blocks-condition-intro";
        const suffixText = this._i18n("webexpress.webui:blocks.condition.suffix", "of these rules hold");
        const match = webexpress.webui.InputSelectionCtrl.create({
            className: "wx-selection-sm wx-blocks-condition-match",
            label: suffixText,
            choices: [
                { value: "all", text: this._i18n("webexpress.webui:blocks.condition.all", "all") },
                { value: "any", text: this._i18n("webexpress.webui:blocks.condition.any", "any") }
            ],
            value: condition.match,
            disabled: this._disabled
        });
        match.addEventListener("change", (e) => {
            e.stopPropagation();
            condition.match = e.target.value === "any" ? "any" : "all";
            changed();
        });
        const suffix = document.createElement("span");
        suffix.textContent = suffixText;
        intro.appendChild(match);
        intro.appendChild(suffix);
        element.appendChild(intro);

        condition.rules.forEach((rule, index) => element.appendChild(this._renderRule(block, condition, rule, index, redraw, changed)));

        if (condition.rules.length === 0) {
            const always = document.createElement("div");
            always.className = "wx-blocks-condition-always";
            always.textContent = this._i18n("webexpress.webui:blocks.condition.none", "No rule yet: the condition always holds.");
            element.appendChild(always);
        }

        if (!this._disabled) {
            const bar = document.createElement("div");
            bar.className = "wx-blocks-condition-bar";
            const add = this._button("wx-blocks-condition-add", "wx-icon-light wx-icon-light-plus",
                this._i18n("webexpress.webui:blocks.condition.add", "Add rule"), true);
            add.addEventListener("click", (e) => {
                e.preventDefault();
                const unary = this._operators.find((o) => !o.unary);
                condition.rules.push({ left: this._operands[0]?.value || "", op: unary?.value || this._operators[0]?.value || "", right: "" });
                redraw();
            });
            const expression = this._button("wx-blocks-condition-expression", "wx-icon-light wx-icon-light-code",
                this._i18n("webexpress.webui:blocks.condition.expression", "Write as expression"), true);
            expression.addEventListener("click", (e) => {
                e.preventDefault();
                condition.mode = "expression";
                redraw();
            });
            bar.appendChild(add);
            bar.appendChild(expression);
            element.appendChild(bar);
        }

        return element;
    }

    /**
     * Draws a rule of a condition.
     * @param {object} block - The block the condition belongs to.
     * @param {object} condition - The condition.
     * @param {object} rule - The rule.
     * @param {number} index - Its place among the rules.
     * @param {Function} redraw - Redraws the condition.
     * @returns {HTMLElement} The rule.
     */
    _renderRule(block, condition, rule, index, redraw, changed) {
        const row = document.createElement("div");
        row.className = "wx-blocks-rule";

        const pick = (cls, choices, current, label, onChange) => {
            const list = choices.slice();
            if (current !== "" && !list.some((o) => o.value === current)) {
                list.unshift({ value: current, text: current });
            }
            const select = webexpress.webui.InputSelectionCtrl.create({
                className: `wx-selection-sm ${cls}`,
                label: label,
                // a rule that lacks its part says so instead of showing the first choice as its own
                choices: current === "" ? [{ value: "", text: label }, ...list] : list,
                value: current,
                disabled: this._disabled
            });
            select.addEventListener("change", (e) => {
                e.stopPropagation();
                onChange(e.target.value);
            });
            return select;
        };

        row.appendChild(pick("wx-blocks-rule-left", this._operands, rule.left,
            this._i18n("webexpress.webui:blocks.rule.left", "Value"), (v) => {
                rule.left = v;
                changed();
            }));
        row.appendChild(pick("wx-blocks-rule-op", this._operators, rule.op,
            this._i18n("webexpress.webui:blocks.rule.op", "Comparison"), (v) => {
                const was = this._context.operators.get(rule.op)?.unary;
                rule.op = v;
                // a value field appears or disappears with the operator
                if (!!was !== !!this._context.operators.get(v)?.unary) {
                    redraw();
                } else {
                    changed();
                }
            }));

        if (!this._context.operators.get(rule.op)?.unary) {
            const right = document.createElement("input");
            right.type = "text";
            right.className = "form-control form-control-sm wx-blocks-rule-right";
            right.setAttribute("aria-label", this._i18n("webexpress.webui:blocks.rule.right", "Compared with"));
            right.value = rule.right;
            right.disabled = this._disabled;
            right.addEventListener("input", (e) => {
                rule.right = e.target.value;
                changed();
            });
            right.addEventListener("change", (e) => e.stopPropagation());
            row.appendChild(right);
        }

        if (!this._disabled) {
            const remove = this._button("wx-blocks-rule-remove", "wx-icon-light wx-icon-light-xmark",
                this._i18n("webexpress.webui:blocks.condition.remove", "Remove rule"));
            remove.addEventListener("click", (e) => {
                e.preventDefault();
                condition.rules.splice(index, 1);
                redraw();
            });
            row.appendChild(remove);
        }

        return row;
    }

    /**
     * Creates a button with an icon, labelled for assistive technology; a labelled button also
     * shows its text.
     * @param {string} cls - The class of the button.
     * @param {string} icon - The icon class.
     * @param {string} text - The text.
     * @param {boolean} [labelled] - Whether the text is shown.
     * @returns {HTMLElement} The button.
     */
    _button(cls, icon, text, labelled = false) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = `btn btn-sm ${labelled ? "btn-link wx-blocks-text-button" : "wx-blocks-icon-button"} ${cls}`;
        button.setAttribute("aria-label", text);
        button.setAttribute("title", text);
        const i = document.createElement("i");
        i.className = icon;
        i.setAttribute("aria-hidden", "true");
        button.appendChild(i);
        if (labelled) {
            const span = document.createElement("span");
            span.textContent = text;
            button.appendChild(span);
        }
        return button;
    }

    /**
     * Tears the control down.
     */
    destroy() {
        this._element.removeEventListener(webexpress.webui.Event.DROP_CHECK_EVENT, this._onCheck);
        this._element.removeEventListener(webexpress.webui.Event.DROP_EVENT, this._onDrop);
        super.destroy();
    }
};

// register the class in the controller
webexpress.webui.Controller.registerClass("wx-webui-input-blocks", webexpress.webui.InputBlocksCtrl);
