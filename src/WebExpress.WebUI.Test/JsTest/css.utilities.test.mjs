/**
 * Guards the utility classes the controls and the applications write.
 *
 * WebExpress carries no css library: a class a control emits is styled by its own sheets or not at
 * all, and a class without a rule fails silently - the markup looks right and nothing happens. The
 * tests below therefore hold the names the type enumerations return and the names the scripts and
 * pages use against the rules of the sheets, and they keep the state classes, attributes and
 * variables of the former library out.
 *
 * Run with Node 18 or newer from the JsTest folder:
 *   node --test
 */

import { test } from "node:test";
import assert from "node:assert";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../../WebExpress.WebUI");

/**
 * Returns the files below a folder that carry the given extension.
 * @param {string} folder - The folder, relative to the project.
 * @param {string} extension - The extension with its dot.
 * @returns {string[]} The absolute paths.
 */
function filesOf(folder, extension) {
    return fs.readdirSync(path.join(root, folder), { recursive: true })
        .filter((x) => x.endsWith(extension))
        .map((x) => path.join(root, folder, x));
}

const read = (file) => fs.readFileSync(file, "utf8");
const withoutComments = (text) => text.replace(/\/\*[\s\S]*?\*\//g, "").replace(/^\s*\/\/.*$/gm, "");
const css = filesOf("Assets/css", ".css").map((x) => withoutComments(read(x))).join("\n");
const selectors = [...css.matchAll(/([^{};]+)\{/g)].flatMap((x) => x[1].split(",")).map((x) => x.trim());

/**
 * Tells whether a class is styled on its own, without a further class or element beside it.
 * @param {string} name - The class.
 * @returns {boolean} True when a rule reaches every element that carries the class.
 */
function isStyled(name) {
    return selectors.some((x) => x.replace(/^:where\((.*)\)$/, "$1").replace(/::?[\w-]+$/, "") === "." + name);
}

test("the utilities the scripts and pages write have a rule", () => {
    const names = [
        "text-break", "user-select-none", "stretched-link", "form-control-color", "dropdown-item-text",
        "list-group-item-action", "display-3", "display-6", "rounded-3", "g-3", "p-md-5", "flex-md-nowrap",
        "border-top", "border-end", "border-bottom", "border-start"
    ];

    assert.deepEqual(names.filter((x) => !isStyled(x)), []);
});

test("the classes the type enumerations return have a rule", () => {
    const missing = [];

    for (const [file, family] of [
        ["TypeVerticalAlignment.cs", /^align-/],
        ["TypeColorBorder.cs", /^border-/],
        ["PropertyBorder.cs", /^border/],
        ["TypeFixed.cs", /^fixed-/],
        ["TypeSticky.cs", /^sticky-/]
    ]) {
        const names = [...withoutComments(read(path.join(root, "WebControl", file))).matchAll(/"([^"]+)"/g)]
            .map((x) => x[1])
            .filter((x) => family.test(x));

        assert.ok(names.length > 0, file + " returns no class the test knows");
        missing.push(...names.filter((x) => !isStyled(x)));
    }

    assert.deepEqual(missing, []);
});

test("the sizes and layouts of pagination, table, list and accordion reach their parts", () => {
    for (const name of ["pagination-sm", "pagination-lg", "table-striped-columns", "list-group-horizontal", "nav-justified", "accordion-flush"]) {
        assert.ok(selectors.some((x) => x.startsWith("." + name)), name + " has no rule");
    }
});

test("a positioned bar yields to a layout of its own", () => {
    for (const name of ["fixed-top", "fixed-bottom", "sticky-top"]) {
        assert.ok(selectors.includes(`:where(.${name})`), name + " must weigh nothing");
    }
});

test("an open menu is asked for by the popover, not by a class nobody sets", () => {
    assert.deepEqual(selectors.filter((x) => /\.dropdown-menu\.show|\.modal\.show|\.modal-backdrop/.test(x)), []);
});

test("nothing of the former library is left", () => {
    const files = [...filesOf("Assets/css", ".css"), ...filesOf("Assets/js", ".js"), ...filesOf("WebControl", ".cs")];
    const found = files.filter((x) => /--bs-|data-bs-|\.bs\.|form-control-file|input-group-prepend|btn-close-white/.test(withoutComments(read(x))));

    assert.deepEqual(found.map((x) => path.basename(x)), []);
});
