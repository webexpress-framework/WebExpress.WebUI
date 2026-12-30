/**
 * Plugin for table operations.
 * Wraps tables in frames for consistent handling and provides native HTML table actions,
 * enhanced navigation (Tab key), intermediate headers, and left-side vertical headers.
 * Only table cells are editable to prevent structural damage.
 */
webexpress.webui.EditorPlugins.register("table", 3000, {
    _selections: new WeakMap(),
    _selectionIds: new WeakMap(),
    _colorControls: null,
    _actions: [
        ["insertRowAbove", "insert.row.above", "add-row-above"],
        ["insertRowBelow", "insert.row.below", "add-row-below"],
        ["insertColumnLeft", "insert.col.left", "add-column-above"],
        ["insertColumnRight", "insert.col.right", "add-column-below"],
        ["insertIntermediateHeader", "add.intermediate.header", "add-row-below"],
        ["toggleLeftHeader", "toggle.left.header", "table-columns"],
        ["mergeCells", "merge.cells", "table-merge-cells"],
        ["splitCell", "split.cell", "split-cell"],
        ["deleteRow", "delete.row", "del-row"],
        ["deleteColumn", "delete.col", "del-column"],
        ["sortable", "sortable", "table-sort"],
        ["filterable", "filterable", "table-filter"]
    ],

    /**
     * The commands that switch a property of the whole table and therefore need no cell.
     */
    _properties: ["sortable", "filterable"],

    /**
     * Keeps navigation and selection listeners tied to the owning editor's lifetime.
     * @param {object} editor - Editor instance.
     */
    init: function(editor) {
        const stopNavigation = this._enableTabNav(editor);
        const stopSelection = this._enableCellSelection(editor);
        return () => {
            stopNavigation();
            stopSelection();
            this._colorControls?.forEach(control => control.destroy());
        };
    },

    /**
     * Triggered by the editor whenever the entire content changes (load/paste).
     * Used to upgrade raw tables into editable frames.
     * @param {object} editor - Editor instance.
     */
    onContentChange: function(editor) {
        const ids = this._selectionIds.get(editor) || [];
        this._colorControls?.forEach(control => control.destroy());
        this._colorControls = new Map();
        this._clearCellSelection(editor);
        const cells = Array.from(editor.getEditorElement().querySelectorAll("td,th")).filter(cell => ids.includes(editor.nodeId(cell)));
        if (cells.length) this._highlightCells(editor, cells);
        this._upgradeRawTables(editor);
        this._updateTableToolbars(editor);
    },

    /**
     * Copies a rectangle of cells as a table of its own. The text range behind it runs through
     * cells outside of it as well.
     * @param {object} editor - Editor instance.
     * @param {DataTransfer} transfer - The clipboard payload.
     * @param {boolean} cut - Whether the cells are emptied afterwards.
     * @returns {boolean} True if a rectangle was copied.
     */
    onCopy: function(editor, transfer, cut) {
        const Model = webexpress.webui.EditorModel, ids = this._selectionIds.get(editor) || [];
        const table = ids.length > 1 && Model.find(editor._state.doc, ids[0])?.ancestors.findLast(n => n.type === "table");
        if (!table) return false;
        const slice = Model.tableSlice(table, ids);
        // tab separated with quoted specials is what spreadsheets read
        const text = cell => {
            const value = (cell?.children ?? []).map(block => editor.plainText(block)).join("\n");
            return /[\t\n"]/.test(value) ? '"' + value.replace(/"/g, '""') + '"' : value;
        };
        editor.writeNodes(transfer, [slice.table], slice.lines.map(line => line.map(text).join("\t")).join("\n"));
        if (cut) this._modifyTable(editor, "clearCells");
        return true;
    },

    /**
     * Spreads a pasted table over the cells from the caret on instead of nesting it in one cell.
     * @param {object} editor - Editor instance.
     * @param {DataTransfer} transfer - The clipboard or drop payload.
     * @returns {boolean} True if the payload was a table and went into the cells.
     */
    onTransfer: function(editor, transfer) {
        const Model = webexpress.webui.EditorModel, { anchor, focus } = editor.selection;
        const holder = Model.block(editor._state.doc, Math.min(anchor, focus))?.ancestors.findLast(n => ["td", "th", "addon"].includes(n.type));
        if (!holder || holder.type === "addon" || !/<table/i.test(transfer.getData("text/html") || "")) return false;
        const nodes = editor._transferNodes(transfer).filter(node => Model.leaves(node).some(leaf => leaf.type !== "text" || leaf.text.trim()));
        if (nodes.length !== 1 || nodes[0].type !== "table") return false;
        const { rows, width, positions } = Model.tableGrid(nodes[0]);
        if (rows.length > this.MAX_FILL_ROWS || width > this.MAX_FILL_COLUMNS) return false;
        const cells = this._selectionIds.get(editor) || [];
        // a single cell is just content, which joins the text at the caret
        if (positions.size === 1 && cells.length < 2) return editor.dispatch({ type: "insertNodes", nodes: [...positions.values()][0].cell.children, source: "paste" });
        editor.dispatch({ type: "table", command: "fillCells", ids: [cells.length > 1 && cells.includes(holder.id) ? cells[0] : holder.id], source: nodes[0] });
        return true;
    },

    /**
     * Larger tables stay one table; growing the target line by line would block the page.
     */
    MAX_FILL_ROWS: 500,
    MAX_FILL_COLUMNS: 100,

    /**
     * Tracks rectangular cell selections independently of browser text-selection quirks.
     */
    _enableCellSelection: function(editor) {
        const root = editor.getEditorElement();
        let anchor = null;
        let dragging = false;
        const down = e => {
            if (e.button !== 0 || e.target.closest?.(".wx-col-resizer,.wx-editor-frame-toolbar,.wx-addon-header")) {
                return;
            }
            const cell = e.target.closest?.("td,th");
            const previous = this._getSelectedCells(editor)[0];
            this._clearCellSelection(editor);
            anchor = cell && root.contains(cell) ? cell : null;
            dragging = false;
            if (e.shiftKey && anchor && previous?.closest("table") === anchor.closest("table")) {
                this._selectCellRectangle(editor, previous, anchor);
                anchor = previous;
                dragging = true;
                e.preventDefault();
            }
        };
        const move = e => {
            if (!anchor || !(e.buttons & 1)) {
                return;
            }
            const cell = e.target.closest?.("td,th");
            if (!cell || cell.closest("table") !== anchor.closest("table") || (!dragging && cell === anchor)) {
                return;
            }
            dragging = true;
            e.preventDefault();
            this._selectCellRectangle(editor, anchor, cell);
        };
        const up = () => {
            anchor = null;
            dragging = false;
            this._updateTableToolbars(editor);
        };
        const change = () => {
            if (anchor) {
                return;
            }
            const range = webexpress.webui.EditorSelection.getRange(root);
            if (range) {
                const cells = this._nativeSelectedCells(editor);
                this._highlightCells(editor, cells);
            }
            this._updateTableToolbars(editor);
        };
        const key = e => {
            const cells = this._selections.get(editor) || [];
            if (cells.length < 2 || e.defaultPrevented) return;
            if (e.key === "Escape") {
                this._clearCellSelection(editor);
                this._focusCell(cells[0]);
            } else if (["Delete", "Backspace"].includes(e.key) && editor.ownsInput(e)) {
                // the text range behind a rectangle runs through cells outside of it, so deleting
                // it would empty more than what is highlighted
                e.preventDefault();
                this._modifyTable(editor, "clearCells");
            }
        };
        const outside = e => {
            if (!root.contains(e.target) && !editor._uiContainer?.contains(e.target) &&
                !e.target.closest?.(".wx-editor-bubble,.wx-editor-bubble-menu")) {
                this._clearCellSelection(editor);
            }
        };
        root.addEventListener("mousedown", down);
        root.addEventListener("keydown", key);
        document.addEventListener("mousemove", move);
        document.addEventListener("mouseup", up);
        document.addEventListener("mousedown", outside);
        document.addEventListener("selectionchange", change);
        return () => {
            root.removeEventListener("mousedown", down);
            root.removeEventListener("keydown", key);
            document.removeEventListener("mousemove", move);
            document.removeEventListener("mouseup", up);
            document.removeEventListener("mousedown", outside);
            document.removeEventListener("selectionchange", change);
            this._clearCellSelection(editor);
        };
    },

    /**
     * Maps logical coordinates to cells so row and column spans do not shift the selection.
     */
    _tableGrid: function(table) {
        const rows = Array.from(table.rows);
        const grid = [];
        const positions = new Map();
        rows.forEach((row, r) => {
            grid[r] ||= [];
            let c = 0;
            const groupEnd = rows.findIndex((next, i) => i > r && next.parentElement !== row.parentElement);
            const remaining = (groupEnd < 0 ? rows.length : groupEnd) - r;
            Array.from(row.cells).forEach(cell => {
                while (grid[r][c]) c++;
                const rowSpan = Math.min(cell.rowSpan || remaining, remaining);
                const colSpan = cell.colSpan;
                positions.set(cell, { top: r, left: c, bottom: r + rowSpan - 1, right: c + colSpan - 1 });
                for (let y = r; y < r + rowSpan; y++) {
                    grid[y] ||= [];
                    for (let x = c; x < c + colSpan; x++) grid[y][x] = cell;
                }
                c += colSpan;
            });
        });
        return { rows, grid, positions };
    },

    /**
     * Expands a rectangle until every intersected spanning cell fits completely inside it.
     */
    _cellRectangle: function(first, last) {
        const table = first?.closest("table");
        if (!table || table !== last?.closest("table")) return [];
        const { positions } = this._tableGrid(table);
        const a = positions.get(first), b = positions.get(last);
        if (!a || !b) return [];
        const bounds = { top: Math.min(a.top, b.top), left: Math.min(a.left, b.left),
            bottom: Math.max(a.bottom, b.bottom), right: Math.max(a.right, b.right) };
        let changed;
        do {
            changed = false;
            positions.forEach(p => {
                if (p.top > bounds.bottom || p.bottom < bounds.top || p.left > bounds.right || p.right < bounds.left) return;
                const expanded = { top: Math.min(bounds.top, p.top), left: Math.min(bounds.left, p.left),
                    bottom: Math.max(bounds.bottom, p.bottom), right: Math.max(bounds.right, p.right) };
                if (Object.keys(bounds).some(key => bounds[key] !== expanded[key])) {
                    Object.assign(bounds, expanded);
                    changed = true;
                }
            });
        } while (changed);
        return Array.from(positions).filter(([, p]) => p.top >= bounds.top && p.bottom <= bounds.bottom &&
            p.left >= bounds.left && p.right <= bounds.right).map(([cell]) => cell);
    },

    /**
     * Accepts both text endpoints and native Firefox cell ranges.
     */
    _boundaryCell: function(node, offset, end = false) {
        const element = node?.nodeType === Node.TEXT_NODE ? node.parentElement : node;
        const cell = element?.closest?.("td,th");
        if (cell) return cell;
        const child = node?.childNodes[end ? offset - 1 : offset];
        if (child?.matches?.("td,th")) return child;
        const cells = child?.querySelectorAll?.("td,th");
        return cells?.length ? cells[end ? cells.length - 1 : 0] : null;
    },

    /**
     * Converts keyboard and native table selections to the same rectangle as mouse dragging.
     */
    _nativeSelectedCells: function(editor) {
        const sel = window.getSelection();
        const root = editor.getEditorElement();
        if (!sel?.rangeCount) return [];
        const start = sel.getRangeAt(0), end = sel.getRangeAt(sel.rangeCount - 1);
        const first = this._boundaryCell(start.startContainer, start.startOffset);
        const last = this._boundaryCell(end.endContainer, end.endOffset, true);
        if (!first || !last || !root.contains(first) || !root.contains(last)) return [];
        return this._cellRectangle(first, last);
    },

    /**
     * Retains cell identity while toolbar focus temporarily removes the native selection.
     */
    _getSelectedCells: function(editor) {
        const cells = this._selections.get(editor);
        if (cells?.length && cells.every(cell => editor.getEditorElement().contains(cell))) return cells;
        const native = this._nativeSelectedCells(editor);
        if (native.length) return native;
        const Model = webexpress.webui.EditorModel, selection = editor.selection;
        const from = Math.min(selection.anchor, selection.focus), to = Math.max(selection.anchor, selection.focus);
        const cellAt = position => Model.block(editor._state.doc, position)?.ancestors.findLast(node => ["td", "th"].includes(node.type));
        const first = cellAt(from), last = cellAt(to > from ? to - 1 : to);
        if (!first || !last) return [];
        const projected = Array.from(editor.getEditorElement().querySelectorAll("td,th"));
        return this._cellRectangle(projected.find(cell => editor.nodeId(cell) === first.id), projected.find(cell => editor.nodeId(cell) === last.id));
    },

    /**
     * Keeps the visible rectangle and command selection in agreement.
     */
    _selectCellRectangle: function(editor, first, last) {
        const cells = this._cellRectangle(first, last);
        if (!cells.length) return;
        this._highlightCells(editor, cells);
        const range = document.createRange();
        range.setStart(cells[0], 0);
        range.setEnd(cells[cells.length - 1], cells[cells.length - 1].childNodes.length);
        webexpress.webui.EditorSelection.apply(range);
        editor._saveCurrentSelection();
    },

    /**
     * Stores presentation state per editor to prevent selections leaking between instances.
     */
    _highlightCells: function(editor, cells) {
        this._clearCellSelection(editor);
        if (cells.length > 1) cells.forEach(cell => cell.setAttribute("data-wx-table-selected", ""));
        this._selections.set(editor, cells);
        this._selectionIds.set(editor, cells.map(cell => editor.nodeId(cell)));
        this._updateTableToolbars(editor);
    },

    /**
     * Removes selection presentation before content replacement or editor teardown.
     */
    _clearCellSelection: function(editor) {
        editor.getEditorElement().querySelectorAll("[data-wx-table-selected]").forEach(cell => {
            cell.removeAttribute("data-wx-table-selected");
        });
        this._selections.delete(editor);
        this._selectionIds.delete(editor);
    },

    /**
     * Adds resize and menu interactions to the tables projected by the editor view.
     * @param {object} editor - Editor instance.
     */
    _upgradeRawTables: function(editor) {
        const root = editor.getEditorElement();
        root.querySelectorAll("table").forEach(table => {
            table._wxEditor = editor;
            this._attachColumnResizersToTable(table);
            this._attachTableToolbar(editor, table);
        });
    },

    /**
     * Places table commands in the frame while preserving the cell selection on pointer input.
     * @param {object} editor - The editor owning table actions and history.
     * @param {HTMLTableElement} table - The table receiving a toolbar.
     */
    _attachTableToolbar: function(editor, table) {
        const frame = table.closest(".wx-editor-table-frame");
        if (!frame) return;
        const toolbar = document.createElement("div");
        toolbar.className = "wx-editor-frame-toolbar wx-editor-table-toolbar";
        toolbar.setAttribute("role", "toolbar");
        toolbar.setAttribute("aria-label", webexpress.webui.I18N.translate("webexpress.webui:editor.table"));
        toolbar.setAttribute("contenteditable", "false");
        toolbar.addEventListener("mousedown", event => {
            if (event.target.closest("button")) { editor._saveCurrentSelection(); event.preventDefault(); }
        });
        this._actions.forEach(([command, label, icon]) => {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "wx-editor-btn";
            button.dataset.tableCommand = command;
            button.title = webexpress.webui.I18N.translate("webexpress.webui:editor.table." + label);
            button.setAttribute("aria-label", button.title);
            button.innerHTML = '<i class="' + webexpress.webui.IconSet.resolve(icon) + '"></i>';
            button.addEventListener("click", () => {
                if (button.disabled || editor.disabled) return;
                if (this._properties.includes(command)) this._toggleProperty(editor, table, command);
                else this._modifyTable(editor, command);
            });
            toolbar.appendChild(button);
        });
        const color = document.createElement("div");
        color.dataset.allowEmpty = "true";
        color.dataset.compact = "true";
        color.dataset.icon = "fill-drip";
        color.setAttribute("aria-label", webexpress.webui.I18N.translate("webexpress.webui:editor.table.cell.background"));
        const control = new webexpress.webui.InputColorCtrl(color);
        const trigger = color.querySelector(".wx-color-trigger");
        trigger.classList.add("wx-editor-btn");
        trigger.title = color.getAttribute("aria-label");
        color.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, event => {
            event.stopPropagation();
            if (!editor.disabled) this._setCellBackground(editor, event.detail.value);
        });
        this._colorControls.set(table, control);
        toolbar.appendChild(color);
        frame.insertBefore(toolbar, frame.querySelector(".card-body"));
    },

    /**
     * Derives button availability and color feedback from cells in the toolbar's own table.
     * @param {object} editor - The editor containing the current cell selection.
     */
    _updateTableToolbars: function(editor) {
        const selected = this._getSelectedCells(editor);
        for (const [table, color] of this._colorControls || []) {
            const cells = selected.filter(cell => cell.closest("table") === table);
            const toolbar = table.closest(".wx-editor-table-frame")?.querySelector(".wx-editor-table-toolbar");
            if (!toolbar) continue;
            toolbar.querySelectorAll("[data-table-command]").forEach(button => {
                const command = button.dataset.tableCommand;
                const property = this._properties.includes(command);
                let enabled = property || cells.length > 0;
                if (command === "mergeCells") enabled = this._canMergeCells(cells);
                if (command === "splitCell") enabled = cells.length === 1 && (cells[0].colSpan > 1 || cells[0].rowSpan > 1);
                button.dataset.wxSelectionDisabled = String(!enabled);
                button.disabled = editor.disabled || !enabled;
                if (command === "toggleLeftHeader") {
                    const first = Array.from(table.rows).find(row => row.parentElement.tagName !== "THEAD")?.cells[0];
                    const active = first?.tagName === "TH";
                    button.setAttribute("aria-pressed", String(active));
                    button.classList.toggle("active", active);
                }
                if (property) {
                    const active = table.getAttribute("data-" + command) === "true";
                    button.setAttribute("aria-pressed", String(active));
                    button.classList.toggle("active", active);
                }
            });
            color.disabled = editor.disabled || !cells.length;
            const values = cells.map(cell => webexpress.webui.EditorModel.find(editor._state.doc, editor.nodeId(cell))?.node.attrs.background || "");
            const value = values.length && values.every(value => value === values[0]) ? values[0] : "";
            if (!color.setValue(value, false)) color.setValue("", false);
            color._colorPreview.style.backgroundColor = value || "transparent";
            color._element.querySelectorAll("button,input").forEach(input => { input.dataset.wxSelectionDisabled = String(!cells.length); });
        }
    },

    /**
     * Enables Tab / Shift+Tab navigation inside tables.
     * Tab moves forward and inserts a new row at the end of the table when necessary.
     * Shift+Tab moves backward without inserting rows.
     * @param {object} editor - Editor instance.
     */
    _enableTabNav: function(editor) {
        return editor.listen(editor.getEditorElement(), "keydown", e => {
            if (e.key !== "Tab" || e.defaultPrevented || e.isComposing || !editor.ownsInput(e)) return;
            editor._saveCurrentSelection();
            const Model = webexpress.webui.EditorModel;
            const block = Model.block(editor._state.doc, editor.selection.focus);
            const cell = block?.ancestors.findLast(n => n.type === "td" || n.type === "th");
            const table = block?.ancestors.findLast(n => n.type === "table");
            if (!cell || !table) return;
            e.preventDefault();
            const cells = table.children.flatMap(section => section.children.flatMap(row => row.children));
            let next = cells[cells.indexOf(cell) + (e.shiftKey ? -1 : 1)];
            if (!next && !e.shiftKey) {
                editor.dispatch({ type: "table", command: "insertRowBelow", ids: [cell.id] });
                const updated = Model.find(editor._state.doc, table.id)?.node;
                next = updated?.children.at(-1)?.children.at(-1)?.children[0];
            }
            if (next) { const pos = Model.find(editor._state.doc, next.id).start; editor.selection = { anchor: pos, focus: pos }; }
        });
    },

    /**
     * Sets caret inside a specific cell at the start.
     * @param {HTMLElement} cell - Target cell element (td or th).
     * @private
     */
    _focusCell: function(cell) {
        if (!cell) {
            return;
        }
        const range = document.createRange();
        range.selectNodeContents(cell);
        // collapse to start
        range.collapse(true);
        const sel = window.getSelection();
        sel.removeAllRanges();
        sel.addRange(range);
    },

    /**
     * Calculates the maximum amount of columns a table has.
     * @param {HTMLTableElement} table - The table element.
     * @returns {number} Maximum column count.
     */
    _getMaxColumns: function(table) {
        return Math.max(0, ...this._tableGrid(table).grid.map(row => row.length));
    },

    /**
     * Adds column resizer handles to a table header row and wires drag behavior.
     * Uses <colgroup> so resizing affects header and body consistently.
     * @param {HTMLTableElement} table - Target table.
     */
    _attachColumnResizersToTable: function(table) {
        if (!table) {
            return;
        }

        const thead = table.tHead;
        if (!thead || !thead.rows.length) {
            return;
        }

        const headerRow = thead.rows[0];
        const cols = this._getMaxColumns(table);
        if (cols < 2) {
            return;
        }

        let colgroup = table.querySelector(":scope > colgroup");
        if (!colgroup) {
            colgroup = document.createElement("colgroup");
            for (let i = 0; i < cols; i++) {
                const col = document.createElement("col");
                col.style.width = "";
                colgroup.appendChild(col);
            }
            table.insertBefore(colgroup, table.firstChild);
        } else {
            while (colgroup.children.length < cols) {
                colgroup.appendChild(document.createElement("col"));
            }
        }

        table.style.tableLayout = "fixed";
        table.style.width = "100%";

        // remove existing resizers to prevent duplicates
        const oldResizers = headerRow.querySelectorAll(".wx-col-resizer");
        for (let i = 0; i < oldResizers.length; i++) {
            oldResizers[i].remove();
        }

        const positions = this._tableGrid(table).positions;
        for (const th of Array.from(headerRow.cells)) {
            const i = positions.get(th).right;

            th.style.position = th.style.position || "relative";

            if (i === cols - 1) {
                continue;
            }

            const handle = document.createElement("span");
            handle.className = "wx-col-resizer";
            // make resizer non-editable
            handle.contentEditable = "false";
            th.appendChild(handle);

            handle.addEventListener("mousedown", (e) => {
                e.preventDefault();
                e.stopPropagation();
                this._beginNativeColumnResize(e, table, colgroup, i, th);
            });

            handle.addEventListener("touchstart", (e) => {
                e.stopPropagation();
                this._beginNativeColumnResize(e, table, colgroup, i, th);
            }, { passive: true });

            handle.addEventListener("click", (e) => {
                e.stopPropagation();
                e.preventDefault();
            });
        }
    },

    /**
     * Starts a resize drag for a table column.
     * @param {Event} evt - Mouse or touch event.
     * @param {HTMLTableElement} table - Target table.
     * @param {HTMLTableColElement|HTMLElement} colgroup - Table colgroup element.
     * @param {number} index - Column index.
     * @param {HTMLElement} th - Header cell.
     */
    _beginNativeColumnResize: function(evt, table, colgroup, index, th) {
        const editor = table._wxEditor;
        if (!editor || editor.disabled) return;
        const id = editor.nodeId(table);
        const pointX = e => e.touches?.[0]?.clientX ?? e.clientX;
        const measured = new Map();
        const positions = this._tableGrid(table).positions;
        // a column without a stored width keeps the one it is shown with, not that of its neighbour
        for (const cell of Array.from(th.parentElement.cells)) {
            const p = positions.get(cell), share = cell.getBoundingClientRect().width / (p.right - p.left + 1);
            for (let c = p.left; c <= p.right; c++) measured.set(c, Math.max(30, Math.round(share)));
        }
        const startX = pointX(evt), startWidth = measured.get(index);
        const widths = Array.from(colgroup.children).map((col, c) => parseFloat(col.style.width) || measured.get(c) || startWidth);
        const rtl = getComputedStyle(table).direction === "rtl";
        let width = widths[index];
        const move = e => { e.preventDefault(); width = Math.max(30, startWidth + (pointX(e) - startX) * (rtl ? -1 : 1)); colgroup.children[index].style.width = width + "px"; };
        const cleanups = [];
        const up = () => { cleanups.forEach(cleanup => cleanup()); widths[index] = width; editor.updateNode(id, { widths }); };
        cleanups.push(editor.listen(document, "mousemove", move), editor.listen(document, "mouseup", up), editor.listen(document, "touchmove", move, { passive: false }), editor.listen(document, "touchend", up));
    },

    /**
     * Creates toolbar fragment containing table insertion controls.
     * @param {object} editor - Editor instance.
     * @returns {DocumentFragment} Toolbar fragment.
     */
    createToolbar: function(editor) {
        const frag = document.createDocumentFragment();
        const sep = document.createElement("span");
        sep.className = "wx-editor-separator";
        frag.appendChild(sep);
        frag.appendChild(this._createInsertButton(editor));
        return frag;
    },

    /**
     * Creates the insert table dropdown with an interactive grid to pick dimensions.
     * @param {object} editor - Editor instance.
     * @returns {HTMLElement} Insert button group.
     */
    _createInsertButton: function(editor) {
        const container = document.createElement("div");
        container.className = "wx-editor-btn-group";
        const button = document.createElement("button");
        button.className = "wx-editor-btn dropdown-toggle";
        button.type = "button";
        button.title = webexpress.webui.I18N.translate("webexpress.webui:editor.table");
        button.setAttribute("aria-label", button.title);

        button.innerHTML = `<i class="${webexpress.webui.IconSet.resolve("table")}"></i>`;

        const menu = document.createElement("div");
        menu.className = "dropdown-menu p-3";
        const grid = document.createElement("div");
        grid.className = "wx-editor-insertable-grid";
        grid.tabIndex = 0;
        grid.setAttribute("role", "application");
        grid.setAttribute("aria-label", button.title);
        const sizeDisplay = document.createElement("div");
        sizeDisplay.className = "wx-editor-table-size-display";
        sizeDisplay.setAttribute("aria-live", "polite");
        sizeDisplay.textContent = "1 × 1";

        const INITIAL_ROWS = 5;
        const INITIAL_COLS = 5;
        const ABS_MAX = 18;
        let maxRows = INITIAL_ROWS;
        let maxCols = INITIAL_COLS;
        let matrix = [];
        let selectedRows = 1;
        let selectedCols = 1;

        const highlightCells = (rows, cols, totalRows, totalCols) => {
            totalRows = totalRows || maxRows;
            totalCols = totalCols || maxCols;
            for (let r = 0; r < totalRows; r++) {
                for (let c = 0; c < totalCols; c++) {
                    if (matrix[r] && matrix[r][c]) {
                        if (r < rows && c < cols && rows > 0 && cols > 0) {
                            matrix[r][c].classList.add("selected");
                        } else {
                            matrix[r][c].classList.remove("selected");
                        }
                    }
                }
            }
        };

        const updateSizeDisplay = (rows, cols) => {
            sizeDisplay.textContent = `${rows} × ${cols}`;
        };

        const commit = () => {
            webexpress.webui.NativeMenu.hide(menu);
            this._insertTable(editor, selectedRows, selectedCols);
            resetGrid();
        };

        const buildGrid = (rows, cols) => {
            grid.innerHTML = "";
            matrix = [];
            grid.style.gridTemplateColumns = `repeat(${cols}, 24px)`;
            grid.style.gridTemplateRows = `repeat(${rows}, 24px)`;

            for (let r = 0; r < rows; r++) {
                matrix[r] = [];
                for (let c = 0; c < cols; c++) {
                    const cell = document.createElement("div");
                    cell.className = "wx-editor-insertable-cell";
                    cell.dataset.row = r + 1;
                    cell.dataset.col = c + 1;
                    matrix[r][c] = cell;

                    cell.addEventListener("mouseenter", () => {
                        // update selection matrix and display
                        selectedRows = r + 1;
                        selectedCols = c + 1;
                        highlightCells(selectedRows, selectedCols, rows, cols);
                        updateSizeDisplay(selectedRows, selectedCols);
                        if ((selectedRows === maxRows || selectedCols === maxCols) && (maxRows < ABS_MAX || maxCols < ABS_MAX)) {
                            if (maxRows < ABS_MAX && selectedRows === maxRows) {
                                maxRows = Math.min(maxRows + 1, ABS_MAX);
                            }
                            if (maxCols < ABS_MAX && selectedCols === maxCols) {
                                maxCols = Math.min(maxCols + 1, ABS_MAX);
                            }
                            buildGrid(maxRows, maxCols);
                            highlightCells(selectedRows, selectedCols, maxRows, maxCols);
                            updateSizeDisplay(selectedRows, selectedCols);
                        }
                    });

                    cell.addEventListener("click", (e) => {
                        commit();
                        e.preventDefault();
                        e.stopPropagation();
                    });
                    grid.appendChild(cell);
                }
            }
            highlightCells(selectedRows, selectedCols, rows, cols);
        };

        const resetGrid = () => {
            maxRows = INITIAL_ROWS;
            maxCols = INITIAL_COLS;
            selectedRows = 1;
            selectedCols = 1;
            buildGrid(maxRows, maxCols);
            updateSizeDisplay(1, 1);
        };

        resetGrid();
        menu.appendChild(grid);
        menu.appendChild(sizeDisplay);
        container.appendChild(button);
        container.appendChild(menu);
        grid.addEventListener("keydown", (event) => {
            const step = { ArrowDown: [1, 0], ArrowUp: [-1, 0], ArrowRight: [0, 1], ArrowLeft: [0, -1] }[event.key];
            if (step) {
                event.preventDefault();
                selectedRows = Math.max(1, Math.min(ABS_MAX, selectedRows + step[0]));
                selectedCols = Math.max(1, Math.min(ABS_MAX, selectedCols + step[1]));
                maxRows = Math.max(maxRows, selectedRows);
                maxCols = Math.max(maxCols, selectedCols);
                buildGrid(maxRows, maxCols);
                updateSizeDisplay(selectedRows, selectedCols);
            } else if (event.key === "Enter" || event.key === " ") {
                event.preventDefault();
                commit();
            }
        });
        menu.addEventListener("toggle", (event) => { if (event.newState === "open") resetGrid(); });
        webexpress.webui.NativeMenu.bind(button, menu);
        return container;
    },

    /**
     * Inserts a table with a header row and puts the caret into its first cell.
     * @param {object} editor - Editor instance.
     * @param {number} rows - Number of rows.
     * @param {number} cols - Number of columns.
     */
    _insertTable: function(editor, rows, cols) {
        const Model = webexpress.webui.EditorModel;
        const caption = webexpress.webui.I18N.translate("webexpress.webui:editor.table.column");
        const row = cell => Model.node("tr", Array.from({ length: cols }, (_, c) => cell(c)));
        const table = Model.node("table", [
            Model.node("thead", [row(c => Model.node("th", [Model.node("p", [{ type: "text", text: caption + " " + (c + 1), marks: {} }])], { scope: "col" }))]),
            Model.node("tbody", Array.from({ length: rows }, () => row(() => Model.node("td", [Model.node("p")]))))
        ]);
        editor.dispatch({ type: "insertNodes", nodes: [table] });
        const entry = Model.find(editor._state.doc, table.id);
        // the first caption is selected, so typing replaces the placeholder
        if (entry) editor.selection = { anchor: entry.start, focus: entry.start + caption.length + 2 };
    },

    /**
     * Sets the background color of the current cell selection.
     * @param {object} editor - Editor instance.
     * @param {string} color - CSS color string.
     */
    _setCellBackground: function(editor, color) {
        editor.dispatch({ type: "table", command: "background", ids: this._getSelectedCells(editor).map(cell => editor.nodeId(cell)), color });
    },

    /**
     * Performs structural table modification actions.
     * @param {object} editor - Editor instance.
     * @param {string} action - Action identifier.
     */
    _modifyTable: function(editor, action) {
        const cells = this._getSelectedCells(editor);
        if (!cells.length) return;
        editor.dispatch({ type: "table", command: action, ids: cells.map(cell => editor.nodeId(cell)), text: webexpress.webui.I18N.translate("webexpress.webui:editor.table.intermediate.header") });
        this._updateTableToolbars(editor);
    },

    /**
     * Switches what the reader may do with the table: order it by a column or search in it.
     * @param {object} editor - Editor instance.
     * @param {HTMLTableElement} table - The table.
     * @param {string} property - The property, `sortable` or `filterable`.
     */
    _toggleProperty: function(editor, table, property) {
        const id = editor.nodeId(table);
        const attrs = webexpress.webui.EditorModel.find(editor._state.doc, id)?.node.attrs;
        if (attrs) editor.updateNode(id, { [property]: attrs[property] !== true });
    },

    /**
     * Rejects incomplete rectangles and row-group crossings that HTML cannot represent with spans.
     */
    _canMergeCells: function(cells) {
        if (cells.length < 2) return false;
        const table = cells[0].closest("table");
        const section = cells[0].parentElement.parentElement;
        if (cells.some(cell => cell.closest("table") !== table || cell.parentElement.parentElement !== section)) return false;
        const rectangle = this._cellRectangle(cells[0], cells[cells.length - 1]);
        if (rectangle.length !== cells.length || rectangle.some(cell => !cells.includes(cell))) return false;
        const { positions } = this._tableGrid(table);
        const bounds = this._selectionBounds(cells, positions);
        const area = cells.reduce((total, cell) => {
            const p = positions.get(cell);
            return total + (p.bottom - p.top + 1) * (p.right - p.left + 1);
        }, 0);
        return area === (bounds.bottom - bounds.top + 1) * (bounds.right - bounds.left + 1);
    },

    /**
     * Finds the logical extent of selected cells including their existing spans.
     */
    _selectionBounds: function(cells, positions) {
        const selected = cells.map(cell => positions.get(cell));
        return { top: Math.min(...selected.map(p => p.top)), left: Math.min(...selected.map(p => p.left)),
            bottom: Math.max(...selected.map(p => p.bottom)), right: Math.max(...selected.map(p => p.right)) };
    }
});
