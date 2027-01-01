import { test } from "node:test";
import assert from "node:assert/strict";
import { loadEditor } from "./editor.runtime.mjs";
const addons = {
    badge: { type: "inline", properties: [{ name: "text" }], renderer: data => `<span class="badge">${data.text}</span>` },
    box: { type: "block", isContainer: true, content: "<p>inside</p>" },
    life: { type: "block", properties: [{ name: "size" }], renderer: data => `<div class="wx-webui-gameoflife" data-size="${data.size}"></div>` }
};
test("add-on values contain configuration rather than live widget DOM", () => {
    const r = loadEditor({ addons }); const M = r.wx.EditorModel;
    r.editor.dispatch({ type: "insertNodes", nodes: [M.node("addon", [], { name: "life", container: false, data: { size: "10" } })] });
    r.root.querySelector(".wx-addon-body-widget").innerHTML = "<canvas>temporary</canvas>";
    assert.equal(r.editor.value.includes("canvas"), false); r.editor.render();
    assert.ok(r.root.querySelector(".wx-webui-gameoflife"));
});
test("nested editable containers retain their recursive document through JSON reload", () => {
    const r = loadEditor({ addons }); const M = r.wx.EditorModel;
    r.editor.dispatch({ type: "insertNodes", nodes: [M.node("addon", [M.node("p", [{ type: "text", text: "inside", marks: {} }])], { name: "box", container: true, data: {} })] });
    const saved = r.editor.value; r.editor.value = "<p>other</p>"; r.editor.value = saved;
    assert.equal(r.root.querySelector(".wx-addon-body-container").textContent, "inside");
    assert.equal(r.editor._history.canUndo(), false);
});
test("configuration edits and atom removal have independent undo actions", () => {
    const r = loadEditor({ addons }); const M = r.wx.EditorModel;
    r.editor.dispatch({ type: "insertNodes", nodes: [M.node("addon", [], { name: "badge", inline: true, data: { text: "old" } })] });
    const id = M.entries(r.editor._state.doc).find(e => e.node.type === "addon").node.id;
    r.editor.updateNode(id, { data: { text: "new" } }); r.editor.removeNode(id);
    r.editor.execCommand("undo"); assert.match(r.root.textContent, /new/);
    r.editor.execCommand("undo"); assert.match(r.root.textContent, /old/);
});
test("disabled container bodies do not reopen nested editing hosts", () => {
    const r = loadEditor({ addons, disabled: true, html: '<div class="wx-addon-frame" data-addon-id="box"><div class="wx-addon-body-container"><p>inside</p></div></div>' });
    assert.equal(r.root.querySelector(".wx-addon-body-container").getAttribute("contenteditable"), "false");
});

test("semantic containers support typing, paragraphs, formatting, deletion, undo and reload", () => {
    for (const [name, color] of [["note", "warning"], ["info", "info"], ["warning", "warning"], ["error", "danger"], ["success", "success"]]) {
        const r = loadEditor({ html: "<p>Before</p>", files: ["editor/addons.js", "editor/addons/default.js", "webexpress.webui.content.js"] });
        const plugin = r.editor._addonPlugin;
        plugin._openModal(r.editor, "_selectionModal", "editor-addon", "Add-ons");
        plugin._insertAddon(r.wx.EditorAddOns.get(name + "-box"), {});
        let body = r.root.querySelector(".wx-addon-body-container");
        assert.equal(body.getAttribute("contenteditable"), "true");
        assert.equal(body.classList.contains("alert-" + color), true);
        assert.equal(body.querySelector(".wx-editor-row"), null);
        const entry = r.wx.EditorModel.entries(r.editor._state.doc).find(e => e.node.type === "addon");
        r.select(entry.start, entry.end - 1);
        r.input("insertText", "Editable");
        r.input("insertParagraph");
        r.editor.execCommand("bold");
        r.input("insertText", "Second");
        const state = r.editor.value;
        r.editor.value = state;
        body = r.root.querySelector(".wx-addon-body-container");
        assert.equal(body.querySelectorAll("p").length, 2);
        assert.equal(body.querySelector("strong").textContent, "Second");
        assert.equal(body.textContent, "EditableSecond");
        const second = r.wx.EditorModel.entries(r.editor._state.doc).find(e => e.node.type === "p" && e.node.children.some(n => n.text === "Second"));
        r.select(second.start, second.end - 1);
        r.input("deleteContentForward");
        assert.equal(r.root.querySelector(".wx-addon-body-container").textContent, "Editable");
        r.editor.execCommand("undo");
        assert.equal(r.root.querySelector(".wx-addon-body-container").textContent, "EditableSecond");
        const reading = r.wx.ContentFormat.toFragment(r.editor.value);
        assert.equal(reading.querySelector(".wx-content-addon").classList.contains("alert-" + color), true);
        assert.equal(reading.querySelector(".wx-content-addon").textContent, "EditableSecond");
        assert.equal(r.wx.EditorAddOns.get("card-container"), undefined);
    }
});

test("saved warning widgets gain editable content without losing authored HTML text", () => {
    const files = ["editor/addons/default.js"];
    const r = loadEditor({ files, html: '<div class="wx-addon-frame" data-addon-id="warning-box"><div class="wx-addon-body-widget"><p>Existing warning</p></div></div>' });
    assert.equal(r.root.querySelector(".wx-addon-body-container").textContent, "Existing warning");
    const state = r.editor.getState();
    const node = r.wx.EditorModel.entries(state.doc).find(e => e.node.type === "addon").node;
    node.attrs.container = false;
    node.children = [];
    r.editor.value = state;
    assert.equal(r.root.querySelector(".wx-addon-body-container").getAttribute("contenteditable"), "true");
    assert.ok(r.root.querySelector(".wx-addon-body-container p"));
});

test("removing a container from the catalog preserves its authored HTML content", () => {
    const r = loadEditor({ files: ["editor/addons/default.js"], html: '<div class="wx-addon-frame" data-addon-id="card-container"><div class="wx-addon-body-container"><p>Retained <strong>content</strong></p></div></div>' });
    assert.equal(r.editor.exportHtml({ layout: false }), "<p>Retained <strong>content</strong></p>");
    assert.equal(r.wx.EditorAddOns.get("card-container"), undefined);
});

test("box border properties survive insertion, editing, undo and reading conversion", () => {
    const r = loadEditor({ html: "<p>{</p>", files: ["editor/addons.js", "webexpress.webui.content.js"] });
    r.wx.BoxCtrl = { LAYOUTS: ["solid", "dashed"] };
    r.load("editor/addons/box.js");
    r.select(1);
    const plugin = r.editor._addonPlugin;
    plugin._openModal(r.editor, "_selectionModal", "editor-addon", "Add-ons", { anchor: 0, focus: 1 });
    const definition = r.wx.EditorAddOns.get("box");
    plugin._openPropertyDialog(definition);
    const color = plugin._propertyColorControls.get("borderColor");
    assert.ok(color instanceof r.wx.InputColorCtrl);
    color.value = "#cc2255";
    plugin._handlePropertySave();
    let frame = r.root.querySelector('[data-addon-id="box"]');
    assert.equal(r.root.querySelector(".wx-editor-region").textContent.includes("{"), false);
    assert.equal(frame.dataset.borderColor, "#cc2255");
    assert.equal(frame.querySelector(".wx-addon-body-container").style.getPropertyValue("--wx-box-line-color"), "#cc2255");
    plugin._openSettingsForNode(r.editor, frame);
    assert.equal(plugin._propertyColorControls.get("borderColor").value, "#cc2255");
    plugin._propertyColorControls.get("borderColor").value = "#336699";
    plugin._handlePropertySave();
    assert.equal(r.root.querySelector('[data-addon-id="box"]').dataset.borderColor, "#336699");
    r.editor.execCommand("undo");
    assert.equal(r.root.querySelector('[data-addon-id="box"]').dataset.borderColor, "#cc2255");
    const reading = r.wx.ContentFormat.toFragment(r.editor.value);
    assert.equal(reading.querySelector(".wx-webui-box").dataset.borderColor, "#cc2255");
});


test("notes remain visible in ContentCtrl while author instructions stay hidden", () => {
    const r = loadEditor({ files: ["editor/addons.js", "editor/addons/default.js", "webexpress.webui.content.js"] });
    const plugin = r.editor._addonPlugin;
    const definition = r.wx.EditorAddOns.get("note-box");
    assert.equal(definition.icon, "note-sticky");
    plugin._openModal(r.editor, "_selectionModal", "editor-addon", "Add-ons");
    plugin._insertAddon(definition, {});
    const note = r.wx.EditorModel.entries(r.editor._state.doc).find(entry => entry.node.type === "addon");
    r.select(note.start, note.end - 1);
    r.input("insertText", "Notiz für Leser <script>alert(1)</script>");
    const saved = r.editor.value;
    r.editor.removeNode(note.node.id);
    assert.equal(r.root.querySelector('[data-addon-id="note-box"]'), null);
    r.editor.execCommand("undo");
    assert.equal(r.editor.value, saved);
    r.editor.execCommand("redo");
    assert.equal(r.root.querySelector('[data-addon-id="note-box"]'), null);
    r.editor.value = saved;
    r.editor.dispatch({ type: "insertNodes", nodes: [r.wx.EditorModel.node("atom", [], { kind: "instruction", text: "Author only" })] });

    // the runtime omits unrelated child controllers; the real content converter still runs
    r.wx.Controller.createInstances = () => {};
    const host = r.document.createElement("div");
    r.document.body.appendChild(host);
    const content = new r.wx.ContentCtrl(host);
    content.value = r.editor.value;
    const block = host.querySelector('.wx-content-addon[data-addon-id="note-box"]');
    assert.ok(block);
    assert.equal(block.classList.contains("alert-warning"), true);
    assert.equal(block.textContent, "Notiz für Leser <script>alert(1)</script>");
    assert.equal(host.querySelector("script"), null);
    assert.equal(host.querySelector(".wx-editor-instruction"), null);
    assert.equal(host.querySelector(".wx-addon-header"), null);
    assert.equal(host.querySelector("[contenteditable]"), null);
    assert.equal(host.querySelector("[draggable]"), null);
    assert.equal(host.querySelector("input"), null);
    content.destroy();
    r.editor.destroy();
});

/**
 * Opens the property dialog of an add-on whose entries are found by a search.
 * @param {Array<object>} properties - The properties.
 * @param {object} [data] - The values of an add-on that is in the document already.
 * @param {object} [members] - Further members of the add-on's definition.
 * @returns {object} The runtime, the plugin and the field of a property by its name.
 */
function searching(properties, data, members) {
    const r = loadEditor({ files: ["editor/addons.js"], addons: { page: { type: "block", properties, renderer: () => "<div></div>", ...members } } });
    const plugin = r.plugins.get("addons");
    plugin._currentEditor = r.editor;
    plugin._activeAddonId = null;
    if (data) {
        const node = r.wx.EditorModel.node("addon", [], { name: "page", container: false, data });
        r.editor.dispatch({ type: "insertNodes", nodes: [node] });
        plugin._activeAddonId = node.id;
    }
    plugin._openPropertyDialog(r.wx.EditorAddOns.get("page"));
    const saved = () => r.wx.EditorModel.entries(r.editor._state.doc).find(e => e.node.type === "addon").node.attrs.data;
    return { r, plugin, saved, field: name => plugin._propModal.querySelector(`[data-prop-name="${name}"]`), ctrl: name => r.wx.Controller.instanceMap.get(plugin._propModal.querySelector(`[data-prop-name="${name}"]`)) };
}
/** Waits for the answers of the searches under way. */
const answered = () => new Promise(resolve => setImmediate(resolve));

test("a search property offers what it finds and stores the value, not the name", async () => {
    const asked = [];
    const pages = [{ value: "KB-1", text: "KB-1 First" }, { value: "KB-2", text: "KB-2 Second" }];
    const { r, plugin, saved, field, ctrl } = searching([{ name: "key", type: "search", placeholder: "Search", search: async (term) => { asked.push(term); return pages.filter(x => x.text.includes(term)); } }]);

    await answered();
    assert.deepEqual(asked, [""], "the first entries are there before anything is typed");
    assert.deepEqual(Array.from(ctrl("key")._items, x => x.id), ["KB-1", "KB-2"]);
    assert.equal(ctrl("key")._selection.textContent, "Search");

    ctrl("key")._filterInput.value = "Second";
    ctrl("key")._dispatch(r.wx.Event.CHANGE_FILTER_EVENT, { filter: "Second" });
    r.flush();
    await answered();
    assert.deepEqual(asked, ["", "Second"]);
    assert.deepEqual(Array.from(ctrl("key")._items, x => x.id), ["KB-2"]);

    ctrl("key").value = ["KB-2"];
    assert.equal(field("key").value, "KB-2");
    plugin._handlePropertySave();
    assert.equal(saved().key, "KB-2");
});

test("a search property names a stored value and keeps one that is not found", async () => {
    const properties = [{ name: "key", type: "search", search: async () => [{ value: "KB-1", text: "KB-1 First" }] }];
    const known = searching(properties, { key: "KB-1" });
    assert.equal(known.ctrl("key")._selection.textContent, "KB-1", "until the answer is there the value stands for itself");
    await answered();
    assert.equal(known.ctrl("key")._selection.textContent, "KB-1 First");

    const gone = searching(properties, { key: "OLD-9" });
    await answered();
    assert.equal(gone.ctrl("key")._selection.textContent, "OLD-9");
    gone.plugin._handlePropertySave();
    assert.equal(gone.saved().key, "OLD-9");

    const broken = searching([{ name: "key", type: "search", search: async () => { throw new Error("offline"); } }], { key: "KB-1" });
    const warn = console.warn;
    console.warn = () => {};
    await answered();
    console.warn = warn;
    broken.plugin._handlePropertySave();
    assert.equal(broken.saved().key, "KB-1", "a search that fails loses nothing");
});

test("a search property knows the other fields and is asked anew when its menu opens", async () => {
    const asked = [];
    const { r, field } = searching([
        { name: "class", type: "search", search: (term, context) => { asked.push([context.data.workspace, Array.from(context.values)]); return []; } },
        { name: "workspace", type: "text", default: "KB" }
    ], { class: "Page" });

    await answered();
    assert.deepEqual(asked, [["KB", ["Page"]]], "the field after it is there already");
    field("workspace").value = "OPS";
    field("class").dispatchEvent({ type: r.wx.Event.DROPDOWN_SHOW_EVENT, stopPropagation() {} });
    await answered();
    assert.deepEqual(asked[1], ["OPS", ["Page"]]);
});

test("a search property for several values reads and writes them with its separator", async () => {
    const properties = [{ name: "columns", type: "search", multiple: true, separator: ",", search: async () => [{ value: "Key", text: "Key" }, { value: "Owner", text: "Responsible" }] }];
    const { plugin, saved, ctrl } = searching(properties, { columns: "Owner, Nonsense" });

    await answered();
    assert.deepEqual(Array.from(ctrl("columns")._selection.querySelectorAll(".wx-chip"), x => x.textContent), ["Responsible", "Nonsense"]);
    ctrl("columns").value = [...ctrl("columns").value, "Key"];
    plugin._handlePropertySave();
    assert.equal(saved().columns, "Owner,Nonsense,Key");
});

test("an answer that is overtaken by a later search is dropped", async () => {
    const waiting = [];
    const { r, field, ctrl } = searching([{ name: "key", type: "search", search: () => new Promise(resolve => waiting.push(resolve)) }]);

    await answered();
    field("key").dispatchEvent({ type: r.wx.Event.DROPDOWN_SHOW_EVENT, stopPropagation() {} });
    await answered();
    waiting[1]([{ value: "new", text: "new" }]);
    waiting[0]([{ value: "old", text: "old" }]);
    await answered();
    assert.deepEqual(Array.from(ctrl("key")._items, x => x.id), ["new"]);
});

test("a property brings its own field, which is filled and read through its value", () => {
    const ids = [];
    const own = document => (id) => {
        const field = document.createElement("div");
        field.id = id;
        ids.push(id);
        Object.defineProperty(field, "value", { get: () => field.textContent, set: value => field.textContent = value });
        return field;
    };
    const { r, plugin, saved, field } = searching([{ name: "max", type: "number", default: 5 }]);

    // the fields are built with the document of the runtime, which exists from here on
    r.wx.EditorAddOns.get("page").properties.unshift(
        { name: "filter", type: "text", default: "a", create: own(r.document) },
        { name: "tone", type: "color", default: "b", create: own(r.document) });
    plugin._openPropertyDialog(r.wx.EditorAddOns.get("page"));

    assert.deepEqual(ids, [plugin._propModal.id + "-filter", plugin._propModal.id + "-tone"]);
    assert.equal(field("filter").value, "a", "a missing value falls back to the default");
    assert.equal(field("tone").value, "b", "the field decides over the type");
    field("filter").value = "x and y";
    plugin._handlePropertySave();
    assert.deepEqual({ ...saved() }, { filter: "x and y", tone: "b", max: "5" });
});

test("an add-on shows former properties as those of today and stores them when saved", () => {
    const properties = [{ name: "filter", type: "text", default: "everything" }];
    const upgrade = data => ({ filter: data.filter ?? "project = " + data.project });
    const former = searching(properties, { project: "KB" }, { upgrade });

    assert.equal(former.field("filter").value, "project = KB");
    assert.deepEqual({ ...former.saved() }, { project: "KB" }, "opening the dialog changes nothing");
    former.plugin._handlePropertySave();
    assert.deepEqual({ ...former.saved() }, { filter: "project = KB" });

    const fresh = searching(properties, undefined, { upgrade: () => assert.fail("a new add-on has no former properties") });
    assert.equal(fresh.field("filter").value, "everything");
});

/** An add-on that tells its content from its options, and what its frame offers. */
function parted(members, data) {
    const definition = { label: "Formula", type: "block", renderer: () => "<div></div>", properties: [
        { name: "latex", default: "", content: true },
        { name: "align", label: "Alignment", default: "center" },
        { name: "tag", label: "Number", default: "" }], ...members };
    const r = loadEditor({ files: ["editor/addons.js"], addons: { formula: definition } });
    // the editor works with a copy of its own
    const plugin = r.editor._addonPlugin;
    const all = () => Array.from(r.wx.EditorModel.entries(r.editor._state.doc)).filter(e => e.node.type === "addon");
    if (data) r.editor.dispatch({ type: "insertNodes", nodes: [r.wx.EditorModel.node("addon", [], { name: "formula", container: false, inline: definition.type === "inline", data })] });
    plugin._currentEditor = r.editor;
    plugin._activeAddonId = null;
    return {
        r, plugin, all,
        saved: () => ({ ...all()[0].node.attrs.data }),
        commands: () => Array.from(r.root.querySelectorAll("[data-addon-command]"), x => x.dataset.addonCommand),
        press: name => r.root.querySelector(`[data-addon-command="${name}"]`).dispatchEvent({ type: "click" }),
        fields: () => Array.from(plugin._propModal.querySelectorAll("[data-prop-name]"), x => x.dataset.propName),
        field: name => plugin._propModal.querySelector(`[data-prop-name="${name}"]`),
        title: () => plugin._propModal.querySelector(".wx-modal-header").textContent
    };
}

test("the pen edits the content of an add-on, the gear its options, and either keeps the rest", () => {
    const x = parted({}, { latex: "x", align: "left", tag: "1" });
    assert.deepEqual(x.commands(), ["edit", "properties"]);

    x.press("edit");
    assert.deepEqual([x.fields(), x.title()], [["latex"], "Formula"]);
    assert.equal(x.plugin._propModal.querySelector("label"), null, "a field without a label names itself");
    x.field("latex").value = "y";
    x.plugin._handlePropertySave();
    assert.deepEqual(x.saved(), { latex: "y", align: "left", tag: "1" });

    x.press("properties");
    assert.deepEqual([x.fields(), x.title()], [["align", "tag"], "webexpress.webui:editor.addon.properties"]);
    x.field("align").value = "right";
    x.plugin._handlePropertySave();
    assert.deepEqual(x.saved(), { latex: "y", align: "right", tag: "1" });
    x.r.editor.execCommand("undo");
    assert.equal(x.saved().align, "left");

    x.r.editor.disabled = true;
    assert.ok(Array.from(x.r.root.querySelectorAll("[data-addon-command]")).every(button => button.disabled));
});

test("a frame offers only what its add-on has", () => {
    assert.deepEqual(parted({ type: "inline", properties: [{ name: "latex", content: true }] }, { latex: "x" }).commands(), ["edit"]);
    assert.deepEqual(parted({ properties: [{ name: "align", label: "Alignment" }] }, { align: "left" }).commands(), ["properties"]);
    assert.deepEqual(parted({ properties: undefined }, {}).commands(), []);
});

test("a new add-on is asked for its content and starts with the defaults of its options", () => {
    const x = parted({});
    x.plugin._openContent(x.r.wx.EditorAddOns.get("formula"));
    assert.deepEqual(x.fields(), ["latex"]);
    x.field("latex").value = "z";
    x.plugin._handlePropertySave();
    assert.deepEqual(x.saved(), { latex: "z", align: "center", tag: "" });

    // one that marks no content is asked for everything, as before
    const plain = parted({ properties: [{ name: "a", label: "A" }, { name: "b", label: "B" }] });
    plain.plugin._openContent(plain.r.wx.EditorAddOns.get("formula"));
    assert.deepEqual(plain.fields(), ["a", "b"]);
});

test("an add-on brings its own editor for its content", () => {
    const opened = [];
    const edit = context => { opened.push(context); };
    const x = parted({ edit }, { latex: "x", align: "left", tag: "1" });
    assert.deepEqual(x.commands(), ["edit", "properties"]);

    x.press("edit");
    assert.equal(x.plugin._propModal, null, "the dialog of the properties stays closed");
    assert.equal(opened[0].editor, x.r.editor);
    assert.deepEqual({ ...opened[0].data }, { latex: "x", align: "left", tag: "1" });
    opened[0].save({ latex: "y" });
    assert.deepEqual(x.saved(), { latex: "y", align: "left", tag: "1" });

    // a new one is inserted when it is saved, not when its editor opens
    const fresh = parted({ edit });
    fresh.plugin._openContent(fresh.r.wx.EditorAddOns.get("formula"));
    assert.equal(fresh.all().length, 0);
    opened[1].save({ latex: "z" });
    assert.deepEqual(fresh.saved(), { latex: "z", align: "center", tag: "" });

    // the caret returns when its dialog is closed without a change
    const back = [];
    const dialog = {};
    const closing = parted({ edit: () => ({ _element: dialog }) }, { latex: "x", align: "left", tag: "1" });
    closing.r.editor.preserveDialogSelection = (...args) => back.push(args);
    closing.press("edit");
    assert.equal(back[0][0], dialog);

    // where it cannot be used the dialog with the content takes its place
    const declined = parted({ edit: () => false }, { latex: "x", align: "left", tag: "1" });
    declined.press("edit");
    assert.deepEqual(declined.fields(), ["latex"]);
});
