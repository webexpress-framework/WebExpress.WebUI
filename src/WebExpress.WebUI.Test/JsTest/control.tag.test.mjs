/**
 * Headless contract test for the TagCtrl control (wx-webui-tag).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.tag.js",
    selector: "wx-webui-tag",
    ctrl: "TagCtrl"
});

test("tag paints a tag in the color it brought", () => {
    // arrange
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.tag.js"] });
    const element = rt.createElement("div");
    const ctrl = new rt.wx.TagCtrl(element);

    // act
    ctrl.value = [{ value: "Frontend", color: "#6f42c1" }, { value: "none" }];

    // validation
    const chips = element.querySelectorAll("li");
    assert.equal(chips.length, 2);
    assert.match(chips[0].style.cssText, /background-color: #6f42c1/);
    assert.ok(chips[1].classList.contains("wx-tag-primary"));
    ctrl.destroy();
});

test("tag draws a changed color again without announcing a change of value", () => {
    // arrange
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.tag.js"] });
    const element = rt.createElement("div");
    const ctrl = new rt.wx.TagCtrl(element);
    ctrl.value = ["a"];
    let changes = 0;
    ctrl._dispatch = () => { changes++; };

    // act
    ctrl.value = [{ value: "a", color: "#198754" }];

    // validation
    assert.equal(changes, 0);
    assert.match(element.querySelector("li").style.cssText, /background-color: #198754/);
    ctrl.destroy();
});
