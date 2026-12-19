/**
 * Guards the password change control and the dialog made of it.
 *
 * The control builds the fields the server's host asks for, checks what the browser can
 * check before anything is sent, posts the change as JSON and shows a refusal of the server
 * on the field it names. The dialog frames it the way the login dialog frames the login:
 * plain, with the submit button on the footer, and every opening starts empty.
 *
 * Run with Node 18 or newer from the JsTest folder:
 *   node --test
 */

import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";

const FILES = [
    "i18n/en.js",
    "webexpress.webui.password.change.js",
    "webexpress.webui.modal.js",
    "webexpress.webui.modal.password.change.js"
];

/**
 * Loads the runtime with the control, the modal and the dialog.
 * @returns {object} The loaded runtime.
 */
function load() {
    return loadWebUi({ browser: true, extraFiles: FILES });
}

/**
 * Mounts a control on its own.
 * @param {object} rt - The loaded runtime.
 * @param {object} [data] - The data attributes the server renders.
 * @returns {object} The controller and its host.
 */
function mountControl(rt, data = {}) {
    const host = rt.createElement("div");
    host.classList.add("wx-webui-password-change");
    for (const [name, value] of Object.entries(data)) {
        host.dataset[name] = value;
    }
    rt.document.body.appendChild(host);
    rt.wx.Controller.createInstances(host);

    return { host, ctrl: rt.wx.Controller.getInstanceByElement(host) };
}

/**
 * Mounts the dialog the way a page does, through the controller framework.
 * @param {object} rt - The loaded runtime.
 * @returns {object} The dialog controller and its hosts.
 */
function mountDialog(rt) {
    const host = rt.createElement("dialog");
    host.id = "pw";
    host.classList.add("wx-webui-modal-password-change");

    const header = rt.createElement("div");
    header.classList.add("wx-modal-header");
    header.textContent = "Change password";

    const content = rt.createElement("div");
    content.classList.add("wx-modal-content");

    const change = rt.createElement("div");
    change.id = "pw_change";
    change.classList.add("wx-webui-password-change");
    change.dataset.uri = "/api/password";
    content.appendChild(change);

    const footer = rt.createElement("div");
    footer.classList.add("wx-modal-footer");

    host.appendChild(header);
    host.appendChild(content);
    host.appendChild(footer);
    rt.document.body.appendChild(host);
    rt.wx.Controller.createInstances(host);

    return { host, change, ctrl: rt.wx.Controller.instanceMap.get(host) };
}

/**
 * Fills the fields and submits the form, then waits for the answer to be handled.
 * @param {object} ctrl - The password change controller.
 * @param {object} values - current, next and confirm.
 * @returns {Promise<void>} Settles once the submission is handled.
 */
async function submit(ctrl, values) {
    if (ctrl._currentInput) {
        ctrl._currentInput.value = values.current ?? "";
    }
    ctrl._newInput.value = values.next ?? "";
    ctrl._confirmInput.value = values.confirm ?? values.next ?? "";
    ctrl._form.dispatchEvent({ type: "submit", preventDefault() { } });
    await new Promise((resolve) => setImmediate(resolve));
}

test("the control builds three password fields that tell password managers what they hold", () => {
    const rt = load();
    const { host, ctrl } = mountControl(rt, { username: "alice", minimumLength: "10" });

    assert.ok(host.classList.contains("wx-password-change"), "on its own the host is the page card");
    assert.ok(host.querySelector(".card"), "with the card around the form");
    assert.match(host.querySelector("h2").textContent, /Change password/);

    assert.equal(ctrl._currentInput.autocomplete, "current-password");
    assert.equal(ctrl._newInput.autocomplete, "new-password");
    assert.equal(ctrl._confirmInput.autocomplete, "new-password");
    assert.equal(ctrl._newInput.getAttribute("aria-describedby"), ctrl._newInput.id + "-hint", "the length hint describes the field");

    const username = Array.from(ctrl._form.querySelectorAll("input")).find((x) => x.name === "username");
    assert.ok(username, "a hidden login name files the password under the account");
    assert.equal(username.value, "alice");
    assert.equal(username.autocomplete, "username");
});

test("without the current password the control asks only for the new one", () => {
    const rt = load();
    const { ctrl } = mountControl(rt, { requireCurrent: "false" });

    assert.equal(ctrl._currentInput, null);
    assert.equal(ctrl._inputs().length, 2);
});

test("what the browser can check is refused before anything is sent", async () => {
    const rt = load();
    const { ctrl } = mountControl(rt, { uri: "/api/password", minimumLength: "8" });

    let sent = 0;
    rt.wx.Transport.request = async () => { sent++; return { ok: true, data: { success: true } }; };

    await submit(ctrl, { current: "", next: "abcdefgh" });
    assert.ok(ctrl._currentInput.classList.contains("is-invalid"), "a missing current password is marked");

    await submit(ctrl, { current: "old-secret", next: "short" });
    assert.match(ctrl._errorContainer.textContent, /at least 8/);
    assert.ok(ctrl._newInput.classList.contains("is-invalid"));

    await submit(ctrl, { current: "old-secret", next: "abcdefgh", confirm: "abcdefgx" });
    assert.match(ctrl._errorContainer.textContent, /do not match/);
    assert.ok(ctrl._confirmInput.classList.contains("is-invalid"));

    await submit(ctrl, { current: "old-secret", next: "old-secret" });
    assert.match(ctrl._errorContainer.textContent, /differ/);

    assert.equal(sent, 0, "none of these reached the server");
});

test("the change is posted as JSON and a success reloads the page", async () => {
    const rt = load();
    const { ctrl } = mountControl(rt, { uri: "/api/password" });

    let request = null;
    let reloaded = 0;
    rt.sandbox.window.location.reload = () => reloaded++;
    rt.wx.Transport.request = async (url, init) => {
        request = { url, init };
        return { ok: true, data: { success: true, message: "Changed" } };
    };

    await submit(ctrl, { current: "old-secret", next: "new-secret" });

    assert.equal(request.url, "/api/password");
    assert.equal(request.init.method, "POST");
    assert.deepEqual(JSON.parse(request.init.body), { newPassword: "new-secret", confirmPassword: "new-secret", currentPassword: "old-secret" });
    assert.equal(reloaded, 1);
    assert.equal(ctrl._newInput.value, "", "no password waits in the fields");
});

test("a redirect named by the server is followed instead of a reload", async () => {
    const rt = load();
    const { ctrl } = mountControl(rt, { uri: "/api/password", redirect: "/home" });

    rt.sandbox.window.location.reload = () => assert.fail("no reload with a redirect");
    rt.wx.Transport.request = async () => ({ ok: true, data: { success: true } });

    await submit(ctrl, { current: "old-secret", next: "new-secret" });

    assert.equal(rt.sandbox.window.location.href, "/home");
});

test("a refusal of the server is shown on the field it names", async () => {
    const rt = load();
    const { ctrl } = mountControl(rt, { uri: "/api/password" });

    rt.sandbox.window.location.reload = () => assert.fail("a refusal does not reload");
    rt.wx.Transport.request = async () => ({
        ok: false,
        status: 422,
        data: { success: false, message: "The current password is not correct.", field: "currentPassword" },
        error: { kind: "http", status: 422 }
    });

    await submit(ctrl, { current: "wrong", next: "new-secret" });

    assert.equal(ctrl._errorContainer.hidden, false);
    assert.equal(ctrl._errorContainer.textContent, "The current password is not correct.");
    assert.ok(ctrl._currentInput.classList.contains("is-invalid"));
    assert.equal(ctrl._submitBtn.disabled, false, "the user may try again");
});

test("an answer that is no refusal of the server is reported generically", async () => {
    const rt = load();
    const { ctrl } = mountControl(rt, { uri: "/api/password" });

    rt.wx.Transport.request = async () => ({ ok: false, data: null, error: { kind: "network" } });

    await submit(ctrl, { current: "old-secret", next: "new-secret" });

    assert.match(ctrl._errorContainer.textContent, /could not be changed/);
});

test("without an address the control says so instead of sending", async () => {
    const rt = load();
    const { ctrl } = mountControl(rt);

    rt.wx.Transport.request = async () => assert.fail("nothing is sent without an address");

    await submit(ctrl, { current: "old-secret", next: "new-secret" });

    assert.match(ctrl._errorContainer.textContent, /No address/);
});

test("the dialog frames the control plain and takes its submit button onto the footer", () => {
    const rt = load();
    const { ctrl, change } = mountDialog(rt);

    assert.ok(ctrl instanceof rt.wx.ModalPasswordChangeCtrl);
    assert.ok(ctrl.change instanceof rt.wx.PasswordChangeCtrl);
    assert.equal(ctrl.change, rt.wx.Controller.getInstanceByElement(change), "the dialog holds the very control the framework mounted");

    assert.ok(change.classList.contains("wx-password-change-plain"), "the host is marked as framed");
    assert.equal(ctrl._bodyDiv.querySelector(".card"), null, "no card inside the dialog");
    assert.equal(ctrl._bodyDiv.querySelector("h2"), null, "no heading repeating the title bar");

    const bar = ctrl._footerDiv.children;
    assert.equal(bar[bar.length - 1], ctrl._cancelButton, "the cancelling action is rightmost");
    assert.equal(bar[bar.length - 2], ctrl.change._submitBtn, "the submit stands in front of it");
    assert.equal(ctrl.change._submitBtn.getAttribute("form"), "pw_change-form", "a click on the footer still submits the form");

    const glyph = ctrl.change._submitBtn.firstChild;
    assert.equal(glyph.tagName.toLowerCase(), "i", "the submit carries an icon in front of its text, like the cancelling action");
    assert.ok(glyph.className.includes("key"), "the icon is the key");
    assert.equal(glyph.getAttribute("aria-hidden"), "true", "the icon is not read out");
    assert.equal(ctrl.change._submitBtn.textContent, "Change password");
});

test("every opening of the dialog starts empty, with the caret in the first field", () => {
    const rt = load();
    const { ctrl, host } = mountDialog(rt);

    const focused = [];
    ctrl.change._currentInput.focus = () => focused.push("current");
    ctrl.change._currentInput.value = "typed and abandoned";
    ctrl.change._showError("old refusal", "currentPassword");

    host.dispatchEvent({ type: "webexpress.webui.modal.show" });

    assert.equal(ctrl.change._currentInput.value, "");
    assert.equal(ctrl.change._errorContainer.hidden, true);
    assert.equal(ctrl.change._currentInput.classList.contains("is-invalid"), false);
    assert.deepEqual(focused.slice(-1), ["current"]);
});

for (const [name, answer] of [
    ["a page answered with 200", { ok: true, status: 200, data: null }],
    ["a JSON answer without the confirmation", { ok: true, status: 200, data: { message: "Saved" } }],
    ["a confirmation that is no boolean", { ok: true, status: 200, data: { success: "true" } }]
]) {
    test(`${name} is no success`, async () => {
        const rt = load();
        const { ctrl } = mountControl(rt, { uri: "/api/password" });

        rt.sandbox.window.location.reload = () => assert.fail("nothing was changed, so nothing reloads");
        rt.wx.Transport.request = async () => answer;

        await submit(ctrl, { current: "old-secret", next: "new-secret" });

        assert.equal(ctrl._errorContainer.hidden, false, "the user learns the change did not happen");
        assert.equal(ctrl._newInput.value, "new-secret", "the fields are kept for another try");
    });
}
