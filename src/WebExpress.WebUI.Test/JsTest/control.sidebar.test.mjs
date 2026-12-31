/**
 * Headless contract test for the SidebarCtrl control (wx-webui-sidebar).
 * The shared contract (controls.contract.mjs) verifies that the control
 * registers correctly and survives a construct / teardown lifecycle. The
 * focused tests below cover the trailing "..." options menu that both flat
 * items and nested tree items expose.
 */
import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";
import { contract } from "./controls.contract.mjs";

contract({
    file: "webexpress.webui.sidebar.js",
    selector: "wx-webui-sidebar",
    ctrl: "SidebarCtrl"
});

/**
 * Loads a runtime with the dropdown control available, because the sidebar
 * builds the "..." menu through webexpress.webui.DropdownCtrl.
 * @returns {object} The loaded runtime.
 */
function loadSidebar() {
    return loadWebUi({ browser: true, extraFiles: ["webexpress.webui.dropdown.js", "webexpress.webui.sidebar.js"] });
}

/**
 * Builds a .wx-sidebar-link element, optionally carrying an options container
 * with one dropdown entry per label.
 * @param {object} rt - The loaded runtime.
 * @param {string} label - The link label.
 * @param {string[]|null} optionLabels - The option entries, or null for none.
 * @returns {object} The link element.
 */
function link(rt, label, optionLabels) {
    const el = rt.document.createElement("div");
    el.classList.add("wx-sidebar-link");
    el.dataset.label = label;

    if (optionLabels) {
        const options = rt.document.createElement("div");
        options.classList.add("wx-sidebar-options");
        for (const text of optionLabels) {
            const item = rt.document.createElement("div");
            item.classList.add("wx-dropdown-item");
            item.textContent = text;
            options.appendChild(item);
        }
        el.appendChild(options);
    }

    return el;
}

test("wx-webui-sidebar builds a '...' menu only for items that declare options", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "with options", ["Edit", "Delete"]));
    host.appendChild(link(rt, "without options", null));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const menus = host.querySelectorAll(".wx-sidebar-options");
    assert.equal(menus.length, 1, "only the item with options gets a menu");
    assert.ok(menus[0].classList.contains("wx-dropdown"), "the menu host is upgraded to a dropdown");
    assert.ok(menus[0].querySelector("button"), "the dropdown renders a toggle button");
});

test("wx-webui-sidebar builds a '...' menu for a nested tree item", () => {
    const rt = loadSidebar();

    const children = rt.document.createElement("div");
    children.classList.add("wx-sidebar-children");
    children.appendChild(link(rt, "child", ["Rename"]));

    const parent = link(rt, "parent", null);
    parent.appendChild(children);

    const host = rt.document.createElement("div");
    host.appendChild(parent);
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const menus = host.querySelectorAll(".wx-sidebar-options");
    assert.equal(menus.length, 1, "the nested child's options produce a menu");
});

/**
 * Builds an active .wx-sidebar-link, optionally nested inside a parent group so
 * the active row lives under a collapsible branch.
 * @param {object} rt - The loaded runtime.
 * @param {boolean} nested - Whether to wrap the active row in a parent group.
 * @returns {object} The top-level element to hand to the controller.
 */
function activeItem(rt, nested) {
    const active = link(rt, "current", null);
    active.dataset.active = "active";

    if (!nested) {
        return active;
    }

    const children = rt.document.createElement("div");
    children.classList.add("wx-sidebar-children");
    children.appendChild(active);

    const parent = link(rt, "parent", null);
    parent.appendChild(children);
    return parent;
}

/**
 * Builds a .wx-sidebar-header element, which starts a new section.
 * @param {object} rt - The loaded runtime.
 * @param {string} label - The header label.
 * @returns {object} The header element.
 */
function header(rt, label) {
    const el = rt.document.createElement("div");
    el.classList.add("wx-sidebar-header");
    el.dataset.label = label;
    return el;
}

/**
 * Builds a .wx-sidebar-link that owns the supplied rows as its children, which
 * turns it into a collapsible group.
 * @param {object} rt - The loaded runtime.
 * @param {string} label - The group label.
 * @param {object[]} rows - The child rows.
 * @returns {object} The group element.
 */
function group(rt, label, rows) {
    const children = rt.document.createElement("div");
    children.classList.add("wx-sidebar-children");
    for (const row of rows) {
        children.appendChild(row);
    }

    const parent = link(rt, label, null);
    parent.appendChild(children);
    return parent;
}

test("wx-webui-sidebar leaves a flat menu unmarked", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "one", null));
    host.appendChild(link(rt, "two", null));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    assert.equal(host.querySelectorAll(".wx-sidebar-bullet").length, 0, "a section without a group owns no carets to line up with");
});

test("wx-webui-sidebar marks the root rows of a section that holds a group", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "leaf", null));
    host.appendChild(group(rt, "branch", [link(rt, "child", null)]));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    assert.equal(host.querySelectorAll(".wx-sidebar-caret").length, 1, "the group row carries the caret");
    assert.equal(host.querySelectorAll(".wx-sidebar-bullet").length, 2, "the root leaf and the nested child are both marked");
});

test("wx-webui-sidebar opens a group without a target of its own from its whole row", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(group(rt, "branch", [link(rt, "child", null)]));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const node = host.querySelector(".wx-sidebar-group");
    node.querySelector(".wx-sidebar-link > a.wx-link").click();
    assert.ok(node.classList.contains("wx-expanded"), "a click on the label opens the group");
    assert.equal(node.querySelector(".wx-sidebar-caret").getAttribute("aria-expanded"), "true", "the caret reports the open group");
    assert.equal(node.querySelector(".wx-sidebar-caret").getAttribute("aria-label"), node.querySelector(".wx-label").textContent, "and names it");
});

test("wx-webui-sidebar leaves a group with a target of its own to navigate on a row click", () => {
    const rt = loadSidebar();
    const branch = group(rt, "branch", [link(rt, "child", null)]);
    branch.dataset.uri = "/branch";
    const host = rt.document.createElement("div");
    host.appendChild(branch);
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const node = host.querySelector(".wx-sidebar-group");
    node.querySelector(".wx-sidebar-link > a.wx-link").click();
    assert.ok(!node.classList.contains("wx-expanded"), "only the caret opens a group that is a destination itself");
});

test("wx-webui-sidebar keeps the marker inside the section that owns the tree", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");

    // a flat block of navigation links, then a header, then a tree: the links
    // above must not grow bullets just because the tree below has branches
    host.appendChild(link(rt, "nav one", null));
    host.appendChild(link(rt, "nav two", null));
    host.appendChild(header(rt, "Documents"));
    host.appendChild(link(rt, "root leaf", null));
    host.appendChild(group(rt, "branch", [link(rt, "child", null)]));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    // the bullet is prepended into its row, and the row carries the label in
    // its .wx-label child
    const marked = Array.from(host.querySelectorAll(".wx-sidebar-bullet"))
        .map(x => x.parentNode.querySelector(".wx-label").textContent);

    assert.deepEqual(marked.sort(), ["child", "root leaf"], "only the rows of the hierarchical section are marked");
});

test("wx-webui-sidebar marks a nested row whose own level does not branch further", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(group(rt, "branch", [link(rt, "child one", null), link(rt, "child two", null)]));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    assert.equal(host.querySelectorAll(".wx-sidebar-bullet").length, 2, "every row below a group is inside the tree by construction");
});

test("wx-webui-sidebar draws the bullet with the dot of the icon set, the glyph the tree marks its leaves with", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(group(rt, "branch", [link(rt, "child", null)]));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const glyph = host.querySelector(".wx-sidebar-bullet > i");
    assert.ok(glyph, "the marker is a glyph, not a drawing of its own");
    assert.equal(glyph.className, rt.wx.IconSet.resolve("dot"), "the same dot the tree uses, in the set the page carries");
    assert.equal(host.querySelector(".wx-sidebar-bullet").getAttribute("aria-hidden"), "true", "and it says nothing to a reader");
});

/**
 * Waits until the hover delays of the sidebar have run out.
 * @param {object} rt - The loaded runtime.
 * @param {string} which - "open" or "close".
 * @returns {Promise<void>} Resolves after the delay.
 */
function afterHoverDelay(rt, which) {
    const delay = which === "open"
        ? rt.wx.SidebarCtrl.HOVER_OPEN_DELAY
        : rt.wx.SidebarCtrl.HOVER_CLOSE_DELAY;
    return new Promise(resolve => setTimeout(resolve, delay + 20));
}

/**
 * Dispatches a mouseover whose target is the given element, as the browser does when the
 * pointer moves onto it.
 * @param {object} rt - The loaded runtime.
 * @param {object} listener - The element the listener sits on.
 * @param {object} target - The element under the pointer.
 */
function mouseOver(rt, listener, target) {
    const event = new rt.sandbox.Event("mouseover");
    event.target = target;
    listener.dispatchEvent(event);
}

test("wx-webui-sidebar reveals a flyout once the pointer rests on the rail and hides it after leaving", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "home", null));
    rt.document.body.appendChild(host);

    // the stubbed element reports offsetWidth 0, so the sidebar starts reduced
    new rt.wx.SidebarCtrl(host);
    assert.ok(host.classList.contains("wx-sidebar-reduced"), "the sidebar starts reduced");

    const wrapper = host.querySelector(".wx-sidebar-wrapper");
    wrapper.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "a pointer only crossing the rail opens nothing yet");

    await afterHoverDelay(rt, "open");
    assert.ok(host.classList.contains("wx-sidebar-flyout"), "resting on the item area opens the flyout");

    host.dispatchEvent(new rt.sandbox.Event("mouseleave"));
    assert.ok(host.classList.contains("wx-sidebar-flyout"), "a pointer overshooting the edge for a moment keeps it open");

    await afterHoverDelay(rt, "close");
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "leaving closes the flyout");
});

test("wx-webui-sidebar keeps the flyout shut for a pointer that leaves before the delay", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "home", null));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const wrapper = host.querySelector(".wx-sidebar-wrapper");
    wrapper.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    host.dispatchEvent(new rt.sandbox.Event("mouseleave"));

    await afterHoverDelay(rt, "open");
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "the pending open is dropped on leave");
});

test("wx-webui-sidebar keeps the flyout open when the pointer comes back in time", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "home", null));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const wrapper = host.querySelector(".wx-sidebar-wrapper");
    wrapper.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    await afterHoverDelay(rt, "open");

    host.dispatchEvent(new rt.sandbox.Event("mouseleave"));
    host.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    await afterHoverDelay(rt, "close");
    assert.ok(host.classList.contains("wx-sidebar-flyout"), "coming back cancels the close");
});

test("wx-webui-sidebar does not open a flyout when the footer toolbar is hovered", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "home", null));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    // the footer toolbar is a sibling of the item area, so entering the sidebar
    // element outside the wrapper must not reveal the flyout
    host.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    await afterHoverDelay(rt, "open");
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "hovering the sidebar chrome does not open the flyout");
});

test("wx-webui-sidebar does not open a flyout when expanded", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "home", null));
    rt.document.body.appendChild(host);

    const ctrl = new rt.wx.SidebarCtrl(host);
    ctrl.expand();

    const wrapper = host.querySelector(".wx-sidebar-wrapper");
    wrapper.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    await afterHoverDelay(rt, "open");
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "an expanded sidebar has no hover flyout");
});

test("wx-webui-sidebar closes the flyout on escape", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "home", null));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const wrapper = host.querySelector(".wx-sidebar-wrapper");
    wrapper.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    await afterHoverDelay(rt, "open");
    assert.ok(host.classList.contains("wx-sidebar-flyout"), "the flyout is open");

    const escape = new rt.sandbox.Event("keydown");
    escape.key = "Escape";
    host.dispatchEvent(escape);
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "escape puts the flyout away");
});

test("wx-webui-sidebar keeps a link in icon mode in the rail, named by a tooltip", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    const kind = link(rt, "Issues", null);
    kind.dataset.mode = "icon";
    kind.dataset.icon = "wx-icon-issues";
    host.appendChild(kind);
    host.appendChild(link(rt, "Recent", null));
    rt.document.body.appendChild(host);

    const ctrl = new rt.wx.SidebarCtrl(host);

    const rows = host.querySelectorAll(".wx-sidebar-link");
    const issues = rows.find(r => r.querySelector(".wx-label").textContent === "Issues");
    const recent = rows.find(r => r.querySelector(".wx-label").textContent === "Recent");

    assert.notEqual(issues.style.display, "none", "the icon link stays in the rail");
    assert.ok(issues.classList.contains("wx-sidebar-rail"), "and is drawn as an icon of the rail");
    assert.equal(issues.querySelector("a.wx-link").title, "Issues", "its tooltip names it while the label is folded away");
    assert.equal(recent.style.display, "none", "a link of the default mode leaves the rail");

    ctrl.expand();
    assert.ok(!issues.classList.contains("wx-sidebar-rail"), "the expanded sidebar draws the full row");
    assert.ok(!issues.querySelector("a.wx-link").hasAttribute("title"), "and the label names it again");
    assert.notEqual(recent.style.display, "none", "the other links come back");
});

test("wx-webui-sidebar gives a rail link without an icon its first letter", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    const plain = link(rt, "polls", null);
    plain.dataset.mode = "icon";
    host.appendChild(plain);
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    assert.equal(host.querySelector(".wx-icon-container").dataset.initial, "P", "the initial stands in for the icon");
});

test("wx-webui-sidebar leaves the flyout shut while the pointer rests on an icon of the rail", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    const kind = link(rt, "Issues", null);
    kind.dataset.mode = "icon";
    kind.dataset.icon = "wx-icon-issues";
    host.appendChild(kind);
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const wrapper = host.querySelector(".wx-sidebar-wrapper");
    const anchor = host.querySelector("a.wx-link");
    wrapper.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    mouseOver(rt, wrapper, anchor);
    await afterHoverDelay(rt, "open");
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "an icon of the rail is a destination, not a way into the flyout");

    mouseOver(rt, wrapper, wrapper);
    await afterHoverDelay(rt, "open");
    assert.ok(host.classList.contains("wx-sidebar-flyout"), "the free space of the rail opens it");
});

test("wx-webui-sidebar drops a pending flyout when the rail is pressed", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "home", null));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const wrapper = host.querySelector(".wx-sidebar-wrapper");
    wrapper.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    host.dispatchEvent(new rt.sandbox.Event("pointerdown"));
    await afterHoverDelay(rt, "open");
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "a click lands where it was aimed");
});

test("wx-webui-sidebar closes the flyout when a navigation link inside it is clicked", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(link(rt, "home", null));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const wrapper = host.querySelector(".wx-sidebar-wrapper");
    wrapper.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    await afterHoverDelay(rt, "open");
    assert.ok(host.classList.contains("wx-sidebar-flyout"), "the flyout is open");

    // simulate the click bubbling from the anchor up to the sidebar listener
    const anchor = host.querySelector("a.wx-link");
    const clickEvent = new rt.sandbox.Event("click");
    clickEvent.target = anchor;
    host.dispatchEvent(clickEvent);
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "choosing a link dismisses the flyout");
});

test("wx-webui-sidebar honors data-hover-expanded=false by suppressing the flyout", async () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.setAttribute("data-hover-expanded", "false");
    host.appendChild(link(rt, "home", null));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const wrapper = host.querySelector(".wx-sidebar-wrapper");
    wrapper.dispatchEvent(new rt.sandbox.Event("mouseenter"));
    await afterHoverDelay(rt, "open");
    assert.ok(!host.classList.contains("wx-sidebar-flyout"), "the flyout stays closed when hover-expand is disabled");
});

test("wx-webui-sidebar honors data-scroll-active=false by leaving groups collapsed", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.setAttribute("data-scroll-active", "false");
    host.appendChild(activeItem(rt, true));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const group = host.querySelector(".wx-sidebar-group");
    assert.ok(group, "the parent link is wrapped into a group");
    assert.ok(!group.classList.contains("wx-expanded"), "the branch is not auto-expanded when scroll-active is disabled");
});

/**
 * Builds a sidebar host with an id holding one group "branch" (row id "row-branch") with
 * a child, and builds the controller on it.
 * @param {object} rt - The loaded runtime.
 * @param {object} [options] - expanded: the server state of the group; active: whether
 * the child is the active row; persist: false to emit data-persist-expanded="false".
 * @returns {object} The host and its group element.
 */
function rememberingSidebar(rt, options = {}) {
    const child = link(rt, "child", null);
    if (options.active) {
        child.dataset.active = "active";
    }

    const branch = group(rt, "branch", [child]);
    branch.id = "row-branch";
    branch.dataset.uri = "/branch";
    if (options.expanded) {
        branch.dataset.expanded = "true";
    }

    const host = rt.document.createElement("div");
    host.id = "nav";
    if (options.persist === false) {
        host.setAttribute("data-persist-expanded", "false");
    }
    host.appendChild(branch);
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    return { host, node: host.querySelector(".wx-sidebar-group") };
}

test("wx-webui-sidebar remembers a group opened by its caret on the next page", () => {
    const first = loadSidebar();
    const page = rememberingSidebar(first);
    assert.ok(!page.node.classList.contains("wx-expanded"), "the group starts as rendered");

    page.node.querySelector(".wx-sidebar-caret").click();
    assert.deepEqual(JSON.parse(first.sandbox.localStorage.getItem("wx-sidebar-expanded-nav")), { "row-branch": 1 });

    const next = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.dropdown.js", "webexpress.webui.sidebar.js"], globals: { localStorage: first.sandbox.localStorage } });
    const restored = rememberingSidebar(next);
    assert.ok(restored.node.classList.contains("wx-expanded"), "the group is open again on the next page");
    assert.equal(restored.node.querySelector(".wx-sidebar-caret").getAttribute("aria-expanded"), "true");
});

test("wx-webui-sidebar remembers a group closed by its caret over the rendered state", () => {
    const first = loadSidebar();
    rememberingSidebar(first, { expanded: true }).node.querySelector(".wx-sidebar-caret").click();

    const next = loadWebUi({ browser: true, extraFiles: ["webexpress.webui.dropdown.js", "webexpress.webui.sidebar.js"], globals: { localStorage: first.sandbox.localStorage } });
    const restored = rememberingSidebar(next, { expanded: true });
    assert.ok(!restored.node.classList.contains("wx-expanded"), "the group the reader closed stays closed");
});

test("wx-webui-sidebar keeps the branch of the active row open whatever was remembered", () => {
    const rt = loadSidebar();
    rt.sandbox.localStorage.setItem("wx-sidebar-expanded-nav", JSON.stringify({ "row-branch": 0 }));

    const page = rememberingSidebar(rt, { active: true });
    assert.ok(page.node.classList.contains("wx-expanded"), "the current location stays visible");
    assert.equal(page.node.querySelector(".wx-sidebar-caret").getAttribute("aria-expanded"), "true");
});

test("wx-webui-sidebar honors data-persist-expanded=false by remembering nothing", () => {
    const rt = loadSidebar();
    rt.sandbox.localStorage.setItem("wx-sidebar-expanded-nav", JSON.stringify({ "row-branch": 1 }));

    const page = rememberingSidebar(rt, { persist: false });
    assert.ok(!page.node.classList.contains("wx-expanded"), "the remembered state is ignored");

    page.node.querySelector(".wx-sidebar-caret").click();
    assert.deepEqual(JSON.parse(rt.sandbox.localStorage.getItem("wx-sidebar-expanded-nav")), { "row-branch": 1 }, "nothing is written");
});

test("wx-webui-sidebar expands the ancestor group of a nested active item", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    host.appendChild(activeItem(rt, true));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const group = host.querySelector(".wx-sidebar-group");
    assert.ok(group, "the parent link is wrapped into a group");
    assert.ok(group.classList.contains("wx-expanded"), "the active item's branch is expanded so it is visible");
});

test("wx-webui-sidebar applies text and background colors to the row", () => {
    const rt = loadSidebar();

    const classed = link(rt, "classed", null);
    classed.dataset.colorCss = "text-primary";
    classed.dataset.backgroundColorCss = "bg-dark";

    const styled = link(rt, "styled", null);
    styled.dataset.colorStyle = "color:#111111;";
    styled.dataset.backgroundColorStyle = "background:#222222;";

    const host = rt.document.createElement("div");
    host.appendChild(classed);
    host.appendChild(styled);
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const rows = host.querySelectorAll(".wx-sidebar-link");
    const classedRow = rows.find(r => r.classList.contains("text-primary"));
    assert.ok(classedRow, "the text color class lands on the row");
    assert.ok(classedRow.classList.contains("bg-dark"), "the background color class lands on the row");

    const styledRow = rows.find(r => (r.style.cssText || "").includes("#222222"));
    assert.ok(styledRow, "the inline background style lands on the row");
    assert.ok(styledRow.style.cssText.includes("#111111"), "the inline text style lands on the row");
});

test("wx-webui-sidebar draws the badge of a header after its text", () => {
    const rt = loadSidebar();
    const host = rt.document.createElement("div");
    const marked = header(rt, "Development");
    marked.dataset.badge = "abstract";
    marked.dataset.badgeColor = "text-bg-secondary";
    host.appendChild(marked);
    host.appendChild(link(rt, "one", null));
    host.appendChild(header(rt, "Plain"));
    rt.document.body.appendChild(host);

    new rt.wx.SidebarCtrl(host);

    const headers = host.querySelectorAll(".wx-sidebar-header");
    assert.equal(headers.length, 2);

    const badge = headers[0].querySelector(".wx-sidebar-header-badge");
    assert.ok(badge, "the header carries the badge");
    assert.equal(badge.textContent, "abstract");
    assert.ok(badge.classList.contains("text-bg-secondary"), "the badge color lands on the pill");
    assert.ok(headers[0].textContent.startsWith("Development"), "the text comes first");

    assert.equal(headers[1].querySelector(".wx-sidebar-header-badge"), null, "a header without badge stays plain");
});
