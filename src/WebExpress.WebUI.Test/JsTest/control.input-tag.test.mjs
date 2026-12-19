/**
 * Headless contract test for the InputTagCtrl control (wx-webui-input-tag).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi, keyEvent } from "./harness.mjs";
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.input.tag.js",
    selector: "wx-webui-input-tag",
    ctrl: "InputTagCtrl"
});

test("input tag paints a tag in the color it brought", () => {
    // arrange
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.input.tag.js"] });
    const element = rt.createElement("div");
    const ctrl = new rt.wx.InputTagCtrl(element);

    // act
    ctrl.value = [{ value: "Backend", color: "#0d6efd" }, "plain"];

    // validation
    const chips = element.querySelectorAll("li");
    assert.equal(ctrl.value, "Backend;plain");
    assert.match(chips[0].style.cssText, /background-color: #0d6efd/);
    assert.ok(!chips[0].classList.contains("wx-tag-primary"));
    assert.ok(chips[1].classList.contains("wx-tag-primary"));
    ctrl.destroy();
});

test("input tag refuses a color that carries further declarations", () => {
    // arrange
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.input.tag.js"] });
    const element = rt.createElement("div");
    const ctrl = new rt.wx.InputTagCtrl(element);

    // act
    ctrl.value = [{ value: "x", color: "red; position: fixed" }];

    // validation
    const chip = element.querySelector("li");
    assert.ok(!String(chip.style.cssText || "").includes("position"));
    assert.ok(chip.classList.contains("wx-tag-primary"));
    ctrl.destroy();
});

test("input tag removes the last tag on backspace through _removeTag", () => {
    // arrange
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.input.tag.js"] });
    const element = rt.createElement("div");
    element.setAttribute("data-value", "a;b");
    const ctrl = new rt.wx.InputTagCtrl(element);
    const removed = [];
    const original = ctrl._removeTag.bind(ctrl);
    ctrl._removeTag = (tag) => { removed.push(tag); original(tag); };

    // act
    ctrl._input.dispatchEvent(keyEvent("Backspace"));

    // validation
    assert.deepEqual(removed, ["b"]);
    assert.equal(ctrl.value, "a");
    ctrl.destroy();
});
