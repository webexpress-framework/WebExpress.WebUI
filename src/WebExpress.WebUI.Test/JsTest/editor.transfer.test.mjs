/**
 * Pins what goes through the clipboard beyond text: image files that have to be uploaded first,
 * and rectangles of table cells. The emoji names authors search by are covered here as well.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadEditor } from "./editor.runtime.mjs";

const settle = async () => { for (let i = 0; i < 5; i++) await null; };
const transfer = (data = {}, files = []) => ({ data, files, types: [...Object.keys(data), ...(files.length ? ["Files"] : [])], getData(type) { return this.data[type] || ""; }, setData(type, value) { this.data[type] = value; } });
const png = (name = "plan.png") => ({ name, type: "image/png" });
const upload = (html, uri = "/up") => {
    const r = loadEditor({ html, files: ["editor/media.js"] });
    r.editor.imageUploadUri = uri;
    return r;
};
const texts = r => r.root.querySelectorAll("td,th").map(cell => cell.textContent);
const cells = r => r.wx.EditorModel.entries(r.editor._state.doc).filter(e => ["td", "th"].includes(e.node.type));
const grid = "<table><tbody><tr><td>a</td><td>b</td><td>c</td></tr><tr><td>d</td><td>e</td><td>f</td></tr></tbody></table>";
const event = (r, target, data) => ({ target, clipboardData: data, defaultPrevented: false, preventDefault() { this.defaultPrevented = true; } });

test("a pasted image is uploaded and appears where the caret stood, while writing goes on", async () => {
    const r = upload("<p>ab</p>");
    r.select(1);
    r.editor._insertTransfer(transfer({}, [png()]));
    assert.equal(r.uploads[0].url, "/up");
    assert.equal(r.uploads[0].body.entries[0][0], "file");
    r.input("insertText", "X");
    r.select(0); r.input("insertText", "Y");
    r.uploads[0].answer({ ok: true, data: { items: [{ uri: "/files/1.png" }] } });
    await settle();
    const image = r.root.querySelector("img");
    assert.equal(image.getAttribute("src"), "/files/1.png");
    assert.equal(image.getAttribute("alt"), "plan");
    assert.equal(r.root.textContent, "YaXb");
    assert.equal(r.editor.selection.focus, 1, "the caret stays with the author");
    assert.equal(r.editor._notice.textContent, "");
});

test("several images keep their order and a refused one is reported", async () => {
    const r = upload("<p>ab</p>");
    r.select(1);
    r.editor._insertTransfer(transfer({}, [png("1.png"), png("2.png"), png("image.png")]));
    r.uploads[0].answer({ ok: true, data: { uri: "/1.png" } }); await settle();
    r.uploads[1].answer({ ok: true, data: { uri: "javascript:alert(1)" } }); await settle();
    r.uploads[2].answer({ ok: true, data: { uri: "/3.png" } }); await settle();
    assert.deepEqual(r.root.querySelectorAll("img").map(i => i.getAttribute("src")), ["/1.png", "/3.png"]);
    assert.equal(r.root.querySelectorAll("img")[1].getAttribute("alt"), "", "the name of a clipboard picture describes nothing");
    assert.match(r.editor._notice.textContent, /noaddress$/);
});

test("a failed upload changes nothing and a destroyed editor ends it", async () => {
    const r = upload("<p>ab</p>");
    r.select(1);
    r.editor._insertTransfer(transfer({}, [png()]));
    r.uploads[0].answer({ ok: false, data: null }); await settle();
    assert.equal(r.root.querySelector("img"), null);
    assert.match(r.editor._notice.textContent, /failed$/);
    r.editor._insertTransfer(transfer({}, [png()]));
    r.editor.destroy();
    assert.equal(r.uploads[1].settings.signal.aborted, true);
});

test("a picture that only accompanies text or an own address is not uploaded", () => {
    const r = upload("<p>ab</p>");
    r.select(1);
    r.editor._insertTransfer(transfer({ "text/html": "<p>word</p>" }, [png()]));
    r.editor._insertTransfer(transfer({ "text/html": '<img src="/own.png">' }, [png()]));
    assert.equal(r.uploads.length, 0);
    assert.match(r.root.textContent, /word/);
    assert.equal(r.root.querySelector("img").getAttribute("src"), "/own.png");
    r.editor._insertTransfer(transfer({ "text/html": '<img src="https://elsewhere.example/x.png">' }, [png()]));
    assert.equal(r.uploads.length, 1, "a foreign image is taken over");
});

test("without an upload address or with another kind of file the content stays and a message says why", () => {
    const r = upload("<p>ab</p>", "");
    r.select(0, 2);
    r.editor._insertTransfer(transfer({}, [png()]));
    assert.match(r.editor._notice.textContent, /unavailable$/);
    r.editor.imageUploadUri = "/up";
    r.editor._insertTransfer(transfer({}, [{ name: "a.zip", type: "application/zip" }]));
    assert.match(r.editor._notice.textContent, /type$/);
    assert.equal(r.root.textContent, "ab");
    assert.equal(r.uploads.length, 0);
});

test("a file dropped beside the text never makes the browser leave the page", () => {
    const r = upload("<p>ab</p>");
    r.select(1);
    const drop = { ...event(r, r.root), dataTransfer: transfer({}, [png()]) };
    r.editor._onDrop(drop);
    assert.ok(drop.defaultPrevented);
    assert.equal(r.uploads.length, 1);
});

test("copying a rectangle of cells takes exactly these cells, and cutting empties them", () => {
    const r = loadEditor({ html: grid, files: ["editor/table.js"] });
    const plugin = r.editor._plugins[0], td = r.root.querySelectorAll("td");
    plugin._selectCellRectangle(r.editor, td[1], td[5]);
    const data = transfer(), copy = event(r, td[1], data);
    r.editor._onCopy(copy, false);
    assert.ok(copy.defaultPrevented);
    assert.equal(data.data["text/plain"], "b\tc\ne\tf");
    assert.equal(data.data["text/html"].match(/<td/g).length, 4);
    assert.deepEqual(texts(r), ["a", "b", "c", "d", "e", "f"]);
    const again = r.root.querySelectorAll("td");
    plugin._selectCellRectangle(r.editor, again[1], again[5]);
    r.editor._onCopy(event(r, again[1], data), true);
    assert.deepEqual(texts(r), ["a", "", "", "d", "", ""]);
});

test("copied cells with spans, breaks and quotes stay readable for a spreadsheet", () => {
    const r = loadEditor({ html: '<table><tbody><tr><td rowspan="2">s</td><td>x "y"</td></tr><tr><td><p>1</p><p>2</p></td></tr></tbody></table>', files: ["editor/table.js"] });
    const td = r.root.querySelectorAll("td"), data = transfer();
    r.editor._plugins[0]._selectCellRectangle(r.editor, td[0], td[2]);
    r.editor._onCopy(event(r, td[0], data), false);
    assert.equal(data.data["text/plain"], 's\t"x ""y"""\n\t"1\n2"');
    assert.match(data.data["text/html"], /rowspan="2"/);
});

test("a table pasted into a cell fills the cells from there and adds what is missing in one step", () => {
    const r = loadEditor({ html: grid, files: ["editor/table.js"] });
    r.select(cells(r)[5].start);
    r.editor._insertTransfer(transfer({ "text/html": "<table><tbody><tr><td>1</td><td>2</td></tr><tr><td>3</td><td>4</td></tr></tbody></table>" }));
    assert.equal(r.root.querySelectorAll("table").length, 1);
    assert.deepEqual(texts(r), ["a", "b", "c", "", "d", "e", "1", "2", "", "", "3", "4"]);
    r.editor.execCommand("undo");
    assert.deepEqual(texts(r), ["a", "b", "c", "d", "e", "f"]);
    r.select(cells(r)[0].start + 1);
    r.editor._insertTransfer(transfer({ "text/html": "<table><tbody><tr><td>1</td></tr></tbody></table>" }));
    assert.equal(texts(r)[0], "a1", "a single cell joins the text");
});

test("a table pasted into a paragraph stays a table", () => {
    const r = loadEditor({ html: "<p>x</p>", files: ["editor/table.js"] });
    r.select(1);
    r.editor._insertTransfer(transfer({ "text/html": grid }));
    assert.equal(r.root.querySelectorAll("td").length, 6);
});

test("emojis are found by their name in the language of the page and by the english one", () => {
    const r = loadEditor({ language: "de", files: ["editor/emojis.js"] });
    const plugin = r.editor._plugins[0];
    assert.ok(plugin.find("Hund").includes("🐶"));
    assert.ok(plugin.find("dog").includes("🐶"));
    assert.equal(plugin._createEmojiButton("🐶", r.editor, r.host).title, "Hund");
    const unnamed = Object.values(plugin._emojis).flat().filter(emoji => plugin._label(emoji).includes("editor.emoji.name"));
    assert.equal(unnamed.join(""), "");
});
