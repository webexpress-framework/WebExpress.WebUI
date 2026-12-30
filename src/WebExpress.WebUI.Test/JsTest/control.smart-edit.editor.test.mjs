/**
 * Runs an inline edit whose field is the real WYSIWYG editor through the insertion of an
 * add-on: the dialog of the add-ons stands on the body, outside the edited element, and the
 * edit has to survive the clicks in it for the add-on to reach the value.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadEditor } from "./editor.runtime.mjs";

/**
 * Presses the pointer on an element, as it reaches the document.
 * @param {object} runtime - The runtime.
 * @param {object} target - The element.
 */
function press(runtime, target) {
    const path = [];
    for (let node = target; node; node = node.parentNode) path.push(node);
    runtime.document.dispatchEvent({ type: "mousedown", target, composedPath: () => path, stopPropagation() { }, preventDefault() { } });
}

test("an add-on chosen in the dialog of the editor reaches the value of the edit", () => {
    const runtime = loadEditor({
        html: "<p>Before</p>",
        files: ["editor/addons.js", "editor/addons/default.js", "webexpress.webui.content.js", "webexpress.webui.smartedit.js"]
    });
    const { document, editor, host, wx } = runtime;
    const element = document.createElement("div");

    // the read view would build the controls of the document, which it holds none of here
    wx.Controller.createInstances = () => { };
    element.appendChild(host);
    document.body.appendChild(element);

    const edit = new wx.SmartEditCtrl(element);
    edit._startEditing(element);
    runtime.flush();
    assert.ok(element.querySelector("form"), "the edit is open");

    const plugin = editor._addonPlugin;
    plugin._openModal(editor, "_selectionModal", "editor-addon", "Add-ons");
    const dialog = plugin._selectionModal.element;
    assert.equal(element.contains(dialog), false, "the dialog stands outside the edited element");

    press(runtime, dialog.querySelector(".submit-btn"));
    assert.ok(element.querySelector("form"), "choosing an add-on keeps the edit open");

    plugin._insertAddon(wx.EditorAddOns.get("note-box"), {});
    assert.match(edit._getEditorValue(element), /note-box/, "the add-on is part of the value that is saved");

    press(runtime, document.body);
    assert.ok(element.querySelector("form"), "a click beside the edit does not end it either");
});
