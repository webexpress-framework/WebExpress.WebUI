/**
 * Headless tests for the block editor (wx-webui-input-blocks) and its tree model. The shared
 * contract (controls.contract.mjs) verifies that the control registers correctly and survives a
 * construct / teardown lifecycle; the tests below pin what a change does to the tree and what
 * the editor submits.
 *
 * Run with Node 18 or newer from the JsTest folder:
 *   node --test
 */

import { test } from "node:test";
import assert from "node:assert";
import { loadWebUi } from "./harness.mjs";
import { contract } from "./controls.contract.mjs";

const sources = [
    "i18n/en.js",
    "webexpress.webui.dragdrop.js",
    "webexpress.webui.input.blocks.model.js",
    "webexpress.webui.input.blocks.js"
];

contract({
    file: "webexpress.webui.input.blocks.js",
    selector: "wx-webui-input-blocks",
    ctrl: "InputBlocksCtrl",
    deps: sources.slice(0, -1)
});

/**
 * The types of the examples: a step with a select and a required text, and a condition with a
 * repeatable "else if" and an optional "else".
 */
const types = [
    {
        key: "say",
        label: "Say",
        category: "Talk",
        summary: "{tone}: {text}",
        fields: [
            { name: "tone", label: "Tone", kind: "select", options: [{ value: "loud", text: "Loudly" }, { value: "soft", text: "Softly" }] },
            { name: "text", label: "Text", kind: "text", required: true }
        ],
        branches: []
    },
    {
        key: "if",
        label: "If",
        category: "Flow",
        summary: "{condition}",
        fields: [],
        branches: [
            { key: "if", label: "If", fields: [{ name: "condition", label: "Condition", kind: "condition" }] },
            { key: "elseif", label: "Else if", fields: [{ name: "condition", label: "Condition", kind: "condition" }], repeatable: true, optional: true },
            { key: "else", label: "Else", fields: [], optional: true }
        ]
    }
];

const operands = [{ value: "status", text: "Status" }, { value: "priority", text: "Priority" }];
const operators = [{ value: "eq", text: "is" }, { value: "empty", text: "is empty", unary: true }];

/**
 * Loads a runtime carrying the block editor.
 * @returns {object} The loaded runtime.
 */
function load() {
    return loadWebUi({ browser: true, extraFiles: sources });
}

/**
 * Builds a connected host with the types of the examples.
 * @param {object} rt - The loaded runtime.
 * @param {*} [value] - The tree the host carries.
 * @returns {object} The host element.
 */
function host(rt, value) {
    const element = rt.createElement("div");
    element.id = "flow";
    element.setAttribute("name", "flow");
    element.dataset.types = JSON.stringify(types);
    element.dataset.operands = JSON.stringify(operands);
    element.dataset.operators = JSON.stringify(operators);
    if (value !== undefined) {
        element.dataset.value = JSON.stringify(value);
    }
    rt.document.body.appendChild(element);
    return element;
}

/**
 * Returns the input the tree is submitted through.
 * @param {object} element - The host element.
 * @returns {object} The hidden input.
 */
function submitted(element) {
    return element.querySelectorAll("input").find((x) => x.type === "hidden");
}

/**
 * Returns the context the model renders sentences with.
 * @returns {object} The context.
 */
function context() {
    return {
        operands: new Map(operands.map((o) => [o.value, o])),
        operators: new Map(operators.map((o) => [o.value, o])),
        and: "and",
        or: "or",
        always: "always"
    };
}

test("a tree read and written again carries no ids of the page", () => {
    const rt = load();
    const tree = [{ type: "say", fields: { text: "hi" }, branches: [] }];
    const read = rt.wx.BlocksModel.parse(JSON.stringify(tree));

    assert.ok(read[0]._id, "the editor names every block");
    assert.deepEqual(JSON.parse(JSON.stringify(rt.wx.BlocksModel.toJson(read))), tree);
});

test("what is no tree is read as an empty one", () => {
    const rt = load();

    assert.deepEqual(rt.wx.BlocksModel.parse("not json"), []);
    assert.deepEqual(rt.wx.BlocksModel.parse(null), []);
    assert.deepEqual(rt.wx.BlocksModel.parse([1, { nope: true }]).length, 0);
});

test("a new container holds the branches it cannot do without, and none of the optional ones", () => {
    const rt = load();
    const block = rt.wx.BlocksModel.create(types[1]);

    assert.deepEqual(block.branches.map((b) => b.key), ["if"]);
    assert.equal(block.branches[0].fields.condition.mode, "rules");
});

test("an added branch takes the place its declaration gives it, whatever was added first", () => {
    const rt = load();
    const block = rt.wx.BlocksModel.create(types[1]);

    rt.wx.BlocksModel.addBranch(types[1], block, "else");
    rt.wx.BlocksModel.addBranch(types[1], block, "elseif");
    rt.wx.BlocksModel.addBranch(types[1], block, "elseif");

    assert.deepEqual(block.branches.map((b) => b.key), ["if", "elseif", "elseif", "else"]);
    assert.equal(rt.wx.BlocksModel.addBranch(types[1], block, "else"), null, "an optional branch exists once");
    assert.equal(rt.wx.BlocksModel.removable(types[1], block, block.branches[0]), false, "the first branch stays");
    assert.equal(rt.wx.BlocksModel.removable(types[1], block, block.branches[3]), true);
});

test("a block cannot be moved into its own branches", () => {
    const rt = load();
    const tree = rt.wx.BlocksModel.parse([{ type: "if", branches: [{ key: "if", blocks: [{ type: "say" }] }] }]);
    const container = tree[0];

    assert.equal(rt.wx.BlocksModel.move(tree, container._id, container.branches[0].blocks, 0), false);
    assert.equal(tree.length, 1);
});

test("a move counts the place as it was before the block left", () => {
    const rt = load();
    const tree = rt.wx.BlocksModel.parse([{ type: "say", fields: { text: "a" } }, { type: "say", fields: { text: "b" } }, { type: "say", fields: { text: "c" } }]);

    assert.ok(rt.wx.BlocksModel.move(tree, tree[0]._id, tree, 2));
    assert.deepEqual(tree.map((b) => b.fields.text), ["b", "a", "c"]);
    assert.ok(rt.wx.BlocksModel.shift(tree, tree[2]._id, -1));
    assert.deepEqual(tree.map((b) => b.fields.text), ["b", "c", "a"]);
});

test("a block moves between lanes", () => {
    const rt = load();
    const tree = rt.wx.BlocksModel.parse([{ type: "say", fields: { text: "a" } }, { type: "if", branches: [{ key: "if", blocks: [] }] }]);

    assert.ok(rt.wx.BlocksModel.move(tree, tree[0]._id, tree[1].branches[0].blocks, 0));
    assert.equal(tree.length, 1);
    assert.equal(tree[0].branches[0].blocks[0].fields.text, "a");
});

test("a summary reads the block as a sentence and shows what is still open", () => {
    const rt = load();
    const say = rt.wx.BlocksModel.parse([{ type: "say", fields: { tone: "loud", text: "" } }])[0];

    assert.equal(rt.wx.BlocksModel.summary(types[0], say, context()), "Loudly: …");
    assert.deepEqual(rt.wx.BlocksModel.missing(types[0], say), ["Text"]);
});

test("a condition reads as its rules, and an empty one as always", () => {
    const rt = load();
    const ctx = context();

    assert.equal(rt.wx.BlocksModel.conditionText({ match: "all", rules: [{ left: "status", op: "eq", right: "Done" }, { left: "priority", op: "empty" }] }, ctx),
        "Status is Done and Priority is empty");
    assert.equal(rt.wx.BlocksModel.conditionText({ match: "any", rules: [] }, ctx), "always");
    assert.equal(rt.wx.BlocksModel.conditionText({ mode: "expression", expression: "x > 1" }, ctx), "x > 1");
});

test("an empty editor shows its hint and submits nothing", () => {
    const rt = load();
    const element = host(rt);
    const ctrl = new rt.wx.InputBlocksCtrl(element);

    assert.equal(ctrl.blockCount, 0);
    assert.ok(element.querySelector(".wx-blocks-empty"));
    assert.equal(submitted(element).value, "");
});

test("an added block is opened and submitted as JSON through the one named input", () => {
    const rt = load();
    const element = host(rt);
    const ctrl = new rt.wx.InputBlocksCtrl(element);

    ctrl.add("say");

    const hidden = submitted(element);
    assert.equal(hidden.name, "flow");
    assert.deepEqual(JSON.parse(hidden.value).map((b) => b.type), ["say"]);
    assert.ok(element.querySelector(".wx-blocks-open"), "a new block opens to its fields");
    assert.ok(element.querySelector(".wx-blocks-incomplete"), "its required text is marked");
    const named = element.querySelectorAll("input").filter((x) => x.name);
    assert.equal(named.length, 1, "only the hidden input is named");
});

test("a typed value reaches the submitted tree and the summary without redrawing", () => {
    const rt = load();
    const element = host(rt);
    const ctrl = new rt.wx.InputBlocksCtrl(element);
    ctrl.add("say");

    const text = element.querySelectorAll("input").find((x) => x.type === "text" && !x.closest(".wx-selection"));
    text.value = "Hello";
    text.dispatchEvent({ type: "input", target: text });

    assert.equal(JSON.parse(submitted(element).value)[0].fields.text, "Hello");
    assert.ok(element.querySelector(".wx-blocks-summary").textContent.endsWith("Hello"));
    assert.equal(element.querySelector(".wx-blocks-incomplete"), null, "the mark goes with the missing value");
    assert.equal(element.querySelectorAll("input").find((x) => x.type === "text" && !x.closest(".wx-selection")), text, "the input kept its place");
});

test("a loaded tree is drawn with its nested blocks", () => {
    const rt = load();
    const ctrl = new rt.wx.InputBlocksCtrl(host(rt));

    ctrl.value = [{ type: "if", branches: [{ key: "if", blocks: [{ type: "say", fields: { text: "a" } }] }, { key: "else", blocks: [] }] }];

    assert.equal(ctrl.blockCount, 2);
    assert.equal(ctrl._element.querySelectorAll(".wx-blocks-branch").length, 2);
});

test("a drop into a lane moves the block there", () => {
    const rt = load();
    const element = host(rt, [{ type: "say", fields: { text: "a" } }, { type: "if", branches: [{ key: "if", blocks: [] }] }]);
    const ctrl = new rt.wx.InputBlocksCtrl(element);
    const [say, container] = ctrl._tree;

    element.dispatchEvent({
        type: rt.wx.Event.DROP_EVENT,
        detail: { sources: [{ id: say._id }], target: { id: `lane:${container._id}:0`, position: "into" } }
    });

    assert.deepEqual(ctrl.value.map((b) => b.type), ["if"]);
    assert.equal(ctrl.value[0].branches[0].blocks[0].type, "say");
});

test("the remove button takes the block out", () => {
    const rt = load();
    const element = host(rt, [{ type: "say", fields: { text: "a" } }]);
    const ctrl = new rt.wx.InputBlocksCtrl(element);

    element.querySelector(".wx-blocks-remove").dispatchEvent({ type: "click" });

    assert.equal(ctrl.blockCount, 0);
    assert.equal(submitted(element).value, "");
});

test("the palette lists the types by category and adds the one picked", () => {
    const rt = load();
    const element = host(rt);
    const ctrl = new rt.wx.InputBlocksCtrl(element);

    element.querySelector(".wx-blocks-add-button").dispatchEvent({ type: "click" });
    const categories = element.querySelectorAll(".wx-blocks-palette-category").map((x) => x.textContent);
    assert.deepEqual(categories, ["Talk", "Flow"]);

    element.querySelector("[data-wx-type=\"if\"]").dispatchEvent({ type: "click" });
    assert.deepEqual(ctrl.value.map((b) => b.type), ["if"]);
    assert.equal(element.querySelector(".wx-blocks-palette"), null, "the palette closes");
});

test("opening a block draws its condition without writing one into the value", () => {
    const rt = load();
    const element = host(rt);
    const ctrl = new rt.wx.InputBlocksCtrl(element);
    ctrl.value = [{ type: "if", branches: [{ key: "if", blocks: [] }] }];
    const before = JSON.stringify(ctrl.value);

    const toggle = element.querySelector(".wx-blocks-title");
    toggle.dispatchEvent({ type: "click", target: toggle, preventDefault() { } });

    assert.ok(element.querySelector(".wx-blocks-condition"), "the open block shows its condition");
    assert.equal(JSON.stringify(ctrl.value), before, "drawing changed nothing");
    assert.equal(submitted(element).value, JSON.stringify(ctrl.value), "control and form agree");

    const match = element.querySelector(".wx-blocks-condition-match");
    match.value = "any";
    match.dispatchEvent({ type: "change", target: match });

    assert.equal(ctrl.value[0].branches[0].fields.condition.match, "any", "a change stores the condition");
    assert.equal(submitted(element).value, JSON.stringify(ctrl.value));
});

test("a number field takes any number, decimals included", () => {
    const rt = load();
    const element = rt.createElement("div");
    element.id = "numbers";
    element.setAttribute("name", "numbers");
    element.dataset.types = JSON.stringify([{ key: "wait", label: "Wait", category: "Flow", summary: "{hours}", fields: [{ name: "hours", label: "Hours", kind: "number" }], branches: [] }]);
    rt.document.body.appendChild(element);
    const ctrl = new rt.wx.InputBlocksCtrl(element);

    ctrl.add("wait");

    const input = element.querySelectorAll("input").find((x) => x.type === "number");
    assert.ok(input, "the field is a number input");
    assert.equal(input.step, "any", "no step of one refuses 2.5");
});

test("a lane takes the types it names only", () => {
    const rt = load();
    const element = host(rt, [
        { type: "say", fields: { text: "Hello" } },
        { type: "if", branches: [{ key: "if", blocks: [{ type: "say", fields: { text: "Inner" } }] }] }
    ]);
    const limited = structuredClone(types);
    limited[1].branches[0].accepts = ["say"];
    element.dataset.types = JSON.stringify(limited);
    element.dataset.accepts = JSON.stringify(["if"]);
    const ctrl = new rt.wx.InputBlocksCtrl(element);
    const lane = ctrl._tree[1].branches[0].blocks;
    const keys = (list) => ctrl._paletteGroups("", list).flatMap(([, x]) => x.map((type) => type.key));

    assert.deepEqual(keys(ctrl._tree), ["if"], "the palette of the top lane");
    assert.deepEqual(keys(lane), ["say"], "the palette of the branch");
    assert.equal(ctrl.add("say"), null, "no step is added at the top");
    assert.equal(ctrl.add("if", lane), null, "no condition is added to the branch");

    ctrl._drop({ sources: [{ id: lane[0]._id }], target: { id: "lane:root" } });
    assert.equal(ctrl._tree.length, 2, "a step is not dropped at the top");
    ctrl._drop({ sources: [{ id: ctrl._tree[0]._id }], target: { id: ctrl._tree[1]._id, position: "below" } });
    assert.equal(ctrl._tree[1].type, "say", "a block already there still moves within its lane");
    ctrl._drop({ sources: [{ id: ctrl._tree[1]._id }], target: { id: `lane:${ctrl._tree[0]._id}:0` } });
    assert.equal(ctrl._tree.length, 1);
    assert.equal(ctrl._tree[0].branches[0].blocks.length, 2, "and into the branch that takes it");
});
