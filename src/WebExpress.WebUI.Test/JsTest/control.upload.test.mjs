/**
 * Headless contract test for the UploadCtrl control (wx-webui-upload).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.upload.js",
    selector: "wx-webui-upload",
    ctrl: "UploadCtrl"
});

test("dragging over the upload marks the whole frame as the drop area, not the inner zone", () => {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.upload.js"] });
    const host = rt.createElement("div");
    rt.document.body.appendChild(host);
    new rt.wx.UploadCtrl(host);
    const zone = host.querySelector(".wx-upload-dropzone");
    const drag = (type) => host.dispatchEvent({ type, target: host, preventDefault() {}, dataTransfer: { files: [] } });

    drag("dragover");
    assert.ok(host.classList.contains("wx-drag-over"), "the frame up to its outer border is the area");
    assert.ok(!zone.classList.contains("wx-drag-over"), "no second area inside the frame");

    drag("dragleave");
    assert.ok(!host.classList.contains("wx-drag-over"));
});

/**
 * Builds an upload inside a form whose transport answers with the given results.
 */
function uploading(attributes, ...results) {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.upload.js"] });
    const form = rt.createElement("form");
    const input = rt.createElement("input");
    const host = rt.createElement("div");
    const seen = { reloads: 0 };
    rt.sandbox.FormData = class { append() {} };

    input.setAttribute("name", "location");
    for (const [name, value] of Object.entries(attributes)) {
        // the stub does not derive the dataset from attributes
        host.dataset[name.slice("data-".length).replace(/-(\w)/g, (_, c) => c.toUpperCase())] = value;
    }
    form.appendChild(input);
    form.appendChild(host);
    rt.document.body.appendChild(form);
    rt.sandbox.window.location.reload = () => seen.reloads++;
    rt.wx.Transport.upload = () => Promise.resolve(results.shift());

    const ctrl = new rt.wx.UploadCtrl(host);
    const send = async (...names) => {
        ctrl.files = names.map((name) => ({ name }));
        ctrl.upload();
        await new Promise((resolve) => setImmediate(resolve));
    };

    return { host, input, seen, send };
}

const taken = (file) => ({ ok: true, data: { file } });
const refused = (message) => ({ ok: false, status: 400, data: message ? { message } : null, error: { message: "Bad Request" } });

test("a value of the answer is entered into the declared field", async () => {
    const t = uploading({ "data-target-field": "location" }, taken("a.csv"));
    await t.send("a.csv");

    assert.equal(t.input.value, "a.csv");
    assert.equal(t.seen.reloads, 0);
});

test("the page is read again once, after the last file", async () => {
    const t = uploading({ "data-reload": "true" }, taken("a"), taken("b"));
    await t.send("a", "b");

    assert.equal(t.seen.reloads, 1);
});

test("a refusal shows the server's words, stops the reload and goes with the next upload", async () => {
    const t = uploading({ "data-reload": "true" }, taken("a"), refused("only CSV"), refused(), taken("d"));
    await t.send("a", "b.exe");

    assert.equal(t.seen.reloads, 0);
    assert.match(t.host.querySelector(".wx-upload-problem").textContent, /b\.exe: only CSV/);

    await t.send("c");
    assert.doesNotMatch(t.host.querySelector(".wx-upload-problem").textContent, /only CSV|Bad Request/);

    await t.send("d");
    assert.equal(t.host.querySelector(".wx-upload-problem"), null);
    assert.equal(t.seen.reloads, 1);
});
