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

    // offers files the way a drop does, which no dialog has filtered
    const drop = async (...files) => {
        seen.sent = [];
        rt.sandbox.FormData = class { append(key, value) { if (key === "file") seen.sent.push(value.name); } };
        ctrl._handleFiles(files);
        await new Promise((resolve) => setImmediate(resolve));
    };
    const problem = () => host.querySelector(".wx-upload-problem")?.textContent ?? "";

    return { host, input, seen, send, drop, problem, ctrl };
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

test("a dropped file beyond the limits is not sent, and the reason outlives the others' upload", async () => {
    const t = uploading({ "data-accept": "image/*,.csv", "data-max-size": "2097152", "data-autoupload": "true", "data-reload": "true" }, taken("a.png"), taken("b.csv"));
    await t.drop(
        { name: "a.png", type: "image/png", size: 2097152 },
        { name: "b.csv", type: "application/vnd.ms-excel", size: 1 },
        { name: "big.png", type: "image/png", size: 2097153 },
        { name: "setup.exe", type: "application/x-msdownload", size: 1 });

    assert.deepEqual(t.seen.sent, ["a.png", "b.csv"]);
    assert.match(t.problem(), /big\.png: .*2 MB/);
    assert.match(t.problem(), /setup\.exe: /);
    assert.equal(t.seen.reloads, 0, "a reload would take the reason away");
});

test("media types accept what the browser cannot tell, and a csv under the type of its program", () => {
    const t = uploading({ "data-accept": "text/csv" });

    assert.ok(t.ctrl._isAccepted({ name: "a.csv", type: "application/vnd.ms-excel" }));
    assert.ok(t.ctrl._isAccepted({ name: "a", type: "" }), "the server decides");
    assert.ok(!t.ctrl._isAccepted({ name: "a.png", type: "image/png" }));
});

test("a request the server refuses as too large is explained", async () => {
    const t = uploading({}, { ok: false, status: 413, data: null, error: { message: "Payload Too Large" } });
    await t.send("a.iso");

    assert.match(t.problem(), /a\.iso: .*larger than the server accepts/);
});
