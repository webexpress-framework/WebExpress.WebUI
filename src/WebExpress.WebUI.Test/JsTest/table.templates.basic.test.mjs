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

test("combo renders a searchable selection with the embedded options in edit mode", () => {
    const rt = loadRuntime();
    // the renderer output is what is under test here, not the inline edit around it
    rt.wx.SmartEditCtrl = class { };
    const options = JSON.stringify([
        { value: "developer", text: "Developer" },
        { value: "designer", text: "Designer" }
    ]);

    const node = render(rt, "combo", "designer", { editable: true, options: options });
    const ctrl = node.firstChild._wx_controller;

    assert.ok(ctrl instanceof rt.wx.InputSelectionCtrl);
    assert.deepEqual(Array.from(ctrl.options, (x) => x.id), ["developer", "designer"]);
    assert.deepEqual(Array.from(ctrl.value), ["designer"], "the current value is preselected");
    assert.equal(ctrl.stickySelection, true, "a cell without an empty choice always holds a value");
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

test("chip shows the label and the color of its item, and an unknown value as it is", () => {
    const rt = loadRuntime();
    const items = JSON.stringify([{ id: "done", label: "Done", color: "success" }]);

    const known = render(rt, "chip", "done", { items });
    assert.equal(known.firstChild.textContent, "Done");
    assert.ok(known.firstChild.classList.contains("wx-table-chip-success"));

    const unknown = render(rt, "chip", "R&D; <b>x</b>", { items, color: "info", solid: true });
    assert.equal(unknown.childNodes.length, 1, "a string is one chip");
    assert.equal(unknown.firstChild.textContent, "R&D; <b>x</b>");
    assert.ok(unknown.firstChild.classList.contains("text-bg-info"));
});

test("chip puts the chips behind the text and shows a text without chips plainly", () => {
    const rt = loadRuntime();
    const node = render(rt, "chip", { text: "KEY", chips: ["a", "b"] });

    assert.deepEqual(Array.from(node.childNodes).map((x) => x.textContent), ["KEY", "a", "b"]);
    assert.equal(render(rt, "chip", { text: "KEY", chips: [] }), "KEY");
    assert.equal(render(rt, "chip", null), "");
});

test("chip shows the picture or the icon of a chip that describes itself in place of the dot", () => {
    const rt = loadRuntime();
    const node = render(rt, "chip", [{ text: "Release", image: "/release.svg" }, { text: "<b>x</b>", icon: "star", color: "info" }, { text: "Plain" }, { text: "" }]);
    const [release, star, plain] = Array.from(node.childNodes);

    assert.equal(node.childNodes.length, 3, "a chip without a text is left out");
    assert.equal(release.firstChild.tagName, "IMG");
    assert.equal(release.firstChild.src, "/release.svg");
    assert.equal(release.textContent, "Release");
    assert.ok(release.classList.contains("wx-table-chip-pictured"));
    assert.ok(star.firstChild.classList.contains("wx-icon-light-star"));
    assert.ok(star.classList.contains("wx-table-chip-info"));
    assert.equal(star.textContent, "<b>x</b>");
    assert.ok(!plain.classList.contains("wx-table-chip-pictured"));
});

test("chip takes a hex color of the application for dot and frame", () => {
    const rt = loadRuntime();
    const items = JSON.stringify([{ id: "a", label: "A", color: "#FFC300" }, { id: "b", label: "B", color: "red;x" }]);

    const custom = render(rt, "chip", "a", { items, solid: true }).firstChild;
    assert.ok(custom.classList.contains("wx-table-chip-custom"));
    assert.equal(custom.style["--wx-chip-color"], "#FFC300");
    assert.ok(render(rt, "chip", "b", { items }).firstChild.classList.contains("wx-table-chip-redx"));
});

test("check takes another icon and label", () => {
    const rt = loadRuntime();
    const node = render(rt, "check", true, { icon: "star", label: "Favorite" });

    assert.equal(node.getAttribute("aria-label"), "Favorite");
    assert.ok(node.firstChild.classList.contains("wx-icon-light-star"));
});

test("datetime writes the moment in the time zone and the pattern of the column", () => {
    const rt = loadRuntime();
    const value = "2026-12-31T23:16:54Z";

    const node = render(rt, "datetime", value, { timeZone: "Europe/Berlin", format: "dd.MM.yyyy", seconds: "true" });
    assert.equal(node.tagName, "TIME");
    assert.equal(node.getAttribute("datetime"), "2026-12-31T23:16:54.000Z");
    assert.match(node.textContent, /^01\.01\.2027 /, "midnight passed in the zone");
    assert.match(node.textContent, /16:54/);

    assert.equal(render(rt, "datetime", value, { timeZone: "UTC", format: "yyyy-MM-dd", show: "date" }).textContent, "2026-12-31");
    assert.equal(render(rt, "datetime", value, { timeZone: "UTC", format: "d/M/yy", show: "date" }).textContent, "31/12/26");
    assert.doesNotThrow(() => render(rt, "datetime", value, { timeZone: "No/Where" }));
    assert.equal(render(rt, "datetime", "never"), "never", "no moment is shown as it is");
    assert.equal(render(rt, "datetime", null), "");
});

test("datetime tells how long ago with the moment in the tooltip", () => {
    const rt = loadRuntime();
    const value = new Date(Date.now() - 3 * 3600 * 1000 - 5000).toISOString();
    const node = render(rt, "datetime", value, { relative: "true", format: "yyyy-MM-dd" });

    assert.match(node.textContent, /3/);
    assert.match(node.title, /^\d{4}-\d\d-\d\d /);
});

test("code shows the value as text", () => {
    const rt = loadRuntime();
    const node = render(rt, "code", "Key = \"<b>\"");

    assert.equal(node.tagName, "CODE");
    assert.equal(node.textContent, "Key = \"<b>\"");
    assert.equal(render(rt, "code", ""), "");
});

test("link opens http and relative addresses only", () => {
    const rt = loadRuntime();

    const outside = render(rt, "link", "https://example.org/a");
    assert.equal(outside.getAttribute("href"), "https://example.org/a");
    assert.equal(outside.getAttribute("target"), "_blank");
    assert.equal(outside.getAttribute("rel"), "noopener noreferrer");

    const inside = render(rt, "link", "/kleenestar/search");
    assert.equal(inside.tagName, "A");
    assert.equal(inside.getAttribute("target"), null);

    for (const address of ["javascript:alert(1)", " java\tscript:alert(1)", "data:text/html,x"]) {
        assert.equal(render(rt, "link", address), address.trim(), "stays a text");
    }
});

test("avatar shows a person the cell names itself", () => {
    const rt = loadRuntime();
    const seen = [];
    rt.wx.AvatarCtrl = { create: (person) => { seen.push(person); return rt.document.createElement("span"); } };

    render(rt, "avatar", { text: "Ada", image: "/ada.png" });
    assert.deepEqual(seen, [{ name: "Ada", image: "/ada.png" }]);
    assert.equal(render(rt, "avatar", { text: "" }), "");
});
