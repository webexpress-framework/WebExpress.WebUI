/**
 * Holds the colors text and field frames are drawn in to the contrast WCAG 2.1 asks for: 4.5:1 for
 * text (1.4.3) and 3:1 for the frame that is all a field shows of itself (1.4.11). They are measured
 * against every surface a page puts them on, because a color that passes on white alone fails on the
 * grey of a card or a table header.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const folder = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../../WebExpress.WebUI/Assets/css");
const read = (name) => fs.readFileSync(path.join(folder, name), "utf8").replace(/\/\*[\s\S]*?\*\//g, "");
const css = read("webexpress.webui.css");
const LIGHT = ["#ffffff", "#f8f9fa", "#e9ecef"];
const DARK = ["#212529", "#2b3035", "#343a40"];

const values = (name) => [...css.matchAll(new RegExp(name + ":\\s*(#[0-9a-f]{6})\\b", "gi"))].map((match) => match[1]);
const luminance = (color) => [1, 3, 5].map((at) => parseInt(color.slice(at, at + 2), 16) / 255)
    .map((part) => part <= 0.04045 ? part / 12.92 : ((part + 0.055) / 1.055) ** 2.4)
    .reduce((sum, part, index) => sum + part * [0.2126, 0.7152, 0.0722][index], 0);
const contrast = (a, b) => {
    const [high, low] = [luminance(a), luminance(b)].sort((x, y) => y - x);
    return (high + 0.05) / (low + 0.05);
};
const lowest = (color, surfaces) => Math.min(...surfaces.map((surface) => contrast(color, surface)));

test("a link reads on every surface of its scheme", () => {
    const [light, dark] = values("--wx-link-color");
    assert.ok(lowest(light, LIGHT) >= 4.5, light);
    assert.ok(lowest(dark, DARK) >= 4.5, dark);
});

test("the frame of a field stands out on every surface of both schemes", () => {
    const frames = values("--wx-form-border-color");
    assert.equal(frames.length, 1, "one value serves both schemes");
    assert.ok(lowest(frames[0], [...LIGHT, ...DARK]) >= 3, frames[0]);
    assert.match(css, /\.form-control, \.form-select \{[^}]*border: 1px solid var\(--wx-form-border-color\)/);
});

test("the focus is shown in a color that reads in every theme, never in the primary color", () => {
    // the primary color is a fill: a pastel theme or a pale accent leaves nothing of the ring
    assert.deepEqual([...css.matchAll(/--wx-focus-ring-color:\s*([^;]+);/g)].map((match) => match[1]),
        ["var(--wx-link-color)", "var(--wx-link-color)"], "both schemes follow their link color");

    const app = path.resolve(folder, "../../../../../WebExpress.WebApp/src/WebExpress.WebApp/Assets/css");
    const sheets = [folder, app].filter((dir) => fs.existsSync(dir))
        .flatMap((dir) => fs.readdirSync(dir).filter((name) => name.endsWith(".css")).map((name) => path.join(dir, name)));
    const wrong = sheets.flatMap((file) => [...fs.readFileSync(file, "utf8").replace(/\/\*[\s\S]*?\*\//g, "").matchAll(/([^{};]+)\{([^{}]*)\}/g)]
        .filter(([, selector, body]) => selector.includes(":focus") && /outline(-color)?:\s*(\d+px solid )?(var\(--wx-primary|#)/.test(body))
        .map(([, selector]) => path.basename(file) + ": " + selector.trim()));
    assert.deepEqual(wrong, []);
});

test("text on a fill of the theme takes the color the theme names for that fill, never a fixed white", () => {
    // a theme may choose a pale fill: white on it is not readable, its "-contrast" token is
    const app = path.resolve(folder, "../../../../../WebExpress.WebApp/src/WebExpress.WebApp/Assets/css");
    const wrong = [folder, app].filter((dir) => fs.existsSync(dir))
        .flatMap((dir) => fs.readdirSync(dir).filter((name) => name.endsWith(".css")).map((name) => path.join(dir, name)))
        .flatMap((file) => [...fs.readFileSync(file, "utf8").replace(/\/\*[\s\S]*?\*\//g, "").matchAll(/([^{};]+)\{([^{}]*)\}/g)]
            .filter(([, , body]) => /(?<![-\w])background(-color)?:\s*[^;]*var\(--wx-(primary|secondary|success|info|warning|danger)[,)]/.test(body)
                && /(?<![-\w])color:\s*(white|#fff|#ffffff)\s*;/i.test(body))
            .map(([, selector]) => path.basename(file) + ": " + selector.trim()));
    assert.deepEqual(wrong, []);
    assert.match(read("webexpress.webui.sidebar.css"), /\.wx-sidebar-link\.active > \.wx-link \{\s*color: var\(--wx-primary-contrast\)/);
    assert.match(read("webexpress.webui.sla.css"), /\.wx-sla-status \{[^}]*color: var\(--wx-sla-ink\)/);
});

test("text utilities take the readable shade of their hue", () => {
    assert.match(css, /\n\.text-primary \{\s*color: var\(--wx-link-color\) !important/);
    assert.match(css, /\n\.text-secondary \{\s*color: var\(--wx-secondary-color\) !important/);
    assert.match(read("webexpress.webui.sla.css"), /\.wx-sla-violated \.wx-sla-remaining \{\s*color: var\(--wx-danger-text-emphasis/);
});

test("the controls of a folded section leave the tab order", () => {
    assert.match(read("webexpress.webui.section.css"),
        /\.wx-section-collapsed > \.wx-section-wrapper > \.wx-section-body \{\s*visibility: hidden/);
});
