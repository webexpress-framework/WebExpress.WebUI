/**
 * Guards the circle of the portraits in a selection of people (the editor of an avatar table
 * cell). The table caps the height of every icon it holds (.wx-table .wx-icon), and a portrait
 * capped below its width is drawn as an oval; the rule of the people's selection has to keep
 * every size bound of the picture at the same length.
 *
 * Run with Node 18 or newer from the JsTest folder:
 *   node --test
 */

import { test } from "node:test";
import assert from "node:assert";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const cssDir = path.resolve(
    path.dirname(fileURLToPath(import.meta.url)),
    "../../WebExpress.WebUI/Assets/css"
);

/**
 * Collects the declarations of every rule of a sheet that names the selector.
 * @param {string} file - The sheet.
 * @param {string} selector - The selector, as written.
 * @returns {object} The declarations by property, later rules winning.
 */
function declarationsOf(file, selector) {
    const css = fs.readFileSync(path.join(cssDir, file), "utf8").replace(/\/\*[\s\S]*?\*\//g, "");
    const declarations = {};

    for (const match of css.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
        if (!match[1].split(",").map((x) => x.trim()).includes(selector)) {
            continue;
        }
        for (const declaration of match[2].matchAll(/([\w-]+)\s*:\s*([^;]+)/g)) {
            declarations[declaration[1].trim()] = declaration[2].trim();
        }
    }

    return declarations;
}

test("the table caps the height of its icons, which a portrait has to answer", () => {
    assert.ok(declarationsOf("webexpress.webui.table.css", ".wx-table .wx-icon")["max-height"],
        "if the cap is gone, this guard can go too");
});

test("a portrait in the selection of people keeps width, height and height cap equal", () => {
    const portrait = declarationsOf("webexpress.webui.avatar.css", ".wx-avatar-selection img.wx-icon");

    assert.equal(portrait["border-radius"], "50%", "the portrait is a circle");
    assert.equal(portrait.width, portrait.height, "as wide as high");
    assert.equal(portrait["max-height"], portrait.height, "not capped below its width inside a table");
});
