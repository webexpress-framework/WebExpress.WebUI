/**
 * Focused tests for the plain table cell templates in templates/default.js:
 * "text", "numeric" and "combo". They pin the option contract the REST
 * column template descriptors emit (colorCss, placeholder, min/max/step and
 * the embedded options JSON string), so a renamed option breaks here rather
 * than silently in the browser.
 *
 * Run with Node 18 or newer from the JsTest folder:
 *   node --test
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";

/**
 * Loads the runtime with the default table templates. The editable branches
 * end in a SmartEditCtrl, so the smartedit control is loaded and the sibling
 * input controls its read view walks over are stubbed, mirroring the other
 * template tests.
 * @returns {object} The loaded runtime.
 */
function loadRuntime() {
    const rt = loadWebUi({
        browser: true,
        extraFiles: [
            "webexpress.webui.smartedit.js",
            "templates/default.js"
        ]
    });

    for (const name of ["InputSelectionCtrl", "InputMoveCtrl", "InputCalendarCtrl", "InputDateCtrl", "InputTagCtrl", "InputRatingCtrl", "InputColorCtrl", "InputTrafficLightCtrl", "EditorCtrl"]) {
        if (!rt.wx[name]) { rt.wx[name] = class { }; }
    }

    return rt;
}

/**
 * Renders one cell through the registered template.
 * @param {object} rt - The loaded runtime.
 * @param {string} type - The template type to render.
 * @param {string} value - The cell value.
 * @param {object} opts - The renderer options.
 * @returns {object} The rendered node (or empty string).
 */
function render(rt, type, value, opts = {}) {
    const tmpl = rt.wx.TableTemplates.get(type);
    assert.ok(tmpl, `the "${type}" template is registered`);
    return tmpl.fn(value, null, { id: "row1" }, {}, "col", opts);
}

test("text renders a read-only span with the color class", () => {
    const rt = loadRuntime();
    const node = render(rt, "text", "Senior developer", { colorCss: "text-info" });

    const span = node.firstChild;
    assert.equal(span.tagName, "SPAN");
    assert.equal(span.textContent, "Senior developer");
    assert.ok(span.classList.contains("text-info"), "the colorCss option lands on the span");
});

test("text renders an input with placeholder and value in edit mode", () => {
    const rt = loadRuntime();
    // smartedit swaps the editor for its display view on construction; the
    // renderer output is what is under test here
    rt.wx.SmartEditCtrl = class { };
    const node = render(rt, "text", "Grace", { editable: true, placeholder: "Enter name" });

    const input = node.firstChild;
    assert.equal(input.tagName, "INPUT");
    assert.equal(input.value, "Grace");
    assert.equal(input.placeholder, "Enter name");
});

test("numeric renders the value read-only and honors the range in edit mode", () => {
    const rt = loadRuntime();
    // smartedit swaps the editor for its display view on construction; the
    // renderer output is what is under test here
    rt.wx.SmartEditCtrl = class { };

    const readOnly = render(rt, "numeric", "42", {});
    assert.equal(readOnly.firstChild.textContent, "42");

    const editable = render(rt, "numeric", "42", { editable: true, min: 0, max: 100, step: 5 });
    const input = editable.firstChild;
    assert.equal(input.tagName, "INPUT");
    assert.equal(input.getAttribute("min"), "0");
    assert.equal(input.getAttribute("max"), "100");
    assert.equal(input.getAttribute("step"), "5");
});

test("combo resolves the label from the embedded options JSON read-only", () => {
    const rt = loadRuntime();
    const options = JSON.stringify([
        { value: "developer", text: "Developer" },
        { value: "designer", text: "Designer" }
    ]);

    const matched = render(rt, "combo", "developer", { options: options });
    assert.equal(matched.textContent, "Developer", "a matching item shows its label");

    const unmatched = render(rt, "combo", "manager", { options: options });
    assert.equal(unmatched.textContent, "manager", "an unmatched value falls back to the raw value");
});

test("combo renders a select with the embedded options in edit mode", () => {
    const rt = loadRuntime();
    // the smartedit read view iterates select.options, which the headless dom
    // stub does not model; the renderer output is what is under test here
    rt.wx.SmartEditCtrl = class { };
    const options = JSON.stringify([
        { value: "developer", text: "Developer" },
        { value: "designer", text: "Designer" }
    ]);

    const node = render(rt, "combo", "designer", { editable: true, options: options });
    const select = node.firstChild;

    assert.equal(select.tagName, "SELECT");
    assert.equal(select.childNodes.length, 2);
    assert.equal(select.childNodes[0].value, "developer");
    assert.equal(select.childNodes[1].value, "designer");
    assert.equal(select.childNodes[1].selected, true, "the current value is preselected");
});

test("an editable tag cell keeps its editor when the last tag was removed", () => {
    const rt = loadRuntime();
    rt.wx.SmartEditCtrl = class { constructor(el) { el.classList.add("wx-smart-edit"); } };

    const node = render(rt, "tag", "", { editable: "true" });

    assert.notEqual(node, "", "the cell is not dropped");
    assert.ok(node.classList.contains("wx-smart-edit"), "so tags can be added again");
    assert.equal(render(rt, "tag", "", {}), "", "a read-only empty cell stays empty");
});

for (const type of ["date", "calendar"]) {
    test(`an editable ${type} cell without a value keeps its editor`, () => {
        const rt = loadRuntime();
        rt.wx.SmartEditCtrl = class { constructor(el) { el.classList.add("wx-smart-edit"); } };

        const node = render(rt, type, "", { editable: "true" });

        assert.notEqual(node, "", "the cell is not dropped");
        assert.ok(node.classList.contains("wx-smart-edit"), "so a date can be entered");
        assert.equal(render(rt, type, "", {}), "", "a read-only empty cell stays empty");
        assert.equal(render(rt, type, "", { editable: "false" }), "", "editable false reads as read-only");
    });
}

test("check shows a mark for every spelling of true", () => {
    const rt = loadRuntime();

    for (const value of ["True", "true", "1", true, 1, " TRUE "]) {
        const node = render(rt, "check", value);
        assert.equal(node.tagName, "SPAN", `${JSON.stringify(value)} renders the mark`);
        assert.ok(node.classList.contains("wx-table-check"));
        assert.equal(node.getAttribute("role"), "img");
        assert.equal(node.getAttribute("aria-label"), "Yes", "without a table the label falls back to English");

        const icon = node.firstChild;
        assert.equal(icon.tagName, "I");
        assert.ok(icon.classList.contains("wx-icon-light-check"), "the check icon of the active set");
        assert.equal(icon.getAttribute("aria-hidden"), "true");
    }
});

test("check leaves the cell empty for anything but true", () => {
    const rt = loadRuntime();

    for (const value of ["False", "false", "0", "", null, undefined, false, "yes"]) {
        assert.equal(render(rt, "check", value), "", `${JSON.stringify(value)} stays empty`);
    }
});

test("check labels the mark through the table's translation", () => {
    const rt = loadRuntime();
    const tmpl = rt.wx.TableTemplates.get("check");
    const table = { _i18n: (key, fallback) => key === "webexpress.webui:check.true" ? "Ja" : fallback };

    const node = tmpl.fn("True", table, { id: "row1" }, {}, "col", {});
    assert.equal(node.getAttribute("aria-label"), "Ja");
});
