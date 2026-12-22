/**
 * Focused tests for the "markdown" and "html" table cell templates
 * (templates/default.js). The markdown renderer must escape the raw value
 * before it rewrites the markup, so markdown data cannot inject HTML; the
 * html renderer inserts the trusted server value verbatim.
 *
 * Run with Node 18 or newer from the JsTest folder:
 *   node --test
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";

/**
 * Loads the runtime with the default table templates and renders one cell.
 * @param {string} type - The template type to render.
 * @param {string} value - The cell value.
 * @returns {object} The rendered node (or empty string).
 */
function render(type, value) {
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.editor.model.js", "templates/default.js"] });
    const tmpl = rt.wx.TableTemplates.get(type);
    assert.ok(tmpl, `the "${type}" template is registered`);
    return tmpl.fn(value, null, {}, {}, "col", {});
}

test("markdown renders emphasis, code and links as elements", () => {
    const node = render("markdown", "**bold** and *italic* with `code` and [link](https://example.com)");

    assert.equal(node.className, "wx-table-markdown");
    assert.ok(node.innerHTML.includes("<strong>bold</strong>"), "bold is rewritten");
    assert.ok(node.innerHTML.includes("<em>italic</em>"), "italic is rewritten");
    assert.ok(node.innerHTML.includes("<code>code</code>"), "code is rewritten");
    assert.ok(node.innerHTML.includes("<a href=\"https://example.com\""), "the link is rewritten");
});

test("markdown renders headings and lists", () => {
    const node = render("markdown", "# Title\n- one\n- two\n1. first");

    assert.ok(node.innerHTML.includes("<p class=\"h1 wx-table-markdown-heading\">Title</p>"), "the heading keeps its look but stays out of the page outline");
    assert.ok(node.innerHTML.includes("<ul><li>one</li><li>two</li></ul>"), "the unordered list is rewritten");
    assert.ok(node.innerHTML.includes("<ol><li>first</li></ol>"), "the ordered list is rewritten");
});

test("markdown escapes raw HTML in the value", () => {
    const node = render("markdown", "<script>alert(1)</script> stays *text*");

    assert.ok(node.innerHTML.includes("&lt;script&gt;"), "markup in the value is escaped");
    assert.ok(!node.innerHTML.includes("<script>"), "no element is injected");
    assert.ok(node.innerHTML.includes("<em>text</em>"), "markdown still renders after escaping");
});

test("markdown keeps the text of a link whose scheme could run script, but not the link", () => {
    for (const href of ["javascript:alert%28document.domain%29", "JaVaScRiPt:alert(1", "data:text/html;base64,PHNjcmlwdD4=", "vbscript:msgbox"]) {
        const node = render("markdown", `[Details](${href})`);

        assert.ok(!node.innerHTML.includes("<a "), `no link is made of ${href}`);
        assert.ok(node.innerHTML.includes("Details"), `the text of ${href} stays readable`);
    }
});

test("markdown keeps relative and mail links", () => {
    assert.ok(render("markdown", "[Ticket](/tickets/4711)").innerHTML.includes("<a href=\"/tickets/4711\""), "a relative address is a link");
    assert.ok(render("markdown", "[Mail](mailto:team@example.com)").innerHTML.includes("<a href=\"mailto:team@example.com\""), "a mail address is a link");
});

test("markdown and html render an empty value as an empty cell", () => {
    assert.equal(render("markdown", ""), "");
    assert.equal(render("html", null), "");
});

test("html renders the value the sanitizer leaves", () => {
    const node = render("html", "<b>Grace</b> &ndash; <i>developer</i>");

    assert.equal(node.className, "wx-table-html");
    assert.equal(node.innerHTML, "<b>Grace</b> &ndash; <i>developer</i>");

    // this document parses no markup, so the filter itself is tested in html.sanitize.test.mjs
    const rt = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.editor.model.js", "templates/default.js"] });
    rt.wx.Html.sanitize = (html) => "clean:" + html;
    const cell = rt.wx.TableTemplates.get("html").fn("<i>x</i>", null, {}, {}, "col", {});
    assert.equal(cell.innerHTML, "clean:<i>x</i>", "the value passes the sanitizer");
});
