/**
 * Regression tests for how the table writes a manual edit back to its model: the cell is
 * found by the column it shows rather than by its position among the cells of the row,
 * so the grip of a movable row, a hidden column or a reordered one does not shift the
 * edit onto a neighbour, and the sortable text follows the edited content.
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";

/**
 * Builds a reorderable table of two columns and two rows.
 * @param {object} [host={}] - The dataset of the host.
 * @param {string[]} [files=[]] - Further scripts to load.
 * @returns {object} The runtime and the control.
 */
function table(host = {}, files = []) {
    const rt = loadWebUi({
        browser: true,
        extraFiles: ["webexpress.webui.table.js", "webexpress.webui.table.reorderable.js", ...files]
    });
    const element = rt.document.createElement("div");
    Object.assign(element.dataset, host);
    const columns = rt.document.createElement("div");
    columns.classList.add("wx-table-columns");
    for (const label of ["Name", "Age"]) {
        const column = rt.document.createElement("div");
        column.dataset.label = label;
        columns.appendChild(column);
    }
    element.appendChild(columns);
    rt.document.body.appendChild(element);

    const ctrl = new rt.wx.TableReorderableCtrl(element);
    ctrl.setRows([
        { id: "steve", cells: [{ content: "Steve", text: "Steve" }, { content: "41", text: "41" }], children: [] },
        { id: "emma", cells: [{ content: "Emma", text: "Emma" }, { content: "35", text: "35" }], children: [] }
    ]);
    ctrl._store.flush();
    return { rt, ctrl };
}

/**
 * Finds the cell element a row renders for a column.
 * @param {object} row - The row record.
 * @param {string} columnId - The id of the column.
 * @returns {object} The cell element.
 */
function cellOf(row, columnId) {
    const cell = row._anchorTr.children.find((el) => el._wxColumn && el._wxColumn.id === columnId);
    assert.ok(cell, `the row renders a cell for ${columnId}`);
    return cell;
}

test("an input in the first data column of a movable row changes exactly that model cell", () => {
    const { rt, ctrl } = table({ movableRow: "true" });
    const steve = ctrl._rows[0];
    const input = rt.document.createElement("input");
    cellOf(steve, "col_0").appendChild(input);

    input.value = "Stanley";
    ctrl._onBodyInput({ target: input });

    assert.equal(steve.cells[0].content, "Stanley");
    assert.equal(steve.cells[0].text, "Stanley", "the sortable text follows the edit");
    assert.equal(steve.cells[1].content, "41", "the neighbour keeps its value");
    assert.equal(steve.cells[1].text, "41");
});

test("a contenteditable cell is written back with its text", () => {
    const { rt, ctrl } = table({ movableRow: "true" });
    const emma = ctrl._rows[1];
    const editable = rt.document.createElement("div");
    editable.setAttribute("contenteditable", "true");
    cellOf(emma, "col_1").appendChild(editable);

    editable.textContent = "36";
    ctrl._onBodyInput({ target: editable });

    assert.equal(emma.cells[1].content, "36");
    assert.equal(emma.cells[1].text, "36");
    assert.equal(emma.cells[0].content, "Emma");
});

test("an edit after a column reorder lands in the column it was made in and sorts by its new text", () => {
    const { rt, ctrl } = table({ movableRow: "true" });
    ctrl._dropColumn("col_1", "col_0", true);
    ctrl._store.flush();
    const emma = ctrl._rows[1];
    const input = rt.document.createElement("input");
    cellOf(emma, "col_0").appendChild(input);

    input.value = "Zed";
    ctrl._onBodyInput({ target: input });
    ctrl._onHeadClick({ target: ctrl._head.querySelectorAll(".wx-col-header").find((el) => el.dataset.columnId === "col_0") });
    ctrl._store.flush();

    assert.deepEqual(ctrl._rows.map((r) => r.id), ["steve", "emma"], "the edited name sorts last");
    assert.equal(emma.cells[ctrl._colIndexCache.get("col_0")].content, "Zed");
    assert.equal(emma.cells[ctrl._colIndexCache.get("col_1")].content, "35");
});

test("a cell whose template brings an editor of its own is left to that editor", () => {
    const { rt, ctrl } = table();
    const steve = ctrl._rows[0];
    const smartEdit = rt.document.createElement("div");
    smartEdit.classList.add("wx-smart-edit");
    const input = rt.document.createElement("input");
    smartEdit.appendChild(input);
    cellOf(steve, "col_0").appendChild(smartEdit);

    input.value = "Stanley";
    ctrl._onBodyInput({ target: input });

    assert.equal(steve.cells[0].content, "Steve", "the editor reports through its save event instead");
});

/**
 * Builds a table whose cells are edited in place, opens the edit of a name and types into it.
 * @returns {object} The runtime, the control, a way to refresh the rows and one to read a cell.
 */
function editing() {
    const { rt, ctrl } = table({}, ["webexpress.webui.smartedit.js"]);
    for (const name of ["InputSelectionCtrl", "InputMoveCtrl", "InputCalendarCtrl", "InputDateCtrl", "InputTagCtrl", "InputRatingCtrl", "InputColorCtrl", "InputTrafficLightCtrl", "EditorCtrl"]) {
        rt.wx[name] ||= class { };
    }

    const edits = [];
    rt.wx.TableTemplates.register("inline", (value) => {
        const host = rt.document.createElement("div");
        const input = rt.document.createElement("input");
        input.type = "text";
        input.value = value;
        host.appendChild(input);
        edits.push(new rt.wx.SmartEditCtrl(host));
        return host;
    });

    // like a refresh from the server, every call brings row and cell records of its own
    const refresh = (steve, emma) => {
        ctrl.setRows([["steve", steve], ["emma", emma]].map(([id, name]) =>
            ({ id, cells: [{ content: name, text: name, type: "inline" }, { content: "1", text: "1" }], children: [] })));
        ctrl._store.flush();
    };
    const cell = (index) => cellOf(ctrl._rows[index], "col_0");

    refresh("Steve", "Emma");
    const host = cell(0).querySelector(".wx-smart-edit");
    const edit = edits.find((x) => x._element === host);
    edit._startEditing(host);
    cell(0).querySelector("input").value = "Stanley";
    // the document of the tests does not let events bubble
    for (const type of [rt.wx.Event.END_INLINE_EDIT_EVENT, rt.wx.Event.SAVED_EVENT]) {
        host.addEventListener(type, (event) => host.parentNode.dispatchEvent(event));
    }

    return { rt, ctrl, refresh, cell, edit, host };
}

test("a refresh leaves the cell being edited alone and updates the others", async () => {
    const { rt, refresh, cell } = editing();

    refresh("Steven", "Emily");
    refresh("Stefan", "Emilia");

    assert.equal(cell(0).querySelector("input").value, "Stanley", "what was typed is still there");
    assert.equal(cell(1).textContent, "Emilia");

    cell(0).querySelector(".wx-smart-edit-cancel").parentNode.dispatchEvent({ type: "click", preventDefault() { } });
    await Promise.resolve();
    await Promise.resolve();
    assert.equal(rt.wx.SmartEditCtrl.isEditing(cell(0)), false);
    assert.equal(cell(0).textContent, "Stefan", "a cancelled edit shows what arrived last");
});

test("a saved edit keeps its value over what arrived before", async () => {
    const { ctrl, refresh, cell, edit, host } = editing();

    refresh("Steven", "Emma");
    edit._finishEditing(true, host, "Stanley");
    await Promise.resolve();
    await Promise.resolve();
    assert.equal(cell(0).textContent, "Stanley");
    ctrl.render();
    ctrl._store.flush();
    assert.equal(cell(0).textContent, "Stanley", "drawing the same rows again does not bring the old value back");

    refresh("Stanley Jr.", "Emma");
    assert.equal(cell(0).textContent, "Stanley Jr.", "the next refresh shows again what the server has");
});
