/**
 * Headless tests for arranging the items of a client-side list (wx-webui-list): the order,
 * the groups and the hierarchy a quickbar or the sort button chooses. The items keep their
 * source order and structure; what changes is the view built from them.
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi, webuiAsset } from "./harness.mjs";

function build(hostAttributes = {}) {
    const runtime = loadWebUi({ browser: true, extraFiles: [webuiAsset("webexpress.webui.list.js")] });
    const host = runtime.document.createElement("div");
    for (const [name, value] of Object.entries(hostAttributes)) {
        host.setAttribute(name, value);
    }
    runtime.document.body.appendChild(host);

    const ctrl = new runtime.wx.ListCtrl(host);
    ctrl.setItems([
        { id: "t1", content: "Write docs", fields: { owner: "anna", parent: "" } },
        { id: "t2", content: "Fix bug", fields: { owner: "bob", parent: "t1" } },
        { id: "t3", content: "Add tests", fields: { owner: "", parent: "t1" } },
        { id: "t4", content: "Review", fields: { owner: "anna", parent: "t2" } }
    ]);

    return { ctrl, host, runtime };
}

// the rendered entries in display order: group headers as [key], items by id
const shown = (host) => Array.from(host.querySelectorAll("li")).map((li) => li.classList.contains("wx-list-group")
    ? "[" + li.dataset.group + "]"
    : li._dataItemRef.id);

test("a sort orders the view by a property path and lifting it restores the source order", () => {
    const { ctrl, host } = build();

    ctrl.setSort({ field: "content", dir: "asc" });
    assert.deepEqual(shown(host), ["t3", "t2", "t4", "t1"]);
    assert.deepEqual(ctrl._items.map((i) => i.id), ["t1", "t2", "t3", "t4"], "the items keep their order");
    assert.equal(ctrl.sortDir, "asc", "the sort button shows the order of its own field");

    ctrl.setSort(null);
    assert.deepEqual(shown(host), ["t1", "t2", "t3", "t4"]);
});

test("the sort button sorts without reordering the items, and announces it", () => {
    const { ctrl, host, runtime } = build();
    const seen = [];
    host.addEventListener(runtime.wx.Event.SORT_CHANGE_EVENT, (e) => seen.push(e.detail.sortDir));

    ctrl.sortDir = "desc";

    assert.deepEqual(shown(host), ["t1", "t4", "t2", "t3"]);
    assert.deepEqual(ctrl._items.map((i) => i.id), ["t1", "t2", "t3", "t4"]);
    assert.deepEqual(seen, ["desc"], "the event constant exists and carries the direction");
});

test("a grouping leads each group with a header and collapses it", () => {
    const { ctrl, host } = build();

    ctrl.setGroup({ field: "owner" });
    assert.deepEqual(shown(host), ["[anna]", "t1", "t4", "[bob]", "t2", "[]", "t3"]);

    host.querySelector(".wx-list-group .wx-list-tree-toggle").click();
    assert.deepEqual(shown(host), ["[anna]", "[bob]", "t2", "[]", "t3"]);
});

test("a hierarchy nests flat items by a field and the selection stays the source item", () => {
    const { ctrl, host } = build();

    ctrl.setHierarchy({ parent: "parent" });
    assert.deepEqual(shown(host), ["t1", "t2", "t4", "t3"]);
    assert.equal(host.querySelectorAll(".wx-list-tree-toggle").length, 2, "both parents carry an expander");

    ctrl.selectItem("t4");
    assert.equal(ctrl._selectedItem, ctrl._items[3]);
    assert.ok(ctrl._items[3]._anchorLi.classList.contains("active"));
});

test("a sort button of a list that follows a quickbar sorts through the bar's registry", () => {
    const { ctrl, host, runtime } = build({ "data-wx-bind": "quickbar" });
    const unfollow = runtime.wx.ArrangeRegistry.follow(host, () => ctrl);

    ctrl.sortDir = "asc";

    assert.equal(runtime.wx.ArrangeRegistry.get("sort").field, "content");
    assert.deepEqual(shown(host), ["t3", "t2", "t4", "t1"]);
    unfollow();
});
