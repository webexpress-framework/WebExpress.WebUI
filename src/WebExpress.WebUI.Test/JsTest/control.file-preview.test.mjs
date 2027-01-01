import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";
import { loadSpreadsheet } from "./spreadsheet.fixture.mjs";

function runtime() {
    return loadWebUi({
        browser: true,
        globals: { URL, URLSearchParams },
        extraFiles: ["webexpress.webui.modal.js", "webexpress.webui.file.preview.js"]
    });
}

const plain = value => JSON.parse(JSON.stringify(value));

test("a file is told by its name and an unknown one has no preview", () => {
    const { wx } = runtime();

    assert.equal(wx.FilePreview.typeOf("Report.DOCX"), "docx");
    assert.equal(wx.FilePreview.typeOf("table.tsv"), "csv");
    assert.equal(wx.FilePreview.typeOf("slides.pptx"), "pptx");
    assert.equal(wx.FilePreview.typeOf("archive.zip"), null);
    assert.equal(wx.FilePreview.typeOf("/blog/DEV-1"), null);
});

test("a text lists its pictures and linked documents once and leaves other links alone", () => {
    const rt = runtime();
    const node = (tag, attributes, parent) => {
        const element = rt.createElement(tag);
        for (const [name, value] of Object.entries(attributes)) element.setAttribute(name, value);
        parent?.appendChild(element);
        return element;
    };
    const root = node("div", { class: "wx-content" });
    node("img", { src: "/media?id=1", alt: "photo.png" }, root);
    node("a", { href: "/download?id=2&name=My%20report.docx" }, root);
    node("a", { href: "/blog/DEV-1" }, root);
    node("a", { href: "https://elsewhere.example/a.pdf" }, root);
    node("img", { src: "/face.png" }, node("span", { class: "avatar" }, root));
    node("img", { src: "/media?id=3" }, node("a", { href: "/blog/DEV-2" }, root));
    node("img", { src: "/media?id=1" }, root);
    rt.sandbox.location = { href: "http://host/page", origin: "http://host" };

    const items = rt.wx.FilePreview.collect(root);

    assert.deepEqual(plain(items.map(item => [item.type, item.name])), [["image", "photo.png"], ["docx", "My report.docx"]]);
});

test("a click opens the preview in the reading view and never in the editor", async () => {
    const rt = runtime();
    rt.sandbox.location = { href: "http://host/page", origin: "http://host" };
    const shown = [];
    rt.wx.FilePreview.open = (items, index) => shown.push(items[index].name);
    const text = host => {
        const root = rt.createElement("div");
        root.className = host;
        const add = (tag, attributes, parent = root) => {
            const element = rt.createElement(tag);
            for (const [name, value] of Object.entries(attributes)) element.setAttribute(name, value);
            parent.appendChild(element);
            return element;
        };
        const files = add("div", { class: "wx-file-list" });
        const link = add("a", { class: "wx-link", href: "/download?id=3&name=plan.xlsx" }, add("li", {}, files));
        return {
            picture: add("img", { src: "/media?id=1", alt: "photo.png" }),
            document: add("a", { href: "/download?id=2&name=report.docx" }),
            file: link,
            page: add("a", { href: "/blog/DEV-1" })
        };
    };
    // the stub does not bubble, so the document hears the click directly
    const click = target => {
        const event = { type: "click", target, button: 0, detail: 1, prevented: false, preventDefault() { this.prevented = true; } };
        rt.document.dispatchEvent(event);
        return event.prevented;
    };

    const read = text("wx-content");
    assert.deepEqual([read.picture, read.document, read.file, read.page].map(click), [true, true, true, false]);
    assert.deepEqual(shown, ["photo.png", "report.docx", "plan.xlsx"]);

    shown.length = 0;
    const edited = text("wx-editor-content");
    // a link to a file is not followed either, which would leave the text being written
    assert.deepEqual([edited.picture, edited.document, edited.file, edited.page].map(click), [true, true, true, false]);
    await new Promise(resolve => setTimeout(resolve, 300));
    assert.deepEqual(shown, []);
});

test("a file list offers its current versions by thumbnail or link and no file still being stored", () => {
    const rt = runtime();
    const list = rt.createElement("div");
    const row = (name, href, thumbnail, version) => {
        const entry = rt.createElement("tr");
        if (version) entry.className = "wx-file-version";
        if (thumbnail) {
            const image = rt.createElement("img");
            image.setAttribute("src", thumbnail);
            entry.appendChild(image);
        }
        const link = rt.createElement("a");
        link.className = "wx-link";
        link.setAttribute("href", href);
        link.textContent = name;
        entry.appendChild(link);
        list.appendChild(entry);
    };
    row("photo.jpg", "/download?id=1", "/preview?id=1");
    row("slides.pptx", "/download?id=2");
    row("slides.pptx", "/download?id=3", null, true);
    row("data.xml", "/download?id=4");
    row("new.docx", "#");

    rt.sandbox.location = { href: "http://host/page", origin: "http://host" };

    const items = rt.wx.FilePreview.collectFiles(list);

    assert.deepEqual(plain(items.map(item => [item.type, new URL(item.src).pathname + new URL(item.src).search])),
        [["image", "/preview?id=1"], ["pptx", "/download?id=2"]]);
    assert.equal(rt.wx.FilePreview.ICONS.pptx, "file-powerpoint");
});

test("an earlier version on a card is previewed only from this site", () => {
    const rt = runtime();
    rt.sandbox.location = { href: "http://host/page", origin: "http://host" };
    const card = rt.createElement("div");
    card.className = "wx-file-view-card";
    card.setAttribute("data-file-name", "report.docx");
    const link = rt.createElement("a");
    link.className = "wx-link";
    link.textContent = "v1";
    card.appendChild(link);

    link.setAttribute("href", "/download?id=1");
    assert.equal(rt.wx.FilePreview.describeEntry(card).type, "docx");

    link.setAttribute("href", "https://elsewhere.example/download?id=1");
    assert.equal(rt.wx.FilePreview.describeEntry(card), null);
});

test("a document is asked through the transport, and paging on ends the request", async () => {
    const rt = loadSpreadsheet({ globals: { URL, URLSearchParams, AbortController }, extraFiles: ["webexpress.webui.modal.js", "webexpress.webui.file.preview.js"] });
    rt.sandbox.location = { href: "http://host/page", origin: "http://host" };
    const signals = [];
    rt.wx.Transport.use({
        request: (url, init) => new Promise(resolve => {
            signals.push(init.signal);
            init.signal.addEventListener("abort", () => resolve(rt.wx.Transport.fail("abort", 0, "aborted", false)));
        })
    });
    const modal = new rt.wx.FilePreviewModal();
    modal._items = [{ type: "docx", src: "/a.docx", name: "a.docx" }, { type: "image", src: "/b.png", name: "b.png" }];

    const first = modal.goTo(0);
    await modal.goTo(1);
    await first;

    assert.equal(signals.length, 1);
    assert.equal(signals[0].aborted, true);
    assert.equal(modal._stage.querySelector("img").alt, "b.png");
});

test("a workbook opens in a read-only spreadsheet, which paging releases", async () => {
    const asked = [];
    const rt = loadSpreadsheet({
        globals: {
            URL, URLSearchParams,
            fetch: async address => {
                asked.push(new URL(address).searchParams.get("preview"));
                const workbook = { sheets: [{ name: "List", cells: { A1: { v: "007" } } }] };
                return { ok: true, status: 200, headers: new Headers({ "Content-Type": "application/json" }), json: async () => workbook };
            }
        },
        extraFiles: ["webexpress.webui.modal.js", "webexpress.webui.file.preview.js"]
    });
    rt.sandbox.location = { href: "http://host/page", origin: "http://host" };
    const modal = new rt.wx.FilePreviewModal();
    modal._items = [{ type: "csv", src: "/a.csv", name: "a.csv" }, { type: "image", src: "/b.png", name: "b.png" }];

    await modal.goTo(0);

    const sheet = modal._sheet;
    assert.deepEqual(asked, ["true"]);
    assert.equal(sheet.readOnly, true);
    assert.equal(sheet._statusBar.hidden, true);
    assert.equal(sheet.activeSheet, "List");
    assert.equal(sheet.getWorkbook().sheets[0].cells.A1.v, "007");

    await modal.goTo(1);

    assert.equal(modal._sheet, null);
    assert.equal(sheet._destroyed, true);
});

test("a document is shown in a frame without scripts, and nothing but its page is", async () => {
    let type = "application/xhtml+xml; charset=utf-8";
    const rt = loadSpreadsheet({
        globals: {
            URL, URLSearchParams,
            fetch: async () => ({ ok: true, status: 200, headers: new Headers({ "Content-Type": type }), text: async () => "<!DOCTYPE html>" })
        },
        extraFiles: ["webexpress.webui.modal.js", "webexpress.webui.file.preview.js"]
    });
    rt.sandbox.location = { href: "http://host/page", origin: "http://host" };
    const modal = new rt.wx.FilePreviewModal();
    const item = { type: "docx", src: "/a.docx", name: "a.docx" };

    const frame = await modal._render(item);

    assert.equal(frame.tagName, "IFRAME");
    assert.equal(frame.getAttribute("sandbox"), "allow-same-origin");
    assert.equal(frame.srcdoc, "<!DOCTYPE html>");

    type = "text/html";

    assert.equal((await modal._render(item)).className, "wx-file-preview-note");
});

test("the slides of a presentation are paged by buttons and keys", () => {
    const rt = loadSpreadsheet({ globals: { URL, URLSearchParams }, extraFiles: ["webexpress.webui.modal.js", "webexpress.webui.file.preview.js"] });
    const modal = new rt.wx.FilePreviewModal();
    modal._items = [{}, {}];
    let shown = 0;
    let file = 0;
    modal.goTo = index => { file = index; };
    const listeners = {};
    const slides = [0, 1, 2].map(index => ({
        getBoundingClientRect: () => ({ top: (index - shown) * 500 }),
        scrollIntoView: () => { shown = index; }
    }));
    const frame = rt.document.createElement("iframe");
    frame.contentDocument = { querySelectorAll: () => slides, addEventListener: (name, listener) => { listeners[name] = listener; } };
    modal._stage.appendChild(frame);
    const press = key => listeners.keydown({ key, preventDefault() {} });

    modal._showPages(frame, { type: "pptx" });

    assert.equal(modal._pager.hidden, false);
    assert.equal(modal._pageUp.disabled, true);

    modal._pageDown.click();
    assert.equal(shown, 1);
    assert.match(modal._pageStatus.textContent, / 2 \/ 3$/);

    press("PageDown");
    press("ArrowDown");
    assert.equal(shown, 2);
    assert.equal(modal._pageDown.disabled, true);

    press("Home");
    assert.equal(shown, 0);

    // one notch turns one slide, the fading events behind it none
    const wheel = (timeStamp, deltaY) => listeners.wheel({ timeStamp, deltaY, deltaX: 0, preventDefault() {} });
    wheel(1000, 100);
    wheel(1050, 40);
    assert.equal(shown, 1);
    wheel(1400, -100);
    assert.equal(shown, 0);

    press("ArrowRight");
    assert.equal(file, 1);

    // a single slide is counted, a single sheet is not
    slides.length = 1;
    modal._showPages(frame, { type: "pptx" });
    assert.equal(modal._pager.hidden, false);
    assert.equal(modal._pageUp.disabled && modal._pageDown.disabled, true);
    modal._showPages(frame, { type: "docx" });
    assert.equal(modal._pager.hidden, true);

    modal._showPages(frame, { type: "pptx" });
    modal._clear();
    assert.equal(modal._pager.hidden, true);
});
