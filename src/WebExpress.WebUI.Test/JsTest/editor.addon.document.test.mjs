import { test } from "node:test";
import assert from "node:assert/strict";
import { loadEditor } from "./editor.runtime.mjs";

const ADDON = "editor/addons/document.js";

test("document add-ons serialize and retain safe text in editor and reading views", () => {
    const rt = loadEditor({ files: [ADDON, "webexpress.webui.content.js"] });
    const M = rt.wx.EditorModel;
    rt.editor.dispatch({ type: "insertNodes", nodes: [
        M.node("addon", [M.node("p", [{ type: "text", text: "notice body", marks: {} }])], { name: "callout", container: true, data: { tone: "warning", title: "Notice <&>" } }),
        M.node("p", [M.node("addon", [], { name: "status", inline: true, container: false, data: { text: "<script>caption</script>", tone: "success" } })]),
        M.node("addon", [], { name: "toc", container: false, data: {} })
    ] });
    assert.match(rt.editor.value, /"name":"callout"/);
    assert.match(rt.editor.value, /"name":"status"/);
    assert.match(rt.editor.value, /"name":"toc"/);
    const content = rt.wx.ContentFormat.toFragment(rt.editor.value);
    assert.equal(content.querySelector("script"), null);
    assert.match(content.textContent, /notice body/);
    assert.match(content.textContent, /<script>caption<\/script>/);
    const notice = content.querySelector(".wx-editor-callout");
    assert.equal(notice.getAttribute("data-tone"), "warning");
    assert.equal(notice.getAttribute("data-title"), "Notice <&>");
    assert.ok(content.querySelector(".wx-webui-document-toc"));
    const status = rt.wx.EditorAddOns.get("status");
    assert.equal(status.properties.find(p => p.name === "text").type, "text");
});

test("contents use document headings and reading anchors without changing editor heading ids", () => {
    const rt = loadEditor({ files: [ADDON, "webexpress.webui.content.js"] });
    const M = rt.wx.EditorModel;
    rt.editor.dispatch({ type: "insertNodes", nodes: [
        M.node("h2", [{ type: "text", text: "Heading one", marks: {} }]),
        M.node("addon", [M.node("addon", [], { name: "toc", container: false, data: {} })], { name: "callout", container: true, data: {} })
    ] });
    rt.document.getElementById = id => rt.document.querySelector(`[id="${id}"]`);
    const editorNav = rt.root.querySelector(".wx-webui-document-toc");
    const editorToc = new rt.wx.DocumentTocCtrl(editorNav);
    rt.flush();
    assert.match(editorNav.textContent, /Heading one/);
    assert.equal(editorNav.querySelector("a"), null);
    assert.equal(rt.root.querySelector("h2").id || "", "");
    const reading = rt.document.createElement("div");
    reading.className = "wx-content";
    reading.appendChild(rt.wx.ContentFormat.toFragment(rt.editor.value));
    rt.document.body.appendChild(reading);
    const readingNav = reading.querySelector(".wx-webui-document-toc");
    const readingToc = new rt.wx.DocumentTocCtrl(readingNav);
    rt.flush();
    assert.ok(readingNav.querySelector("a").getAttribute("href").startsWith("#wx-heading-"));
    assert.ok(reading.querySelector("h2").id);
    editorToc.destroy();
    readingToc.destroy();
});

test("the carousel repeats the document's own pictures and follows changes in both views", () => {
    const rt = loadEditor({ files: [ADDON, "webexpress.webui.content.js"], html: '<p><img src="/a.png" alt="first"></p><p><img src="/b.png"></p>' });
    const M = rt.wx.EditorModel;
    rt.editor.dispatch({ type: "insertNodes", nodes: [M.node("addon", [], { name: "carousel", container: false, data: { interval: "3" } })] });
    const slides = [];
    rt.wx.CarouselCtrl = class {
        constructor(element) { slides.push(element); this.destroyed = false; }
        destroy() { this.destroyed = true; }
    };
    const host = rt.root.querySelector(".wx-webui-document-carousel");
    const carousel = new rt.wx.DocumentCarouselCtrl(host);
    rt.flush();
    const sources = element => Array.from(element.querySelectorAll("img")).map(image => image.getAttribute("src"));
    assert.deepEqual(sources(host), ["/a.png", "/b.png"]);
    assert.equal(slides[0].getAttribute("data-wx-interval"), "3000");
    const first = carousel._carousel;
    carousel.render();
    assert.equal(slides.length, 1, "its own slides are no new pictures");
    const added = rt.document.createElement("img");
    added.setAttribute("src", "/c.png");
    rt.root.appendChild(added);
    rt.observers.at(-1).callback();
    assert.equal(first.destroyed, true);
    assert.deepEqual(sources(host), ["/a.png", "/b.png", "/c.png"]);
    assert.doesNotMatch(rt.editor.value, /carousel-item/);

    const reading = rt.document.createElement("div");
    reading.className = "wx-content";
    reading.appendChild(rt.wx.ContentFormat.toFragment(rt.editor.value));
    rt.document.body.appendChild(reading);
    const readingHost = reading.querySelector(".wx-webui-document-carousel");
    new rt.wx.DocumentCarouselCtrl(readingHost);
    rt.flush();
    assert.deepEqual(sources(readingHost), ["/a.png", "/b.png"]);
});

test("the carousel offers the document's pictures and shows only the chosen ones", () => {
    const rt = loadEditor({ files: ["editor/addons.js", ADDON], html: '<p><img src="/a.png" alt="first"></p><p><img src="/b.png"></p>' });
    const definition = rt.wx.EditorAddOns.get("carousel");
    const property = definition.properties.find(p => p.name === "images");
    const plugin = rt.plugins.get("addons");
    plugin._currentEditor = rt.editor;
    const picker = plugin._createPropertyInput(property, "pick");
    const boxes = picker.querySelectorAll("input");
    assert.equal(boxes.length, 2);
    picker.value = "";
    assert.ok(boxes.every(box => box.checked));
    assert.equal(picker.value, "");
    boxes[0].checked = false;
    assert.equal(picker.value, '["/b.png"]');

    rt.wx.CarouselCtrl = class { destroy() {} };
    const host = definition.build({ images: picker.value, interval: "2" });
    assert.equal(host.getAttribute("data-interval"), "2");
    rt.root.appendChild(host);
    new rt.wx.DocumentCarouselCtrl(host);
    rt.flush();
    assert.deepEqual(Array.from(host.querySelectorAll("img")).map(image => image.getAttribute("src")), ["/b.png"]);
});
