/**
 * Headless unit tests for the webexpress.webui controller lifecycle.
 *
 * They cover the deterministic teardown of the View, State and Service
 * architecture (see WebExpress/docs/view-state-service.md, section 4): the
 * controller instantiates registered classes for new DOM elements, destroys
 * the instances of removed elements, runs element cleanups, and leaves moved
 * or intentionally detached elements untouched.
 *
 * Run with Node 18 or newer from the jstest folder:
 *   node --test
 */

import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi, childListMutation } from "./harness.mjs";

/**
 * Registers a probe control class that records its destruction.
 * @param {object} wx - The webui namespace.
 * @param {string} selector - The marker class to register under.
 * @returns {Function} The probe class.
 */
function registerProbe(wx, selector) {
    class Probe extends wx.Ctrl {
        constructor(element) {
            super(element);
            this.destroyed = 0;
        }
        destroy() {
            this.destroyed += 1;
            super.destroy();
        }
    }

    wx.Controller.registerClass(selector, Probe);
    return Probe;
}

test("controller creates an instance for a registered selector and strips the marker class", () => {
    const { wx, createElement } = loadWebUi();
    registerProbe(wx, "wx-probe");

    const element = createElement("div");
    element.classList.add("wx-probe");
    wx.Controller.createInstances(element);

    const instance = wx.Controller.instanceMap.get(element);
    assert.ok(instance, "the instance is registered in the instance map");
    assert.equal(element.classList.contains("wx-probe"), false, "the marker class is consumed");
});

test("a removed element destroys its instance and leaves the instance map", () => {
    const { wx, createElement } = loadWebUi();
    registerProbe(wx, "wx-probe");

    const element = createElement("div");
    element.classList.add("wx-probe");
    wx.Controller.createInstances(element);
    const instance = wx.Controller.instanceMap.get(element);

    // the element is not connected, so the removal is final
    wx.Controller.handleMutations([childListMutation({ removed: [element] })]);

    assert.equal(instance.destroyed, 1, "destroy ran once");
    assert.equal(wx.Controller.instanceMap.has(element), false, "the instance left the map");
});

test("descendant instances are destroyed with their removed ancestor", () => {
    const { wx, createElement } = loadWebUi();
    registerProbe(wx, "wx-probe");

    const host = createElement("div");
    const child = createElement("span");
    child.classList.add("wx-probe");
    host.appendChild(child);
    wx.Controller.createInstances(host);
    const instance = wx.Controller.instanceMap.get(child);
    assert.ok(instance);

    wx.Controller.handleMutations([childListMutation({ removed: [host] })]);

    assert.equal(instance.destroyed, 1);
    assert.equal(wx.Controller.instanceMap.has(child), false);
});

test("a still connected element is treated as moved and kept alive", () => {
    const { wx, document, createElement } = loadWebUi();
    registerProbe(wx, "wx-probe");

    const element = createElement("div");
    element.classList.add("wx-probe");
    wx.Controller.createInstances(element);
    const instance = wx.Controller.instanceMap.get(element);

    // the element was re-inserted before the mutation batch is processed
    document.body.appendChild(element);
    wx.Controller.handleMutations([childListMutation({ removed: [element] })]);

    assert.equal(instance.destroyed, 0, "a moved element is not destroyed");
    assert.equal(wx.Controller.instanceMap.has(element), true);
});

test("an intentional detach keeps the instance until the element is finally removed", () => {
    const { wx, document, createElement } = loadWebUi();
    registerProbe(wx, "wx-probe");

    const element = createElement("div");
    element.classList.add("wx-probe");
    document.body.appendChild(element);
    wx.Controller.createInstances(element);
    const instance = wx.Controller.instanceMap.get(element);

    // a control detaches the element to hold it offline (expandable, modal,
    // smartedit); the detach flags the element and the teardown skips it
    instance._detachElement(element);
    assert.equal(element._wxDetached, true);
    wx.Controller.handleMutations([childListMutation({ removed: [element] })]);
    assert.equal(instance.destroyed, 0, "a detached element is not destroyed");
    assert.equal(wx.Controller.instanceMap.has(element), true);

    // reattaching clears the flag, so a later removal is final
    document.body.appendChild(element);
    wx.Controller.handleMutations([childListMutation({ added: [element] })]);
    assert.equal(element._wxDetached, undefined, "the flag is cleared on re-add");

    document.body.removeChild(element);
    wx.Controller.handleMutations([childListMutation({ removed: [element] })]);
    assert.equal(instance.destroyed, 1, "the final removal destroys the instance");
    assert.equal(wx.Controller.instanceMap.has(element), false);
});

test("a stale insertion record does not strip the mark from a held element", () => {
    const { wx, document, createElement } = loadWebUi();
    registerProbe(wx, "wx-probe");

    const host = createElement("div");
    const element = createElement("div");
    element.classList.add("wx-probe");
    host.appendChild(element);
    document.body.appendChild(host);
    wx.Controller.createInstances(host);
    const instance = wx.Controller.instanceMap.get(element);

    // the shape a parsed page produces: the batch still carries the insertion of
    // the element, and by the time it is processed the control that was built
    // from the same batch has taken the element out again to hold on to it
    instance._detachElement(element);
    wx.Controller.handleMutations([childListMutation({ added: [element] })]);
    assert.equal(element._wxDetached, true, "an insertion that no longer holds leaves the mark alone");

    wx.Controller.handleMutations([childListMutation({ removed: [element] })]);
    assert.equal(instance.destroyed, 0, "so the element the control holds survives the batch");
    assert.equal(wx.Controller.instanceMap.has(element), true);
});

test("an element reported while the page is parsed is instantiated once the page is complete", () => {
    const { wx, document, createElement } = loadWebUi({ readyState: "loading" });
    let seen = null;
    class Tabs extends wx.Ctrl {
        constructor(element) {
            super(element);
            seen = element.querySelectorAll("template").length;
        }
    }
    wx.Controller.registerClass("wx-probe-tabs", Tabs);

    // the parser reports the host as soon as its start tag is read; its templates follow later
    const host = createElement("div");
    host.classList.add("wx-probe-tabs");
    document.body.appendChild(host);
    host.appendChild(createElement("template"));
    wx.Controller.handleMutations([childListMutation({ added: [host] })]);

    assert.equal(wx.Controller.instanceMap.has(host), false, "a half parsed host is not instantiated");

    host.appendChild(createElement("template"));
    document.readyState = "interactive";
    document.dispatchEvent({ type: "DOMContentLoaded" });

    assert.equal(wx.Controller.instanceMap.has(host), true, "the complete page is instantiated");
    assert.equal(seen, 2, "the control sees every template of its host");

    // from now on an inserted element is instantiated at once
    const later = createElement("div");
    later.classList.add("wx-probe-tabs");
    document.body.appendChild(later);
    wx.Controller.handleMutations([childListMutation({ added: [later] })]);
    assert.equal(wx.Controller.instanceMap.has(later), true);
});

test("a deferred runtime instantiates the parsed page on DOMContentLoaded, after every class is registered", () => {
    // a deferred script runs once the page is parsed, before the deferred scripts after it
    const { wx, document, createElement } = loadWebUi({ readyState: "interactive", deferred: true });
    const host = createElement("div");
    host.classList.add("wx-probe-deferred");
    document.body.appendChild(host);

    // the class is registered by a later script of the same page
    wx.Controller.registerClass("wx-probe-deferred", class extends wx.Ctrl { });
    assert.equal(wx.Controller.instanceMap.has(host), false, "nothing is built before the page is announced");

    document.dispatchEvent({ type: "DOMContentLoaded" });

    assert.equal(wx.Controller.instanceMap.has(host), true, "the parsed page is instantiated");
});

test("the page stays hidden until its controls are built from it", () => {
    const { wx, document, createElement } = loadWebUi({
        readyState: "interactive",
        deferred: true,
        rootAttributes: { "data-wx-pending": "" }
    });
    const host = createElement("div");
    host.classList.add("wx-probe-pending");
    document.body.appendChild(host);
    wx.Controller.registerClass("wx-probe-pending", class extends wx.Ctrl { });

    assert.equal(document.documentElement.hasAttribute("data-wx-pending"), true, "the bare markup is not shown");

    document.dispatchEvent({ type: "DOMContentLoaded" });

    assert.equal(wx.Controller.instanceMap.has(host), true);
    assert.equal(document.documentElement.hasAttribute("data-wx-pending"), false, "the built page is shown");
});

test("the page is shown even when a control fails to build", () => {
    const { wx, document } = loadWebUi({
        readyState: "interactive",
        deferred: true,
        rootAttributes: { "data-wx-pending": "" }
    });
    wx.Controller.createInstances = () => { throw new Error("broken control"); };

    assert.throws(() => document.dispatchEvent({ type: "DOMContentLoaded" }));
    assert.equal(document.documentElement.hasAttribute("data-wx-pending"), false, "a broken control hides nothing else");
});

test("a runtime loaded into a built page shows it at once", () => {
    const { document } = loadWebUi({ readyState: "interactive", rootAttributes: { "data-wx-pending": "" } });

    assert.equal(document.documentElement.hasAttribute("data-wx-pending"), false);
});

test("a runtime loaded into a complete page does not wait for DOMContentLoaded", () => {
    const { wx } = loadWebUi({ readyState: "interactive" });

    assert.equal(wx.Controller._parsing, false, "an event that already fired is not awaited");
});

test("a template keeps its data-wx-bind for the control that instantiates it", () => {
    const { wx, document, createElement } = loadWebUi();
    const bound = [];
    wx.Binds.register("title", { bind: (el) => bound.push(el) });
    const warnings = [];
    const warn = console.warn;
    console.warn = (...args) => warnings.push(args.join(" "));

    try {
        const template = createElement("template");
        template.setAttribute("data-wx-bind", "title, uri");
        document.body.appendChild(template);
        wx.Controller.createInstances(template);
    } finally {
        console.warn = warn;
    }

    assert.equal(bound.length, 0, "no WebUI bind is attached to the template");
    assert.deepEqual(warnings, [], "an item binding of a template is no unknown WebUI bind");
});

test("a detached element parked inside a removed container keeps its instance", () => {
    const { wx, document, createElement } = loadWebUi();
    registerProbe(wx, "wx-probe");

    const host = createElement("div");
    const element = createElement("div");
    element.classList.add("wx-probe");
    host.appendChild(element);
    document.body.appendChild(host);
    wx.Controller.createInstances(host);
    const instance = wx.Controller.instanceMap.get(element);

    // the shape the smart edit produces: the held element is flagged, then put
    // into a container that the control empties again when the edit ends. the
    // container is what the observer reports as removed, so a teardown that
    // walked into it unconditionally destroyed the element the control still holds
    instance._detachElement(element);
    const container = createElement("form");
    container.appendChild(element);
    host.appendChild(container);
    wx.Controller.handleMutations([childListMutation({ added: [container] })]);

    host.removeChild(container);
    wx.Controller.handleMutations([childListMutation({ removed: [container] })]);

    assert.equal(instance.destroyed, 0, "the element the control still holds is not destroyed");
    assert.equal(wx.Controller.instanceMap.has(element), true, "and its instance stays reachable");
});

test("a plain descendant of a removed container is still destroyed", () => {
    const { wx, document, createElement } = loadWebUi();
    registerProbe(wx, "wx-probe");

    const container = createElement("div");
    const element = createElement("div");
    element.classList.add("wx-probe");
    container.appendChild(element);
    document.body.appendChild(container);
    wx.Controller.createInstances(container);
    const instance = wx.Controller.instanceMap.get(element);

    document.body.removeChild(container);
    wx.Controller.handleMutations([childListMutation({ removed: [container] })]);

    assert.equal(instance.destroyed, 1, "an ordinary descendant still gets its teardown");
    assert.equal(wx.Controller.instanceMap.has(element), false);
});

test("element cleanups registered by binds run on removal", () => {
    const { wx, createElement } = loadWebUi();

    const element = createElement("span");
    let cleaned = 0;
    element._wxCleanup = [() => { cleaned += 1; }];

    wx.Controller.handleMutations([childListMutation({ removed: [element] })]);

    assert.equal(cleaned, 1, "the cleanup ran");
    assert.equal(element._wxCleanup, undefined, "the cleanup list is dropped");
});

test("a failing destroy does not interrupt the teardown of siblings", () => {
    const { wx, createElement } = loadWebUi();

    class Faulty extends wx.Ctrl {
        destroy() { throw new Error("boom"); }
    }
    wx.Controller.registerClass("wx-faulty", Faulty);
    registerProbe(wx, "wx-probe");

    const host = createElement("div");
    const faulty = createElement("span");
    faulty.classList.add("wx-faulty");
    const probe = createElement("span");
    probe.classList.add("wx-probe");
    host.appendChild(faulty);
    host.appendChild(probe);
    wx.Controller.createInstances(host);
    const probeInstance = wx.Controller.instanceMap.get(probe);

    wx.Controller.handleMutations([childListMutation({ removed: [host] })]);

    assert.equal(probeInstance.destroyed, 1, "the sibling teardown still ran");
    assert.equal(wx.Controller.instanceMap.has(faulty), false);
    assert.equal(wx.Controller.instanceMap.has(probe), false);
});

test("the actions and binds registries follow the register, get and unregister shape", () => {
    const { wx } = loadWebUi();

    const action = { execute() { } };
    wx.Actions.register("probe-action", action);
    assert.equal(wx.Actions.get("probe-action"), action);
    wx.Actions.unregister("probe-action");
    assert.equal(wx.Actions.get("probe-action"), null);

    const bind = { bind() { } };
    wx.Binds.register("probe-bind", bind);
    assert.equal(wx.Binds.get("probe-bind"), bind);
    wx.Binds.unregister("probe-bind");
    assert.equal(wx.Binds.get("probe-bind"), null);
});

test("a click on a button or a link inside an action element is theirs, not the element's", () => {
    const { wx, document } = loadWebUi();
    const runs = [];
    wx.Actions.register("probe-row", { execute(element) { runs.push(element.id); } });

    const row = document.createElement("div");
    row.id = "row";
    row.setAttribute("data-wx-primary-action", "probe-row");
    const label = document.createElement("span");
    const button = document.createElement("button");
    const icon = document.createElement("i");
    button.appendChild(icon);
    row.appendChild(label);
    row.appendChild(button);
    document.body.appendChild(row);
    wx.Controller._registerWxEvents(row);

    row.dispatchEvent({ type: "click", target: icon });
    assert.deepEqual(runs, [], "the button inside the row owns the click, from the pointer or from enter");

    row.dispatchEvent({ type: "click", target: label });
    assert.deepEqual(runs, ["row"], "a click on the row itself still runs its action");

    const link = document.createElement("a");
    link.id = "link";
    link.setAttribute("data-wx-primary-action", "probe-row");
    const inner = document.createElement("i");
    link.appendChild(inner);
    document.body.appendChild(link);
    wx.Controller._registerWxEvents(link);
    link.dispatchEvent({ type: "click", target: inner });
    assert.deepEqual(runs, ["row", "link"], "an action element that is itself a link keeps its clicks");
});

test("a link to \"#\" runs its action and keeps the page", () => {
    const { wx, document } = loadWebUi();
    const runs = [];
    wx.Actions.register("probe-link", { execute(element) { runs.push(element.id); } });

    const click = (id, href) => {
        const link = document.createElement("a");
        link.id = id;
        link.setAttribute("href", href);
        link.setAttribute("data-wx-primary-action", "probe-link");
        document.body.appendChild(link);
        wx.Controller._registerWxEvents(link);
        let prevented = false;
        link.dispatchEvent({ type: "click", target: link, preventDefault() { prevented = true; } });
        return prevented;
    };

    assert.equal(click("nowhere", "#"), true, "followed, the link would resolve against the <base> and leave the page");
    assert.equal(click("somewhere", "/kleenestar"), false, "a link with an address of its own is still followed");
    assert.deepEqual(runs, ["nowhere", "somewhere"]);
});
