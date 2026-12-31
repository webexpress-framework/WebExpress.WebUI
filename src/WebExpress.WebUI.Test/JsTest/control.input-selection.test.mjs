/**
 * Headless contract test for the InputSelectionCtrl control (wx-webui-input-selection).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle.
 */
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.input.selection.js",
    selector: "wx-webui-input-selection",
    ctrl: "InputSelectionCtrl"
});

import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";

/**
 * Builds a selection with two named groups and a divider between them.
 */
function grouped() {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.input.selection.js"] });
    const host = rt.createElement("div");
    rt.document.body.appendChild(host);
    const ctrl = new rt.wx.InputSelectionCtrl(host);
    ctrl.options = [
        { type: "header", content: "Fruit" },
        { id: "apple", label: "Apple", content: "Apple" },
        { id: "pear", label: "Pear", content: "Pear" },
        { type: "divider" },
        { type: "header", content: "Vegetables" },
        { id: "leek", label: "Leek", content: "Leek" },
        { type: "divider" },
        { id: "salt", label: "Salt", content: "Salt" }
    ];
    return { rt, ctrl };
}

/**
 * Returns the menu rows as a compact shape: "H" for a header, "-" for a divider, the id of an option.
 */
function shape(ctrl) {
    return [...ctrl._dropdownoptions.querySelectorAll("li")].map(li =>
        li.classList.contains("dropdown-header") ? "H" : li.classList.contains("dropdown-divider") ? "-" : li.dataset.id);
}

test("the full menu keeps every header and divider", () => {
    const { ctrl } = grouped();
    assert.deepEqual(shape(ctrl), ["H", "apple", "pear", "-", "H", "leek", "-", "salt"]);
});

test("a filter that empties a group takes its header and the divider with it", () => {
    const { ctrl } = grouped();
    ctrl._filterInput.value = "le";
    ctrl.render();
    // "Apple" and "Leek" match; the fruit group keeps its header, the vegetables keep theirs,
    // and the divider before the now empty tail is gone
    assert.deepEqual(shape(ctrl), ["H", "apple", "-", "H", "leek"]);

    ctrl._filterInput.value = "salt";
    ctrl.render();
    assert.deepEqual(shape(ctrl), ["salt"], "no group is left, so no caption and no rule remains");
});

test("choosing the last option of a group removes its header from the menu", () => {
    const { ctrl } = grouped();
    ctrl.value = ["leek"];
    assert.deepEqual(shape(ctrl), ["H", "apple", "pear", "-", "salt"]);
});

test("a preset value leaves the arrow, not the remove button of its chip, opening the menu", () => {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.input.selection.js"] });
    const host = rt.createElement("div");
    const item = rt.createElement("div");
    item.setAttribute("id", "de");
    item.classList.add("wx-selection-item");
    item.dataset.label = "Germany";
    host.appendChild(item);
    // the stub keeps dataset apart from the attributes, so the value is handed over through it
    host.dataset.value = "de";
    rt.document.body.appendChild(host);

    const ctrl = new rt.wx.InputSelectionCtrl(host);

    const menuId = ctrl._dropdownmenu.id;
    assert.ok(ctrl._selection.querySelector(".wx-chip-remove"), "the preset value is shown as a removable chip");
    assert.equal(host.querySelector(".wx-selection-trigger").getAttribute("popovertarget"), menuId);
    assert.equal(ctrl._selection.querySelector(".wx-chip-remove").getAttribute("popovertarget"), null);
});

/**
 * Clicks the menu row of an option the way the delegated listener on the option list sees it.
 */
function pick(ctrl, id) {
    const row = [...ctrl._dropdownoptions.querySelectorAll("li.dropdown-item")].find(li => li.dataset.id === id);
    ctrl._dropdownoptions.dispatchEvent({ type: "click", target: row.querySelector("button"), stopPropagation() { } });
}

test("picking in a single choice replaces the value with one announcement and hands focus back to the arrow", () => {
    const { rt, ctrl } = grouped();
    ctrl.value = ["apple"];
    const announced = [];
    ctrl._element.addEventListener(rt.wx.Event.CHANGE_VALUE_EVENT, e => announced.push(JSON.parse(JSON.stringify(e.detail.value))));
    const trigger = ctrl._element.querySelector(".wx-selection-trigger");
    let focused = false;
    trigger.focus = () => { focused = true; };

    pick(ctrl, "pear");

    assert.deepEqual(JSON.parse(JSON.stringify(ctrl.value)), ["pear"]);
    assert.deepEqual(announced, [["pear"]], "no empty value is announced on the way");
    assert.ok(focused, "the arrow takes the focus back once the menu closes");
});

test("picking in a multiple choice adds to the value", () => {
    const { ctrl } = grouped();
    ctrl.multiSelect = true;
    ctrl.value = ["apple"];

    pick(ctrl, "leek");

    assert.deepEqual(JSON.parse(JSON.stringify(ctrl.value)), ["apple", "leek"]);
});

/**
 * Builds a selection with many options in two groups.
 */
function long() {
    const { rt, ctrl } = grouped();
    const items = [{ type: "header", content: "First" }];
    for (let i = 0; i < 25; i++) { items.push({ id: "a" + i, label: "Alpha " + i }); }
    items.push({ type: "divider" }, { type: "header", content: "Second" });
    for (let i = 0; i < 40; i++) { items.push({ id: "b" + i, label: "Beta " + i }); }
    ctrl.options = items;
    return { rt, ctrl };
}

test("a long list shows its first entries and says that the search finds the others", () => {
    const { ctrl } = long();
    const rows = [...ctrl._dropdownoptions.querySelectorAll("li")];

    assert.equal(ctrl._dropdownoptions.querySelectorAll("li.dropdown-item").length, 25);
    assert.ok(rows.at(-1).classList.contains("wx-selection-more"), "the hint ends the list");
    assert.equal(rows.at(-2).dataset.id, "a24", "no caption or rule is left dangling before it");

    ctrl._filterInput.value = "beta 39";
    ctrl.render();
    assert.deepEqual([...ctrl._dropdownoptions.querySelectorAll("li.dropdown-item")].map(x => x.dataset.id), ["b39"], "an entry far down is found");
    assert.equal(ctrl._dropdownoptions.querySelector(".wx-selection-more"), null, "nothing is left out any more");
});

test("the number of entries shown at once can be set", () => {
    const { ctrl } = long();
    ctrl.maxItems = 3;
    assert.equal(ctrl._dropdownoptions.querySelectorAll("li.dropdown-item").length, 3);
});

test("a disabled selection opens no menu, keeps its chip and is not posted", () => {
    const { ctrl } = grouped();
    ctrl.value = ["apple"];
    ctrl.disabled = true;

    assert.equal(ctrl._trigger.disabled, true);
    assert.equal(ctrl._selection.querySelector(".wx-chip-remove"), null);
    assert.equal(ctrl._hidden.disabled, true);

    ctrl.disabled = false;
    assert.equal(ctrl._trigger.disabled, false);
    assert.equal(ctrl._hidden.disabled, false);
});

/**
 * Creates the stand-in of a native select inside a form and records the changes it announces.
 * The DOM stub does not bubble, so what is held back is checked by the stopped event itself.
 */
function choice(options) {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.input.selection.js"] });
    const form = rt.createElement("form");
    rt.document.body.appendChild(form);
    const heard = [];
    const element = rt.wx.InputSelectionCtrl.create(options);
    element.addEventListener("change", (event) => heard.push([event.type, event.bubbles]));
    form.appendChild(element);
    return { rt, element, heard, ctrl: rt.wx.Controller.getInstanceByElement(element) };
}

test("create answers like a select: the first choice is chosen unless a value says otherwise", () => {
    assert.equal(choice({ choices: ["a", "b"] }).element.value, "a");
    assert.equal(choice({ choices: ["a", "b"], value: "b" }).element.value, "b");
    assert.equal(choice({ choices: [{ value: "1", text: "One" }], value: 1 }).element.value, "1", "a number is compared as text");
    assert.equal(choice({ choices: [{ value: "a", disabled: true }, { value: "b" }] }).element.value, "b");
});

test("create takes the choice without a value as the empty state", () => {
    const { element, ctrl } = choice({ choices: [{ value: "", text: "Nobody" }, { value: "a", text: "Ann" }], value: "a" });

    assert.equal(ctrl._dropdownoptions.querySelectorAll("li.dropdown-item").length, 0, "the empty choice is no entry of the menu");
    assert.ok(ctrl._selection.querySelector(".wx-chip-remove"), "removing the entry is the way back to it");
    element.value = "";
    assert.equal(element.value, "");
    assert.equal(ctrl._selection.textContent, "Nobody");
});

test("create announces a choice of the user by one change and keeps everything else inside", () => {
    const { rt, element, heard, ctrl } = choice({ choices: ["a", "b"] });

    element.value = "b";
    assert.deepEqual(heard, [], "a value written by code is no choice");

    for (const type of ["input", "change", rt.wx.Event.CHANGE_FILTER_EVENT]) {
        let stopped = false;
        element.dispatchEvent({ type, target: ctrl._filterInput, stopPropagation() { stopped = true; } });
        assert.ok(stopped, `${type} of the search field stays inside`);
    }
    heard.length = 0;

    pick(ctrl, "a");
    assert.equal(element.value, "a");
    assert.deepEqual(heard, [["change", true]]);
});

test("create groups its choices and gives the label the button to point at", () => {
    const { element, ctrl } = choice({ id: "who", choices: [{ value: "g", text: "Team", group: "Groups" }, { value: "x", text: "Free" }, { value: "h", text: "Crew", group: "Groups" }], value: "x" });

    assert.deepEqual(shape(ctrl), ["H", "g", "h"]);
    assert.equal(element.querySelector(".wx-selection-trigger").id, "who");
});

test("create with stickySelection chooses nothing by itself and decides whether an entry can be removed", () => {
    const kept = choice({ choices: ["a", "b"], stickySelection: true, placeholder: "Choose" });
    assert.equal(kept.element.value, "");
    assert.equal(kept.ctrl._selection.textContent, "Choose");
    kept.element.value = "gone";
    assert.equal(kept.element.value, "", "a value no choice names is none");
    pick(kept.ctrl, "b");
    assert.equal(kept.element.value, "b");
    assert.equal(kept.ctrl._selection.querySelector(".wx-chip-remove"), null);

    const free = choice({ choices: ["a", "b"], stickySelection: false, value: "a" });
    assert.ok(free.ctrl._selection.querySelector(".wx-chip-remove"));
    free.element.choices = ["b"];
    assert.equal(free.element.value, "", "no other entry takes the place of one that is gone");
});

test("create with search hands on the term and shows the answer unfiltered", () => {
    const terms = [];
    const { element, heard, ctrl } = choice({ choices: ["a"], stickySelection: false, search: (term) => terms.push(term) });

    ctrl._filterInput.value = "room";
    ctrl._filterInput.dispatchEvent({ type: "input", stopPropagation() { } });
    assert.deepEqual(terms, ["room"]);

    element.choices = [{ value: "1", text: "Found by its class" }];
    assert.deepEqual(shape(ctrl), ["1"]);
    ctrl._clearFilter();
    assert.deepEqual(terms, ["room", ""]);
    assert.deepEqual(heard, [], "a search is no choice");
});

test("create with multiple chooses several entries in their order and none by itself", () => {
    const { element, heard, ctrl } = choice({ choices: ["a", "b", "c"], multiple: true });

    assert.equal(element.value, "", "nothing is chosen by itself");
    pick(ctrl, "c");
    pick(ctrl, "a");
    assert.equal(element.value, "c;a");
    assert.deepEqual([...element.values], ["c", "a"]);
    assert.equal(heard.length, 2);

    element.value = "b;gone;a";
    assert.deepEqual([...element.values], ["b", "a"], "what no choice names is left out");
    element.choices = ["a", "b"];
    assert.equal(element.value, "b;a", "new choices keep what is chosen");
    assert.equal(ctrl._selection.querySelectorAll(".wx-chip-remove").length, 2);
});
