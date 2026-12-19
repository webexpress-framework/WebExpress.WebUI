/**
 * Headless tests for the controls of a page that works under a privileged action: the notice
 * that it does, with the way to give the rights up, and the stand-in for a page the user
 * navigated to before confirming it.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";
import { settle } from "./modal.harness.mjs";
import { contract } from "./controls.contract.mjs";

const FILES = ["i18n/en.js", "webexpress.webui.modal.js", "webexpress.webui.input.password.js", "webexpress.webui.elevation.js"];

contract({
    file: "webexpress.webui.elevation.js",
    deps: ["webexpress.webui.modal.js"],
    selector: "wx-webui-elevation-notice",
    ctrl: "ElevationNoticeCtrl"
});

contract({
    file: "webexpress.webui.elevation.js",
    deps: ["webexpress.webui.modal.js"],
    selector: "wx-webui-elevation-prompt",
    ctrl: "ElevationPromptCtrl",
    // the stand-in asks the server at once; an unanswered request keeps the test quiet
    host: (rt, selector) => {
        rt.sandbox.fetch = () => new Promise(() => { });
        const element = rt.createElement("div");
        element.classList.add(selector);
        element.setAttribute("data-wx-uri", "/settings");
        rt.document.body.appendChild(element);
        return element;
    }
});

/**
 * Loads the runtime with a fetch stub that plays the server.
 * @param {Function} answer - Receives the call and answers with { status, body }.
 * @returns {object} The runtime and the recorded calls.
 */
function setup(answer) {
    const calls = [];
    const rt = loadWebUi({
        browser: true,
        extraFiles: FILES,
        fetch: async (url, init) => {
            const call = { url: String(url), method: init.method || "GET", headers: init.headers || {}, body: init.body };
            calls.push(call);
            const { status, body } = answer(call, calls);
            return {
                ok: status >= 200 && status < 300,
                status,
                headers: { get: () => "application/json" },
                json: async () => body,
                text: async () => JSON.stringify(body)
            };
        }
    });
    return { rt, calls };
}

/**
 * Builds a host element carrying the attributes the server renders.
 * @param {object} rt - The runtime.
 * @param {string} className - The marker class.
 * @param {object} attributes - The data attributes.
 * @returns {HTMLElement} The host.
 */
function host(rt, className, attributes) {
    const element = rt.createElement("div");
    element.classList.add(className);
    for (const [name, value] of Object.entries(attributes)) {
        element.setAttribute(name, value);
    }
    rt.document.body.appendChild(element);
    return element;
}

/**
 * Waits until the confirmation prompt is open.
 * @param {object} rt - The runtime.
 * @returns {Promise<object>} The prompt.
 */
async function opened(rt) {
    for (let i = 0; i < 50; i++) {
        const modal = rt.wx.Elevation._modal;
        if (modal && modal._resolve && modal._element.open) {
            return modal;
        }
        await settle();
    }
    throw new Error("the prompt did not open");
}

const CHALLENGE = {
    error: "elevation_required",
    elevation: {
        challenge: "signed",
        application: "app",
        action: "WebExpress.WebCore.WebSettingPage.ManageSettingsAction",
        name: "Manage settings",
        assurance: "credential",
        method: { method: "password", name: "Password", assurance: "credential", fields: [{ name: "password", kind: "password", label: "Password" }] }
    }
};

test("the notice names the action but no end, because working extends the rights", () => {
    const { rt } = setup(() => ({ status: 204, body: null }));
    const element = host(rt, "wx-webui-elevation-notice", {
        "data-wx-application": "app",
        "data-wx-action": "Manage settings",
        "data-wx-return": "/app"
    });

    const ctrl = new rt.wx.ElevationNoticeCtrl(element);

    assert.equal(ctrl._text.textContent, "You are working with elevated rights: Manage settings.");
    for (const name of ["m-0", "rounded-0", "border-start-0", "border-end-0"]) {
        assert.ok(element.classList.contains(name), "a bar across the page without a gap: " + name);
    }
    assert.equal(ctrl._button.textContent, "Give up elevated rights");
    ctrl.destroy();
});

test("giving the rights up drops them on the server and leaves the page", async () => {
    const { rt, calls } = setup(() => ({ status: 204, body: null }));
    const element = host(rt, "wx-webui-elevation-notice", {
        "data-wx-application": "my app",
        "data-wx-return": "/app"
    });
    const ctrl = new rt.wx.ElevationNoticeCtrl(element);
    const destinations = [];
    ctrl._navigate = (uri) => destinations.push(uri);

    await ctrl._onClick();

    assert.deepEqual(calls.map((x) => x.method + " " + x.url), ["DELETE /api/auth/elevate?application=my%20app"]);
    assert.equal(calls[0].headers["X-WebExpress-Auth"], "1");
    assert.deepEqual(destinations, ["/app"], "the page that needed the rights is left");
    ctrl.destroy();
});

test("a refused drop stays on the page and says so", async () => {
    const { rt } = setup(() => ({ status: 500, body: {} }));
    const element = host(rt, "wx-webui-elevation-notice", { "data-wx-application": "app" });
    const ctrl = new rt.wx.ElevationNoticeCtrl(element);
    const destinations = [];
    ctrl._navigate = (uri) => destinations.push(uri);

    await ctrl._onClick();

    assert.deepEqual(destinations, []);
    assert.match(ctrl._text.textContent, /could not be given up/);
    ctrl.destroy();
});

test("the stand-in fetches the page's challenge, prompts and loads the page once confirmed", async () => {
    let confirmed = false;
    const { rt, calls } = setup((call) => {
        if (call.url.startsWith("/api/auth/elevate")) {
            confirmed = true;
            return { status: 200, body: { elevated: true } };
        }
        return confirmed ? { status: 200, body: { text: "<html>" } } : { status: 403, body: CHALLENGE };
    });
    let reloaded = 0;
    rt.wx.ElevationPromptCtrl.prototype._reload = () => reloaded++;
    const element = host(rt, "wx-webui-elevation-prompt", { "data-wx-uri": "/app/settings", "data-wx-action": "Manage settings", "data-wx-return": "/app" });

    const ctrl = new rt.wx.ElevationPromptCtrl(element);
    const modal = await opened(rt);
    modal._inputs[0].element.value = "secret";
    modal._inputs[0].element.dispatchEvent({ type: "input" });
    await modal._submit();
    const outcome = await ctrl._running;

    assert.equal(outcome, "granted");
    assert.equal(reloaded, 1, "the page loads again and opens");
    assert.equal(calls[0].url, "/app/settings");
    assert.equal(calls[0].headers["X-WebExpress-Elevation"], "1", "the page is asked for its challenge, not its markup");
    assert.deepEqual(calls.map((x) => x.method + " " + x.url),
        ["GET /app/settings", "POST /api/auth/elevate?application=app"], "the page itself is loaded by the reload, not fetched twice");
});

test("a declined prompt keeps the stand-in with a way to confirm and a way back", async () => {
    const { rt } = setup(() => ({ status: 403, body: CHALLENGE }));
    let reloaded = 0;
    rt.wx.ElevationPromptCtrl.prototype._reload = () => reloaded++;
    const element = host(rt, "wx-webui-elevation-prompt", { "data-wx-uri": "/app/settings", "data-wx-return": "/app" });

    const ctrl = new rt.wx.ElevationPromptCtrl(element);
    (await opened(rt)).hide();
    const outcome = await ctrl._running;

    assert.equal(outcome, "cancelled");
    assert.equal(reloaded, 0);
    assert.equal(ctrl._button.disabled, false, "the user can confirm later");
    assert.equal(element.querySelector("a").getAttribute("href"), "/app");
});

test("a page that cannot be confirmed says so instead of prompting", async () => {
    const { rt } = setup(() => ({ status: 403, body: { error: "elevation_unavailable" } }));
    const element = host(rt, "wx-webui-elevation-prompt", { "data-wx-uri": "/app/settings" });

    const ctrl = new rt.wx.ElevationPromptCtrl(element);
    const outcome = await ctrl._running;

    assert.equal(outcome, "unavailable");
    assert.equal(ctrl._message.hidden, false);
    assert.equal(rt.wx.Elevation._modal, null, "no prompt is shown that could not succeed");
});
