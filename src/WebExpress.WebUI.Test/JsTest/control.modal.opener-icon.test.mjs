/**
 * Headless tests for the icon an opener lends a dialog. A dialog shared by many openers - the
 * form dialog every add, edit and delete loads its form into - is authored without an icon,
 * and shows the one of the button or menu entry that opened it.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";

/**
 * Loads the dialogs and the default actions.
 * @returns {object} The runtime.
 */
function load() {
    return loadWebUi({
        browser: true,
        extraFiles: ["webexpress.webui.modal.js", "webexpress.webui.modal.page.js", "webexpress.webui.modal.form.js", "action/default.js"]
    });
}

/**
 * Creates a form dialog on the page.
 * @param {object} rt - The runtime.
 * @param {string} [icon] - The icon class the dialog is authored with.
 * @returns {object} The host and the dialog controller.
 */
function dialog(rt, icon) {
    const host = rt.createElement("dialog");
    host.id = "modal-form";
    if (icon) {
        const header = rt.createElement("div");
        header.className = "wx-modal-header";
        const span = rt.createElement("span");
        span.className = "wx-modal-icon";
        span.appendChild(glyph(rt, icon));
        header.appendChild(span);
        host.appendChild(header);
    }
    rt.document.body.appendChild(host);
    const ctrl = new rt.wx.ModalFormCtrl(host);
    ctrl.show = () => { };
    return { host, ctrl };
}

/**
 * Creates an opener of the dialog.
 * @param {object} rt - The runtime.
 * @param {string|null} icon - The icon class of the opener, or null for none.
 * @returns {HTMLElement} The opener.
 */
function opener(rt, icon) {
    const button = rt.createElement("button");
    button.setAttribute("data-wx-primary-target", "#modal-form");
    button.setAttribute("data-wx-primary-uri", "/form");
    if (icon) {
        button.appendChild(glyph(rt, icon + " me-2"));
    }
    button.appendChild(rt.createElement("span"));
    return button;
}

/**
 * Creates an icon element.
 * @param {object} rt - The runtime.
 * @param {string} icon - The icon class.
 * @returns {HTMLElement} The icon element.
 */
function glyph(rt, icon) {
    const i = rt.createElement("i");
    i.className = icon;
    return i;
}

/**
 * Returns the icons in the title bar of the dialog.
 * @param {object} ctrl - The dialog controller.
 * @returns {Array<HTMLElement>} The icon elements.
 */
function icons(ctrl) {
    return [...ctrl._headerDiv.children]
        .filter(x => x.classList.contains("wx-modal-icon"))
        .map(x => x.firstElementChild);
}

test("a dialog without an icon shows the icon of its opener, without the label spacing", () => {
    const rt = load();
    const { host, ctrl } = dialog(rt);
    const lookup = { getInstance: () => ctrl };

    rt.wx.Actions.get("modal").execute(opener(rt, "wx-icon-light wx-icon-light-plus"), "primary", lookup);

    const shown = icons(ctrl);
    assert.equal(shown.length, 1);
    assert.equal(shown[0].className, "wx-icon-light wx-icon-light-plus");
    assert.equal(ctrl._headerDiv.firstElementChild.classList.contains("wx-modal-icon"), true, "the icon stands in front of the title");
});

test("the next opener replaces the icon, an opener without one and closing remove it", async () => {
    const rt = load();
    const { host, ctrl } = dialog(rt);
    const lookup = { getInstance: () => ctrl };
    const modal = rt.wx.Actions.get("modal");

    modal.execute(opener(rt, "wx-icon-light wx-icon-light-plus"), "primary", lookup);
    modal.execute(opener(rt, "wx-icon-light wx-icon-light-pen"), "primary", lookup);
    assert.deepEqual(icons(ctrl).map(x => x.className), ["wx-icon-light wx-icon-light-pen"]);

    modal.execute(opener(rt, null), "primary", lookup);
    assert.equal(icons(ctrl).length, 0);

    modal.execute(opener(rt, "wx-icon-light wx-icon-light-trash"), "primary", lookup);
    host.showModal();
    ctrl.hide();
    assert.equal(icons(ctrl).length, 1, "the icon stays while the dialog fades out");

    // the icon goes once the fading animations have settled
    await new Promise(resolve => setTimeout(resolve, 0));
    assert.equal(icons(ctrl).length, 0, "the lent icon belongs to one opening");
});

test("a dialog authored with an icon keeps its own", () => {
    const rt = load();
    const { host, ctrl } = dialog(rt, "wx-icon-light wx-icon-light-key");

    rt.wx.Actions.get("modal").execute(opener(rt, "wx-icon-light wx-icon-light-plus"), "primary", { getInstance: () => ctrl });

    assert.deepEqual(icons(ctrl).map(x => x.className), ["wx-icon-light wx-icon-light-key"]);
});

test("a table row lends no icon: the picture in its first cell is the record's", () => {
    const rt = load();
    const { host, ctrl } = dialog(rt);
    const row = rt.createElement("tr");
    row.setAttribute("data-wx-primary-target", "#modal-form");
    row.appendChild(glyph(rt, "wx-icon-light wx-icon-light-star"));

    rt.wx.Actions.get("modal").execute(row, "primary", { getInstance: () => ctrl });

    assert.equal(icons(ctrl).length, 0);
});
