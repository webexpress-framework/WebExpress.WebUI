/**
 * Headless tests for the marks of changed fields (docs/js/contract.md, Changed Fields):
 * webexpress.webui.ChangedFields gives the box of a form field whose value differs from its
 * baseline the class wx-changed, asks a control rather than the inputs it is built from, and
 * leaves boxes that are no fields of the form alone.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";

/**
 * Loads the runtime with the marker and a minimal value control that builds a box and a
 * search input of its own, like the selection does.
 * @returns {object} The runtime.
 */
function load() {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.changed.js"] });
    const Event = rt.wx.Event;

    class ValueCtrl extends rt.wx.Ctrl {
        constructor(element) {
            super(element);
            this._value = element.getAttribute("data-value") || "";
            this.box = rt.createElement("div");
            this.box.classList.add("form-control");
            this.search = rt.createElement("input");
            this.search.classList.add("form-control");
            this.box.appendChild(this.search);
            element.appendChild(this.box);
        }

        get value() {
            return this._value;
        }

        set value(value) {
            this._value = value == null ? "" : String(value);
            this._dispatch(Event.CHANGE_VALUE_EVENT, { value: this._value });
        }
    }

    rt.wx.Controller.registerClass("wx-test-value", ValueCtrl);
    return rt;
}

/**
 * Builds a form in the body.
 * @param {object} rt - The runtime.
 * @returns {HTMLElement} The form.
 */
function form(rt) {
    const el = rt.createElement("form");
    rt.document.body.appendChild(el);
    return el;
}

/**
 * Adds a native field to a parent.
 * @param {object} rt - The runtime.
 * @param {HTMLElement} parent - The parent.
 * @param {string} tag - The tag name.
 * @param {string} cls - The box class.
 * @param {string} [value=""] - The value.
 * @returns {HTMLElement} The field.
 */
function field(rt, parent, tag, cls, value = "") {
    const el = rt.createElement(tag);
    el.classList.add(cls);
    el.value = value;
    parent.appendChild(el);
    return el;
}

/**
 * Adds a control of the test class to a form and lets the controller create it.
 * @param {object} rt - The runtime.
 * @param {HTMLElement} parent - The form.
 * @param {string} [value] - The initial value.
 * @returns {object} The control.
 */
function control(rt, parent, value) {
    const host = rt.createElement("div");
    host.classList.add("wx-test-value");
    if (value) {
        host.setAttribute("data-value", value);
    }
    parent.appendChild(host);
    rt.wx.Controller.createInstances(host);
    return rt.wx.Controller.getInstanceByElement(host);
}

const marked = (el) => el.classList.contains("wx-changed");

test("a native field is marked once its value differs from the value it appeared with", () => {
    const rt = load();
    const f = form(rt);
    const rendered = field(rt, f, "input", "form-control", "Name");
    const empty = field(rt, f, "textarea", "form-control");

    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(rendered), false, "a rendered value is no change");
    assert.equal(marked(empty), false);

    rendered.value = "Other";
    empty.value = "Test";
    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(rendered), true);
    assert.equal(marked(empty), true);

    rendered.value = "Name";
    rendered.value = "Name";
    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(rendered), false, "a value changed back loses the mark");
});

test("a value written before a new baseline is no change", () => {
    const rt = load();
    const f = form(rt);
    const input = field(rt, f, "input", "form-control");
    rt.wx.ChangedFields.refresh(f);

    // what a form does after loading its fields
    input.value = "loaded";
    rt.wx.Field.markPristine(input);
    rt.wx.ChangedFields.refresh(f);

    assert.equal(marked(input), false);
});

test("a select is marked when another option is chosen", () => {
    const rt = load();
    const f = form(rt);
    const select = field(rt, f, "select", "form-select", "open");

    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(select), false);

    select.value = "closed";
    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(select), true);
});

test("a field outside a form, disabled or read only is not marked", () => {
    const rt = load();
    const outside = field(rt, rt.document.body, "input", "form-control");
    const f = form(rt);
    const disabled = field(rt, f, "input", "form-control");
    disabled.setAttribute("disabled", "");
    const readonly = field(rt, f, "input", "form-control");
    readonly.setAttribute("readonly", "");
    rt.wx.ChangedFields.refresh(rt.document.body);

    for (const el of [outside, disabled, readonly]) {
        el.value = "x";
    }
    rt.wx.ChangedFields.refresh(rt.document.body);

    assert.equal(marked(outside), false, "a search box is no field of a form");
    assert.equal(marked(disabled), false);
    assert.equal(marked(readonly), false);
});

test("the title input of a dialog header and a filter in a dropdown are not marked", () => {
    const rt = load();
    const f = form(rt);
    const title = field(rt, f, "input", "form-control");
    title.classList.add("wx-modal-title-input");
    const menu = rt.createElement("div");
    menu.classList.add("dropdown-menu");
    f.appendChild(menu);
    const filter = field(rt, menu, "input", "form-control");
    rt.wx.ChangedFields.refresh(f);

    title.value = "Copy";
    filter.value = "de";
    rt.wx.ChangedFields.refresh(f);

    assert.equal(marked(title), false);
    assert.equal(marked(filter), false);
});

test("the boxes of a control follow the control's value, not its inner inputs", () => {
    const rt = load();
    const f = form(rt);
    const ctrl = control(rt, f, "red");

    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(ctrl.box), false, "the value the control was created with is no change");

    ctrl.search.value = "typed filter text";
    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(ctrl.search), false, "the search text of a control is no change");

    ctrl.value = "green";
    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(ctrl.box), true);
    assert.equal(marked(ctrl.search), true, "every box of the control shows its change");
});

test("an input event judges the form of its target", async () => {
    const rt = load();
    const f = form(rt);
    const input = field(rt, f, "input", "form-control");
    rt.wx.ChangedFields.refresh(f);

    input.value = "Test";
    rt.document.dispatchEvent({ type: "input", target: input });
    await new Promise((resolve) => setTimeout(resolve, 5));

    assert.equal(marked(input), true);
});

test("a wysiwyg editor and the boxes inside it are not marked", () => {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.changed.js"] });

    // stands in for the editor: a field that reports itself changed
    class EditorCtrl extends rt.wx.Ctrl {
        get value() { return "{\"version\":1,\"doc\":{}}"; }
        set value(value) { }
        get dirty() { return true; }
    }
    rt.wx.Controller.registerClass("wx-webui-editor", EditorCtrl);

    const f = form(rt);
    const host = rt.createElement("div");
    host.classList.add("wx-webui-editor");
    host.classList.add("form-control");
    const panel = field(rt, host, "input", "form-control");
    f.appendChild(host);
    rt.wx.Controller.createInstances(host);
    rt.wx.ChangedFields.refresh(f);

    panel.value = "https://example.com";
    rt.wx.ChangedFields.refresh(f);

    assert.equal(marked(host), false);
    assert.equal(marked(panel), false, "an input of the editor's own is no field of the form");
});

test("an excluded control and an element marked off keep their boxes unmarked", () => {
    const rt = load();
    const f = form(rt);
    const ctrl = control(rt, f);
    const off = rt.createElement("div");
    off.setAttribute("data-wx-changed", "off");
    f.appendChild(off);
    const inside = field(rt, off, "input", "form-control");
    rt.wx.ChangedFields.refresh(f);

    ctrl.value = "red";
    inside.value = "x";
    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(ctrl.box), true);
    assert.equal(marked(inside), false);

    rt.wx.ChangedFields.exclude("wx-test-value");
    rt.wx.ChangedFields.refresh(f);
    assert.equal(marked(ctrl.box), false, "the mark is taken back");
});
