/**
 * Headless tests for the board "…" menu of the kanban and the dashboard placed into a
 * target (data-menu-target): the menu moves into the slot and the row above the columns
 * is dropped; without a target, or while the target does not exist, it stays the first
 * row of the board; a re-render places the new menu again and releases the old one.
 *
 * Run with Node 18 or newer from the jstest folder:
 *   node --test
 */

import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi, webuiAsset } from "./harness.mjs";

const BOARDS = [
    { name: "kanban", file: "webexpress.webui.kanban.js", ctrl: "KanbanCtrl", toolbar: "wx-kanban-toolbar" },
    { name: "dashboard", file: "webexpress.webui.dashboard.js", ctrl: "DashboardCtrl", toolbar: "wx-dashboard-toolbar" }
];

/**
 * Loads a runtime with the slot registry and the board control.
 * @param {object} board - The board under test.
 * @returns {object} The runtime.
 */
function load(board) {
    const rt = loadWebUi({
        browser: true,
        extraFiles: ["webexpress.webui.slot.js", webuiAsset(board.file)],
        globals: { CSS: { escape: (value) => String(value) } }
    });

    // the stub has no layout: every connected element counts as shown
    const proto = Object.getPrototypeOf(rt.document.createElement("div"));
    if (typeof proto.getClientRects !== "function") {
        proto.getClientRects = function () { return this.isConnected ? [{}] : []; };
    }
    if (typeof proto.compareDocumentPosition !== "function") {
        proto.compareDocumentPosition = function () { return 0; };
    }
    if (typeof proto.toggleAttribute !== "function") {
        proto.toggleAttribute = function (name, force) {
            const on = force === undefined ? this.getAttribute(name) === null : !!force;
            if (on) {
                this.setAttribute(name, "");
            } else {
                this.removeAttribute(name);
            }
            return on;
        };
    }

    return rt;
}

/**
 * Builds a page with a slot and a board inside the same container, and constructs the
 * board control.
 * @param {object} rt - The runtime.
 * @param {object} board - The board under test.
 * @param {object} hostData - The data attributes of the board host.
 * @param {boolean} [withSlot=true] - Whether the page offers the slot.
 * @returns {{ctrl: object, host: object, slot: object|null}} The parts.
 */
function build(rt, board, hostData, withSlot = true) {
    const page = rt.document.createElement("div");
    rt.document.body.appendChild(page);

    let slot = null;
    if (withSlot) {
        slot = rt.document.createElement("div");
        slot.setAttribute("data-wx-slot", "tab-toolbar");
        page.appendChild(slot);
    }

    const host = rt.document.createElement("div");
    Object.assign(host.dataset, { columns: "todo,done", addableColumn: "true" }, hostData);
    page.appendChild(host);

    const ctrl = new rt.wx[board.ctrl](host);
    return { ctrl, host, slot };
}

for (const board of BOARDS) {
    test(`the ${board.name} board menu moves into its target and leaves no row above the columns`, () => {
        const rt = load(board);
        const { host, slot } = build(rt, board, { menuTarget: "slot:tab-toolbar" });

        assert.equal(host.querySelectorAll("." + board.toolbar).length, 0, "no menu row in the board");
        assert.equal(slot.querySelectorAll("." + board.toolbar).length, 1, "the menu stands in the slot");
    });

    test(`the ${board.name} board menu stays above the columns without a target`, () => {
        const rt = load(board);
        const { host, slot } = build(rt, board, {});

        assert.equal(host.querySelectorAll("." + board.toolbar).length, 1);
        assert.equal(slot.querySelectorAll("." + board.toolbar).length, 0);
    });

    test(`the ${board.name} board menu waits one frame for a missing target, then stays in the board`, async () => {
        const rt = load(board);
        const { host } = build(rt, board, { menuTarget: "slot:tab-toolbar" }, false);

        const bar = host.querySelector("." + board.toolbar);
        assert.ok(bar, "the menu is kept in the board meanwhile");
        assert.ok(bar.classList.contains("wx-board-menu-pending"), "and holds back its row");

        await new Promise((resolve) => setTimeout(resolve, 50));
        assert.ok(!bar.classList.contains("wx-board-menu-pending"), "without a target it takes its row after all");
    });

    test(`a re-render of the ${board.name} places the new menu and releases the old one`, () => {
        const rt = load(board);
        const { ctrl, slot } = build(rt, board, { menuTarget: "slot:tab-toolbar" });

        const first = slot.querySelector("." + board.toolbar);
        ctrl.render();
        const bars = slot.querySelectorAll("." + board.toolbar);

        assert.equal(bars.length, 1, "one menu in the slot");
        assert.notEqual(bars[0], first, "the menu of the new render");

        ctrl.destroy();
        assert.equal(slot.querySelectorAll("." + board.toolbar).length, 0, "destroying the board takes its menu out of the slot");
    });
}
