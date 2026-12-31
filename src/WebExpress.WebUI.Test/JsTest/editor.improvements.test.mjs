/**
 * Pins the editing behaviour of the document structures: quotes, code blocks, lists, tables and
 * the ways out of them, together with the keyboard and the pickers that lead there.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadEditor } from "./editor.runtime.mjs";

const html = r => r.editor.exportHtml().replace(/^<div class="wx-editor-row"><div [^>]*>([\s\S]*)<\/div><\/div>$/, "$1").replace(/ (?:colspan|rowspan)="1"/g, "").replace(/<table[^>]*>/g, "<table>");
const type = (r, text) => { for (const character of text) r.input("insertText", character); };
const plugin = r => r.editor._plugins.find(entry => entry.onTransaction);
const key = (r, name, options = {}) => {
    const event = { key: name, target: r.root.querySelector(".wx-editor-region"), defaultPrevented: false, preventDefault() { this.defaultPrevented = true; }, ...options };
    r.editor._onKeyDown(event);
    return event;
};
const cells = r => r.wx.EditorModel.entries(r.editor._state.doc).filter(e => ["td", "th"].includes(e.node.type));
const table = "<table><tbody><tr><td>a</td><td>b</td><td>c</td></tr><tr><td>d</td><td>e</td><td>f</td></tr></tbody></table>";

test("the toolbar offers add-ons behind a plus", () => {
    const r = loadEditor({ files: ["editor/addons.js"], addons: { note: { type: "block", content: "<p>x</p>" } } });
    const button = r.editor._addonPlugin.createToolbar(r.editor).querySelector("button");
    assert.match(button.innerHTML, /class="plus"/);
    assert.ok(button.getAttribute("aria-label"), "the icon alone names nothing");
});

test("deleting at a block edge joins list items and paragraphs in both directions", () => {
    const back = loadEditor({ html: "<ul><li>a</li></ul><p>b</p>" });
    back.select(2); back.input("deleteContentBackward");
    assert.equal(html(back), "<ul><li><p>ab</p></li></ul>");
    const forward = loadEditor({ html: "<ul><li>a</li><li>b</li></ul>" });
    forward.select(1); forward.input("deleteContentForward");
    assert.equal(html(forward), "<ul><li><p>ab</p></li></ul>");
});

test("deleting at the edge of a cell pulls nothing into it", () => {
    const r = loadEditor({ html: table });
    const before = html(r), second = cells(r)[1];
    r.select(second.start); r.input("deleteContentBackward");
    assert.equal(html(r), before);
});

test("quotes group paragraphs, toggle off and are left by Enter", () => {
    const r = loadEditor({ html: "<p>a</p><p>b</p>" });
    r.select(0, 3);
    r.editor.execCommand("formatBlock", "blockquote");
    assert.equal(html(r), "<blockquote><p>a</p><p>b</p></blockquote>");
    r.select(3); r.input("insertParagraph"); r.input("insertParagraph"); type(r, "c");
    assert.equal(html(r), "<blockquote><p>a</p><p>b</p></blockquote><p>c</p>");
    r.select(0);
    r.editor.execCommand("formatBlock", "p");
    assert.equal(html(r), "<p>a</p><blockquote><p>b</p></blockquote><p>c</p>");
});

test("a code block takes several lines and is left by a second Enter at its end", () => {
    const r = loadEditor({ html: "<pre>a</pre>" });
    r.select(1); r.input("insertParagraph");
    assert.ok(r.root.querySelector("pre br"), "the new line is visible before anything is typed");
    assert.equal(html(r), "<pre>a\n</pre>", "the filler is not exported");
    type(r, "b"); r.input("insertParagraph"); r.input("insertParagraph"); type(r, "c");
    assert.equal(html(r), "<pre>a\nb</pre><p>c</p>");
});

test("outdenting keeps the reading order", () => {
    const nested = "<ul><li>p<ul><li>a</li><li>b</li></ul></li></ul>";
    const both = loadEditor({ html: nested });
    both.select(2, 5); both.editor.execCommand("outdent");
    assert.equal(html(both), "<ul><li><p>p</p></li><li><p>a</p></li><li><p>b</p></li></ul>");
    const first = loadEditor({ html: nested });
    first.select(2); first.editor.execCommand("outdent");
    assert.equal(html(first), "<ul><li><p>p</p></li><li><p>a</p><ul><li><p>b</p></li></ul></li></ul>");
});

test("deleting across cells empties them and keeps the grid", () => {
    const r = loadEditor({ html: table });
    r.select(cells(r)[1].start, cells(r)[4].end - 1); r.input("deleteContentBackward");
    assert.equal(cells(r).length, 6);
    assert.deepEqual(r.root.querySelectorAll("td").map(cell => cell.textContent), ["a", "", "", "", "", "f"]);
});

test("table commands act on every selected row and column, spans included", () => {
    const r = loadEditor({ html: table });
    let ids = cells(r).map(e => e.node.id);
    r.editor.dispatch({ type: "table", command: "deleteColumn", ids: [ids[0], ids[1]] });
    assert.equal(r.root.querySelectorAll("td").map(cell => cell.textContent).join(""), "cf");
    const s = loadEditor({ html: "<table><tbody><tr><td rowspan=\"3\">s</td><td>a</td></tr><tr><td>b</td></tr><tr><td>c</td></tr></tbody></table>" });
    ids = cells(s).map(e => e.node.id);
    s.editor.dispatch({ type: "table", command: "deleteRow", ids: [ids[1], ids[2]] });
    assert.equal(s.root.querySelectorAll("tr").length, 1);
    assert.equal(s.root.querySelectorAll("td").map(cell => cell.textContent).join(""), "sc");
    ids = cells(s).map(e => e.node.id);
    s.editor.dispatch({ type: "table", command: "clearCells", ids });
    assert.equal(s.root.querySelector("table").textContent, "");
});

test("a new table is captioned in the page's language and its first caption is ready to be typed over", () => {
    const r = loadEditor({ files: ["editor/table.js"] });
    r.editor._plugins[0]._insertTable(r.editor, 2, 2);
    assert.match(r.root.querySelector("th").textContent, /editor\.table\.column 1$/);
    const { anchor, focus } = r.editor.selection;
    assert.equal(focus - anchor, r.root.querySelector("th").textContent.length);
    r.input("insertText", "Name", { target: r.root.querySelector("th") });
    assert.equal(r.root.querySelector("th").textContent, "Name");
});

test("the arrow keys lead out of a structure standing at the edge of the document", () => {
    const r = loadEditor({ html: table });
    r.select(cells(r)[1].start);
    assert.ok(!key(r, "ArrowDown").defaultPrevented, "a row below is left to the browser");
    r.select(cells(r)[4].start + 1);
    assert.ok(key(r, "ArrowDown").defaultPrevented);
    type(r, "after");
    assert.match(html(r), /<\/table><p>after<\/p>$/);
    r.select(cells(r)[0].start);
    key(r, "ArrowUp"); type(r, "before");
    assert.match(html(r), /^<p>before<\/p><table>/);
    const p = loadEditor({ html: "<p>a</p>" });
    p.select(1);
    assert.ok(!key(p, "ArrowDown").defaultPrevented);
    assert.equal(html(p), "<p>a</p>");
});

test("the shortcuts of the toolbar commands work on every keyboard layout", () => {
    const r = loadEditor({ html: "<p>ab</p>" });
    r.select(0, 2);
    key(r, "X", { ctrlKey: true, shiftKey: true });
    assert.match(html(r), /<s>ab<\/s>/);
    key(r, "/", { code: "Digit7", ctrlKey: true, shiftKey: true });
    assert.match(html(r), /^<ol/);
    key(r, "(", { code: "Digit8", ctrlKey: true, shiftKey: true });
    assert.match(html(r), /^<ul/);
});

test("the format painter leaves links alone, waits for a selection and shows that it is armed", () => {
    const r = loadEditor({ html: '<p><a href="/x"><strong>ab</strong></a> cd</p>' });
    r.select(0, 2);
    r.editor.execCommand("formatpainter");
    assert.ok(r.root.classList.contains("wx-editor-painting"));
    r.select(4); r.editor._paint();
    assert.ok(r.editor._paintMarks, "a click selects nothing to paint");
    r.select(3, 5); r.editor._paint();
    assert.ok(!r.root.classList.contains("wx-editor-painting"));
    assert.match(html(r), /<\/a> <strong>cd<\/strong><\/p>$/);
});

test("only the innermost list lights its button", () => {
    const r = loadEditor({ html: "<ol><li>p<ul><li>a</li></ul></li></ol>" });
    r.select(2);
    assert.equal(r.editor.queryCommandState("insertUnorderedList"), true);
    assert.equal(r.editor.queryCommandState("insertOrderedList"), false);
});

test("markdown markers create rules and headings and keep the text behind them", () => {
    const files = ["editor/shortcut.js"];
    const rule = loadEditor({ html: "<p></p>", files });
    rule.select(0); type(rule, "--- "); type(rule, "x");
    assert.equal(html(rule), "<hr><p>x</p>");
    const heading = loadEditor({ html: "<p>Title</p>", files });
    heading.select(0); type(heading, "#### ");
    assert.equal(html(heading), "<h4>Title</h4>");
    const quoted = loadEditor({ html: "<blockquote><p></p></blockquote>", files });
    quoted.select(0); type(quoted, "> ");
    assert.equal(quoted.root.querySelectorAll("blockquote").length, 1, "the marker does not take the quote away");
});

test("addresses become links when typed or pasted over text", () => {
    const r = loadEditor({ html: "<p></p>", files: ["editor/shortcut.js"] });
    r.select(0); type(r, "see https://example.com/a. ok");
    const link = r.root.querySelector("a");
    assert.equal(link.getAttribute("href"), "https://example.com/a");
    assert.equal(link.textContent, "https://example.com/a");
    assert.equal(r.root.textContent, "see https://example.com/a. ok");
    const p = loadEditor({ html: "<p>word</p>" });
    p.select(0, 4);
    p.editor._insertTransfer({ getData: kind => kind === "text/plain" ? "https://example.com" : "", types: [], files: [] });
    assert.equal(p.root.textContent, "word");
    assert.equal(p.root.querySelector("a").getAttribute("href"), "https://example.com");
});

test("a mention keeps its address through saving and loading, and refuses a scripted one", () => {
    const r = loadEditor({ html: '<p><a class="wx-mention" data-value="1" href="/profile/1">@Ada</a></p>' });
    assert.equal(r.root.querySelector(".wx-mention").tagName.toLowerCase(), "span", "nothing to follow while editing");
    assert.match(html(r), /<a [^>]*href="\/profile\/1"/);
    assert.match(html(r), /class="wx-mention"/);
    const bad = loadEditor({ html: '<p><a class="wx-mention" data-value="1" href="javascript:alert(1)">@Ada</a></p>' });
    assert.doesNotMatch(html(bad), /javascript/);
});

test("the emoji picker steps aside without a match and once the caret leaves its query", () => {
    const r = loadEditor({ html: "<p>x </p>", files: ["editor/emojis.js", "editor/shortcut.js"] });
    r.root.getBoundingClientRect ??= () => ({ left: 0, top: 0, bottom: 0, right: 0, width: 0, height: 0 });
    const shortcut = plugin(r);
    shortcut._positionInlinePopup = () => {};
    r.select(2); type(r, ":smi");
    assert.ok(shortcut._inlineState);
    assert.equal(shortcut._inlineQuery(), "smi");
    r.select(0);
    assert.equal(shortcut._inlineQuery(), null);
    shortcut._updateInlineQuery();
    assert.equal(shortcut._inlineState, null);
});

test("an emptied add-on property stays empty when it is edited again", () => {
    const addons = { note: { type: "block", isContainer: true, content: "<p>x</p>", properties: [{ name: "header", label: "Header", type: "text", default: "Standard" }] } };
    const r = loadEditor({ files: ["editor/addons.js"], addons });
    const p = r.editor._addonPlugin;
    p._currentEditor = r.editor;
    p._insertAddon(r.wx.EditorAddOns.get("note"), { header: "" });
    p._openSettingsForNode(r.editor, r.root.querySelector("[data-addon-id]"));
    assert.equal(p._propModal.querySelector("[data-prop-name=\"header\"]").value, "");
    assert.match(p._propModal.querySelector(".save-prop").textContent, /:save$/);
});
