/**
 * Headless unit tests for the arrangement of a quickbar scope: the pure functions that
 * order, group and build a hierarchy from records (webexpress.webui.Arrange), and the
 * registry that keeps the chosen sort, grouping and hierarchy per scope
 * (webexpress.webui.ArrangeRegistry).
 */

import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";

const CHANGE_ARRANGE_EVENT = "webexpress.webui.change.arrange";

function runtime(storage) {
    return loadWebUi({
        browser: true,
        extraFiles: ["action/default.js"],
        globals: storage ? { localStorage: storage } : {}
    });
}

// records as a table or list holds them: an id, fields and, for hierarchies, a parent field
const records = [
    { id: "1", fields: { title: "Write docs", prio: "2", owner: "anna", parent: "" } },
    { id: "2", fields: { title: "Fix bug", prio: "10", owner: "bob", parent: "1" } },
    { id: "3", fields: { title: "Add tests", prio: "1", owner: "", parent: "1" } },
    { id: "4", fields: { title: "Review", prio: "", owner: "anna,bob", parent: "2" } }
];

const valueOf = (record, field) => record.fields[field];
const ids = (nodes) => nodes.map((n) => n.item.id).join(",");
const tree = (nodes) => nodes.map((n) => n.item.id + (n.context ? "?" : "") + (n.children.length ? "(" + tree(n.children) + ")" : "")).join(",");

test("sort orders numbers naturally, keeps empty values last and is stable", () => {
    const { wx } = runtime();
    const nodes = wx.Arrange.nodes(records);

    assert.equal(ids(wx.Arrange.sort(nodes, { field: "prio", dir: "asc" }, valueOf)), "3,1,2,4");
    assert.equal(ids(wx.Arrange.sort(nodes, { field: "prio", dir: "desc" }, valueOf)), "2,1,3,4", "the empty value stays last");
    assert.equal(ids(wx.Arrange.sort(nodes, { field: "owner", dir: "asc" }, valueOf)), "1,4,2,3", "equal keys keep the source order");
});

test("lifting the sort restores the source order instead of keeping the last one", () => {
    const { wx } = runtime();
    const sorted = wx.Arrange.sort(wx.Arrange.nodes(records), { field: "title", dir: "asc" }, valueOf);

    assert.equal(ids(sorted), "3,2,4,1");
    assert.equal(ids(wx.Arrange.sort(sorted, null, valueOf)), "1,2,3,4");
});

test("sort orders the children of every level, not only the roots", () => {
    const { wx } = runtime();
    const forest = wx.Arrange.hierarchy(records, { idOf: (r) => r.id, parentsOf: (r) => r.fields.parent });
    const sorted = wx.Arrange.sort(forest, { field: "title", dir: "asc" }, valueOf);

    assert.equal(tree(sorted), "1(3,2(4))");
});

test("group splits by value, puts a multi-valued record into each group and the empty one last", () => {
    const { wx } = runtime();
    const groups = wx.Arrange.group(wx.Arrange.nodes(records), "owner", valueOf);

    assert.equal(groups.map((g) => `${g.key}:${ids(g.nodes)}`).join(" "), "anna:1,4 bob:2,4 :3");
    assert.equal(groups[0].count, 2);
});

test("hierarchy builds a forest from parent links and keeps unknown parents as roots", () => {
    const { wx } = runtime();
    const items = [...records, { id: "5", fields: { parent: "99" } }];
    const forest = wx.Arrange.hierarchy(items, { idOf: (r) => r.id, parentsOf: (r) => r.fields.parent });

    assert.equal(tree(forest), "1(2(4),3),5");
});

test("hierarchy keeps filtered-out ancestors as context so the path to a match stays intact", () => {
    const { wx } = runtime();
    const forest = wx.Arrange.hierarchy(records, {
        idOf: (r) => r.id,
        parentsOf: (r) => r.fields.parent,
        matches: (r) => r.id === "4"
    });

    assert.equal(tree(forest), "1?(2?(4))", "only the match and its ancestors, the ancestors as context");
});

test("hierarchy shows a record under each of several parents and cuts cycles", () => {
    const { wx } = runtime();
    const graph = [
        { id: "a", parents: [] },
        { id: "b", parents: ["a"] },
        { id: "c", parents: ["a", "b"] },
        { id: "x", parents: ["y"] },
        { id: "y", parents: ["x"] }
    ];
    const forest = wx.Arrange.hierarchy(graph, { idOf: (r) => r.id, parentsOf: (r) => r.parents });

    assert.equal(tree(forest), "a(b(c),c),x(y)", "the dependency appears twice, the ring is cut once");
});

test("flatten lays out the visible rows with their depth and skips collapsed children", () => {
    const { wx } = runtime();
    const forest = wx.Arrange.hierarchy(records, { idOf: (r) => r.id, parentsOf: (r) => r.fields.parent });

    assert.equal(wx.Arrange.flatten(forest).map((r) => r.node.item.id + "@" + r.depth).join(","), "1@0,2@1,4@2,3@1");
    assert.equal(wx.Arrange.flatten(forest, (n) => n.item.id !== "2").map((r) => r.node.item.id).join(","), "1,2,3");
});

test("the registry announces a change of a facet with the full arrangement and its scope", () => {
    const rt = runtime();
    const registry = rt.wx.ArrangeRegistry;
    const events = [];
    rt.document.addEventListener(CHANGE_ARRANGE_EVENT, (e) => events.push(e.detail));

    registry.defineOptions("sort", [{ id: "prio", label: "Priority", dir: "desc" }]);
    registry.defineOptions("group", [{ id: "owner", label: "Owner" }]);
    registry.set("sort", "prio");
    registry.set("group", "owner");
    registry.set("group", "owner");

    assert.equal(events.length, 2, "choosing the active option again announces nothing");
    assert.equal(events[0].facet, "sort");
    assert.equal(events[0].arrange.sort.dir, "desc", "the option's default direction applies");
    assert.equal(events[1].arrange.group.field, "owner");
    assert.equal(events[1].scope, "");
});

test("the registry ignores options the bar does not offer", () => {
    const { wx } = runtime();
    wx.ArrangeRegistry.defineOptions("group", [{ id: "owner" }]);

    wx.ArrangeRegistry.set("group", "unknown");

    assert.equal(wx.ArrangeRegistry.get("group"), null);
});

test("the arrangement persists per scope and only known options are restored", async () => {
    const first = runtime();
    const scoped = first.document.createElement("div");
    scoped.setAttribute("data-wx-quickbar-scope", "left");
    first.document.body.appendChild(scoped);

    const registry = first.wx.ArrangeRegistry.forElement(scoped);
    registry.defineOptions("sort", [{ id: "prio" }]);
    registry.defineOptions("hierarchy", [{ id: "parent", parent: "parent" }]);
    registry.set("sort", "prio", "desc");
    registry.set("hierarchy", "parent");
    registry.set("sort", { id: "title", field: "title" }, "asc");
    await new Promise((resolve) => setTimeout(resolve, 330));

    const saved = JSON.parse(first.sandbox.localStorage.getItem("wx_quickbar:left"));
    assert.equal(saved.hierarchy.id, "parent");
    assert.equal(saved.sort, undefined, "an ad-hoc header sort is not remembered");
    assert.equal(first.sandbox.localStorage.getItem("wx_quickbar"), null, "the document-wide key stays untouched");

    first.sandbox.localStorage.setItem("wx_quickbar:left", JSON.stringify({ sort: { id: "prio", dir: "desc" }, group: "gone", hierarchy: { id: "parent" } }));
    const next = runtime(first.sandbox.localStorage);
    const host = next.document.createElement("div");
    host.setAttribute("data-wx-quickbar-scope", "left");
    next.document.body.appendChild(host);
    const restored = next.wx.ArrangeRegistry.forElement(host);
    const events = [];
    next.document.addEventListener(CHANGE_ARRANGE_EVENT, (e) => events.push(e.detail.facet));
    restored.defineOptions("sort", [{ id: "prio" }]);
    restored.defineOptions("hierarchy", [{ id: "parent", parent: "parent" }]);

    restored.init();
    restored.init();

    assert.equal(restored.get("sort").dir, "desc");
    assert.equal(restored.get("hierarchy").parent, "parent");
    assert.equal(restored.get("group"), null, "an option the bar no longer offers is dropped");
    assert.equal(events.join(","), "sort,hierarchy", "a restore that changes nothing announces nothing");
});

test("a bound control follows its scope through its setters and stops after removal", async () => {
    const rt = runtime();
    const host = rt.document.createElement("div");
    rt.document.body.appendChild(host);
    const calls = [];
    const control = {
        setSort: (spec) => calls.push("sort:" + (spec ? spec.id + "/" + spec.dir : "none")),
        setGroup: (spec) => calls.push("group:" + (spec ? spec.id : "none"))
    };

    rt.wx.ArrangeRegistry.defineOptions("sort", [{ id: "prio" }]);
    rt.wx.ArrangeRegistry.defineOptions("group", [{ id: "owner" }]);
    rt.wx.ArrangeRegistry.set("sort", "prio");

    const unfollow = rt.wx.ArrangeRegistry.follow(host, () => control);
    await Promise.resolve();
    rt.wx.ArrangeRegistry.set("group", "owner");
    unfollow();
    rt.wx.ArrangeRegistry.set("group", null);

    assert.equal(calls.join(" "), "sort:prio/asc group:owner", "the chosen sort applies at once, later changes as they come");
});

test("the arrange actions set, reverse and lift the arrangement of their scope", () => {
    const rt = runtime();
    const registry = rt.wx.ArrangeRegistry;
    registry.defineOptions("sort", [{ id: "prio" }]);
    registry.defineOptions("group", [{ id: "owner" }]);

    const button = (action, option) => {
        const el = rt.document.createElement("button");
        el.setAttribute("data-wx-primary-action", action);
        el.setAttribute("data-wx-primary-option", option);
        rt.document.body.appendChild(el);
        return () => rt.wx.Actions.get(action).execute(el, "primary", rt.wx.Controller, { preventDefault() { } });
    };

    const sort = button("sort", "prio");
    const group = button("group", "owner");

    sort();
    assert.equal(registry.get("sort").dir, "asc");
    sort();
    assert.equal(registry.get("sort").dir, "desc", "the active sort is reversed");
    group();
    assert.equal(registry.get("group").id, "owner");
    group();
    assert.equal(registry.get("group"), null, "the active grouping is lifted");
});
