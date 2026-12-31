/**
 * Headless tests for the HoldButtonCtrl control (wx-webui-button-hold).
 */
import { test } from "node:test";
import assert from "node:assert";
import { contract } from "./controls.contract.mjs";
import { loadWebUi } from "./harness.mjs";

contract({
    file: "webexpress.webui.button.hold.js",
    selector: "wx-webui-button-hold",
    ctrl: "HoldButtonCtrl"
});

function setup(t) {
    t.mock.timers.enable({ apis: ["setTimeout"] });
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.button.hold.js"] });
    const host = rt.createElement("button");
    host.dataset.duration = "1000";
    rt.document.body.appendChild(host);
    const ctrl = new rt.wx.HoldButtonCtrl(host);

    const seen = { clicks: 0, confirmed: 0 };
    host.addEventListener("click", () => seen.clicks++);
    host.addEventListener(rt.wx.Event.CONFIRM_EVENT, () => seen.confirmed++);
    const fire = (type, init = {}) => {
        const event = { type, button: 0, stopped: false, ...init };
        event.stopImmediatePropagation = () => { event.stopped = true; };
        host.dispatchEvent(event);
        return event;
    };
    return { rt, host, ctrl, seen, fire };
}

test("holding for the full duration clicks the button once and confirms", (t) => {
    const { host, seen, fire } = setup(t);

    fire("pointerdown");
    t.mock.timers.tick(999);
    assert.equal(seen.confirmed, 0, "nothing happens before the duration is over");
    assert.ok(host.classList.contains("wx-holding"));

    t.mock.timers.tick(1);
    assert.equal(seen.clicks, 1);
    assert.equal(seen.confirmed, 1);
    assert.equal(host.classList.contains("wx-holding"), false);
});

test("a completed hold stays confirmed until it is reset", (t) => {
    const { host, ctrl, fire } = setup(t);

    fire("pointerdown");
    t.mock.timers.tick(1000);
    assert.ok(host.classList.contains("wx-confirmed"));

    t.mock.timers.tick(60000);
    assert.ok(host.classList.contains("wx-confirmed"), "the state does not expire");

    fire("pointerdown");
    assert.equal(host.classList.contains("wx-holding"), false, "a confirmed button cannot be held again");

    ctrl.reset();
    assert.equal(host.classList.contains("wx-confirmed"), false);
});

test("the confirmation text is in the button only while confirmed", (t) => {
    const { host, ctrl, fire } = setup(t);
    ctrl.confirmText = "Deleted";

    assert.equal(host.textContent.includes("Deleted"), false);
    fire("pointerdown");
    t.mock.timers.tick(1000);
    assert.ok(host.textContent.includes("Deleted"));
    ctrl.reset();
    assert.equal(host.textContent.includes("Deleted"), false);
});

test("a repeatable button can be confirmed again after a moment", (t) => {
    const { host, ctrl, seen, fire } = setup(t);
    ctrl.repeatable = true;

    fire("pointerdown");
    t.mock.timers.tick(1000);
    fire("pointerdown");
    t.mock.timers.tick(1499);
    assert.ok(host.classList.contains("wx-confirmed"), "the check mark is shown first");

    t.mock.timers.tick(1);
    assert.equal(host.classList.contains("wx-confirmed"), false);
    fire("pointerdown");
    t.mock.timers.tick(1000);
    assert.equal(seen.confirmed, 2);
});

test("letting go early aborts the hold", (t) => {
    const { seen, fire } = setup(t);

    for (const release of ["pointerup", "pointerleave", "pointercancel", "blur"]) {
        fire("pointerdown");
        t.mock.timers.tick(500);
        fire(release);
        t.mock.timers.tick(1000);
    }

    assert.equal(seen.confirmed, 0);
});

test("a plain click or double click is swallowed", (t) => {
    const { fire } = setup(t);

    assert.ok(fire("click").stopped);
    assert.ok(fire("dblclick").stopped);
});

test("space and enter hold like the pointer, auto repeat does not restart", (t) => {
    const { ctrl, seen, fire } = setup(t);

    for (const key of [" ", "Enter"]) {
        fire("keydown", { key });
        t.mock.timers.tick(600);
        fire("keydown", { key, repeat: true });
        t.mock.timers.tick(400);
        fire("keydown", { key, repeat: true });
        t.mock.timers.tick(1000);
        fire("keyup", { key });
        ctrl.reset();
    }

    assert.equal(seen.confirmed, 2);
});

test("a disabled or destroyed button confirms nothing", (t) => {
    const { host, ctrl, seen, fire } = setup(t);

    host.disabled = true;
    fire("pointerdown");
    t.mock.timers.tick(1000);

    host.disabled = false;
    fire("pointerdown");
    ctrl.destroy();
    t.mock.timers.tick(1000);

    assert.equal(seen.confirmed, 0);
});

test("a short key press asks for a second one, which confirms", (t) => {
    const { host, ctrl, seen, fire } = setup(t);
    const press = (key) => {
        fire("keydown", { key });
        t.mock.timers.tick(100);
        fire("keyup", { key });
    };

    press("Enter");
    assert.ok(ctrl.armed);
    assert.equal(seen.clicks, 0);
    assert.ok(host.textContent.includes("again"));

    t.mock.timers.tick(600000);
    assert.ok(ctrl.armed, "there is no time limit");

    press(" ");
    assert.equal(seen.clicks, 1);
    assert.equal(seen.confirmed, 1);
    assert.equal(ctrl.armed, false);
});

test("a click without a pointer counts as a press", (t) => {
    const { ctrl, seen, fire } = setup(t);

    assert.ok(fire("click").stopped);
    assert.ok(ctrl.armed);
    fire("click");
    assert.equal(seen.confirmed, 1);
});

test("a click of the pointer never counts as a press", (t) => {
    const { ctrl, seen, fire } = setup(t);

    for (let i = 0; i < 3; i++) {
        fire("pointerdown");
        t.mock.timers.tick(100);
        fire("pointerup");
        assert.ok(fire("click").stopped);
    }

    assert.equal(ctrl.armed, false);
    assert.equal(seen.confirmed, 0);
});

test("the first press is forgotten on blur, escape and reset", (t) => {
    const { ctrl, seen, fire } = setup(t);

    for (const forget of [() => fire("blur"), () => fire("keydown", { key: "Escape" }), () => ctrl.reset()]) {
        fire("click");
        assert.ok(ctrl.armed);
        forget();
        assert.equal(ctrl.armed, false);
    }

    assert.equal(seen.confirmed, 0);
});

test("a key pressed elsewhere and released here is no press", (t) => {
    const { ctrl, fire } = setup(t);

    fire("keyup", { key: "Enter" });

    assert.equal(ctrl.armed, false);
});

test("a disabled button takes no press", (t) => {
    const { host, ctrl, fire } = setup(t);

    host.disabled = true;
    fire("click");

    assert.equal(ctrl.armed, false);
});
