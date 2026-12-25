/**
 * Headless tests for the size slider of a picture and the switch property of the add-on dialog.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";
import { loadEditor } from "./editor.runtime.mjs";

test("the size slider keeps a width it cannot express until it is moved", () => {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.editor.image.size.js"] });
    const size = new rt.wx.EditorImageSize();

    size.width = "25%";
    assert.equal(size.input.value, "25");

    size.width = undefined;
    assert.equal(size.input.value, "0");
    assert.equal(size.width, undefined);

    size.input.value = "50";
    size.input.dispatchEvent({ type: "input" });
    assert.equal(size.width, "50%");

    size.input.value = "0";
    size.input.dispatchEvent({ type: "input" });
    assert.equal(size.width, "", "the left end is the original size");
});

test("a switch property is filled and read through its value", () => {
    const r = loadEditor({ files: ["editor/addons.js"] });
    const field = r.plugins.get("addons")._createPropertyInput({ type: "switch", on: "yes", off: "no" }, "numbered");

    field.value = "yes";
    assert.equal(field.querySelector("input").checked, true);
    field.querySelector("input").checked = false;
    assert.equal(field.value, "no");
});
