/**
 * Headless contract test for the PasswordChangeCtrl control (wx-webui-password-change).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle.
 */
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.password.change.js",
    selector: "wx-webui-password-change",
    ctrl: "PasswordChangeCtrl"
});
