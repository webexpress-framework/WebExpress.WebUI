/**
 * Headless tests for narrowing the rows of a client-side table (wx-webui-table) with the
 * quickfilters of its quickbar: a filter names a field and a value, the quickbar bind hands
 * the active definitions to filter(), and the table evaluates them itself - no subclass and
 * no round trip.
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";

/**
 * Builds a table with the columns name and kind and four plugins; the state travels as a
 * field of the row, which no column shows.
 * @param {object} [options] - extraFiles to load and attributes of the host.
 * @returns {object} The runtime, the host and the control.
 */
function table(options = {}) {
    const rt = options.rt || loadWebUi({ browser: true, extraFiles: ["webexpress.webui.table.js"] });
    const element = rt.document.createElement("div");
    for (const [name, value] of Object.entries(options.host || {})) {
        element.setAttribute(name, value);
    }
    const columns = rt.document.createElement("div");
    columns.classList.add("wx-table-columns");
    for (const id of ["name", "kind"]) {
        const column = rt.document.createElement("div");
        column.id = id;
        column.dataset.label = id;
        columns.appendChild(column);
    }
    element.appendChild(columns);
    rt.document.body.appendChild(element);

    const ctrl = new rt.wx.TableCtrl(element);
    ctrl.setRows([
        plugin("calendar", "Calendar", "content", "Active"),
        plugin("automation", "Automation", "platform", "Disable"),
        plugin("integration", "Integration", "platform", "Available"),
        plugin("poll", "Poll", "content", "Active")
    ]);
    ctrl._store.flush();
    return { rt, element, ctrl };
}

function plugin(id, name, kind, state) {
    return { id, fields: { state }, cells: [{ content: name, text: name }, { content: kind, text: kind }], children: [], parent: null, expanded: true };
}

// a filter definition as the registry holds it
const definition = (id, group, field, value) => ({ id, group, field, value });

// the rendered body rows in display order; the no-match row as "-"
const shown = (ctrl) => {
    ctrl._store.flush();
    return ctrl._body.children.map((el) => el._dataRowRef ? el._dataRowRef.id : (el.classList.contains("wx-table-search-empty") ? "-" : "?"));
};

test("a filter admits the rows whose field carries its value and lifting it shows every row", () => {
    const { ctrl } = table();

    ctrl.filter(["active"], [definition("active", "state", "state", "Active")]);
    assert.deepEqual(shown(ctrl), ["calendar", "poll"]);
    assert.deepEqual(ctrl._rows.map((r) => r.id), ["calendar", "automation", "integration", "poll"], "the rows stay loaded");

    ctrl.filter([], []);
    assert.deepEqual(shown(ctrl), ["calendar", "automation", "integration", "poll"]);
});

test("filters of one group are alternatives, groups narrow each other, a column is the fallback field", () => {
    const { ctrl } = table();

    ctrl.filter(["disable", "available"], [
        definition("disable", "state", "state", "Disable"),
        definition("available", "state", "state", "Available")
    ]);
    assert.deepEqual(shown(ctrl), ["automation", "integration"]);

    ctrl.filter(["active", "content"], [
        definition("active", "state", "state", "Active"),
        definition("content", "kind", "kind", "content")
    ]);
    assert.deepEqual(shown(ctrl), ["calendar", "poll"]);

    ctrl.filter(["disable", "content"], [
        definition("disable", "state", "state", "Disable"),
        definition("content", "kind", "kind", "content")
    ]);
    assert.deepEqual(shown(ctrl), ["-"], "an empty result says so instead of leaving the body blank");
});

test("the search narrows within the filter, and a filter without a field is left to the server", () => {
    const { ctrl } = table();

    ctrl.filter(["active"], [definition("active", "state", "state", "Active")]);
    ctrl.search("poll");
    assert.deepEqual(shown(ctrl), ["poll"]);

    ctrl.search("automation");
    assert.deepEqual(shown(ctrl), ["-"]);

    ctrl.search("");
    ctrl.filter(["mine"], [{ id: "mine", group: null, field: null, value: null }]);
    assert.deepEqual(shown(ctrl), ["calendar", "automation", "integration", "poll"], "a filter the table cannot evaluate hides nothing");
});

test("a selected row the filter hides is no longer selected", () => {
    const { ctrl } = table();

    ctrl.selectRow("automation");
    ctrl.filter(["active"], [definition("active", "state", "state", "Active")]);

    assert.equal(ctrl.getSelectedRow(), null);
});

test("a grouped table leaves out the groups the filter empties", () => {
    const { ctrl } = table();

    ctrl.setGroup({ field: "kind" });
    ctrl.filter(["disable"], [definition("disable", "state", "state", "Disable")]);

    ctrl._store.flush();
    const body = ctrl._body.children.map((el) => el.classList.contains("wx-table-group") ? "[" + el.dataset.group + "]" : el._dataRowRef?.id);
    assert.deepEqual(body, ["[platform]", "automation"]);
});

test("a quickbar button filters the bound table through the bind, without a subclass", async () => {
    const rt = loadWebUi({
        browser: true,
        extraFiles: ["webexpress.webui.button.js", "webexpress.webui.quickbar.js", "webexpress.webui.table.js", "bind/default.js", "action/default.js"]
    });

    // the bar of the scope, with one button per state as the server renders it
    const bar = rt.document.createElement("div");
    bar.id = "bar";
    bar.setAttribute("data-wx-quickbar-scope", "plugin-state");
    // the stub keeps dataset and attributes apart; a browser mirrors one in the other
    bar.dataset.wxQuickbarScope = "plugin-state";
    for (const state of ["Active", "Disable", "Available"]) {
        const button = rt.document.createElement("button");
        button.id = "plugin-state-" + state;
        button.classList.add("wx-quickfilter-button");
        button.textContent = state;
        button.dataset.wxPrimaryAction = "filter";
        button.dataset.wxPrimaryGroup = "plugin-state";
        button.dataset.wxPrimaryExclusive = "true";
        button.dataset.wxPrimaryField = "state";
        button.dataset.wxPrimaryValue = state;
        bar.appendChild(button);
    }
    rt.document.body.appendChild(bar);
    new rt.wx.QuickbarCtrl(bar);

    const { element, ctrl } = table({ rt, host: { "data-wx-bind": "quickbar", "data-wx-quickbar-scope": "plugin-state" } });
    element.dataset.wxQuickbarScope = "plugin-state";
    rt.wx.Binds.get("quickbar").bind(element, { getInstanceByElement: (el) => (el === element ? ctrl : null) });

    const chip = (state) => bar.querySelectorAll("button").find((b) => b.dataset.wxFilterId === "plugin-state-" + state);
    const click = (state) => rt.wx.Actions.get("filter").execute(chip(state), "wxPrimary", rt.wx.Controller, { preventDefault() { } });

    click("Available");
    assert.deepEqual(shown(ctrl), ["integration"]);

    // exclusive within the group: the next state replaces the first
    click("Active");
    assert.deepEqual(shown(ctrl), ["calendar", "poll"]);

    click("Active");
    assert.deepEqual(shown(ctrl), ["calendar", "automation", "integration", "poll"]);
});

test("a quickfilter inserted after the page loaded keeps its field and value", () => {
    const rt = loadWebUi({ browser: true });
    const button = rt.document.createElement("button");
    button.id = "late-active";
    button.textContent = "Active";
    Object.assign(button.dataset, {
        wxPrimaryAction: "filter",
        wxPrimaryGroup: "state",
        wxPrimaryExclusive: "true",
        wxPrimaryField: "state",
        wxPrimaryValue: "Active"
    });
    rt.document.body.appendChild(button);

    // the mutation observer registers it the same way the page load does
    rt.wx.Controller._registerQuickfilterElement(button);

    const definition = rt.wx.FilterRegistry.getFilterConfig("late-active");
    assert.strictEqual(definition.field, "state");
    assert.strictEqual(definition.value, "Active");
    assert.strictEqual(definition.group, "state");
    assert.strictEqual(definition.exclusive, true);
});
