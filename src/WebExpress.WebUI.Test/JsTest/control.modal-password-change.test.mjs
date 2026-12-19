/**
 * Headless contract test for the ModalPasswordChangeCtrl control (wx-webui-modal-password-change).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle.
 * The dialog frames the password change control and derives from the modal,
 * so both load first.
 */
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.modal.password.change.js",
    selector: "wx-webui-modal-password-change",
    ctrl: "ModalPasswordChangeCtrl",
    deps: [
        "webexpress.webui.password.change.js",
        "webexpress.webui.modal.js"
    ]
});
