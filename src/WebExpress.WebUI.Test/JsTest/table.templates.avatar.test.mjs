/**
 * Tests for the "avatar" table cell template in templates/default.js: a column of people,
 * drawn with the avatar control (AvatarCtrl) rather than as plain text.
 *
 * Run with Node 18 or newer from the JsTest folder:
 *   node --test
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";

/**
 * Loads the runtime with the avatar control and the default table templates.
 * @returns {object} The loaded runtime.
 */
function loadRuntime() {
    const rt = loadWebUi({
        browser: true,
        extraFiles: [
            "webexpress.webui.avatar.js",
            "webexpress.webui.input.selection.js",
            "webexpress.webui.selection.js",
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
 * Renders one cell through the avatar template.
 * @param {object} rt - The loaded runtime.
 * @param {string} value - The cell value.
 * @param {object} opts - The renderer options.
 * @returns {object} The rendered node (or empty string).
 */
function render(rt, value, opts = {}) {
    const tmpl = rt.wx.TableTemplates.get("avatar");
    assert.ok(tmpl, "the avatar template is registered");
    return tmpl.fn(value, null, { id: "row1" }, {}, "col", opts);
}

const OPTIONS = JSON.stringify([
    { value: "", text: "" },
    { value: "1", text: "Isabel Costa", image: "/avatar/isabel.png" },
    { value: "2", text: "Owen van Dijk" }
]);

test("a read-only person is drawn by the avatar control", () => {
    const rt = loadRuntime();

    const node = render(rt, "1", { options: OPTIONS });
    const avatar = node.firstChild;

    assert.ok(avatar.classList.contains("wx-avatar"), "the avatar control took the host over");
    assert.equal(avatar.querySelector(".wx-avatar-name").textContent, "Isabel Costa");
    assert.equal(avatar.querySelector(".wx-avatar-thumb").style.borderRadius, "50%", "the avatar is round");
});

test("a person without a picture shows the initials of first and last name", () => {
    const rt = loadRuntime();

    const node = render(rt, "2", { options: OPTIONS });

    assert.equal(node.querySelector(".wx-avatar-initials").textContent, "OD");
});

test("an empty read-only cell stays empty", () => {
    const rt = loadRuntime();

    assert.equal(render(rt, "", { options: OPTIONS }), "");
});

test("an editable cell offers the people in the selection input, with picture or initials", () => {
    const rt = loadRuntime();
    rt.wx.SmartEditCtrl = class { };

    const node = render(rt, "1", { editable: true, options: OPTIONS });
    const editor = node.firstChild;
    const ctrl = editor._wx_controller;

    assert.ok(ctrl instanceof rt.wx.InputSelectionCtrl, "the people are offered by the selection input");
    assert.ok(editor.classList.contains("wx-avatar-selection"), "the stylesheet draws the pictures round");
    assert.equal(editor.dataset.avatar, "true");
    assert.deepEqual(ctrl.options.map((o) => o.id), ["1", "2"], "the empty entry is no person");
    assert.equal(ctrl.options[0].image, "/avatar/isabel.png");
    assert.ok(ctrl.options[1].content.includes("wx-avatar-selection-initials"), "a person without a picture is listed with the initials");
    assert.ok(ctrl.options[1].content.includes(">OD<"));
    assert.deepEqual(ctrl.value, ["1"], "the current person is chosen");
});

test("the read view of the inline edit shows the chosen person as an avatar", () => {
    const rt = loadRuntime();

    const node = render(rt, "1", { editable: true, options: OPTIONS });

    assert.ok(node.querySelector(".wx-avatar"), "the avatar control draws the person");
    assert.equal(node.querySelector(".wx-avatar-name").textContent, "Isabel Costa");
});
