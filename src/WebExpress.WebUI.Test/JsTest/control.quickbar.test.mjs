/**
 * Headless contract test for the QuickbarCtrl control (wx-webui-quickbar).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle. The
 * focused tests below cover the optional icon and badge visuals of the filter
 * items and the multi-select count badge.
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.quickbar.js",
    selector: "wx-webui-quickbar",
    ctrl: "QuickbarCtrl"
});

/**
 * Loads a runtime with the button control available, because the quickfilter
 * rebuilds its chips through webexpress.webui.ButtonCtrl.
 * @returns {object} The loaded runtime.
 */
function loadQuickfilter() {
    return loadWebUi({ browser: true, extraFiles: ["webexpress.webui.button.js", "webexpress.webui.quickbar.js"] });
}

/**
 * Builds a static one-click filter button carrying the given data attributes.
 * @param {object} rt - The loaded runtime.
 * @param {string} id - The filter id.
 * @param {string} label - The button label.
 * @param {object} data - The dataset entries (icon, badge, ...).
 * @returns {object} The button element.
 */
function filterButton(rt, id, label, data = {}) {
    const btn = rt.document.createElement("button");
    btn.id = id;
    btn.classList.add("wx-quickfilter-button");
    btn.textContent = label;
    for (const [key, value] of Object.entries(data)) {
        btn.dataset[key] = value;
    }
    return btn;
}

test("wx-webui-quickbar renders the icon and badge of a static button chip", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(filterButton(rt, "status", "Status", { icon: "fas fa-home", badge: "42" }));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    const icon = host.querySelector("i.fa-home");
    assert.ok(icon, "the chip renders the icon element");

    const badge = host.querySelector(".wx-quickfilter-badge");
    assert.ok(badge, "the chip renders the badge element");
    assert.equal(badge.textContent, "42", "the badge carries the count");
});

test("wx-webui-quickbar applies the badge color class and style", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(filterButton(rt, "classed", "Classed", { badge: "3", badgeColor: "text-bg-danger" }));
    host.appendChild(filterButton(rt, "styled", "Styled", { badge: "7", badgeStyle: "background:#7c3aed;" }));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    const badges = host.querySelectorAll(".wx-quickfilter-badge");
    assert.equal(badges.length, 2, "both chips carry a badge");

    const classed = badges.find((b) => b.classList.contains("text-bg-danger"));
    assert.ok(classed, "the system color lands as a css class on the badge");

    const styled = badges.find((b) => (b.style.cssText || "").includes("#7c3aed"));
    assert.ok(styled, "the user color lands as an inline style on the badge");
});

test("wx-webui-quickbar colors a chip through its class and accent", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(filterButton(rt, "system", "System", { color: "btn-success" }));
    host.appendChild(filterButton(rt, "user", "User", { colorValue: "#7c3aed" }));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    const system = host.querySelector("#system");
    assert.ok(system.classList.contains("btn-success"), "the system color class lands on the chip");

    const user = host.querySelector("#user");
    assert.equal(user.style.getPropertyValue("--wx-quickfilter-accent"), "#7c3aed", "the user color feeds the chip accent");
});

test("wx-webui-quickbar omits the badge when no badge text is authored", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(filterButton(rt, "plain", "Plain"));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    assert.equal(host.querySelectorAll(".wx-quickfilter-badge").length, 0, "a chip without a badge stays unchanged");
});

test("wx-webui-quickbar renders the badge of a dropdown option", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");

    const dropdown = rt.document.createElement("div");
    dropdown.id = "sprint";
    dropdown.classList.add("wx-quickfilter-dropdown");
    dropdown.dataset.text = "Sprint";

    const option = rt.document.createElement("button");
    option.id = "sprint-current";
    option.classList.add("wx-quickfilter-dropdown-option");
    option.dataset.text = "Current";
    option.dataset.badge = "14";
    option.dataset.badgeColor = "text-bg-danger";
    dropdown.appendChild(option);

    host.appendChild(dropdown);
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    const badge = host.querySelector(".wx-quickfilter-dropdown-menu .wx-quickfilter-badge");
    assert.ok(badge, "the rebuilt option carries the badge");
    assert.equal(badge.textContent, "14", "the badge carries the count");
    assert.ok(badge.classList.contains("text-bg-danger"), "the badge carries the color class");
});

/**
 * Builds a chip that creates a new filter, carrying the given data attributes.
 * @param {object} rt - The loaded runtime.
 * @param {string} id - The chip id.
 * @param {object} data - The dataset entries (text, icon, ...).
 * @returns {object} The chip element.
 */
function addChip(rt, id, data = {}) {
    const chip = rt.document.createElement("button");
    chip.id = id;
    chip.classList.add("wx-quickfilter-add");
    chip.dataset.wxPrimaryAction = "modal";
    chip.dataset.wxPrimaryTarget = "#newfilter";
    for (const [key, value] of Object.entries(data)) {
        chip.dataset[key] = value;
    }
    return chip;
}

test("wx-webui-quickbar renders the add chip with its action and the plus default", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(addChip(rt, "newfilter", { text: "New filter" }));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    const chip = host.querySelector("#newfilter");
    assert.ok(chip, "the add chip is rebuilt");
    assert.ok(chip.classList.contains("wx-quickfilter-add"), "the chip keeps its add class");
    assert.ok(chip.classList.contains("wx-quickfilter-btn-chip"), "the chip looks like the other chips");
    assert.ok(chip.textContent.includes("New filter"), "the chip carries the authored label");
    assert.ok(chip.querySelector("i.wx-icon-light-plus"), "the chip falls back to the plus icon");
    assert.equal(chip.dataset.wxPrimaryTarget, "#newfilter", "the authored action survives the rebuild");
});

test("wx-webui-quickbar labels an icon-only add chip for assistive technology", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(addChip(rt, "newfilter"));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    const chip = host.querySelector("#newfilter");
    assert.ok(chip.getAttribute("aria-label"), "an icon-only chip announces its action");
});

test("wx-webui-quickbar keeps the add chip trailing the active filter chips", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(addChip(rt, "newfilter"));
    host.appendChild(filterButton(rt, "status", "Status"));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    rt.wx.FilterRegistry.registerFilters([{ id: "loose", name: "Loose" }]);
    rt.wx.FilterRegistry.activate("loose");

    const row = host.querySelector("div");
    const last = row.children[row.children.length - 1];
    assert.equal(last.id, "newfilter", "the add chip stays at the end of the bar");
});

test("wx-webui-quickbar does not treat the add chip as a filter", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(addChip(rt, "newfilter"));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    assert.ok(!rt.wx.FilterRegistry.getFilterConfig("newfilter"), "the add chip is not registered as a filter");

    const chip = host.querySelector("#newfilter");
    assert.ok(!chip.classList.contains("active"), "the add chip never shows active");
});

test("wx-webui-quickbar shows the multi-select selection count as a badge", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");

    const multi = rt.document.createElement("div");
    multi.id = "tags";
    multi.classList.add("wx-quickfilter-multiselect");
    multi.dataset.text = "Tags";

    for (const id of ["tag-bug", "tag-feature"]) {
        const option = rt.document.createElement("button");
        option.id = id;
        option.classList.add("wx-quickfilter-dropdown-option");
        option.dataset.text = id;
        option.dataset.wxPrimaryGroup = "tags";
        multi.appendChild(option);
    }

    host.appendChild(multi);
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    // no selection: the toggle shows the plain label without a badge
    let toggle = host.querySelector(".wx-quickfilter-dropdown-toggle");
    assert.ok(toggle, "the multi-select renders a toggle");
    assert.equal(toggle.querySelectorAll(".wx-quickfilter-badge").length, 0, "no badge while nothing is selected");

    // selecting an option re-renders the bar and the count appears as a badge
    rt.wx.FilterRegistry.activate("tag-bug");

    toggle = host.querySelector(".wx-quickfilter-dropdown-toggle");
    const badge = toggle.querySelector(".wx-quickfilter-badge");
    assert.ok(badge, "the selection count renders as a badge");
    assert.equal(badge.textContent, "1", "the badge carries the selection count");

    const label = toggle.querySelector("span");
    assert.ok(!label.textContent.includes("(1)"), "the count no longer piggybacks on the label text");
});

test("wx-webui-quickbar announces a definition change so bound controls refresh", () => {
    const rt = loadQuickfilter();
    const seen = [];
    rt.document.addEventListener(rt.wx.Event.CHANGE_FILTER_DEFINITION_EVENT, (e) => seen.push(e.detail));

    rt.wx.FilterRegistry.defineFilter({ id: "mine", name: "Mine", custom: true, criteria: "author:me" }, "bar");
    assert.equal(seen.length, 1, "defining a filter is announced");
    assert.equal(seen[0].origin, "bar", "the origin travels along so the causing control skips its own event");

    const config = rt.wx.FilterRegistry.getFilterConfig("mine");
    assert.equal(config.custom, true, "the registry keeps the user-defined flag");
    assert.equal(config.criteria, "author:me", "the registry keeps the opaque criteria");

    rt.wx.FilterRegistry.activate("mine");
    rt.wx.FilterRegistry.undefineFilter("mine", "bar");

    assert.equal(seen.length, 2, "removing a filter is announced");
    assert.equal(rt.wx.FilterRegistry.getFilterConfig("mine"), null, "the definition is gone");
    assert.ok(!rt.wx.FilterRegistry.getActiveFilters().includes("mine"), "a removed filter is no longer active");
});

test("wx-webui-quickbar stops following filter changes once it is destroyed", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(filterButton(rt, "status", "Status"));
    rt.document.body.appendChild(host);
    const ctrl = new rt.wx.QuickbarCtrl(host);
    let renders = 0;
    ctrl.render = () => { renders++; };

    rt.document.dispatchEvent(new rt.sandbox.CustomEvent(rt.wx.Event.CHANGE_FILTER_EVENT, { detail: { scope: "" } }));
    assert.equal(renders, 1, "a live bar follows the registry");

    ctrl.destroy();
    rt.document.dispatchEvent(new rt.sandbox.CustomEvent(rt.wx.Event.CHANGE_FILTER_EVENT, { detail: { scope: "" } }));
    assert.equal(renders, 1, "a destroyed bar leaves no listener on the document behind");
});

test("wx-webui-quickbar leaves an application filter without an options menu", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(filterButton(rt, "status", "Status"));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    assert.equal(host.querySelectorAll(".wx-quickfilter-menu-toggle").length, 0, "an authored filter carries no menu");
});

test("wx-webui-quickbar keeps the authored action on a rebuilt add chip", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    host.appendChild(addChip(rt, "newfilter"));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);

    // the framework ships no editor; the chip carries the modal action the
    // application authored, so the framework's action mechanism opens its dialog
    const chip = host.querySelector("#newfilter");
    assert.equal(chip.dataset.wxPrimaryAction, "modal", "the chip keeps the authored action");
    assert.equal(chip.dataset.wxPrimaryTarget, "#newfilter", "the chip keeps the authored target");
});

test("wx-webui-quickbar puts the authored edit action on a user-defined chip", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");

    const prototype = rt.document.createElement("div");
    prototype.classList.add("wx-quickfilter-edit-action");
    prototype.dataset.wxPrimaryAction = "modal";
    prototype.dataset.wxPrimaryTarget = "#filtereditor";
    prototype.dataset.wxPrimaryUri = "/games";
    host.appendChild(prototype);
    rt.document.body.appendChild(host);

    const ctrl = new rt.wx.QuickbarCtrl(host);

    rt.wx.FilterRegistry.defineFilter({ id: "mine", name: "Mine", custom: true });
    ctrl._staticButtonConfigs = [];
    const container = rt.document.createElement("div");
    const chip = rt.document.createElement("button");
    chip.id = "mine";
    container.appendChild(ctrl._withCustomMenu(chip, { id: "mine", custom: true }));

    const edit = container.querySelectorAll(".dropdown-item")[0];
    assert.equal(edit.dataset.wxPrimaryAction, "modal", "the entry carries the authored action");
    assert.equal(edit.dataset.wxPrimaryTarget, "#filtereditor", "the entry carries the authored target");
    assert.equal(edit.dataset.wxPrimaryUri, "/games?id=mine", "the uri names the filter being edited");
    assert.equal(edit.dataset.wxFilter, "mine", "the entry names the filter it edits");
});

test("wx-webui-quickbar offers no edit entry without an authored edit action", () => {
    const rt = loadQuickfilter();
    const host = rt.document.createElement("div");
    rt.document.body.appendChild(host);

    const ctrl = new rt.wx.QuickbarCtrl(host);

    const container = rt.document.createElement("div");
    const chip = rt.document.createElement("button");
    chip.id = "mine";
    container.appendChild(ctrl._withCustomMenu(chip, { id: "mine", custom: true }));

    const items = container.querySelectorAll(".dropdown-item");
    assert.equal(items.length, 1, "only the removal is offered");
});

test("quickfilter options are native popovers and retain a multi-selection across rendering", async () => {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    const template = rt.createElement("div");
    template.id = "states";
    template.className = "wx-quickfilter-multiselect";
    template.dataset.text = "States";
    const option = rt.createElement("span");
    option.className = "wx-quickfilter-dropdown-option";
    option.id = "open-state";
    option.dataset.text = "Open";
    template.appendChild(option);
    host.appendChild(template);
    rt.document.body.appendChild(host);
    const ctrl = new rt.wx.QuickbarCtrl(host);
    const menu = host.querySelector("[popover]");
    const button = host.querySelector("[popovertarget]");
    assert.ok(menu);
    assert.equal(menu.matches(":popover-open"), false);
    assert.equal(button.getAttribute("popovertarget"), menu.id);
    menu.showPopover();
    ctrl.render();
    await Promise.resolve();
    assert.equal(host.querySelector("[popover]").matches(":popover-open"), true);
    host.querySelector("[popover]").hidePopover();
    ctrl.render();
    await Promise.resolve();
    assert.equal(host.querySelector("[popover]").matches(":popover-open"), false);
});

/**
 * Builds an arrange item (quicksort, quickgroup or quickhierarchy) as the server renders it.
 * @param {object} rt - The loaded runtime.
 * @param {string} kind - "quicksort", "quickgroup" or "quickhierarchy".
 * @param {Array<object>} options - The options: { id, label, field, dir, parent }.
 * @returns {object} The item element.
 */
function arrangeItem(rt, kind, options) {
    const item = rt.createElement("div");
    item.className = "wx-" + kind;
    for (const o of options) {
        const option = rt.createElement("button");
        option.className = "wx-" + kind + "-option";
        option.setAttribute("data-id", o.id);
        for (const name of ["field", "dir", "parent", "section"]) {
            if (o[name]) {
                option.setAttribute("data-" + name, o[name]);
            }
        }
        option.textContent = o.label;
        item.appendChild(option);
    }
    return item;
}

test("arrange items offer their options in the scope and render as chips naming the active one", () => {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    host.setAttribute("data-wx-quickbar-scope", "board");
    host.appendChild(arrangeItem(rt, "quicksort", [{ id: "prio", label: "Priority", field: "priority", dir: "desc" }]));
    host.appendChild(arrangeItem(rt, "quickgroup", [{ id: "owner", label: "Assignee", field: "assignee" }]));
    host.appendChild(arrangeItem(rt, "quickhierarchy", [{ id: "deps", label: "Dependencies", parent: "blockedBy" }]));
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);
    const registry = rt.wx.ArrangeRegistry.forElement(host);

    assert.equal(registry.getOptions("sort")[0].field, "priority");
    assert.equal(registry.getOptions("hierarchy")[0].parent, "blockedBy");
    const chip = (kind) => Array.from(host.querySelectorAll(".dropdown")).find((wrap) => wrap.classList.contains("wx-" + kind));
    assert.ok(chip("quicksort") && chip("quickgroup") && chip("quickhierarchy"), "each item renders as a chip");
    assert.equal(host.querySelectorAll(".wx-quickfilter-dropdown-toggle.active").length, 0, "nothing is arranged yet");

    registry.set("group", "owner");

    const toggle = chip("quickgroup").querySelector(".wx-quickfilter-dropdown-toggle");
    assert.ok(toggle.classList.contains("active"), "the bar re-renders on the change of its scope");
    assert.match(toggle.textContent, /Assignee/);
});

/**
 * Adds a hidden action prototype to an arrange item, as the server renders it.
 * @param {object} rt - The loaded runtime.
 * @param {object} item - The arrange item.
 * @param {string} css - The class naming the action.
 * @param {string} uri - The action uri.
 */
function arrangeAction(rt, item, css, uri) {
    const prototype = rt.createElement("div");
    prototype.classList.add(css);
    prototype.dataset.wxPrimaryAction = "modal";
    prototype.dataset.wxPrimaryUri = uri;
    item.appendChild(prototype);
}

test("an arrange item offers to create options and to edit the ones the user defined", () => {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    const item = arrangeItem(rt, "quickhierarchy", [{ id: "parent", label: "Parent" }]);
    arrangeAction(rt, item, "wx-quickbar-arrange-add", "/paths/add");
    arrangeAction(rt, item, "wx-quickbar-arrange-edit", "/paths/edit?view=issues");
    host.appendChild(item);
    rt.document.body.appendChild(host);

    rt.wx.ArrangeRegistry.defineOptions("hierarchy", [{ id: "mine", label: "Mine", custom: true }]);
    const ctrl = new rt.wx.QuickbarCtrl(host);
    ctrl._items[0].optionIds.push("mine");
    ctrl.render();

    const add = host.querySelector(".wx-quickbar-arrange-add-entry");
    assert.ok(add, "the menu offers to create a hierarchy");
    assert.equal(add.dataset.wxPrimaryUri, "/paths/add");

    const edits = host.querySelectorAll(".wx-quickbar-arrange-custom .wx-quickbar-arrange-action");
    assert.equal(edits.length, 1, "only the user's own option can be edited");
    assert.equal(edits[0].dataset.wxPrimaryUri, "/paths/edit?view=issues&id=mine");

    edits[0].click();
    assert.equal(rt.wx.ArrangeRegistry.get("hierarchy"), null, "editing an option does not choose it");
});

test("the entries of an arrange item let the click through to their action", () => {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    const item = arrangeItem(rt, "quickhierarchy", [{ id: "parent", label: "Parent" }]);
    arrangeAction(rt, item, "wx-quickbar-arrange-add", "/paths/add");
    arrangeAction(rt, item, "wx-quickbar-arrange-edit", "/paths/edit");
    host.appendChild(item);
    rt.document.body.appendChild(host);

    rt.wx.ArrangeRegistry.defineOptions("hierarchy", [{ id: "mine", label: "Mine", custom: true }]);
    const ctrl = new rt.wx.QuickbarCtrl(host);
    ctrl._items[0].optionIds.push("mine");
    ctrl.render();

    // a browser runs the target's capturing listeners in a pass of their own; a stop there
    // skips the bubbling listener of the action that opens the dialog (the stub runs every
    // listener regardless, so the test asks for the stop itself)
    for (const selector of [".wx-quickbar-arrange-add-entry", ".wx-quickbar-arrange-custom .wx-quickbar-arrange-action"]) {
        let stopped = false;
        host.querySelector(selector).dispatchEvent({ type: "click", stopPropagation() { stopped = true; } });
        assert.equal(stopped, false, `the click on ${selector} reaches its action`);
    }

    assert.equal(rt.wx.ArrangeRegistry.get("hierarchy"), null, "running an action chooses no option");
});

/**
 * Builds a hierarchy chip with options under two sections and renders its bar.
 * @param {object} [attributes] - Further attributes of the item.
 * @returns {{rt: object, host: object, ctrl: object}} The runtime, the bar and its controller.
 */
function sectionedChip(attributes = {}) {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    const item = arrangeItem(rt, "quickhierarchy", [
        { id: "parent", label: "Parent and child", section: "Built-in" },
        { id: "deps", label: "Dependencies", section: "Built-in" },
        { id: "mine", label: "My path", section: "My paths" },
        { id: "team", label: "Team path", section: "Shared with me" }
    ]);
    for (const [name, value] of Object.entries(attributes)) {
        item.setAttribute(name, value);
    }
    host.appendChild(item);
    rt.document.body.appendChild(host);

    return { rt, host, ctrl: new rt.wx.QuickbarCtrl(host) };
}

/**
 * Reads the menu of a chip as the sequence a user sees: headings in brackets, entries by text.
 * @param {object} host - The bar.
 * @returns {Array<string>} The headings and entries.
 */
function menuOutline(host) {
    const list = host.querySelector(".wx-quickbar-arrange-menu .wx-quickfilter-dropdown-list");
    const outline = [];
    const walk = (node) => {
        for (const child of node.children || []) {
            if (child.classList.contains("wx-quickbar-arrange-section")) {
                outline.push("[" + child.textContent + "]");
            } else if (child.classList.contains("dropdown-item")) {
                outline.push(child.textContent.trim());
            } else {
                walk(child);
            }
        }
    };
    walk(list);
    return outline;
}

test("the menu of an arrange item lists its options under the sections they name", () => {
    const { host } = sectionedChip();

    assert.deepEqual(menuOutline(host), [
        "None",
        "[Built-in]", "Parent and child", "Dependencies",
        "[My paths]", "My path",
        "[Shared with me]", "Team path"
    ]);
    assert.equal(host.querySelector(".wx-quickfilter-dropdown-search"), null, "no search unless the item asks for one");
    assert.equal(host.querySelector(".wx-quickbar-arrange-favorite"), null, "no favorite toggles unless the item asks for them");
});

test("the search of an arrange item narrows its options and drops the empty sections", () => {
    const { host } = sectionedChip({ "data-searchable": "true" });
    const search = host.querySelector(".wx-quickfilter-dropdown-search input");
    assert.ok(search, "the menu carries a search field");

    search.value = "PATH";
    search.dispatchEvent({ type: "input" });
    assert.deepEqual(menuOutline(host), ["[My paths]", "My path", "[Shared with me]", "Team path"],
        "the search ignores case, hides none and the sections without a match");

    search.value = "nothing like it";
    search.dispatchEvent({ type: "input" });
    assert.ok(host.querySelector(".wx-quickbar-arrange-empty"), "a search without a match says so");

    search.value = "";
    search.dispatchEvent({ type: "input" });
    assert.equal(menuOutline(host)[0], "None", "an empty search lists everything again");
});

test("marking an option as favorite lists it first under its own section and is remembered", () => {
    const { rt, host } = sectionedChip({ "data-allow-favorites": "true" });
    const favoriteOf = (id) => Array.from(host.querySelectorAll(".wx-quickbar-arrange-favorite")).find((x) => x.dataset.option === id);

    assert.equal(host.querySelectorAll(".wx-quickbar-arrange-favorite").length, 4, "every option carries a favorite toggle");

    favoriteOf("team").click();

    assert.deepEqual(menuOutline(host), [
        "None",
        "[Favorites]", "Team path",
        "[Built-in]", "Parent and child", "Dependencies",
        "[My paths]", "My path"
    ]);
    assert.equal(favoriteOf("team").getAttribute("aria-pressed"), "true");
    assert.ok(rt.wx.ArrangeRegistry.isFavorite("hierarchy", "team"));
    assert.equal(rt.wx.ArrangeRegistry.get("hierarchy"), null, "a favorite toggle chooses no option");

    favoriteOf("team").click();
    assert.equal(menuOutline(host).includes("[Favorites]"), false, "without a favorite option the section goes");
    assert.equal(rt.wx.ArrangeRegistry.isFavorite("hierarchy", "team"), false);
});

test("the manage entry of an arrange item opens on the active option the user defined", () => {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    const item = arrangeItem(rt, "quickhierarchy", [{ id: "parent", label: "Parent" }]);
    arrangeAction(rt, item, "wx-quickbar-arrange-manage", "/paths?view=issues");
    host.appendChild(item);
    rt.document.body.appendChild(host);

    rt.wx.ArrangeRegistry.defineOptions("hierarchy", [{ id: "mine", label: "Mine", custom: true }]);
    const ctrl = new rt.wx.QuickbarCtrl(host);
    ctrl._items[0].optionIds.push("mine");
    ctrl.render();

    const manage = () => host.querySelector(".wx-quickbar-arrange-manage-entry");
    assert.ok(manage(), "the menu offers to manage the options");
    assert.equal(manage().dataset.wxPrimaryUri, "/paths?view=issues", "a built-in option opens the dialog on nothing");

    rt.wx.ArrangeRegistry.set("hierarchy", "mine");
    ctrl.render();
    assert.equal(manage().dataset.wxPrimaryUri, "/paths?view=issues&id=mine", "the user's own active option is opened");

    let stopped = false;
    manage().dispatchEvent({ type: "click", stopPropagation() { stopped = true; } });
    assert.equal(stopped, false, "the click reaches the action");
});

test("the switch of an arrange item lifts the arrangement and brings the last one back", () => {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    const item = arrangeItem(rt, "quickhierarchy", [{ id: "parent", label: "Parent" }, { id: "deps", label: "Dependencies" }]);
    item.setAttribute("data-toggle", "true");
    item.setAttribute("data-default", "parent");
    host.appendChild(item);
    rt.document.body.appendChild(host);

    new rt.wx.QuickbarCtrl(host);
    const registry = rt.wx.ArrangeRegistry;
    const switcher = () => host.querySelector(".wx-quickbar-arrange-switch");

    assert.equal(registry.get("hierarchy").id, "parent", "the default applies on the first visit");
    assert.equal(switcher().getAttribute("aria-checked"), "true");

    registry.set("hierarchy", "deps");
    switcher().click();
    assert.equal(registry.get("hierarchy"), null);
    assert.equal(switcher().getAttribute("aria-checked"), "false");

    switcher().click();
    assert.equal(registry.get("hierarchy").id, "deps", "the switch brings back the last choice");
});

test("reloading an arrange item adopts new options, drops deleted ones and activates one", async () => {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    const item = arrangeItem(rt, "quickhierarchy", [{ id: "parent", label: "Parent" }]);
    item.setAttribute("data-rest-uri", "/table");
    host.appendChild(item);
    rt.document.body.appendChild(host);

    let offered = [{ id: "old", label: "Old", custom: true }];
    const Ctrl = class extends rt.wx.QuickbarCtrl {
        _fetchArrangeOptions() {
            return Promise.resolve({ hierarchies: offered });
        }
    };
    const ctrl = new Ctrl(host);
    await new Promise((resolve) => setTimeout(resolve, 0));

    const registry = rt.wx.ArrangeRegistry;
    assert.deepEqual(registry.getOptions("hierarchy").map((x) => x.id), ["parent", "old"]);

    registry.set("hierarchy", "old");
    offered = [{ id: "new", label: "New", custom: true }];
    await ctrl.reloadArrange("hierarchy", "new");

    assert.deepEqual(registry.getOptions("hierarchy").map((x) => x.id), ["parent", "new"], "the authored option stays, the deleted one goes");
    assert.equal(registry.get("hierarchy").id, "new");
    assert.match(host.querySelector(".wx-quickhierarchy .wx-quickfilter-dropdown-toggle").textContent, /New/);
});

test("the sort chip chooses an order from its menu and reverses it with its own button", () => {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    host.appendChild(arrangeItem(rt, "quicksort", [{ id: "prio", label: "Priority", dir: "desc" }, { id: "title", label: "Title" }]));
    rt.document.body.appendChild(host);
    new rt.wx.QuickbarCtrl(host);
    const registry = rt.wx.ArrangeRegistry;

    const entries = () => Array.from(host.querySelectorAll(".dropdown-item"));
    assert.equal(entries().length, 3, "none plus the two orders");

    entries()[1].click();
    assert.equal(registry.get("sort").id, "prio");
    assert.equal(registry.get("sort").dir, "desc", "an order starts in its own direction");

    host.querySelector(".wx-quicksort-dir").click();
    assert.equal(registry.get("sort").dir, "asc");

    entries()[0].click();
    assert.equal(registry.get("sort"), null, "the first entry restores the original order");
    assert.equal(host.querySelector(".wx-quicksort-dir"), null, "without an order there is nothing to reverse");
});

test("a bar does not react to the arrangement of another scope and releases its listener", () => {
    const rt = loadQuickfilter();
    const host = rt.createElement("div");
    host.setAttribute("data-wx-quickbar-scope", "left");
    host.appendChild(arrangeItem(rt, "quickgroup", [{ id: "owner", label: "Assignee" }]));
    rt.document.body.appendChild(host);
    const ctrl = new rt.wx.QuickbarCtrl(host);
    let renders = 0;
    const render = ctrl.render.bind(ctrl);
    ctrl.render = () => { renders++; render(); };

    rt.wx.ArrangeRegistry.defineOptions("group", [{ id: "owner" }]);
    rt.wx.ArrangeRegistry.set("group", "owner");
    assert.equal(renders, 0, "the document-wide arrangement is not this bar's");

    ctrl.destroy();
    rt.wx.ArrangeRegistry.forElement(host).set("group", "owner");
    assert.equal(renders, 0, "a destroyed bar no longer listens");
});
