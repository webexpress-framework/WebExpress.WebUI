/**
 * Headless tests for what the framework does so that a page can be used without a pointer: the
 * actions a key reaches, where the focus starts in a dialog, and where it goes when what had it is
 * replaced, locked or closed.
 *
 * The stub neither moves the focus nor reports mutations, so the tests give focus() its effect on
 * activeElement and call the follow-up a mutation would trigger.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";

/**
 * Loads the framework with a focus that moves.
 */
function setup(...extraFiles) {
    const rt = loadWebUi({ browser: true, extraFiles });
    const base = Object.getPrototypeOf(rt.createElement("div"));
    base.focus = function () {
        rt.document.activeElement = this;
        for (let node = this; node; node = node.parentNode) { node.dispatchEvent?.({ type: "focusin", target: this }); }
    };
    return rt;
}

/**
 * Builds an element with attributes below a parent.
 */
function add(rt, parent, tag, attributes = {}, className = "") {
    const element = rt.createElement(tag);
    for (const [name, value] of Object.entries(attributes)) { element.setAttribute(name, value); }
    element.className = className;
    parent.appendChild(element);
    return element;
}

/**
 * Sends a key to an element and tells whether the page may still act on it.
 */
function press(element, key, extra = {}) {
    let prevented = false;
    element.dispatchEvent({ type: "keydown", key, target: element, preventDefault() { prevented = true; }, ...extra });
    return prevented;
}

test("an action on an anchor without an address is a button to the keyboard", () => {
    const rt = setup();
    let runs = 0;
    rt.wx.Actions.register("probe", { execute() { runs++; } });
    const anchor = add(rt, rt.document.body, "a", { "data-wx-primary-action": "probe" });
    rt.wx.Controller._registerWxEvents(anchor);

    assert.equal(anchor.getAttribute("role"), "button");
    assert.equal(anchor.getAttribute("tabindex"), "0");
    assert.equal(press(anchor, "Enter"), true);
    assert.equal(press(anchor, " "), true, "the space bar runs the action instead of scrolling the page");
    assert.equal(runs, 2);
    press(anchor, "Enter", { repeat: true });
    press(anchor, "Enter", { ctrlKey: true });
    press(anchor, "a");
    assert.equal(runs, 2, "a held key, a shortcut and any other key run nothing");
});

test("what the browser already operates, or a control operates itself, is left alone", () => {
    const rt = setup();
    rt.wx.Actions.register("probe", { execute() { } });
    const action = { "data-wx-primary-action": "probe" };
    const link = add(rt, rt.document.body, "a", { ...action, href: "/x" });
    const disabled = add(rt, rt.document.body, "a", { ...action, tabindex: "-1", "aria-disabled": "true" });
    const row = add(rt, rt.document.body, "div", action, "wx-list-item");
    const card = add(rt, rt.document.body, "div", { ...action, role: "group" }, "wx-tile-card");
    add(rt, card, "button");
    [link, disabled, row, card].forEach((element) => rt.wx.Controller._registerWxEvents(element));

    assert.equal(link.getAttribute("tabindex"), null);
    assert.equal(disabled.getAttribute("tabindex"), "-1", "a disabled link stays out of the tab order");
    assert.equal(row.getAttribute("tabindex"), null);
    assert.equal(card.getAttribute("role"), "group", "a card with controls is operated through them");
});

test("a card with an action is a button, an entry of a menu a menu item", () => {
    const rt = setup();
    rt.wx.Actions.register("probe", { execute() { } });
    const card = add(rt, rt.document.body, "div", { "data-wx-primary-action": "probe", role: "group" }, "wx-tile-card");
    const menu = add(rt, rt.document.body, "ul", { role: "menu" });
    const entry = add(rt, menu, "a", { "data-wx-primary-action": "probe" });
    [card, entry].forEach((element) => rt.wx.Controller._registerWxEvents(element));

    assert.equal(card.getAttribute("role"), "button");
    assert.equal(card.getAttribute("tabindex"), "0");
    assert.equal(entry.getAttribute("role"), "menuitem");
});

/**
 * Builds a dialog, optionally with fields in its body.
 */
function dialog(rt, ...fields) {
    const element = rt.createElement("dialog");
    const content = add(rt, element, "div", {}, "wx-modal-content");
    fields.forEach((attributes) => add(rt, content, "input", attributes));
    rt.document.body.appendChild(element);
    return new rt.wx.ModalCtrl(element);
}

test("a dialog starts at its first field", () => {
    const rt = setup("webexpress.webui.modal.js");
    const modal = dialog(rt, { type: "hidden", name: "id" }, { name: "title" }, { name: "other" });
    modal.show();
    assert.equal(rt.document.activeElement.getAttribute("name"), "title");
});

test("a dialog that asks for nothing starts at the button that leaves it", () => {
    const rt = setup("webexpress.webui.modal.js");
    const modal = dialog(rt);
    modal.show();
    assert.equal(rt.document.activeElement, modal._cancelButton);
});

test("a field that arrives later takes the focus until the reader acts", () => {
    const rt = setup("webexpress.webui.modal.js");
    const modal = dialog(rt);
    modal.show();
    const late = add(rt, modal._bodyDiv, "input", { name: "late" });
    modal._entry._follow();
    assert.equal(rt.document.activeElement, late);

    const earlier = rt.createElement("input");
    modal._bodyDiv.insertBefore(earlier, late);
    modal._entry._act({ type: "keydown" });
    modal._entry._follow();
    assert.equal(rt.document.activeElement, late, "the reader is not pulled out of a field in use");
});

test("a locked button keeps the start where it is and gets the focus back", () => {
    const rt = setup("webexpress.webui.modal.js");
    const modal = dialog(rt);
    modal.show();
    modal._cancelButton.disabled = true;
    modal._entry._follow();
    assert.equal(rt.document.activeElement, modal._cancelButton, "nothing better is there while the form loads");

    modal._cancelButton.disabled = false;
    const save = add(rt, modal._footerDiv, "button");
    modal._entry._act({ type: "keydown" });
    save.focus();
    save.disabled = true;
    rt.document.activeElement = rt.document.body;
    modal._entry._follow();
    assert.equal(rt.document.activeElement, rt.document.body, "the form is saving");
    save.disabled = false;
    modal._entry._follow();
    assert.equal(rt.document.activeElement, save);
});

test("a press beside every control takes the focus away on purpose", () => {
    const rt = setup("webexpress.webui.modal.js");
    const modal = dialog(rt, { name: "title" });
    modal.show();
    modal._entry._act({ type: "pointerdown" });
    rt.document.activeElement = rt.document.body;
    modal._entry._follow();
    assert.equal(rt.document.activeElement, rt.document.body);
});

test("a dialog that chose its start while it was shown keeps it", () => {
    const rt = setup("webexpress.webui.modal.js");
    const modal = dialog(rt, { name: "user" }, { name: "password" });
    const password = modal._bodyDiv.querySelectorAll("input")[1];
    modal._element.addEventListener(rt.wx.Event.MODAL_SHOW_EVENT, () => password.focus());
    modal.show();
    modal._entry._follow();
    assert.equal(rt.document.activeElement, password);
});

test("a dialog opened from a menu gives the focus back to the button of the menu", () => {
    const rt = setup("webexpress.webui.modal.js");
    const button = add(rt, rt.document.body, "button");
    const menu = add(rt, rt.document.body, "ul");
    const entry = add(rt, menu, "a", { href: "#" });
    rt.wx.NativeMenu.bind(button, menu);
    const modal = dialog(rt, { name: "title" });

    rt.wx.NativeMenu.show(menu);
    entry.focus();
    modal.show();
    rt.wx.NativeMenu.hide(menu);
    modal.hide();
    assert.equal(rt.document.activeElement, button);
});

test("a menu the server rendered walks with the arrow keys", () => {
    const rt = setup("webexpress.webui.native.js");
    const button = add(rt, rt.document.body, "button", { popovertarget: "menu" });
    const menu = add(rt, rt.document.body, "ul", { popover: "auto" }, "dropdown-menu");
    menu.id = "menu";
    const entry = add(rt, menu, "a", { href: "/x" });

    rt.wx.NativeMenu.adopt(menu);
    assert.equal(button.getAttribute("aria-controls"), "menu");
    button.dispatchEvent({ type: "keydown", key: "ArrowDown", target: button, currentTarget: button, preventDefault() { } });
    assert.equal(rt.document.activeElement, entry);

    const other = add(rt, rt.document.body, "div", { popover: "auto" }, "tooltip");
    other.id = "tip";
    rt.wx.NativeMenu.adopt(other);
    assert.equal(other.classList.contains("wx-native-menu"), false, "another popover is no menu");
});

test("paging by keyboard keeps the focus on the button that pages", () => {
    const rt = setup("webexpress.webui.pagination.js");
    const host = add(rt, rt.document.body, "div");
    host.dataset.total = "3";
    const pager = new rt.wx.PaginationCtrl(host);
    pager.updateState(0, 3);
    const named = (name) => Array.from(host.querySelectorAll("button")).find((button) => button.getAttribute("aria-label") === name);
    const next = host.querySelectorAll("button")[host.querySelectorAll("button").length - 1].getAttribute("aria-label");

    named(next).focus();
    pager.page = 1;
    assert.equal(rt.document.activeElement, named(next), "the new button stands in for the old one");
    pager.page = 2;
    assert.equal(rt.document.activeElement.getAttribute("aria-current"), "page", "at the end the arrow is locked");
});

test("a dark mode entry of a menu is checked or renamed, never pressed", () => {
    const rt = setup("bind/default.js");
    const menu = add(rt, rt.document.body, "ul", { role: "menu" });
    const renamed = add(rt, menu, "a", { role: "menuitem", "data-wx-bind-text-light": "Dark mode", "data-wx-bind-text-dark": "Light mode" });
    const plain = add(rt, menu, "a", { role: "menuitem" });
    const button = add(rt, rt.document.body, "button");
    const template = add(rt, rt.document.body, "div", {}, "wx-dropdown-item");
    [renamed, plain, button, template].forEach((element) => rt.wx.Binds.get("darkmode").bind(element, rt.wx.Controller));

    assert.equal(renamed.getAttribute("aria-pressed"), null);
    assert.equal(renamed.getAttribute("role"), "menuitem");
    assert.equal(plain.getAttribute("role"), "menuitemcheckbox");
    assert.equal(plain.getAttribute("aria-checked"), "false");
    assert.equal(button.getAttribute("aria-pressed"), "false");
    assert.equal(template.getAttribute("aria-pressed"), null, "the entry built from the template would inherit it");
});

test("choosing a tile by keyboard keeps the focus on the tile", () => {
    const rt = setup("webexpress.webui.input.tile.js");
    const host = add(rt, rt.document.body, "div");
    for (const id of ["a", "b"]) { add(rt, host, "div", {}, "wx-tile-card").dataset.id = id; }
    const picker = new rt.wx.InputTileCtrl(host);
    const card = (id) => Array.from(host.querySelectorAll(".wx-tile-card")).find((tile) => tile.dataset.tileId === id);

    const before = card("b");
    before.focus();
    press(before, "Enter");
    before.dispatchEvent({ type: "keyup", key: "Enter", target: before });
    assert.equal(picker.value, "b");
    assert.notEqual(card("b"), before, "the cards are drawn anew");
    assert.equal(rt.document.activeElement, card("b"));

    rt.document.activeElement = rt.document.body;
    picker.value = "a";
    assert.equal(rt.document.activeElement, rt.document.body, "a value set by a script takes no focus");
});
