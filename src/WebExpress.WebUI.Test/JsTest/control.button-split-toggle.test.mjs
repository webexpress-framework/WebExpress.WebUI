/**
 * Headless contract test for the ButtonSplitToggleCtrl control (wx-webui-button-split-toggle).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle. The
 * focused tests below cover the hover text, which says what a click does next.
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.button.split.toggle.js",
    selector: "wx-webui-button-split-toggle",
    ctrl: "ButtonSplitToggleCtrl",
    deps: ["webexpress.webui.button.js"]
});

/**
 * Loads a runtime with the split toggle available and builds one toggle.
 * @param {string|null} title - A hover text of the author's own, or null for none.
 * @returns {{ rt: object, element: object, ctrl: object }} The runtime, the element and the control.
 */
function loadToggle(title) {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.button.js", "webexpress.webui.button.split.toggle.js"] });
    const element = rt.document.createElement("button");
    if (title) {
        element.dataset.title = title;
    }
    rt.document.body.appendChild(element);
    const ctrl = new rt.wx.ButtonSplitToggleCtrl(element);
    return { rt, element, ctrl };
}

test("wx-webui-button-split-toggle names what a click does next", () => {
    const { element, ctrl } = loadToggle(null);
    const expandedTitle = element.title;
    assert.ok(expandedTitle, "the open pane offers to collapse");

    ctrl.collapsed = true;
    assert.ok(element.title, "the collapsed pane offers to expand");
    assert.notEqual(element.title, expandedTitle, "the hover text follows the state");
    assert.equal(element.getAttribute("aria-expanded"), "false", "and so does the state a reader hears");
});

test("wx-webui-button-split-toggle keeps a hover text of the author's own", () => {
    const { element, ctrl } = loadToggle("Navigation");

    ctrl.collapsed = true;
    assert.equal(element.title, "Navigation", "the author's text wins in both states");
});
