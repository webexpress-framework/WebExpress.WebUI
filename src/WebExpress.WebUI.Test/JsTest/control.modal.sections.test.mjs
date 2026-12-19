/**
 * Guards what a dialog is made of, which the base decides.
 *
 * Every dialog has a title bar and a footer bar, so every dialog has to be able to take the
 * sections an author wrote for them - not only the one that assembles itself from a page it
 * fetched. The rule therefore lives in ModalCtrl, and the remote form reuses it rather than
 * repeating it. A section is recognised by the class a control emits or by the element an
 * author writes, and a section belonging to a dialog nested inside is left alone.
 *
 * Run with Node 18 or newer from the JsTest folder:
 *   node --test
 */

import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";

const FILES = ["webexpress.webui.modal.js"];

/**
 * Builds a dialog host carrying the given sections and mounts the controller on it.
 * @param {object} rt - The loaded runtime.
 * @param {Array<{tag: string, cls?: string, text?: string}>} sections - What the dialog declares.
 * @returns {object} The host, the controller and the bars it assembled.
 */
function mount(rt, sections) {
    const host = rt.createElement("dialog");
    host.classList.add("wx-webui-modal");

    for (const section of sections) {
        const el = rt.createElement(section.tag);
        if (section.cls) { el.classList.add(section.cls); }
        if (section.text) { el.textContent = section.text; }
        host.appendChild(el);
    }

    rt.document.body.appendChild(host);
    rt.wx.Controller.createInstances(host);

    const ctrl = rt.wx.Controller.instanceMap.get(host);

    return { host, ctrl, title: ctrl._titleHeading, body: ctrl._bodyDiv, footer: ctrl._footerDiv };
}

test("a dialog takes the sections a control marked with a class", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const { title, body, footer } = mount(rt, [
        { tag: "div", cls: "wx-modal-header", text: "Name" },
        { tag: "div", cls: "wx-modal-content", text: "Body" },
        { tag: "div", cls: "wx-modal-footer", text: "State" }
    ]);

    assert.match(title.textContent, /Name/);
    assert.match(body.textContent, /Body/);
    assert.match(footer.textContent, /State/, "the footer bar carries what the dialog declared for it");
});

test("a dialog takes the sections an author wrote as elements", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const { title, footer } = mount(rt, [
        { tag: "header", text: "Name" },
        { tag: "footer", text: "State" }
    ]);

    assert.match(title.textContent, /Name/, "a header titles the dialog");
    assert.match(footer.textContent, /State/, "and a footer reaches the bar the buttons sit on");
});

test("a footer belonging to the content is not the dialog's", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const host = rt.createElement("dialog");
    host.classList.add("wx-webui-modal");

    const content = rt.createElement("div");
    content.classList.add("wx-modal-content");

    // an article inside the body may well end in a footer of its own
    const inner = rt.createElement("footer");
    inner.textContent = "article footer";
    content.appendChild(inner);
    host.appendChild(content);

    rt.document.body.appendChild(host);
    rt.wx.Controller.createInstances(host);

    const ctrl = rt.wx.Controller.instanceMap.get(host);

    assert.doesNotMatch(ctrl._footerDiv.textContent, /article footer/, "it stays where it was written");
    assert.match(ctrl._bodyDiv.textContent, /article footer/);
});

test("a dialog nested in the content keeps its own bars", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const host = rt.createElement("dialog");
    host.classList.add("wx-webui-modal");

    const content = rt.createElement("div");
    content.classList.add("wx-modal-content");

    // a form carrying a whole dialog of its own - the document editor is one - must not be
    // dismantled to build the dialog around it
    const nested = rt.createElement("dialog");
    nested.classList.add("wx-webui-modal");

    const nestedTitle = rt.createElement("div");
    nestedTitle.classList.add("wx-modal-header");
    nestedTitle.textContent = "inner name";
    nested.appendChild(nestedTitle);

    content.appendChild(nested);
    host.appendChild(content);

    rt.document.body.appendChild(host);
    rt.wx.Controller.createInstances(host);

    const ctrl = rt.wx.Controller.instanceMap.get(host);

    assert.doesNotMatch(ctrl._titleHeading.textContent, /inner name/, "the inner title is not hoisted");
});

test("the lift reports whether the subtree declared a title, so a caller can fall back", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const { ctrl } = mount(rt, [{ tag: "div", cls: "wx-modal-content", text: "Body" }]);

    const root = rt.createElement("div");
    const header = rt.createElement("header");

    header.textContent = "Served";
    root.appendChild(header);
    rt.document.body.appendChild(root);

    assert.equal(ctrl.liftTitle(root), 1, "a served subtree can be lifted the same way");
    assert.match(ctrl._titleHeading.textContent, /Served/);
    assert.equal(ctrl.liftTitle(root), 0, "and reports nothing left to lift");
});

/**
 * Builds a dialog whose header carries an icon in front of its title, as ControlModal renders it.
 * @param {object} rt - The loaded runtime.
 * @param {HTMLElement} [parent] - The element the dialog is placed in; the body by default.
 * @returns {HTMLElement} The dialog host, not yet mounted.
 */
function iconDialog(rt, parent) {
    const host = rt.createElement("dialog");
    host.classList.add("wx-webui-modal");

    const header = rt.createElement("div");
    header.classList.add("wx-modal-header");
    const icon = rt.createElement("span");
    icon.classList.add("wx-modal-icon");
    icon.setAttribute("aria-hidden", "true");
    icon.appendChild(rt.createElement("i"));
    header.appendChild(icon);
    header.appendChild(rt.document.createTextNode("Name"));
    host.appendChild(header);

    (parent ?? rt.document.body).appendChild(host);

    return host;
}

test("the icon of a dialog stands on the title bar in front of the heading", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const host = iconDialog(rt);
    rt.wx.Controller.createInstances(host);
    const ctrl = rt.wx.Controller.instanceMap.get(host);

    const bar = [...ctrl._headerDiv.children];
    assert.strictEqual(bar[0].classList.contains("wx-modal-icon"), true, "the icon leads the bar");
    assert.strictEqual(bar[1], ctrl._titleHeading, "the heading follows it");
    assert.strictEqual(ctrl._titleHeading.querySelector(".wx-modal-icon"), null, "the heading carries the title alone");
    assert.match(ctrl._titleHeading.textContent, /Name/);
});

test("the icon outlives a heading rewritten with the title of what a dialog loads", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const host = iconDialog(rt);
    rt.wx.Controller.createInstances(host);
    const ctrl = rt.wx.Controller.instanceMap.get(host);

    // what the remote dialogs do once their page arrived
    ctrl._titleHeading.textContent = "Loaded";

    assert.notStrictEqual(ctrl._headerDiv.querySelector(":scope > .wx-modal-icon"), null);
});

test("a dialog without an icon shows the heading alone", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const { ctrl } = mount(rt, [{ tag: "div", cls: "wx-modal-header", text: "Name" }]);

    assert.strictEqual(ctrl._headerDiv.querySelector(".wx-modal-icon"), null);
    assert.strictEqual(ctrl._headerDiv.children[0], ctrl._titleHeading);
});

test("the icon of a dialog nested inside is left to that dialog", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const outer = rt.createElement("dialog");
    outer.classList.add("wx-webui-modal");
    const content = rt.createElement("div");
    content.classList.add("wx-modal-content");
    outer.appendChild(content);
    rt.document.body.appendChild(outer);

    const inner = iconDialog(rt, content);
    // the inner dialog is not mounted yet, so only the outer controller looks at it
    inner.classList.remove("wx-webui-modal");

    rt.wx.Controller.createInstances(outer);
    const ctrl = rt.wx.Controller.instanceMap.get(outer);

    assert.strictEqual(ctrl._headerDiv.querySelector(".wx-modal-icon"), null, "the outer bar takes no icon");
    assert.notStrictEqual(inner.querySelector(".wx-modal-icon"), null, "the inner dialog keeps its own");
});

/**
 * Builds a dialog whose header carries a badge behind its title, as ControlModal renders it.
 * @param {object} rt - The loaded runtime.
 * @returns {HTMLElement} The dialog host, not yet mounted.
 */
function badgeDialog(rt) {
    const host = rt.createElement("dialog");
    host.classList.add("wx-webui-modal");
    host.id = "dlg";

    const header = rt.createElement("div");
    header.classList.add("wx-modal-header");
    header.appendChild(rt.document.createTextNode("Name"));
    const badge = rt.createElement("span");
    badge.classList.add("badge");
    badge.classList.add("wx-modal-badge");
    badge.textContent = "Draft";
    header.appendChild(badge);
    host.appendChild(header);

    rt.document.body.appendChild(host);

    return host;
}

test("the badge of a dialog follows the heading on the title bar", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const host = badgeDialog(rt);
    rt.wx.Controller.createInstances(host);
    const ctrl = rt.wx.Controller.instanceMap.get(host);

    const bar = [...ctrl._headerDiv.children];
    assert.strictEqual(bar[0], ctrl._titleHeading, "the heading leads the bar");
    assert.strictEqual(bar[1].classList.contains("wx-modal-badge"), true, "the badge follows it");
    assert.strictEqual(ctrl._titleHeading.textContent.includes("Draft"), false, "the heading carries the title alone");
    assert.strictEqual(ctrl._titleHeading.classList.contains("flex-grow-1"), false, "the heading leaves the free space to the badge");
});

test("the badge joins the accessible name of the dialog", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const host = badgeDialog(rt);
    rt.wx.Controller.createInstances(host);
    const ctrl = rt.wx.Controller.instanceMap.get(host);

    assert.strictEqual(host.getAttribute("aria-labelledby"), ctrl._titleHeading.id + " " + ctrl._badge.id);
});

test("the badge outlives a heading rewritten with the title of what a dialog loads", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const host = badgeDialog(rt);
    rt.wx.Controller.createInstances(host);
    const ctrl = rt.wx.Controller.instanceMap.get(host);

    ctrl._titleHeading.textContent = "Loaded";

    assert.notStrictEqual(ctrl._headerDiv.querySelector(":scope > .wx-modal-badge"), null);
});

test("a dialog without a badge keeps a growing heading and the title as its name", () => {
    const rt = loadWebUi({ browser: true, extraFiles: FILES });
    const { host, ctrl } = mount(rt, [{ tag: "div", cls: "wx-modal-header", text: "Name" }]);

    assert.strictEqual(ctrl._titleHeading.classList.contains("flex-grow-1"), true);
    assert.strictEqual(host.getAttribute("aria-labelledby"), ctrl._titleHeading.id);
});
