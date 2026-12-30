/**
 * Tests that an inline edit ends by its own buttons only. A click anywhere else - beside it,
 * in the dialog of its editor, on another field - keeps the edit open with what was typed.
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";

/**
 * Builds an inline edit over a text field.
 * @param {object} rt - The runtime.
 * @param {string} value - The value of the field.
 * @returns {object} The control and its host.
 */
function field(rt, value) {
    const host = rt.document.createElement("div");
    const input = rt.document.createElement("input");

    input.type = "text";
    input.value = value;
    host.appendChild(input);
    rt.document.body.appendChild(host);

    return { host, ctrl: new rt.wx.SmartEditCtrl(host) };
}

/**
 * Opens an inline edit and types into it.
 * @returns {Promise<object>} The runtime, the control and its host.
 */
async function edit() {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.smartedit.js"] });
    const { host, ctrl } = field(rt, "before");

    ctrl._startEditing(host);
    host.querySelector("input").value = "typed";

    // a listener an edit adds comes a tick later at the earliest
    await new Promise((resolve) => setTimeout(resolve, 5));

    return { rt, host, ctrl };
}

/**
 * Presses the pointer on an element, as it reaches the document.
 * @param {object} rt - The runtime.
 * @param {object} target - The element.
 */
function press(rt, target) {
    const path = [];

    for (let node = target; node; node = node.parentNode) {
        path.push(node);
    }

    for (const type of ["pointerdown", "mousedown", "touchstart", "click"]) {
        rt.document.dispatchEvent({ type, target, composedPath: () => path, stopPropagation() { }, preventDefault() { } });
    }
}

for (const [name, tag] of [["beside the edit", "div"], ["in a dialog of its editor", "dialog"]]) {
    test(`a click ${name} leaves the edit open`, async () => {
        const { rt, host } = await edit();
        const surface = rt.document.createElement(tag);

        rt.document.body.appendChild(surface);
        press(rt, surface);
        press(rt, rt.document.body);

        assert.ok(host.querySelector("form"), "the edit is open");
        assert.equal(host.querySelector("input").value, "typed", "and keeps what was typed");
    });
}

test("the cancel button ends the edit with the value from before", async () => {
    const { rt, host } = await edit();

    assert.equal(rt.wx.SmartEditCtrl.isEditing(host), true);
    host.querySelector(".wx-smart-edit-cancel").parentNode.dispatchEvent({ type: "click", preventDefault() { } });

    assert.equal(rt.wx.SmartEditCtrl.isEditing(host), false);
    assert.equal(host.textContent, "before");
});

test("two edits are open side by side and end on their own", async () => {
    const { rt, host } = await edit();
    const other = field(rt, "second");

    other.ctrl._startEditing(other.host);
    other.host.querySelector(".wx-smart-edit-cancel").parentNode.dispatchEvent({ type: "click", preventDefault() { } });

    assert.equal(other.host.querySelector("form"), null);
    assert.equal(host.querySelector("input").value, "typed");
});
