/**
 * Headless tests for the AttentionCtrl control (wx-webui-attention).
 */
import { test } from "node:test";
import assert from "node:assert";
import { contract } from "./controls.contract.mjs";
import { loadWebUi } from "./harness.mjs";

contract({
    file: "webexpress.webui.attention.js",
    selector: "wx-webui-attention",
    ctrl: "AttentionCtrl"
});

/**
 * Builds a page with a target and an attention control. The observer of the stub never fires, so
 * the returned sight() reports the target as in or out of sight by hand.
 */
function setup(t, data = {}, { target: withTarget = true } = {}) {
    t.mock.timers.enable({ apis: ["setTimeout"] });

    const observers = [];
    class Observer {
        constructor(callback) { this.callback = callback; this.observed = null; observers.push(this); }
        observe(element) { this.observed = element; }
        disconnect() { this.observed = null; }
    }

    const rt = loadWebUi({
        browser: true,
        extraFiles: ["webexpress.webui.attention.js"],
        globals: { IntersectionObserver: Observer }
    });

    const target = rt.createElement("button");
    target.id = "save";
    if (withTarget) {
        rt.document.body.appendChild(target);
    }

    const host = rt.createElement("div");
    Object.assign(host.dataset, { target: "#save", ...data });
    rt.document.body.appendChild(host);

    const seen = { shown: 0, hidden: 0 };
    host.addEventListener(rt.wx.Event.SHOW_EVENT, () => seen.shown++);
    host.addEventListener(rt.wx.Event.HIDE_EVENT, () => seen.hidden++);

    const ctrl = new rt.wx.AttentionCtrl(host);
    const sight = (isIntersecting = true) => observers
        .filter((observer) => observer.observed)
        .forEach((observer) => observer.callback([{ isIntersecting, target: observer.observed }]));

    return { rt, host, target, ctrl, seen, sight, observers };
}

test("the rings wait until the target is in sight", (t) => {
    const { host, ctrl, seen, sight } = setup(t);

    assert.equal(ctrl.isVisible, false);
    sight(false);
    t.mock.timers.tick(60000);
    assert.equal(seen.shown, 0, "waiting uses up none of the waves");

    sight();
    assert.ok(ctrl.isVisible);
    assert.ok(host.matches(":popover-open"), "the rings lie in the top layer");
    assert.equal(seen.shown, 1);
});

test("the default ends within five seconds, after the last ring has run out", (t) => {
    const { host, ctrl, seen, sight } = setup(t);

    sight();
    // three waves of 1200 ms, and the third ring starts 800 ms after the first
    t.mock.timers.tick(4399);
    assert.ok(ctrl.isVisible);

    t.mock.timers.tick(1);
    assert.equal(ctrl.isVisible, false);
    assert.equal(host.matches(":popover-open"), false);
    assert.equal(seen.hidden, 1);
});

test("without a limit the rings run until the target is reached", (t) => {
    for (const type of ["click", "focusin"]) {
        const { host, target, ctrl, seen, sight } = setup(t, { repeat: "0" });

        sight();
        assert.equal(host.style.getPropertyValue("--wx-attention-repeat"), "infinite");
        t.mock.timers.tick(600000);
        assert.ok(ctrl.isVisible);

        target.dispatchEvent({ type });
        assert.equal(ctrl.isVisible, false, `${type} reaches the target`);
        assert.equal(seen.hidden, 1);
        t.mock.timers.reset();
    }
});

test("a target that gets the focus before the rings run is not reached yet", (t) => {
    const { rt, target, ctrl, sight } = setup(t, { repeat: "0" });

    // a dialog focuses its first control while it opens, ahead of the report that it is in sight
    target.dispatchEvent({ type: "focusin" });
    sight();
    assert.ok(ctrl.isVisible);

    rt.document.dispatchEvent({ type: "keydown", key: "a", target });
    assert.equal(ctrl.isVisible, false, "typing into the focused target reaches it");
});

test("escape ends running rings, but not the wait for the target", (t) => {
    const { rt, ctrl, sight } = setup(t, { repeat: "0" });

    rt.document.dispatchEvent({ type: "keydown", key: "Escape" });
    sight();
    assert.ok(ctrl.isVisible, "the key belonged to something else while nothing was shown");

    rt.document.dispatchEvent({ type: "keydown", key: "a", target: rt.document.body });
    assert.ok(ctrl.isVisible, "typing elsewhere leaves the rings alone");
    rt.document.dispatchEvent({ type: "keydown", key: "Escape" });
    assert.equal(ctrl.isVisible, false);
});

test("a control that starts hidden waits for show and can be shown again", (t) => {
    const { host, ctrl, seen, sight, observers } = setup(t, { initialHidden: "true" });

    assert.equal(observers.length, 0);
    ctrl.show();
    sight();
    assert.ok(ctrl.isVisible);

    ctrl.show();
    assert.equal(seen.hidden, 1, "the running rings end before they start over");
    sight();
    assert.equal(seen.shown, 2);

    ctrl.toggle();
    assert.equal(host.matches(":popover-open"), false);
    ctrl.toggle();
    sight();
    assert.ok(ctrl.isVisible);
});

test("a report that arrives after the rings were stopped starts nothing", (t) => {
    const { ctrl, seen, observers } = setup(t);

    ctrl.hide();
    observers[0].callback([{ isIntersecting: true }]);
    assert.equal(ctrl.isVisible, false);
    assert.deepEqual(seen, { shown: 0, hidden: 0 }, "a wait that ends announces nothing");
});

test("a target built later is found on the next call", (t) => {
    const { rt, target, ctrl, seen, sight } = setup(t, {}, { target: false });

    sight();
    assert.equal(seen.shown, 0, "nothing is shown without a target");

    rt.document.body.appendChild(target);
    ctrl.show();
    sight();
    assert.ok(ctrl.isVisible);
});

test("the number of rings is configurable within limits", (t) => {
    for (const [rings, expected] of [[undefined, 3], ["1", 1], ["5", 5], ["50", 5], ["0", 3], ["-2", 3], ["many", 3]]) {
        const { host } = setup(t, rings === undefined ? {} : { rings });

        assert.equal(host.children.length, expected, `data-rings="${rings}"`);
        assert.equal(host.style.getPropertyValue("--wx-attention-rings"), String(expected));
        t.mock.timers.reset();
    }
});

test("thin and thick rings take turns", (t) => {
    for (const [rings, odd] of [["4", false], ["3", true], ["1", true]]) {
        const { host } = setup(t, { rings });

        assert.deepEqual(
            host.children.map((ring) => ring.classList.contains("wx-attention-ring-thick")),
            [false, true, false, true].slice(0, Number(rings)));
        assert.equal(host.classList.contains("wx-attention-odd"), odd,
            `${rings} rings ${odd ? "swap their widths every round" : "keep their widths"}`);
        t.mock.timers.reset();
    }
});

test("the target keeps the anchors of its menus", (t) => {
    const { target, ctrl } = setup(t, { initialHidden: "true" });
    target.style.setProperty("anchor-name", "--wx-menu-1");

    ctrl.show();
    assert.match(target.style.getPropertyValue("anchor-name"), /^--wx-menu-1, --wx-attention-\d+$/);
    ctrl.hide();
    assert.equal(target.style.getPropertyValue("anchor-name"), "--wx-menu-1");
});

test("destroying the control releases the target and the document", (t) => {
    const { rt, host, target, ctrl, seen, sight } = setup(t);

    sight();
    ctrl.destroy();
    assert.equal(host.matches(":popover-open"), false);
    assert.equal(target.style.getPropertyValue("anchor-name"), "", "no anchor is left behind");
    assert.equal(target._listeners.click.size, 0);
    assert.equal(target._listeners.focusin.size, 0);

    rt.document.dispatchEvent({ type: "keydown", key: "Escape" });
    t.mock.timers.tick(60000);
    assert.equal(seen.hidden, 0, "a control that is gone announces nothing");
});
