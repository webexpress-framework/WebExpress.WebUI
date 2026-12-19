/**
 * Headless contract test for the TableReorderableCtrl control (wx-webui-table-reorderable).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle.
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.table.reorderable.js",
    selector: "wx-webui-table-reorderable",
    ctrl: "TableReorderableCtrl",
    deps: ["webexpress.webui.table.js"]
});

/**
 * Builds a reorderable table with two columns and one row without options.
 * @param {object} config - The data attributes of the host.
 * @returns {object} The runtime and the control.
 */
function table(config = {}) {
    const rt = loadWebUi({
        browser: true,
        extraFiles: ["webexpress.webui.table.js", "webexpress.webui.table.reorderable.js"]
    });
    const element = rt.document.createElement("div");
    Object.assign(element.dataset, config.host || {});

    const columns = rt.document.createElement("div");
    columns.classList.add("wx-table-columns");
    Object.assign(columns.dataset, config.columns || {});
    for (const label of ["Name", "Age"]) {
        const column = rt.document.createElement("div");
        column.dataset.label = label;
        columns.appendChild(column);
    }
    element.appendChild(columns);

    const row = rt.document.createElement("div");
    row.classList.add("wx-table-row");
    for (const text of ["Grace", "21"]) {
        const cell = rt.document.createElement("div");
        cell.textContent = text;
        row.appendChild(cell);
    }
    // a child row turns the row into a branch of a tree
    if (config.tree) {
        row.id = "parent";
        const child = rt.document.createElement("div");
        child.classList.add("wx-table-row");
        child.id = "child";
        for (const text of ["Ada", "7"]) {
            const cell = rt.document.createElement("div");
            cell.textContent = text;
            child.appendChild(cell);
        }
        row.appendChild(child);
    }
    element.appendChild(row);

    rt.document.body.appendChild(element);
    return { rt, ctrl: new rt.wx.TableReorderableCtrl(element) };
}

test("a row the reader closed by its toggle is remembered under the persist key", () => {
    const { rt, ctrl } = table({ host: { persistKey: "crew" }, tree: true });
    const parent = ctrl._rows[0];

    ctrl._body.querySelector(".wx-tree-toggle").click();
    assert.equal(parent.expanded, false);
    assert.deepEqual(JSON.parse(rt.sandbox.localStorage.getItem("wx-table-tree-crew")), { parent: 0 });

    // the next load of the rows sends the row open; the reader's choice wins
    parent.expanded = true;
    ctrl._restoreCollapsed(null);
    assert.equal(parent.expanded, false, "the row is closed again");
});

test("a table without a persist key or id remembers no row", () => {
    const { rt, ctrl } = table({ tree: true });

    ctrl._body.querySelector(".wx-tree-toggle").click();
    assert.equal(ctrl._rows[0].expanded, false);
    assert.equal(ctrl._treeKey(), null);
    assert.equal(rt.sandbox.localStorage.getItem("wx-table-tree-null"), null);
});

test("the header carries the column manager although no row has options", () => {
    const { ctrl } = table();

    const actions = ctrl._head.querySelector(".wx-table-actions");
    assert.ok(actions, "the header has an actions cell");
    assert.ok(actions.querySelector("button"), "the actions cell holds the column manager");
    assert.ok(ctrl._body.querySelector(".wx-table-actions"), "the rows keep their cells aligned under it");
    assert.match(ctrl._table.style.getPropertyValue("--wx-grid-template"), /1\.5rem$/, "the grid reserves the actions track");
});

test("a table without a header has no column manager and no actions track", () => {
    const { ctrl } = table({ columns: { suppressHeaders: "true" } });

    assert.equal(ctrl._head.querySelector(".wx-table-actions"), null);
    assert.equal(ctrl._body.querySelector(".wx-table-actions"), null);
    assert.doesNotMatch(ctrl._table.style.getPropertyValue("--wx-grid-template"), /1\.5rem$/);
});

test("hiding a column in the manager is offered only where columns may be removed", () => {
    const fixed = {};
    table().ctrl._bindModalActions(fixed);
    assert.notEqual(typeof fixed.applyVisibility, "function", "a fixed set of columns can only be reordered");
    assert.equal(typeof fixed.applyOrder, "function");

    const removable = {};
    table({ host: { allowColumnRemove: "true" } }).ctrl._bindModalActions(removable);
    assert.equal(typeof removable.applyVisibility, "function");
});

test("the column manager remains accessible when its native dialog opens", () => {
    // arrange
    const { rt, ctrl } = table();
    rt.wx.ModalSidebarPanelCtrl = class {
        /**
         * Accepts the dialog while keeping this test focused on its generated markup.
         * @param {HTMLElement} element - The generated dialog.
         */
        constructor(element) {
            this.element = element;
        }
    };

    // act
    ctrl._createColumnsModal();
    ctrl._columnsModalEl.showModal();

    // validation
    assert.equal(ctrl._columnsModalEl.open, true);
    assert.notEqual(ctrl._columnsModalEl.getAttribute("aria-hidden"), "true");
});

test("the column manager carries the icon of its opener in its title bar", () => {
    // arrange
    const { rt, ctrl } = table();
    rt.wx.ModalSidebarPanelCtrl = class {
        /**
         * Accepts the dialog while keeping this test focused on its generated markup.
         * @param {HTMLElement} element - The generated dialog.
         */
        constructor(element) {
            this.element = element;
        }
    };

    // act
    ctrl._createColumnsModal();

    // validation
    const icon = ctrl._columnsModalEl.querySelector(".wx-modal-header > .wx-modal-icon > i");
    assert.ok(icon, "the title bar is authored with an icon");
    assert.equal(icon.className, ctrl._iconClass("bars-vertical"), "the icon is the one of the column button");
    assert.match(ctrl._columnsModalEl.querySelector(".wx-modal-header").textContent, /Columns|Spalten/);
});
