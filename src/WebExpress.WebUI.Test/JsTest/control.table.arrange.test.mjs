/**
 * Headless tests for arranging the rows of a client-side table (wx-webui-table): the order,
 * the groups and the hierarchy a quickbar or the header chooses. The rows in state keep
 * their source order and structure; what changes is the view built from them.
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";

/**
 * Builds a table with the columns title and owner and four tasks; the tasks carry the id of
 * their parent and of what blocks them as fields, which no column shows.
 * @param {object} [host] - Attributes of the host.
 * @returns {object} The runtime, the host and the control.
 */
function table(host = {}) {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.table.js"] });
    const element = rt.document.createElement("div");
    for (const [name, value] of Object.entries(host)) {
        element.setAttribute(name, value);
    }
    const columns = rt.document.createElement("div");
    columns.classList.add("wx-table-columns");
    for (const id of ["title", "owner"]) {
        const column = rt.document.createElement("div");
        column.id = id;
        column.dataset.label = id;
        columns.appendChild(column);
    }
    element.appendChild(columns);
    rt.document.body.appendChild(element);

    const ctrl = new rt.wx.TableCtrl(element);
    ctrl.setRows([
        task("t1", "Write docs", "anna", { parent: "" }),
        task("t2", "Fix bug", "bob", { parent: "t1", blockedBy: "t3" }),
        task("t3", "Add tests", "", { parent: "t1" }),
        task("t4", "Review", "anna", { parent: "t2", blockedBy: "t2,t3" })
    ]);
    ctrl._store.flush();
    return { rt, element, ctrl };
}

function task(id, title, owner, fields) {
    return { id, fields, cells: [{ content: title, text: title }, { content: owner, text: owner }], children: [], parent: null, expanded: true };
}

// the rendered body rows in display order: group headers as [label], context rows with a ?
const shown = (ctrl) => {
    ctrl._store.flush();
    return ctrl._body.children.map((el) => el.classList.contains("wx-table-group")
        ? "[" + el.dataset.group + "]"
        : el._dataRowRef.id + (el.classList.contains("wx-table-row-context") ? "?" : ""));
};

test("a sort orders the view and lifting it restores the source order", () => {
    const { ctrl } = table();

    ctrl.setSort({ field: "title", dir: "asc" });
    assert.deepEqual(shown(ctrl), ["t3", "t2", "t4", "t1"]);
    assert.deepEqual(ctrl._rows.map((r) => r.id), ["t1", "t2", "t3", "t4"], "the rows in state keep their order");
    assert.equal(ctrl._columns[0].sort, "asc", "the header shows the order the bar chose");

    ctrl.setSort(null);
    assert.deepEqual(shown(ctrl), ["t1", "t2", "t3", "t4"]);
    assert.equal(ctrl._columns[0].sort, null);
});

test("a grouping leads each group with a header, puts rows without a value last and collapses", () => {
    const { ctrl } = table();

    ctrl.setGroup({ field: "owner" });
    assert.deepEqual(shown(ctrl), ["[anna]", "t1", "t4", "[bob]", "t2", "[]", "t3"]);

    const header = ctrl._body.children[0];
    header.querySelector(".wx-tree-toggle").click();
    assert.deepEqual(shown(ctrl), ["[anna]", "[bob]", "t2", "[]", "t3"], "a collapsed group keeps only its header");
    assert.deepEqual(ctrl._visibleRowsFlat().map((r) => r.id), ["t2", "t3"], "the keyboard skips the collapsed rows");
});

test("a hierarchy nests flat rows by a field and keeps the ancestors of a search match as context", () => {
    const { ctrl } = table();

    ctrl.setHierarchy({ parent: "parent" });
    assert.deepEqual(shown(ctrl), ["t1", "t2", "t4", "t3"]);

    ctrl.search("review");
    assert.deepEqual(shown(ctrl), ["t1?", "t2?", "t4"], "the path to the match stays, dimmed");
});

test("a dependency hierarchy shows a task under each task that blocks it", () => {
    const { ctrl } = table();

    ctrl.setHierarchy({ parent: "blockedBy" });
    ctrl.setSort({ field: "title", dir: "asc" });

    assert.deepEqual(shown(ctrl), ["t3", "t2", "t4", "t4", "t1"], "review hangs below both of its blockers");
    assert.equal(new Set(ctrl._rowElements.keys()).size, ctrl._rowElements.size, "every place has a key of its own");
});

test("a row selected in the arranged view is the source row", () => {
    const { ctrl } = table({ "data-selectable": "true" });

    ctrl.setGroup({ field: "owner" });
    ctrl._store.flush();
    const row = ctrl._body.children.find((el) => el._dataRowRef && el._dataRowRef.id === "t2");
    ctrl._selectRowInternal(row._dataRowRef);

    assert.equal(ctrl.getSelectedRow(), ctrl._rows[1]);
});

test("a header click of a table that follows a quickbar sorts through the bar's registry", () => {
    const { rt, ctrl } = table({ "data-wx-bind": "quickbar" });
    const registry = rt.wx.ArrangeRegistry;
    const unfollow = registry.follow(ctrl._element, () => ctrl);

    ctrl._handleSortClick(null, ctrl._columns[1]);

    assert.equal(registry.get("sort").field, "owner", "the bar learns the order the header chose");
    assert.deepEqual(shown(ctrl), ["t1", "t4", "t2", "t3"], "and the table follows it");
    unfollow();
});
