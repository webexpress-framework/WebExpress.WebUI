/**
 * Headless tests for what a remote dialog shows while it loads. The title bar and the footer bar
 * outlive an opening: a loaded form lifts its title and icon onto the one and its buttons onto
 * the other. The next opening has to start from what the dialog itself was authored with, not
 * from what the previous form left there, or the loading dialog shows the previous title, icon
 * and buttons until the answer arrives.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { loadWebUi } from "./harness.mjs";

/**
 * Loads the dialogs and the default actions.
 * @returns {object} The runtime.
 */
function load() {
    const rt = loadWebUi({
        browser: true,
        extraFiles: ["webexpress.webui.modal.js", "webexpress.webui.modal.page.js", "webexpress.webui.modal.form.js", "action/default.js"],
        globals: {
            DOMParser: class { parseFromString() { return served(rt); } }
        }
    });
    return rt;
}

/**
 * Builds the document of a served form: a header carrying an icon and a title, a filling body,
 * a submit and a reset button.
 * @param {object} rt - The runtime.
 * @returns {object} The parsed document.
 */
function served(rt) {
    const form = rt.createElement("form");

    const header = rt.createElement("header");
    header.className = "wx-modal-header";
    const span = rt.createElement("span");
    span.className = "wx-modal-icon";
    const glyph = rt.createElement("i");
    glyph.className = "wx-icon-light wx-icon-light-copy";
    span.appendChild(glyph);
    header.appendChild(span);
    header.appendChild(rt.document.createTextNode("Clone HR-1"));
    form.appendChild(header);

    const body = rt.createElement("div");
    body.setAttribute("data-fill", "true");
    body.textContent = "content";
    form.appendChild(body);

    for (const [type, label] of [["submit", "Clone"], ["reset", "Reset"]]) {
        const button = rt.createElement("button");
        button.setAttribute("type", type);
        button.textContent = label;
        form.appendChild(button);
    }

    return { title: "Page", querySelector: (selector) => (selector === "form" ? form : null) };
}

/**
 * Creates a form dialog on the page whose requests never answer, so the loading state stays.
 * @param {object} rt - The runtime.
 * @param {object} [authored] - What the dialog is authored with: { title, footer }.
 * @returns {object} The host and the dialog controller.
 */
function dialog(rt, authored = {}) {
    const host = rt.createElement("dialog");
    host.id = "modal-form";
    host.setAttribute("data-uri", "/form");
    if (authored.title) {
        const header = rt.createElement("div");
        header.className = "wx-modal-header";
        header.textContent = authored.title;
        host.appendChild(header);
    }
    if (authored.footer) {
        const footer = rt.createElement("div");
        footer.className = "wx-modal-footer";
        footer.textContent = authored.footer;
        host.appendChild(footer);
    }
    rt.document.body.appendChild(host);
    rt.wx.Transport.request = () => new Promise(() => { });
    return { host, ctrl: new rt.wx.ModalFormCtrl(host) };
}

/**
 * Returns the labels of the buttons on the footer bar; the generated close button is "Close".
 * @param {object} ctrl - The dialog controller.
 * @returns {Array<string>} The labels.
 */
function buttons(ctrl) {
    return [...ctrl._footerDiv.querySelectorAll("button")]
        .map(b => b === ctrl._cancelButton ? "Close" : b.textContent.trim());
}

test("a loaded form leaves its title, icon and buttons behind only until the next opening", () => {
    const rt = load();
    const { host, ctrl } = dialog(rt);

    ctrl.show();
    ctrl._update("<html/>");
    assert.match(ctrl._titleHeading.textContent, /Clone HR-1/);
    assert.equal(ctrl._titleHeading.querySelectorAll(".wx-modal-icon").length, 1);
    assert.deepEqual(buttons(ctrl), ["Clone", "Reset", "Close"]);
    assert.equal(ctrl._bodyDiv.classList.contains("wx-modal-fill"), true);

    ctrl.hide();
    ctrl.show();

    assert.equal(ctrl._titleHeading.textContent, "", "the loading dialog shows no title of the previous form");
    assert.equal(host.querySelectorAll(".wx-modal-icon").length, 0, "nor its icon");
    assert.deepEqual(buttons(ctrl), ["Close"], "nor its buttons");
    assert.equal(ctrl._bodyDiv.classList.contains("wx-modal-fill"), false, "the placeholder fills nothing");
    assert.ok(ctrl._bodyDiv.querySelector(".placeholder-glow"), "the placeholder is shown");
});

test("the next opening starts from the title and footer the dialog was authored with", () => {
    const rt = load();
    const { ctrl } = dialog(rt, { title: "Edit", footer: "State" });

    ctrl.show();
    ctrl._update("<html/>");
    assert.doesNotMatch(ctrl._titleHeading.textContent, /Edit/);

    ctrl.hide();
    ctrl.show();

    assert.equal(ctrl._titleHeading.textContent.trim(), "Edit");
    assert.match(ctrl._footerDiv.textContent, /State/);
    assert.deepEqual(buttons(ctrl), ["Close"]);
    assert.equal(ctrl._footerDiv.lastElementChild, ctrl._cancelButton, "the close button stays last");
});

test("the icon an opener lends survives the reset of the bars", () => {
    const rt = load();
    const { ctrl } = dialog(rt);
    const lookup = { getInstance: () => ctrl };
    const opener = rt.createElement("button");
    opener.setAttribute("data-wx-primary-target", "#modal-form");
    const icon = rt.createElement("i");
    icon.className = "wx-icon-light wx-icon-light-pen me-2";
    opener.appendChild(icon);

    rt.wx.Actions.get("modal").execute(opener, "primary", lookup);

    assert.equal(ctrl.openerIcon?.className, "wx-icon-light wx-icon-light-pen");
    assert.equal(ctrl._headerDiv.firstElementChild.classList.contains("wx-modal-icon"), true);
});
