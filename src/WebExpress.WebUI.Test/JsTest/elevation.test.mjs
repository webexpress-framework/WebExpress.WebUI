/**
 * Headless tests for webexpress.webui.Elevation, the transport middleware that answers the
 * server's challenge for a privileged action with a prompt and sends the request again, and
 * for webexpress.webui.ModalElevation, the prompt itself.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";
import { settle } from "./modal.harness.mjs";

/**
 * Builds the challenge the server answers an unconfirmed privileged action with.
 * @param {object} [overrides] - Parts of the elevation to replace.
 * @returns {object} The json body.
 */
function challenge(overrides = {}) {
    return {
        error: "elevation_required",
        elevation: Object.assign({
            challenge: "signed-challenge",
            application: "app",
            action: "Demo.DeleteAction",
            name: "Delete record",
            description: "Removes the record for good.",
            subject: "record-42",
            assurance: "credential",
            account: "alice",
            singleUse: false,
            method: {
                method: "password",
                name: "Password",
                assurance: "credential",
                fields: [{ name: "password", kind: "password", label: "Password" }]
            }
        }, overrides)
    };
}

/**
 * Loads the runtime with a fetch stub that plays the server.
 * @param {Function} answer - Receives the call and answers with { status, body }.
 * @returns {object} The runtime and the recorded calls.
 */
function setup(answer) {
    const calls = [];
    const rt = loadWebUi({
        browser: true,
        extraFiles: ["i18n/en.js", "webexpress.webui.modal.js", "webexpress.webui.input.password.js", "webexpress.webui.elevation.js"],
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
 * Waits until the prompt is open.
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

/**
 * Types into the prompt's first input and submits it.
 * @param {object} modal - The prompt.
 * @param {string} [value] - The value to type, or nothing for a mere confirmation.
 * @returns {Promise<void>} Settles once the proof was answered.
 */
async function answerPrompt(modal, value) {
    const input = modal._inputs[0];
    if (input && value !== undefined) {
        // typed, so the input control takes the value the way it takes a keystroke
        input.element.value = value;
        input.element.dispatchEvent({ type: "input" });
    }
    await modal._submit();
}

test("a challenge is answered with the prompt and the very same request is sent again", async () => {
    let confirmed = false;
    const { rt, calls } = setup((call) => {
        if (call.url.startsWith("/api/auth/elevate")) {
            confirmed = true;
            return { status: 200, body: { elevated: true } };
        }
        return confirmed ? { status: 200, body: { deleted: true } } : { status: 403, body: challenge() };
    });
    const granted = [];
    rt.document.addEventListener(rt.wx.Elevation.GRANTED_EVENT, (event) => granted.push(event.detail));

    const pending = rt.wx.Transport.request("/api/records/42", { method: "DELETE", body: "payload" });
    const modal = await opened(rt);
    await answerPrompt(modal, "secret");
    const result = await pending;

    assert.equal(result.ok, true);
    assert.deepEqual(result.data, { deleted: true });
    assert.deepEqual(calls.map((x) => x.method + " " + x.url),
        ["DELETE /api/records/42", "POST /api/auth/elevate?application=app", "DELETE /api/records/42"]);
    assert.deepEqual(JSON.parse(calls[1].body), { challenge: "signed-challenge", method: "password", proof: { password: "secret" } });
    assert.equal(calls[1].headers["X-WebExpress-Auth"], "1");
    assert.equal(calls[2].body, "payload", "the retry carries the original body");
    assert.equal(modal._element.open, false);
    assert.equal(granted.length, 1);
    assert.equal(granted[0].subject, "record-42");
});

test("a cancelled prompt hands the control the refusal as it came", async () => {
    const { rt, calls } = setup(() => ({ status: 403, body: challenge() }));

    const pending = rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    const modal = await opened(rt);
    modal.hide();
    const result = await pending;

    assert.equal(result.ok, false);
    assert.equal(result.status, 403);
    assert.equal(result.data.error, "elevation_required");
    assert.equal(calls.length, 1, "nothing is sent after the user declined");
});

test("a wrong proof keeps the prompt open, says so and forgets the secret", async () => {
    let attempts = 0;
    const { rt } = setup((call) => {
        if (call.url.startsWith("/api/auth/elevate")) {
            attempts++;
            return attempts === 1
                ? { status: 403, body: { error: "elevation_failed" } }
                : { status: 200, body: { elevated: true } };
        }
        return attempts >= 2 ? { status: 200, body: {} } : { status: 403, body: challenge() };
    });

    const pending = rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    const modal = await opened(rt);
    await answerPrompt(modal, "wrong");

    assert.equal(modal._element.open, true);
    assert.equal(modal._errorElement.hidden, false);
    assert.match(modal._errorElement.textContent, /did not succeed/);
    assert.equal(modal._inputs[0].element.value, "", "the secret is not kept in the page");
    assert.equal(modal._inputs[0].read(), "");

    await answerPrompt(modal, "right");
    assert.equal((await pending).ok, true);
});

test("a stale challenge sends the request again, which brings a fresh challenge", async () => {
    let elevations = 0;
    let served = 0;
    const { rt, calls } = setup((call) => {
        if (call.url.startsWith("/api/auth/elevate")) {
            elevations++;
            return elevations === 1
                ? { status: 403, body: { error: "elevation_rejected" } }
                : { status: 200, body: { elevated: true } };
        }
        served++;
        return elevations >= 2 ? { status: 200, body: {} } : { status: 403, body: challenge({ challenge: "challenge-" + served }) };
    });

    const pending = rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    await answerPrompt(await opened(rt), "secret");
    await answerPrompt(await opened(rt), "secret");
    const result = await pending;

    assert.equal(result.ok, true);
    const proofs = calls.filter((x) => x.url.startsWith("/api/auth/elevate")).map((x) => JSON.parse(x.body).challenge);
    assert.deepEqual(proofs, ["challenge-1", "challenge-2"]);
});

test("a close the browser delivers late does not end the prompt already reopened for the next request", async () => {
    let elevations = 0;
    let granted = false;
    const { rt } = setup((call) => {
        if (call.url.startsWith("/api/auth/elevate")) {
            elevations++;
            if (elevations === 1) {
                return { status: 403, body: { error: "elevation_rejected" } };
            }
            granted = true;
            return { status: 200, body: { elevated: true } };
        }
        return granted ? { status: 200, body: {} } : { status: 403, body: challenge({ challenge: "challenge-" + call.url }) };
    });
    const dialog = rt.wx.Elevation._dialog()._element;
    // as in a browser: close is delivered as a task of its own, after the microtasks
    dialog.close = function () {
        if (!this.open) {
            return;
        }
        this.removeAttribute("open");
        setTimeout(() => this.dispatchEvent({ type: "close" }), 0);
    };

    const first = rt.wx.Transport.request("/api/records/1", { method: "DELETE" });
    const second = rt.wx.Transport.request("/api/records/2", { method: "DELETE" });
    await answerPrompt(await opened(rt), "secret");
    const next = await opened(rt);
    await new Promise((resolve) => setTimeout(resolve, 5));

    assert.equal(next._element.open, true, "the prompt of the next request stays open");
    assert.ok(next._resolve, "and still waits for its answer");
    await answerPrompt(next, "secret");

    assert.equal((await first).ok, true);
    assert.equal((await second).ok, true);
});

test("the prompt shows the server's texts as text and asks only for the one method the server chose", async () => {
    const { rt } = setup(() => ({
        status: 403,
        body: challenge({
            name: "<img src=x onerror=bad()>",
            account: "<b>alice</b>",
            method: { method: "code", name: "One-time code", assurance: "multifactor", fields: [{ name: "code", kind: "otp", label: "Code" }] }
        })
    }));

    rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    const modal = await opened(rt);

    assert.equal(modal._titleHeading.textContent, "<img src=x onerror=bad()>");
    assert.equal(modal._titleHeading.querySelector("img"), null);
    assert.equal(modal._bodyDiv.querySelector("select"), null, "there is nothing to choose");
    assert.ok([...modal._bodyDiv.querySelectorAll("strong")].some((x) => x.textContent === "<b>alice</b>"));
    assert.equal(modal._bodyDiv.querySelector("b"), null);
    assert.equal(modal._inputs.length, 1);
    assert.equal(modal._inputs[0].name, "code");
    assert.equal(modal._inputs[0].element.autocomplete, "one-time-code");
    modal.hide();
});

test("the prompt is the standard dialog with its full title bar", async () => {
    const { rt } = setup(() => ({ status: 403, body: challenge() }));

    rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    const modal = await opened(rt);

    assert.equal(modal._fullscreenButton.parentNode, modal._headerDiv, "the fullscreen toggle stays");
    assert.notEqual(modal._headerDiv.querySelector(".wx-button-close"), null);
    assert.equal(modal._footerDiv.firstChild, modal._confirmButton, "the submit goes ahead of the cancel");
    assert.notEqual(modal._confirmButton.querySelector("i"), null, "the confirm button has its icon");
    assert.notEqual(modal._cancelButton.querySelector("i"), null, "the cancel button has its icon");
    assert.match(modal._confirmButton.textContent, /Confirm/);
    assert.match(modal._cancelButton.textContent, /Cancel/);
    modal.hide();
});

test("a mere confirmation shows a hint instead of inputs and names no end", async () => {
    const { rt } = setup(() => ({
        status: 403,
        body: challenge({ method: { method: "consent", name: "Confirm", assurance: "consent", fields: [] } })
    }));

    rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    const modal = await opened(rt);

    assert.equal(modal._fieldsHost.querySelector("input"), null);
    assert.match(modal._bodyDiv.textContent, /Continue only if you started this action yourself\./);
    assert.doesNotMatch(modal._bodyDiv.textContent, /minute/);
    modal.hide();
});

test("the password is asked for with the framework's password input and emptied once the dialog closes", async () => {
    const { rt } = setup(() => ({ status: 403, body: challenge({ singleUse: true }) }));

    rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    const modal = await opened(rt);
    const input = modal._inputs[0].element;

    assert.ok(rt.wx.Controller.getInstanceByElement(input.parentNode) instanceof rt.wx.InputPasswordCtrl);
    assert.equal(input.type, "password");
    assert.equal(input.autocomplete, "current-password");
    assert.match(modal._bodyDiv.textContent, /this one execution only/, "a single use is said");

    input.value = "secret";
    input.dispatchEvent({ type: "input" });
    assert.equal(modal._inputs[0].read(), "secret");
    modal.hide();
    assert.equal(input.value, "", "no secret outlives the dialog");
    assert.equal(modal._inputs[0].read(), "");
});

test("the password typed is the password sent, also once the controller has mounted the attached dialog", async () => {
    let proof = null;
    const { rt } = setup((call) => {
        if (call.url.startsWith("/api/auth/elevate")) {
            proof = JSON.parse(call.body).proof;
            return { status: 200, body: { elevated: true } };
        }
        return proof ? { status: 200, body: {} } : { status: 403, body: challenge() };
    });

    const pending = rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    const modal = await opened(rt);
    // what the mutation observer does in the browser once the dialog body is attached
    rt.wx.Controller.createInstances(modal._bodyDiv);
    const shown = [...modal._fieldsHost.querySelectorAll("input")].filter((x) => x.type === "password");

    assert.equal(shown.length, 1, "the password input is mounted once");
    assert.equal(shown[0], modal._inputs[0].element, "the input on the screen is the one read");
    shown[0].value = "password";
    shown[0].dispatchEvent({ type: "input" });
    await modal._submit();

    assert.deepEqual(proof, { password: "password" });
    assert.equal((await pending).ok, true);
});

test("only same-origin requests outside the authentication endpoints say they can prompt", async () => {
    const { rt, calls } = setup(() => ({ status: 200, body: {} }));

    await rt.wx.Transport.request("/api/records", { headers: { Accept: "application/json" } });
    await rt.wx.Transport.request("/api/auth/refresh", { method: "POST" });
    await rt.wx.Transport.request("https://other.example/api", {});

    assert.equal(calls[0].headers["X-WebExpress-Elevation"], "1");
    assert.equal(calls[0].headers.Accept, "application/json", "the caller's headers are kept");
    assert.equal(calls[1].headers["X-WebExpress-Elevation"], undefined);
    assert.equal(calls[2].headers["X-WebExpress-Elevation"], undefined);
});

test("a challenge is not announced as a transport failure", async () => {
    const { rt } = setup(() => ({ status: 403, body: challenge() }));
    const errors = [];
    rt.document.addEventListener("webexpress.webui.transport.error", (event) => errors.push(event.detail));

    const pending = rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    (await opened(rt)).hide();
    await pending;

    assert.equal(errors.length, 0);
});

test("a middleware that throws still answers with a failed result", async () => {
    const { rt } = setup(() => ({ status: 200, body: {} }));
    rt.wx.Transport.intercept(() => { throw new Error("broken"); });

    const result = await rt.wx.Transport.request("/api/records", {});

    assert.equal(result.ok, false);
    assert.equal(result.error.kind, "network");
});

test("a network layer of its own is prompted for through the transport, and its adapter is not asked twice", async () => {
    let confirmed = false;
    const { rt, calls } = setup((call) => {
        if (call.url.startsWith("/api/auth/elevate")) {
            confirmed = true;
            return { status: 200, body: { elevated: true } };
        }
        return confirmed ? { status: 200, body: {} } : { status: 403, body: challenge() };
    });

    // stands in for the WebApp service layer: it sends with fetch of its own through the
    // middlewares and is installed as an adapter that does so
    const serviceLayer = {
        intercepts: true,
        request: (url, init) => rt.wx.Transport.through(url, init, (u, i) => rt.wx.Transport.builtIn.request(u, i))
    };
    rt.wx.Transport.use(serviceLayer);

    const pending = rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    await answerPrompt(await opened(rt), "secret");
    const result = await pending;

    assert.equal(result.ok, true);
    assert.deepEqual(calls.map((x) => x.method + " " + x.url),
        ["DELETE /api/records/42", "POST /api/auth/elevate?application=app", "DELETE /api/records/42"],
        "one prompt, one retry - the middleware ran once per attempt");
});

test("a cancelled prompt of a network layer of its own is not shown a second time", async () => {
    const { rt, calls } = setup(() => ({ status: 403, body: challenge() }));
    rt.wx.Transport.use({
        intercepts: true,
        request: (url, init) => rt.wx.Transport.through(url, init, (u, i) => rt.wx.Transport.builtIn.request(u, i))
    });

    const pending = rt.wx.Transport.request("/api/records/42", { method: "DELETE" });
    (await opened(rt)).hide();
    for (let i = 0; i < 10; i++) {
        await settle();
    }

    assert.equal(rt.wx.Elevation._modal._element.open, false, "the user is not asked again");
    assert.equal((await pending).status, 403);
    assert.equal(calls.length, 1);
});
