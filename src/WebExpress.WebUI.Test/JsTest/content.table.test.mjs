/**
 * Headless tests for tables a reader may order and narrow (webexpress.webui.content.table.js):
 * the property from the toolbar of the editor over the stored document to the reading view, the
 * order of texts, numbers and dates, the search, and the tables that keep their order.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadEditor } from "./editor.runtime.mjs";

const FILES = ["webexpress.webui.content.js", "webexpress.webui.content.table.js"];

/**
 * Renders a table in the reading view and starts its control.
 * @param {string} rows - The markup of the head and the body.
 * @param {string} [flags] - The properties the author switched on.
 * @param {string} [language] - The language of the page.
 * @returns {object} The runtime, the reading table, its control and the stored value.
 */
function read(rows, flags = 'data-sortable="true" data-filterable="true"', language = "en") {
    const rt = loadEditor({ html: `<table ${flags}>${rows}</table>`, files: FILES });
    rt.wx.I18N.language = language;
    const value = rt.editor.value;
    const content = rt.document.createElement("div");
    content.appendChild(rt.wx.ContentFormat.toFragment(value));
    rt.document.body.appendChild(content);
    const table = content.querySelector("table");
    const marked = table.classList.contains("wx-webui-content-table");
    const ctrl = marked ? new rt.wx.ContentTableCtrl(table) : null;
    return { rt, content, table, ctrl, marked, value };
}

/** Builds a table with one heading row and one column per entry of a row. */
const grid = (head, ...lines) => `<thead><tr>${head.map(text => `<th>${text}</th>`).join("")}</tr></thead>`
    + `<tbody>${lines.map(line => `<tr>${line.map(text => `<td>${text}</td>`).join("")}</tr>`).join("")}</tbody>`;

/** The texts of a column as the page shows them. */
const column = (table, index = 0) => Array.from(table.tBodies[0].children).filter(row => !row.hidden).map(row => row.cells[index].textContent.trim());

/** Presses a heading the way a pointer or, through its button, the keyboard does. */
function press(target) {
    const event = { type: "click", target, bubbles: true, preventDefault() {}, stopPropagation() {} };
    (target.closest("th") || target).dispatchEvent(event);
}

test("the toolbar switches both properties, and a table without them is stored as before", () => {
    const rt = loadEditor({ html: `<table>${grid(["Name"], ["b"], ["a"])}</table>`, files: ["editor/table.js"] });
    const attrs = () => rt.wx.EditorModel.entries(rt.editor._state.doc).find(entry => entry.node.type === "table").node.attrs;
    assert.equal(rt.editor.value.includes("sortable"), false);
    assert.equal(rt.editor.value.includes("filterable"), false);
    const before = rt.editor.value;
    const button = name => rt.root.querySelector(`[data-table-command="${name}"]`);
    // neither command needs a selected cell
    assert.equal(button("sortable").disabled, false);
    assert.equal(button("sortable").getAttribute("aria-pressed"), "false");
    button("sortable").dispatchEvent({ type: "click", target: button("sortable") });
    assert.equal(attrs().sortable, true);
    assert.equal(button("sortable").getAttribute("aria-pressed"), "true");
    button("filterable").dispatchEvent({ type: "click", target: button("filterable") });
    assert.equal(attrs().filterable, true);
    // the document survives being stored, checked and opened again
    rt.wx.EditorModel.check(rt.editor._state.doc);
    const stored = rt.editor.value;
    rt.editor.value = stored;
    assert.equal(attrs().sortable && attrs().filterable, true);
    assert.match(rt.editor.exportHtml({ layout: false }), /data-sortable="true"/);
    button("sortable").dispatchEvent({ type: "click", target: button("sortable") });
    button("filterable").dispatchEvent({ type: "click", target: button("filterable") });
    assert.equal("sortable" in attrs() || "filterable" in attrs(), false);
    assert.equal(rt.editor.value.replace(/"selection":.*$/, ""), before.replace(/"selection":.*$/, ""));
});

test("only an explicit true switches a property on", () => {
    const { wx } = loadEditor();
    for (const value of ["true", 1, "yes", false, null]) assert.equal("sortable" in wx.EditorModel.attributes("table", { sortable: value }), false);
    assert.equal(wx.EditorModel.attributes("table", { sortable: true }).sortable, true);
    assert.equal("sortable" in wx.EditorModel.attributes("p", { sortable: true }), false);
});

test("a table without the properties is no control in the reading view", () => {
    const { marked, table } = read(grid(["Name"], ["b"], ["a"]), "");
    assert.equal(marked, false);
    assert.equal(table.querySelector("button"), null);
});

test("a heading orders texts ascending, descending and as written, whatever their case", () => {
    const { table, value, rt } = read(grid(["Name", "No"], ["beta", "1"], ["Äpfel", "2"], ["Alpha", "3"], ["", "4"], ["item 10", "5"], ["Item 9", "6"]));
    const heading = table.tHead.rows[0].cells[0];
    assert.equal(heading.getAttribute("aria-sort"), "none");
    press(heading);
    assert.deepEqual(column(table), ["Alpha", "Äpfel", "beta", "Item 9", "item 10", ""]);
    assert.equal(heading.getAttribute("aria-sort"), "ascending");
    press(heading);
    assert.deepEqual(column(table), ["item 10", "Item 9", "beta", "Äpfel", "Alpha", ""], "an empty cell stays at the end");
    assert.equal(heading.getAttribute("aria-sort"), "descending");
    press(heading);
    assert.deepEqual(column(table), ["beta", "Äpfel", "Alpha", "", "item 10", "Item 9"]);
    assert.equal(rt.editor.value, value, "the document is not touched");
});

test("the keyboard sorts through the button of the heading, and a link in it is followed", () => {
    const { table } = read(grid(['Name <a href="/help">?</a>', "No"], ["b", "1"], ["a", "2"]));
    const heading = table.tHead.rows[0].cells[0], button = heading.querySelector("button");
    assert.equal(button.type, "button");
    assert.match(button.getAttribute("aria-label"), /content\.table\.sort\.asc/);
    press(heading.querySelector("a"));
    assert.deepEqual(column(table), ["b", "a"]);
    press(button);
    assert.deepEqual(column(table), ["a", "b"]);
    assert.match(button.getAttribute("aria-label"), /content\.table\.sort\.desc/);
});

test("numbers are ordered by their value, as the language of the page writes them", () => {
    const german = read(grid(["Preis"], ["1.200,50 €"], ["99 €"], ["-5 €"], ["1.200 €"], ["offen"], ["0,5 €"]), undefined, "de");
    german.ctrl.sort(0, "asc");
    assert.deepEqual(column(german.table), ["-5 €", "0,5 €", "99 €", "1.200 €", "1.200,50 €", "offen"]);
    const english = read(grid(["Price"], ["$1,200.50"], ["$99"], ["1,200"], ["12.5 %"], ["1 000 000"]));
    english.ctrl.sort(0, "asc");
    assert.deepEqual(column(english.table), ["12.5 %", "$99", "1,200", "$1,200.50", "1 000 000"]);
});

test("the unambiguous cells of a column decide how the others are read", () => {
    const { rt } = read(grid(["n"], ["1"], ["2"]));
    const numbers = (language, ...texts) => Array.from(rt.wx.ContentTableValue._numbers(texts, language));
    assert.deepEqual(numbers("en", "1.234", "2,5"), [1234, 2.5]);
    assert.deepEqual(numbers("de", "1.234", "2.5"), [1.234, 2.5]);
    assert.deepEqual(numbers("en", "1.234"), [1.234]);
    assert.deepEqual(numbers("de", "1.234", "0.125"), [1.234, 0.125]);
    assert.deepEqual(numbers("en", "2.0.1", "12 kg", "", "1-2", "12'500", "1.234.567"), [null, null, null, null, 12500, 1234567]);
});

test("dates are ordered by the day they name", () => {
    const { ctrl, table } = read(grid(["Date"], ["02.01.2025"], ["15.11.2024"], ["01.12.2024 08:30"], ["01.12.2024"], ["tbd"]), undefined, "de");
    ctrl.sort(0, "asc");
    assert.deepEqual(column(table), ["15.11.2024", "01.12.2024", "01.12.2024 08:30", "02.01.2025", "tbd"]);
    ctrl.sort(0, "desc");
    assert.deepEqual(column(table), ["tbd", "02.01.2025", "01.12.2024 08:30", "01.12.2024", "15.11.2024"]);
});

test("dates are read in the forms people write", () => {
    const { rt } = read(grid(["n"], ["1"], ["2"]));
    const dates = (language, ...texts) => Array.from(rt.wx.ContentTableValue._dates(texts, language), value => value === null ? null : new Date(value).toISOString().slice(0, 16));
    assert.deepEqual(dates("de", "2024-03-05", "5. März 2024", "5.3.24", "2024-03-05T10:15"), ["2024-03-05T00:00", "2024-03-05T00:00", "2024-03-05T00:00", "2024-03-05T10:15"]);
    assert.deepEqual(dates("en", "March 5, 2024", "5 Mar 2024", "3/5/2024", "3/5/2024 1:05 pm"), ["2024-03-05T00:00", "2024-03-05T00:00", "2024-03-05T00:00", "2024-03-05T13:05"]);
    assert.deepEqual(dates("en", "3/5/2024", "20/5/2024"), ["2024-05-03T00:00", "2024-05-20T00:00"], "a day above twelve settles the column");
    assert.deepEqual(dates("de", "3/5/2024", "5/20/2024"), ["2024-03-05T00:00", "2024-05-20T00:00"]);
    // the region decides, and a language starting with the year says nothing about this form
    for (const [language, moment] of [["en-US", "2024-03-04"], ["en-GB", "2024-04-03"], ["en-AU", "2024-04-03"], ["es-PA", "2024-03-04"], ["sv-SE", "2024-04-03"], ["en-ZA", "2024-04-03"]])
        assert.deepEqual(dates(language, "3/4/2024"), [moment + "T00:00"], language);
    assert.deepEqual(dates("en-GB", "3/20/2024", "3/4/2024"), ["2024-03-20T00:00", "2024-03-04T00:00"], "the column is stronger than the region");
    assert.deepEqual(dates("en-GB", "5 Sept 2024"), ["2024-09-05T00:00"]);
    assert.deepEqual(dates("de", "31.02.2024", "1.2.3", "2024", "Mai"), [null, null, null, null]);
});

test("the search shows the rows holding every word and ends with Escape", () => {
    const { content, table, ctrl } = read(grid(["Name", "Town"], ["Anna", "Berlin"], ["Bert", "Berlin"], ["Anna", "Bonn"]));
    const field = content.querySelector("input");
    assert.equal(field.getAttribute("type") || field.type, "search");
    assert.ok(field.getAttribute("aria-label"));
    const type = text => { field.value = text; field.dispatchEvent({ type: "input", target: field }); };
    type("berlin");
    assert.deepEqual(column(table), ["Anna", "Bert"]);
    type("BERLIN  ann");
    assert.deepEqual(column(table), ["Anna"]);
    // the choice stays while the order changes
    ctrl.sort(0, "desc");
    assert.deepEqual(column(table), ["Anna"]);
    type("nobody");
    assert.deepEqual(column(table), []);
    const escape = { type: "keydown", key: "Escape", target: field, preventDefault() { this.prevented = true; }, stopPropagation() {} };
    field.dispatchEvent(escape);
    assert.equal(escape.prevented, true);
    assert.deepEqual(column(table), ["Bert", "Anna", "Anna"]);
    assert.equal(content.querySelector(".wx-content-table-status").textContent, "");
});

test("the search says how many rows are left", () => {
    const rt = loadEditor({ html: `<table data-filterable="true">${grid(["Name"], ["a"], ["b"])}</table>`, files: FILES, language: "de" });
    const content = rt.document.createElement("div");
    content.appendChild(rt.wx.ContentFormat.toFragment(rt.editor.value));
    const table = content.querySelector("table"), ctrl = new rt.wx.ContentTableCtrl(table);
    ctrl.filter("a");
    assert.equal(content.querySelector(".wx-content-table-status").textContent, "1 von 2 Zeilen");
    assert.equal(table.querySelector("button"), null, "a table that is only filterable has no sort buttons");
    ctrl.destroy();
    assert.equal(content.querySelector("input"), null);
});

test("merged cells and headings between the rows keep the written order", () => {
    const merged = read('<thead><tr><th>A</th><th>B</th></tr></thead><tbody><tr><td rowspan="2">x</td><td>2</td></tr><tr><td>1</td></tr><tr><td>w</td><td>0</td></tr></tbody>');
    assert.equal(merged.table.querySelector("button"), null);
    merged.ctrl.sort(0, "asc");
    assert.deepEqual(column(merged.table), ["x", "1", "w"]);
    // the rows a cell reaches over are found together
    merged.ctrl.filter("1");
    assert.deepEqual(column(merged.table), ["x", "1"]);

    const parts = read('<thead><tr><th>A</th><th>B</th></tr></thead><tbody><tr><th colspan="2">Fruit</th></tr><tr><td>pear</td><td>2</td></tr><tr><th colspan="2">Trees</th></tr><tr><td>oak</td><td>1</td></tr></tbody>');
    assert.equal(parts.table.querySelector("button"), null);
    parts.ctrl.filter("oak");
    assert.deepEqual(column(parts.table), ["Trees", "oak"], "a heading stays with the rows below it");

    // the heading of a table with a single column reaches over nothing, but it is a heading
    const narrow = read("<thead><tr><th>A</th></tr></thead><tbody><tr><td>b</td></tr><tr><th>Part</th></tr><tr><td>a</td></tr></tbody>");
    assert.equal(narrow.table.querySelector("button"), null);
});

test("a table whose headings are an ordinary first row is ordered below it", () => {
    const { table, ctrl } = read("<tbody><tr><th>Name</th></tr><tr><td>b</td></tr><tr><td>a</td></tr></tbody>");
    ctrl.sort(0, "asc");
    assert.deepEqual(column(table), ["Name", "a", "b"]);
});

test("a table is ordered by the region of the page", () => {
    const ordered = locale => {
        const { rt, table } = read(grid(["Due"], ["3/4/2024"], ["1/5/2024"]));
        // the control asks when it starts, so it is started again with the region
        rt.wx.I18N.locale = locale;
        new rt.wx.ContentTableCtrl(table).sort(0, "asc");
        return column(table);
    };
    assert.deepEqual(ordered("en-US"), ["1/5/2024", "3/4/2024"]);
    assert.deepEqual(ordered("en-GB"), ["3/4/2024", "1/5/2024"]);
});
