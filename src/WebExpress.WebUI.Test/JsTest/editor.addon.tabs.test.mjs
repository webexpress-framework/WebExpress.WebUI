/**
 * Headless tests for the tabs of a document (editor/addons/tabs.js): inserting them, adding,
 * naming and filling sections, the stored value, and the reading view with the real TabCtrl.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import { loadEditor } from "./editor.runtime.mjs";
import { loadWebUi, webuiAsset } from "./harness.mjs";

const FILES = ["editor/addons.js", "editor/addons/tabs.js", "webexpress.webui.content.js"];

/** The sections of the first tabs block as title and text. */
const sections = rt => {
    const M = rt.wx.EditorModel;
    const tabs = M.entries(rt.editor._state.doc).find(entry => entry.node.attrs?.name === "tabs").node;
    return Array.from(tabs.children, node => [node.attrs.name, node.attrs.data?.title, M.leaves(node).map(leaf => leaf.text ?? "").join("")]);
};

/** Inserts the add-on the way the library does. */
function insert(rt) {
    const plugin = rt.editor._addonPlugin;
    plugin._openModal(rt.editor, "_selectionModal", "editor-addon", "Add-ons");
    plugin._insertAddon(rt.wx.EditorAddOns.get("tabs"), {});
    return plugin;
}

/** Puts the caret into a section. */
function enter(rt, title) {
    const entry = rt.wx.EditorModel.entries(rt.editor._state.doc).find(e => e.node.attrs?.data?.title === title);
    rt.select(entry.start);
    return entry;
}

test("tabs start with two sections that take any content and survive saving", () => {
    const rt = loadEditor({ files: FILES, language: "en" });
    insert(rt);
    assert.deepEqual(sections(rt), [["tab", "Tab 1", ""], ["tab", "Tab 2", ""]]);
    enter(rt, "Tab 1");
    rt.input("insertText", "first");
    enter(rt, "Tab 2");
    rt.input("insertText", "second");
    // a section is a container like any other: a table and further tabs fit into it
    rt.editor.dispatch({ type: "insertNodes", nodes: [rt.wx.EditorModel.node("table", [rt.wx.EditorModel.node("tbody", [rt.wx.EditorModel.node("tr", [rt.wx.EditorModel.node("td")])])])] });
    rt.wx.EditorModel.check(rt.editor._state.doc);
    const saved = rt.editor.value;
    rt.editor.value = "<p>other</p>";
    rt.editor.value = saved;
    assert.deepEqual(sections(rt).map(([, title, text]) => [title, text]), [["Tab 1", "first"], ["Tab 2", "second"]]);
    assert.equal(rt.root.querySelectorAll('[data-addon-id="tabs"] table').length, 1);
    assert.equal(rt.editor.value, saved);
});

test("the frame adds a section, a section is renamed in its properties and removed again", () => {
    const rt = loadEditor({ files: FILES, language: "en" });
    const plugin = insert(rt);
    const add = () => { const button = rt.root.querySelector('[data-addon-command="add-child"]'); button.dispatchEvent({ type: "click", target: button }); };
    assert.equal(rt.root.querySelectorAll('[data-addon-command="add-child"]').length, 1, "a section itself has nothing to add");
    add();
    rt.input("insertText", "typed at once");
    assert.deepEqual(sections(rt).at(-1), ["tab", "Tab 3", "typed at once"]);
    rt.editor.execCommand("undo");
    rt.editor.execCommand("undo");
    assert.equal(sections(rt).length, 2);

    const frame = rt.root.querySelectorAll('[data-addon-id="tab"]')[1];
    plugin._openSettingsForNode(rt.editor, frame);
    plugin._propModal.querySelector("[data-prop-name]").value = "Costs <b>";
    plugin._handlePropertySave();
    assert.equal(sections(rt)[1][1], "Costs <b>");
    const title = rt.root.querySelectorAll('[data-addon-id="tab"]')[1].querySelector(".wx-addon-title");
    assert.equal(title.textContent, "Costs <b>", "the frame shows which section it is");

    for (const node of rt.wx.EditorModel.entries(rt.editor._state.doc).filter(e => e.node.attrs?.name === "tab").map(e => e.node.id)) rt.editor.removeNode(node);
    add();
    assert.deepEqual(sections(rt), [["tab", "Tab 1", ""]], "an emptied block starts over");
});

test("the library offers the tabs and not their parts", () => {
    const rt = loadEditor({ files: [...FILES, "panels/webexpress.webui.panel.editor.addon.js"] });
    rt.wx.EditorAddOns.getAll = () => ["tabs", "tab"].map(id => rt.wx.EditorAddOns.get(id));
    const modal = {};
    rt.panels.get("editor-addon-page").render(rt.document.createElement("div"), modal);
    assert.deepEqual(Array.from(modal._addonState.addons, addon => addon.id), ["tabs"]);
});

test("the reading view keeps every section with its title until the control takes over", () => {
    const rt = loadEditor({ files: FILES, language: "en" });
    insert(rt);
    enter(rt, "Tab 1");
    rt.input("insertText", "first");
    const reading = rt.wx.ContentFormat.toFragment(rt.editor.value);
    const block = reading.querySelector(".wx-webui-document-tabs");
    assert.ok(block);
    assert.deepEqual(Array.from(block.querySelectorAll(".wx-document-tab"), tab => tab.getAttribute("data-title")), ["Tab 1", "Tab 2"]);
    assert.equal(reading.querySelector(".wx-addon-header"), null);
});

/** Builds the block the reading view hands to the control. */
function block(rt, ...parts) {
    const element = rt.document.createElement("div");
    for (const [title, text] of parts) {
        const part = rt.document.createElement(title === null ? "p" : "div");
        if (title !== null) { part.className = "wx-content-addon wx-document-tab"; part.setAttribute("data-title", title); }
        const body = rt.document.createElement("span");
        body.textContent = text;
        part.appendChild(body);
        element.appendChild(part);
    }
    rt.document.body.appendChild(element);
    return element;
}

test("the control shows the sections as the panes of a tab control", () => {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.tab.js", "editor/addons/tabs.js"] });
    rt.wx.ContentFormat = { _isEmptyParagraph: () => false };
    const element = block(rt, [null, "lead"], ["One", "first"], [null, "between"], ["", "second"]);
    const ctrl = new rt.wx.DocumentTabsCtrl(element);
    const buttons = Array.from(element.querySelectorAll(".nav-link"));
    assert.equal(buttons.length, 2);
    assert.match(buttons[0].textContent, /One/);
    const panes = Array.from(element.querySelectorAll(".tab-pane"));
    assert.deepEqual(panes.map(pane => pane.classList.contains("active")), [true, false]);
    assert.match(panes[0].textContent, /first.*between/, "a text between two sections joins the one before it");
    assert.match(element.childNodes[0].textContent, /lead/);
    assert.equal(panes[0].getAttribute("data-label") ?? panes[0].dataset.label, "One", "the title the printed page shows");
    assert.notEqual(panes[0].id, panes[1].id);
    const other = new rt.wx.DocumentTabsCtrl(block(rt, ["One", "x"]));
    assert.notEqual(other._element.querySelector(".tab-pane").id, panes[0].id, "two blocks of a page share no id");
    ctrl.destroy();
    other.destroy();
});

test("the printed page shows every section under its title", () => {
    const css = fs.readFileSync(webuiAsset("webexpress.webui.editor.css").replace(/([\\/])js([\\/])/, "$1css$2"), "utf8");
    const print = [...css.matchAll(/@media print \{([\s\S]*?)\n\}/g)].map(match => match[1]).join("\n");
    assert.match(print, /\.tab-pane \{ display: block !important/);
    assert.match(print, /\.tab-pane::before \{ content: attr\(data-label\)/);
    assert.match(print, /\.wx-tab-header \{ display: none/);
});

/**
 * Opens a page with an anchor: tabs with a heading in the hidden section, and a contents list.
 * @param {string} hash - The anchor of the address.
 * @param {(rt: object, body: object, element: object) => void} [prepare] - Changes the page before it starts.
 * @returns {Promise<object>} The runtime, the titles of the open sections and the headings scrolled to.
 */
async function open(hash, prepare = () => { }) {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.tab.js", "editor/addons/tabs.js", "editor/addons/document.js"] });
    rt.wx.ContentFormat = { _isEmptyParagraph: () => false };
    rt.sandbox.window.location.hash = hash;
    const content = rt.document.createElement("div");
    content.className = "wx-content";
    rt.document.body.appendChild(content);
    const element = block(rt, ["One", "first"], ["Two", "second"]);
    content.appendChild(element);
    const heading = rt.document.createElement("h2");
    heading.textContent = "Costs";
    element.querySelectorAll(".wx-document-tab")[1].appendChild(heading);
    const scrolled = [];
    heading.scrollIntoView = () => scrolled.push(heading.textContent);
    prepare(rt, content, heading);
    const ctrl = new rt.wx.DocumentTabsCtrl(element);
    // the contents list starts after the tabs, and gives the headings their anchors even later
    const toc = rt.document.createElement("nav");
    content.appendChild(toc);
    new rt.wx.DocumentTocCtrl(toc);
    const active = () => Array.from(element.querySelectorAll(".tab-pane")).filter(pane => pane.classList.contains("active")).map(pane => pane.dataset.label);
    // turns of the timers instead of a time: on a busy machine a time passes before they ran
    for (let turn = 0; turn < 5; turn++) await new Promise(resolve => setTimeout(resolve, 0));
    return { rt, ctrl, active, scrolled };
}

test("a page opened with an anchor opens the section around it", async () => {
    const plain = await open("");
    assert.deepEqual([plain.active(), plain.scrolled], [["One"], []]);

    const generated = await open("#wx-heading-0");
    assert.deepEqual([generated.active(), generated.scrolled], [["Two"], ["Costs"]], "an anchor of the contents list");

    const named = await open("#caf%C3%A9", (rt, content, heading) => { heading.id = "caf\u00e9"; });
    assert.deepEqual(named.active(), ["Two"]);

    const elsewhere = await open("#elsewhere");
    assert.deepEqual([elsewhere.active(), elsewhere.scrolled], [["One"], []]);
});

test("an anchor that is no valid encoding breaks nothing", async () => {
    const broken = await open("#100%");
    assert.deepEqual(broken.active(), ["One"]);
    broken.rt.sandbox.window.dispatchEvent({ type: "hashchange" });
    assert.deepEqual(broken.active(), ["One"]);

    const literal = await open("#100%", (rt, content, heading) => { heading.id = "100%"; });
    assert.deepEqual(literal.active(), ["Two"]);
});
