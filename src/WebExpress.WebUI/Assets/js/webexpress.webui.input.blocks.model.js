/**
 * The tree behind the block editor (wx-webui-input-blocks), kept apart from the DOM so that what
 * a change does to the tree can be tested and reused without drawing anything.
 *
 * A tree is a list of blocks: { type, fields: { name: value }, branches: [{ key, fields,
 * blocks }] }. While the editor works on it, every block carries an id of the page (_id) that
 * names it for a move, a drop or an open state; toJson leaves it out, so the submitted tree is
 * the consumer's notation only.
 *
 * The types are the definitions the server declared: { key, label, fields, branches }, a branch
 * { key, label, fields, repeatable, optional, accepts }. The model keeps the branches of a block in the
 * order they are declared, so a repeatable branch ("else if") stays before the ones declared
 * after it ("else") whatever the user added last.
 */
webexpress.webui.BlocksModel = class {
    /**
     * The counter behind the ids of blocks on this page.
     */
    static _next = 0;

    /**
     * Reads a tree from what a form or a server holds: the JSON text, a parsed list, or nothing.
     * A block that is no object is dropped; its missing parts are filled, so the editor never
     * meets a half block.
     * @param {string|Array|null} value - The tree.
     * @returns {Array<object>} The tree, each block with an id.
     */
    static parse(value) {
        let list = value;

        if (typeof value === "string") {
            if (value.trim() === "") {
                return [];
            }
            try {
                list = JSON.parse(value);
            } catch (error) {
                return [];
            }
        }

        return Array.isArray(list) ? list.map((x) => webexpress.webui.BlocksModel._read(x)).filter((x) => x) : [];
    }

    /**
     * Reads one block and its branches.
     * @param {*} raw - The block as stored.
     * @returns {object|null} The block, or null for something that is no block.
     */
    static _read(raw) {
        if (!raw || typeof raw !== "object" || typeof raw.type !== "string") {
            return null;
        }

        return {
            _id: webexpress.webui.BlocksModel.nextId(),
            type: raw.type,
            fields: raw.fields && typeof raw.fields === "object" ? { ...raw.fields } : {},
            branches: Array.isArray(raw.branches)
                ? raw.branches.filter((b) => b && typeof b === "object").map((b) => ({
                    key: String(b.key ?? ""),
                    fields: b.fields && typeof b.fields === "object" ? { ...b.fields } : {},
                    blocks: webexpress.webui.BlocksModel.parse(Array.isArray(b.blocks) ? b.blocks : [])
                }))
                : []
        };
    }

    /**
     * Returns a new id for a block of this page.
     * @returns {string} The id.
     */
    static nextId() {
        webexpress.webui.BlocksModel._next++;
        return `b${webexpress.webui.BlocksModel._next}`;
    }

    /**
     * Writes the tree as the consumer reads it: without the ids of the page.
     * @param {Array<object>} tree - The tree.
     * @returns {Array<object>} The tree to submit.
     */
    static toJson(tree) {
        return (tree || []).map((block) => ({
            type: block.type,
            fields: webexpress.webui.BlocksModel._copy(block.fields),
            branches: (block.branches || []).map((branch) => ({
                key: branch.key,
                fields: webexpress.webui.BlocksModel._copy(branch.fields),
                blocks: webexpress.webui.BlocksModel.toJson(branch.blocks)
            }))
        }));
    }

    /**
     * Copies the values of fields deeply; a condition is an object the editor changes in place.
     * @param {object} fields - The fields.
     * @returns {object} The copy.
     */
    static _copy(fields) {
        return JSON.parse(JSON.stringify(fields || {}));
    }

    /**
     * Returns the value a field starts with.
     * @param {object} field - The field definition.
     * @returns {*} The value.
     */
    static defaultValue(field) {
        switch (field.kind) {
            case "switch":
                return String(field.default).toLowerCase() === "true";
            case "condition":
                return webexpress.webui.BlocksModel.condition(null);
            default:
                return field.default ?? "";
        }
    }

    /**
     * Reads the value of a condition field, filling what is missing: a condition without rules
     * and without an expression always holds.
     * @param {*} value - The stored value.
     * @returns {object} { mode, match, rules, expression }.
     */
    static condition(value) {
        const v = value && typeof value === "object" ? value : {};

        return {
            mode: v.mode === "expression" ? "expression" : "rules",
            match: v.match === "any" ? "any" : "all",
            rules: Array.isArray(v.rules)
                ? v.rules.filter((r) => r && typeof r === "object").map((r) => ({
                    left: String(r.left ?? ""),
                    op: String(r.op ?? ""),
                    right: String(r.right ?? "")
                }))
                : [],
            expression: typeof v.expression === "string" ? v.expression : ""
        };
    }

    /**
     * Creates a block of a type: its fields with their defaults, and one of every branch that is
     * neither optional nor repeatable - or repeatable but required, which needs one to exist.
     * @param {object} type - The type definition.
     * @returns {object} The block.
     */
    static create(type) {
        const fields = {};
        (type.fields || []).forEach((f) => {
            fields[f.name] = webexpress.webui.BlocksModel.defaultValue(f);
        });

        return {
            _id: webexpress.webui.BlocksModel.nextId(),
            type: type.key,
            fields: fields,
            branches: (type.branches || [])
                .filter((b) => !b.optional)
                .map((b) => webexpress.webui.BlocksModel.createBranch(b))
        };
    }

    /**
     * Creates an empty branch with the defaults of its fields.
     * @param {object} definition - The branch definition.
     * @returns {object} The branch.
     */
    static createBranch(definition) {
        const fields = {};
        (definition.fields || []).forEach((f) => {
            fields[f.name] = webexpress.webui.BlocksModel.defaultValue(f);
        });

        return { key: definition.key, fields: fields, blocks: [] };
    }

    /**
     * Copies a block with all it holds; the copy and every block inside it get new ids.
     * @param {object} block - The block.
     * @returns {object} The copy.
     */
    static duplicate(block) {
        return webexpress.webui.BlocksModel.parse(webexpress.webui.BlocksModel.toJson([block]))[0];
    }

    /**
     * Finds a block in a tree.
     * @param {Array<object>} tree - The tree.
     * @param {string} id - The id of the block.
     * @returns {object|null} { block, list, index, parent, branch }, or null.
     */
    static locate(tree, id, parent = null, branch = null) {
        for (let i = 0; i < tree.length; i++) {
            const block = tree[i];
            if (block._id === id) {
                return { block: block, list: tree, index: i, parent: parent, branch: branch };
            }
            for (const b of block.branches || []) {
                const found = webexpress.webui.BlocksModel.locate(b.blocks, id, block, b);
                if (found) {
                    return found;
                }
            }
        }

        return null;
    }

    /**
     * Finds the branch a list belongs to.
     * @param {Array<object>} tree - The tree.
     * @param {Array<object>} list - The list.
     * @returns {object|null} { block, branch }, or null for the top list.
     */
    static owner(tree, list) {
        for (const block of tree) {
            for (const branch of block.branches || []) {
                const found = branch.blocks === list
                    ? { block: block, branch: branch }
                    : webexpress.webui.BlocksModel.owner(branch.blocks, list);
                if (found) {
                    return found;
                }
            }
        }

        return null;
    }

    /**
     * Tells whether a list lies inside a block - one of its branches or any branch below them.
     * A block cannot be moved into itself.
     * @param {object} block - The block.
     * @param {Array<object>} list - The list.
     * @returns {boolean} True when the list is the block's own.
     */
    static contains(block, list) {
        return (block.branches || []).some((b) => b.blocks === list
            || b.blocks.some((inner) => webexpress.webui.BlocksModel.contains(inner, list)));
    }

    /**
     * Removes a block from its list.
     * @param {Array<object>} tree - The tree.
     * @param {string} id - The id of the block.
     * @returns {object|null} The removed block, or null.
     */
    static remove(tree, id) {
        const found = webexpress.webui.BlocksModel.locate(tree, id);
        if (!found) {
            return null;
        }

        found.list.splice(found.index, 1);
        return found.block;
    }

    /**
     * Moves a block to a place in a list, which may be the list it stands in. A place inside the
     * block itself is refused, as nothing would be left to hold it.
     * @param {Array<object>} tree - The tree.
     * @param {string} id - The id of the block.
     * @param {Array<object>} list - The list it moves to.
     * @param {number} index - The place in that list, counted before the block left.
     * @returns {boolean} True when the block moved.
     */
    static move(tree, id, list, index) {
        const found = webexpress.webui.BlocksModel.locate(tree, id);
        if (!found || webexpress.webui.BlocksModel.contains(found.block, list)) {
            return false;
        }

        let at = Math.max(0, Math.min(index, list.length));

        // the place was counted with the block still in its list; taking it out shifts the
        // places behind it by one
        if (found.list === list && found.index < at) {
            at--;
        }
        if (found.list === list && found.index === at) {
            return false;
        }

        found.list.splice(found.index, 1);
        list.splice(at, 0, found.block);
        return true;
    }

    /**
     * Moves a block one place up or down within its list.
     * @param {Array<object>} tree - The tree.
     * @param {string} id - The id of the block.
     * @param {number} step - -1 for up, 1 for down.
     * @returns {boolean} True when the block moved.
     */
    static shift(tree, id, step) {
        const found = webexpress.webui.BlocksModel.locate(tree, id);
        if (!found) {
            return false;
        }

        const target = found.index + step;
        if (target < 0 || target >= found.list.length) {
            return false;
        }

        found.list.splice(found.index, 1);
        found.list.splice(target, 0, found.block);
        return true;
    }

    /**
     * Returns the branches a user may still add to a block: a repeatable one always, an optional
     * one while it is absent.
     * @param {object} type - The type of the block.
     * @param {object} block - The block.
     * @returns {Array<object>} The branch definitions.
     */
    static addable(type, block) {
        return (type.branches || []).filter((d) => d.repeatable
            || (d.optional && !block.branches.some((b) => b.key === d.key)));
    }

    /**
     * Tells whether a branch of a block may be removed: an optional one, or one of several of a
     * repeatable kind that must exist once.
     * @param {object} type - The type of the block.
     * @param {object} block - The block.
     * @param {object} branch - The branch.
     * @returns {boolean} True when the branch may go.
     */
    static removable(type, block, branch) {
        const definition = (type.branches || []).find((d) => d.key === branch.key);
        if (!definition) {
            return true;
        }
        if (definition.optional) {
            return true;
        }

        return !!definition.repeatable && block.branches.filter((b) => b.key === branch.key).length > 1;
    }

    /**
     * Adds a branch to a block at the place its declaration gives it: behind the branches
     * declared before or alongside it, in front of the ones declared after it.
     * @param {object} type - The type of the block.
     * @param {object} block - The block.
     * @param {string} key - The key of the branch.
     * @returns {object|null} The new branch, or null when the type does not allow it.
     */
    static addBranch(type, block, key) {
        const definitions = type.branches || [];
        const definition = webexpress.webui.BlocksModel.addable(type, block).find((d) => d.key === key);
        if (!definition) {
            return null;
        }

        const rank = (k) => {
            const i = definitions.findIndex((d) => d.key === k);
            return i < 0 ? definitions.length : i;
        };
        const own = rank(key);
        let at = block.branches.length;
        for (let i = 0; i < block.branches.length; i++) {
            if (rank(block.branches[i].key) > own) {
                at = i;
                break;
            }
        }

        const branch = webexpress.webui.BlocksModel.createBranch(definition);
        block.branches.splice(at, 0, branch);
        return branch;
    }

    /**
     * Tells whether the value of a field is empty: nothing written, or a condition without rules
     * and without an expression.
     * @param {object} field - The field definition.
     * @param {*} value - The value.
     * @returns {boolean} True when empty.
     */
    static isEmpty(field, value) {
        if (field.kind === "switch") {
            return false;
        }
        if (field.kind === "condition") {
            const c = webexpress.webui.BlocksModel.condition(value);
            return c.mode === "expression"
                ? c.expression.trim() === ""
                : c.rules.filter((r) => r.left !== "").length === 0;
        }

        return value === null || value === undefined || String(value).trim() === "";
    }

    /**
     * Returns the labels of the required fields of a block and its branches that are empty, so
     * an incomplete block can be marked before the form is submitted.
     * @param {object} type - The type of the block.
     * @param {object} block - The block.
     * @returns {Array<string>} The labels, or names where a field has no label.
     */
    static missing(type, block) {
        const labels = [];
        (type.fields || []).filter((f) => f.required).forEach((f) => {
            if (webexpress.webui.BlocksModel.isEmpty(f, block.fields[f.name])) {
                labels.push(f.label || f.name);
            }
        });
        (block.branches || []).forEach((b) => {
            const definition = (type.branches || []).find((d) => d.key === b.key);
            (definition?.fields || []).filter((f) => f.required).forEach((f) => {
                if (webexpress.webui.BlocksModel.isEmpty(f, b.fields[f.name])) {
                    labels.push(f.label || f.name);
                }
            });
        });

        return labels;
    }

    /**
     * Renders a condition as a sentence: "Status = Done and Priority is empty".
     * @param {*} value - The condition.
     * @param {object} context - { operands: Map, operators: Map, and, or, always }.
     * @returns {string} The sentence.
     */
    static conditionText(value, context) {
        const c = webexpress.webui.BlocksModel.condition(value);
        if (c.mode === "expression") {
            return c.expression.trim() || context.always || "";
        }

        const rules = c.rules.filter((r) => r.left !== "");
        if (rules.length === 0) {
            return context.always || "";
        }

        const text = (map, key) => (map && map.has(key) ? map.get(key).text : key);
        const unary = (op) => !!(context.operators && context.operators.has(op) && context.operators.get(op).unary);
        const join = c.match === "any" ? (context.or || "or") : (context.and || "and");

        return rules.map((r) => {
            const left = text(context.operands, r.left);
            const op = text(context.operators, r.op);
            return unary(r.op) ? `${left} ${op}` : `${left} ${op} ${r.right}`.trim();
        }).join(` ${join} `);
    }

    /**
     * Renders the value of a field for a reader: the text of a chosen option, the sentence of a
     * condition, yes or no for a switch, the text otherwise.
     * @param {object} field - The field definition.
     * @param {*} value - The value.
     * @param {object} context - The words of conditions and switches.
     * @returns {string} The text.
     */
    static display(field, value, context) {
        switch (field.kind) {
            case "condition":
                return webexpress.webui.BlocksModel.conditionText(value, context);
            case "switch":
                return value === true ? (context.yes || "yes") : (context.no || "no");
            case "select": {
                const option = (field.options || []).find((o) => String(o.value) === String(value ?? ""));
                return option ? option.text : String(value ?? "");
            }
            default:
                return String(value ?? "").replace(/\s+/g, " ").trim();
        }
    }

    /**
     * Renders the summary of a block: the type's summary with its {field} placeholders filled.
     * A placeholder whose field is empty leaves "…", so the sentence shows what is still open.
     * @param {object} type - The type of the block.
     * @param {object} block - The block.
     * @param {object} context - The words of conditions and switches.
     * @returns {string} The summary, or an empty text when the type has none.
     */
    static summary(type, block, context) {
        if (!type || !type.summary) {
            return "";
        }

        const fields = new Map((type.fields || []).map((f) => [f.name, f]));
        const first = block.branches && block.branches[0];
        const definition = first ? (type.branches || []).find((d) => d.key === first.key) : null;
        (definition?.fields || []).forEach((f) => {
            if (!fields.has(f.name)) {
                fields.set(f.name, { ...f, _branch: true });
            }
        });

        return type.summary.replace(/\{([^{}]+)\}/g, (all, name) => {
            const field = fields.get(name);
            if (!field) {
                return all;
            }
            const value = field._branch ? first.fields[name] : block.fields[name];
            const text = webexpress.webui.BlocksModel.display(field, value, context);
            return text === "" ? "…" : text;
        });
    }

    /**
     * Counts the blocks of a tree, inner ones included.
     * @param {Array<object>} tree - The tree.
     * @returns {number} The number of blocks.
     */
    static count(tree) {
        return (tree || []).reduce((n, block) => n + 1
            + (block.branches || []).reduce((m, b) => m + webexpress.webui.BlocksModel.count(b.blocks), 0), 0);
    }
};
