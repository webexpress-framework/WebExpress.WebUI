/**
 * Headless contract test for the SlaGroupCtrl control (wx-webui-sla-group) -
 * the panel rendering of the agreement control, which ships in the same asset.
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle.
 *
 * The stylesheet test below reads the declarations directly, because how the
 * panel sits in its host is a claim about the cascade that no dom stub answers.
 */
import { test } from "node:test";
import assert from "node:assert";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { contract } from "./controls.contract.mjs";

const CSS_PATH = path.resolve(
    path.dirname(fileURLToPath(import.meta.url)),
    "..", "..", "WebExpress.WebUI", "Assets", "css", "webexpress.webui.sla.css"
);

/**
 * Returns the declarations of the rule carrying exactly the given selector list.
 * @param {string} selector - The selector list as authored, whitespace-normalized.
 * @returns {string|null} The declaration block, or null when no rule matches.
 */
function cssRule(selector) {
    const css = fs.readFileSync(CSS_PATH, "utf8").replace(/\/\*[\s\S]*?\*\//g, "");

    for (const rule of css.matchAll(/([^{}]+)\{([^}]*)\}/g)) {
        if (rule[1].trim().replace(/\s*\n\s*/g, " ") === selector) {
            return rule[2];
        }
    }

    return null;
}

contract({
    file: "webexpress.webui.sla.js",
    selector: "wx-webui-sla-group",
    ctrl: "SlaGroupCtrl"
});

test("the panel gives up its own inset when a section already stepped it in", () => {
    // the section indents its body from the label; a second inset on top of that reads
    // as a nesting the panel does not have, since it draws no box to nest in
    const declarations = cssRule(".wx-section-body > .wx-sla-group");

    assert.match(declarations, /padding-left:\s*0/);
    assert.match(declarations, /padding-right:\s*0/);
    assert.match(cssRule(".wx-sla-group"), /padding:\s*0\.85rem 1rem/, "standalone it keeps the inset");
});

test("an open panel leaves the summary to the tiles and shows it only folded", () => {
    // the summary condenses the tiles; while they are in view it repeats them, so it only
    // stands in for them in the folded line - and only where the client can fold at all
    const open = cssRule(".wx-sla-group-foldable:not(.wx-sla-group-collapsed) > .wx-sla-group-header > .wx-sla-summary");

    assert.match(open, /display:\s*none/);
    assert.doesNotMatch(cssRule(".wx-sla-summary"), /display:\s*none/, "without the client the summary stays");
});

test("the chevron keeps the right edge while the text takes the rest and the summary goes beneath", () => {
    // a long agreement name must neither push the chevron aside nor run into the counts:
    // the text column shrinks, the chevron column does not, and the summary takes a row
    // of its own in the text column
    const header = cssRule(".wx-sla-group-header");

    assert.match(header, /display:\s*grid/);
    assert.match(header, /grid-template-columns:\s*minmax\(0,\s*1fr\)\s+auto/);
    assert.match(cssRule(".wx-sla-group-label"), /grid-column:\s*1/);
    assert.match(cssRule(".wx-sla-summary"), /grid-column:\s*1/);
    assert.doesNotMatch(cssRule(".wx-sla-summary"), /margin-left:\s*auto/, "the summary no longer competes for the line");

    const toggle = cssRule(".wx-sla-group-toggle");

    assert.match(toggle, /grid-column:\s*2/);
    assert.match(toggle, /grid-row:\s*1/);
});
