/**
 * Points the inline editor of a cell at the record of its row, so a finished edit is
 * written to the endpoint the row carries in "restApi" instead of only announcing itself
 * through the save event. Without this an editable column can be edited but never saves.
 *
 * The payload name is the column name, so the request body is { name: value }. The
 * SmartEditCtrl drops the field it reserves for the value when the editor already
 * contributes a control of that name, so an editor may carry the name as well.
 *
 * @param {HTMLElement} container - The cell container the SmartEditCtrl is mounted on.
 * @param {Object} row - The row data.
 * @param {string} name - The payload name of the column.
 */
webexpress.webui.TableTemplates.bindInlineEdit = (container, row, name) => {
    if (!row) {
        return;
    }

    if (row.id !== null && typeof row.id !== "undefined") {
        container.dataset.objectId = row.id;
    }

    // without an endpoint the host owns the persistence and listens for the save event
    if (!row.restApi || !name) {
        return;
    }

    container.setAttribute("data-object-name", name);
    container.setAttribute("data-form-action", row.restApi);
    container.setAttribute("data-form-method", "PUT");
};

// Date renderer
webexpress.webui.TableTemplates.register("date", (val, table, row, cell, name, opts) => {
    // ensure opts is an object to prevent runtime errors
    opts = opts || {};

    const editable = opts.editable === true || opts.editable === "true";
    // an editable cell keeps its editor when empty, otherwise a date could never be entered
    if (!val && !editable) {
        return "";
    }
    const format = opts.format || "yyyy-MM-dd";
    const placeholder = opts.placeholder || null;
    const cssColor = opts.colorCss || null;
    const styleColor = opts.colorStyle || null;
    const container = document.createElement("div");

    if (editable) {
        const editor = document.createElement("div");
        const inputCtrl = new webexpress.webui.InputDateCtrl(editor);
        editor._wx_controller = inputCtrl;
        inputCtrl.format = format;
        inputCtrl._placeholderText = placeholder;
        inputCtrl.value = val;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        if (cssColor) {
            container.setAttribute("data-color-css", cssColor);
        }
        if (styleColor) {
            container.setAttribute("data-color-style", styleColor);
        }
        const ctrl = new webexpress.webui.DateCtrl(container);
        ctrl.format = format;
        ctrl.value = val;
    }

    return container;
});

// Calendar renderer
webexpress.webui.TableTemplates.register("calendar", (val, table, row, cell, name, opts) => {
    // ensure opts is an object
    opts = opts || {};

    const editable = opts.editable === true || opts.editable === "true";
    // an editable cell keeps its editor when empty, otherwise a date could never be entered
    if (!val && !editable) {
        return "";
    }
    const format = opts.format || "yyyy-MM-dd";
    const placeholder = opts.placeholder || null;
    const cssColor = opts.colorCss || null;
    const styleColor = opts.colorStyle || null;
    const container = document.createElement("div");

    if (editable) {
        const editor = document.createElement("div");
        const inputCtrl = new webexpress.webui.InputCalendarCtrl(editor);
        editor._wx_controller = inputCtrl;
        inputCtrl.format = format;
        inputCtrl._placeholderText = placeholder;
        inputCtrl.value = val;
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        container.appendChild(editor);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        if (cssColor) {
            container.setAttribute("data-color-css", cssColor);
        }
        if (styleColor) {
            container.setAttribute("data-color-style", styleColor);
        }
        const ctrl = new webexpress.webui.DateCtrl(container);
        ctrl.format = format;
        ctrl.value = val;
    }

    return container;
});

// Tag renderer
webexpress.webui.TableTemplates.register("tag", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    const editable = opts.editable === true || opts.editable === "true";
    // an editable cell keeps its editor when empty, otherwise removing the last tag
    // would leave no way to add one again
    if (!val && !editable) {
        return "";
    }
    const container = document.createElement("div");
    const cssColor = opts.colorCss || null;
    const styleColor = opts.colorStyle || null;
    const placeholder = opts.placeholder || null;

    if (editable) {
        const editor = document.createElement("div");
        editor.setAttribute("name", name);
        const inputCtrl = new webexpress.webui.InputTagCtrl(editor);
        editor._wx_controller = inputCtrl;
        inputCtrl._colorCss = cssColor;
        inputCtrl._colorStyle = styleColor;
        inputCtrl._placeholderText = placeholder;
        inputCtrl.value = val;
        container.id = `${row.id}_${name}`;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);

    } else {
        const ctrl = new webexpress.webui.TagCtrl(container);
        ctrl._colorCss = cssColor;
        ctrl._colorStyle = styleColor;
        ctrl.value = val;
    }

    return container;
});

// Chip renderer
webexpress.webui.TableTemplates.register("chip", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    // a string is one chip whatever it contains; several travel as an array, and a text
    // with chips behind it as { text, chips }; a chip is an id, or describes itself as
    // { text, image, icon, color }
    const described = val !== null && typeof val === "object" && !Array.isArray(val);
    const text = described ? val.text : null;
    const chips = [].concat((described ? val.chips : val) ?? [])
        .map((x) => typeof x === "object" && x !== null ? { ...x, text: String(x.text ?? "") } : String(x))
        .filter((x) => (x.text ?? x) !== "");

    if (chips.length === 0) {
        return text ?? "";
    }

    let items = opts.items || [];
    if (typeof items === "string") {
        try {
            items = JSON.parse(items);
        } catch (e) {
            items = [];
        }
    }

    const container = document.createElement("div");
    container.className = "wx-table-chips";

    if (text) {
        const label = document.createElement("span");
        label.textContent = text;
        container.appendChild(label);
    }

    const solid = opts.solid === true || opts.solid === "true";
    for (const entry of chips) {
        // a value the column does not know is shown as it is
        const item = typeof entry === "object" ? entry : items.find((x) => String(x.id) === entry) || {};
        const named = String(item.color || opts.color || "primary");
        const chip = document.createElement("span");
        if (/^#[0-9a-f]{3,8}$/i.test(named)) {
            // a color of the application colors the dot and the frame; the text keeps the color
            // of the page, since nobody checked the contrast
            chip.className = "wx-table-chip wx-table-chip-custom";
            chip.style.setProperty("--wx-chip-color", named);
        } else {
            const color = named.replace(/[^a-z0-9-]/gi, "");
            chip.className = solid
                ? `badge rounded-pill text-bg-${color}`
                : `wx-table-chip wx-table-chip-${color}`;
        }
        chip.textContent = typeof entry === "object" ? entry.text : item.label || entry;
        if (item.image || item.icon) {
            // the picture stands in place of the dot; the name beside it already says what it is
            const picture = document.createElement(item.image ? "img" : "i");
            if (item.image) {
                picture.className = "wx-table-chip-image";
                picture.src = item.image;
                picture.alt = "";
            } else {
                picture.className = webexpress.webui.IconSet.resolve(item.icon);
                picture.setAttribute("aria-hidden", "true");
            }
            chip.classList.add("wx-table-chip-pictured");
            chip.insertBefore(picture, chip.firstChild);
        }
        container.appendChild(chip);
    }

    return container;
});

// Selection renderer
webexpress.webui.TableTemplates.register("selection", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if ((val === null || val === undefined || val === "") && !opts.editable) {
        return "";
    }

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";
    const multiselection = opts.multiselection || null;
    let options = [];

    if (opts.children && opts.children.length > 0) {
        options = opts.children.map((child) => {
            return {
                id: child.getAttribute("id") || null,
                label: child.dataset.label || child.textContent.trim(),
                labelColor: child.dataset.labelColor || null,
                icon: child.dataset.icon || null,
                image: child.dataset.image || null,
                // keep original rich content if needed later
                content: child.innerHTML || "",
                disabled: child.hasAttribute("disabled")
            };
        });
    } else if (opts.options) {
        try {
            options = JSON.parse(opts.options);
        } catch (e) {
            // ignore parse error
        }
    }

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        const inputCtrl = new webexpress.webui.InputSelectionCtrl(editor);
        inputCtrl.options = options;
        inputCtrl.multiSelect = multiselection;
        inputCtrl.value = val;
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // read-only
        const ctrl = new webexpress.webui.SelectionCtrl(container);
        ctrl.options = options;
        ctrl.value = val;
    }

    return container;
});

// Dnf renderer
webexpress.webui.TableTemplates.register("dnf", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if ((val === null || val === undefined || val === "") && !opts.editable) {
        return "";
    }

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";
    const options = webexpress.webui.TableTemplates.dnfOptions(opts);

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        editor.setAttribute("name", name);
        if (opts.placeholder) {
            editor.setAttribute("placeholder", opts.placeholder);
        }
        if (opts.maxGroups) {
            editor.dataset.maxGroups = opts.maxGroups;
        }
        const inputCtrl = new webexpress.webui.InputDnfCtrl(editor);
        inputCtrl.options = options;
        inputCtrl.value = val;
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // a cell is narrower than the expression it may hold, so the read state
        // clips to one line unless the column asked for the full rendering
        container.dataset.compact = opts.compact === "false" ? "false" : "true";
        if (opts.placeholder) {
            container.dataset.placeholder = opts.placeholder;
        }
        const ctrl = new webexpress.webui.DnfCtrl(container);
        ctrl.options = options;
        ctrl.value = val;
    }

    return container;
});

/**
 * Reads the selectable terms of a DNF column, which arrive either as the
 * template's child elements (a server rendered table) or as embedded JSON (a
 * REST rendered table).
 *
 * @param {Object} opts - The renderer options of the column.
 * @returns {Array} The items.
 */
webexpress.webui.TableTemplates.dnfOptions = (opts) => {
    if (opts.children && opts.children.length > 0) {
        return opts.children.map((child) => {
            return {
                id: child.getAttribute("id") || null,
                label: child.dataset.label || child.textContent.trim(),
                color: child.dataset.color || child.dataset.labelColor || null,
                icon: child.dataset.icon || null,
                image: child.dataset.image || null,
                content: child.innerHTML || "",
                disabled: child.hasAttribute("disabled")
            };
        });
    }

    if (opts.options) {
        try {
            return JSON.parse(opts.options);
        } catch (e) {
            // a malformed option list costs the labels, not the expression: the
            // controls fall back to rendering the term ids themselves
            return [];
        }
    }

    return [];
};

// Combo renderer
webexpress.webui.TableTemplates.register("combo", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if ((val === null || val === undefined || val === "") && !opts.editable) {
        return "";
    }

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";
    let options = [];

    // parse generic children
    if (opts.children && opts.children.length > 0) {
        options = opts.children.map((child) => {
            return {
                value: child.value || child.id || child.text,
                text: child.text
            };
        });
    } else if (opts.options) {
        try {
            options = JSON.parse(opts.options);
        } catch (e) {
            // ignore parse error
        }
    }

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        const empty = options.find((opt) => String(opt.value ?? "") === "");
        if (empty && empty.text) {
            editor.setAttribute("placeholder", empty.text);
        }
        const inputCtrl = new webexpress.webui.InputSelectionCtrl(editor);
        inputCtrl.options = options.filter((opt) => opt !== empty).map((opt) => ({
            id: String(opt.value),
            label: String(opt.text ?? opt.label ?? opt.value),
            icon: opt.icon || null,
            image: opt.image || null
        }));
        // without an empty choice a cell always holds one of the values
        inputCtrl.stickySelection = !empty;
        inputCtrl.value = val === null || val === undefined || val === "" ? [] : [String(val)];
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // read-only
        const valStr = String(val ?? "");
        const match = options.find((o) => {
            return String(o.value) === valStr;
        });
        container.textContent = match ? (match.text || match.label) : valStr;
    }

    return container;
});

// Avatar renderer
// A column of people: the cell value is the person's id, the options name the people
// ({ value, text, image }). Read-only the cell is the person's avatar (AvatarCtrl: the picture
// or the initials in a circle, the name beside it); a cell may also name the person itself
// as { text, image }, so the column need not list everyone. Editable it offers the people in the
// selection input, each with the picture or the initials in a circle, and the read view of
// the inline edit shows the avatar too.
webexpress.webui.TableTemplates.register("avatar", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    const editable = opts.editable === true || opts.editable === "true";

    if ((val === null || val === undefined || val === "") && !editable) {
        return "";
    }

    let options = [];
    if (opts.options) {
        try {
            options = JSON.parse(opts.options);
        } catch (e) {
            // a malformed option list costs the names: the ids are shown instead
        }
    }

    const container = document.createElement("div");

    if (editable) {
        const html = webexpress.webui.Html;
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        const inputCtrl = new webexpress.webui.InputSelectionCtrl(editor);
        // the empty entry of a list of people is no person; clearing the chip unassigns
        inputCtrl.options = options
            .filter((opt) => opt.value !== null && opt.value !== undefined && String(opt.value) !== "")
            .map((opt) => ({
                id: String(opt.value),
                label: opt.text,
                image: opt.image || null,
                // a person without a picture is listed with the initials in the same circle
                content: opt.image
                    ? html.escape(opt.text)
                    : "<span class=\"wx-avatar-selection-initials\">" + html.escape(webexpress.webui.AvatarCtrl.initials(opt.text)) + "</span>" + html.escape(opt.text)
            }));
        inputCtrl.multiSelect = false;
        inputCtrl.value = val === null || val === undefined || val === "" ? [] : [String(val)];
        editor._wx_controller = inputCtrl;
        // the stylesheet draws the pictures of the list round; the read view of the smart edit
        // shows the chosen person as an avatar
        editor.classList.add("wx-avatar-selection");
        editor.dataset.avatar = "true";

        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        const valStr = String(typeof val === "object" ? val.text ?? "" : val);
        if (valStr === "") {
            return "";
        }
        const match = typeof val === "object" ? val : options.find((o) => String(o.value) === valStr);
        container.appendChild(webexpress.webui.AvatarCtrl.create({
            name: match ? (match.text || match.label || valStr) : valStr,
            image: match?.image || null
        }));
    }

    return container;
});

// Text renderer
// Registers a simple text renderer that shows a native input[type="text"] in edit mode
// and a plain text node in read-only mode.
webexpress.webui.TableTemplates.register("text", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";
    const cssColor = opts.colorCss || null;
    const styleColor = opts.colorStyle || null;
    const placeholder = opts.placeholder || null;

    if (editable) {
        // create native text input for editing
        const input = document.createElement("input");
        input.type = "text";
        input.className = "form-control";
        input.id = "wx_" + Math.random().toString(36).slice(2, 7);
        input.value = val !== null && typeof val !== "undefined" ? String(val) : "";

        // apply placeholder
        if (placeholder) {
            input.placeholder = placeholder;
        }

        // attach input to container
        container.appendChild(input);

        // set optional object id for smart edit/save integration
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);

        // initialize smarteditctrl so inline-edit lifecycle is available
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // create simple text view for read-only mode
        const span = document.createElement("span");
        // apply color (CSS class or inline style)
        if (cssColor) {
            span.classList.add(cssColor);
        }
        if (styleColor) {
            span.style = styleColor;
        }
        span.textContent = val !== null && typeof val !== "undefined" ? String(val) : "";
        container.appendChild(span);
    }

    return container;
});

// Numeric renderer
// Registers a simple numeric renderer that shows a native input[type="number"] in edit mode
// and a plain text node in read-only mode.
webexpress.webui.TableTemplates.register("numeric", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    // container for renderer output
    const container = document.createElement("div");

    // determine if field should be editable
    const editable = opts.editable === true || opts.editable === "true";
    const cssColor = opts.colorCss || null;
    const styleColor = opts.colorStyle || null;
    const placeholder = opts.placeholder || null;

    if (editable) {
        // create native number input for editing
        const input = document.createElement("input");
        input.type = "number";
        input.className = "form-control";
        input.id = "wx_" + Math.random().toString(36).slice(2, 7);

        // set value if provided
        if (val !== null && typeof val !== "undefined" && val !== "") {
            input.value = String(val);
        } else {
            input.value = "";
        }

        // apply placeholder
        if (placeholder) {
            input.placeholder = placeholder;
        }

        // set optional numeric attributes from options (if provided)
        if (typeof opts.min !== "undefined") {
            input.setAttribute("min", String(opts.min));
        }
        if (typeof opts.max !== "undefined") {
            input.setAttribute("max", String(opts.max));
        }
        if (typeof opts.step !== "undefined") {
            input.setAttribute("step", String(opts.step));
        }

        // append input to container
        container.appendChild(input);

        // set optional object id for smart edit/save integration
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);

        // initialize smarteditctrl so inline-edit lifecycle is available
        new webexpress.webui.SmartEditCtrl(container);

    } else {
        // create simple text view for read-only mode
        const span = document.createElement("span");
        // apply color (CSS class or inline style)
        if (cssColor) {
            span.classList.add(cssColor);
        }
        if (styleColor) {
            span.style = styleColor;
        }
        span.textContent = val !== null && typeof val !== "undefined" ? String(val) : "";
        container.appendChild(span);
    }

    return container;
});

// Move renderer
webexpress.webui.TableTemplates.register("move", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if ((val === null || val === undefined || val === "") && !opts.editable) {
        return "";
    }

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";
    let options = [];

    if (opts.children && opts.children.length > 0) {
        options = opts.children.map((child) => {
            return {
                id: child.getAttribute("id") || null,
                label: child.dataset.label || child.textContent.trim(),
                labelColor: child.dataset.labelColor || null,
                icon: child.dataset.icon || null,
                image: child.dataset.image || null,
                // keep original rich content if needed later
                content: child.innerHTML || "",
                disabled: child.hasAttribute("disabled")
            };
        });
    } else if (opts.options) {
        try {
            options = JSON.parse(opts.options);
        } catch (e) {
            // ignore parse error
        }
    }

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        const inputCtrl = new webexpress.webui.InputMoveCtrl(editor);
        inputCtrl.options = options;
        inputCtrl.value = val;
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // read-only
        const ctrl = new webexpress.webui.MoveCtrl(container);
        ctrl.options = options;
        ctrl.value = val;
    }

    return container;
});

// Rating renderer
webexpress.webui.TableTemplates.register("rating", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if ((val === null || val === undefined || val === "") && !opts.editable) {
        return "";
    }

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";
    const stars = opts.stars || 5;

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        const inputCtrl = new webexpress.webui.InputRatingCtrl(editor);
        inputCtrl.stars = stars;
        inputCtrl.value = val;
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // read-only
        const ctrl = new webexpress.webui.RatingCtrl(container);
        ctrl.stars = stars;
        ctrl.value = val;
    }

    return container;
});

// Barcode renderer
webexpress.webui.TableTemplates.register("barcode", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if ((val === null || val === undefined || val === "") && !opts.editable) {
        return "";
    }

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";
    const type = opts.barcodeType || opts.type || "code128";
    const level = opts.level || "M";
    const colors = [
        ["data-color-css", opts.colorCss],
        ["data-color-style", opts.colorStyle],
        ["data-bgcolor-css", opts.bgcolorCss],
        ["data-bgcolor-style", opts.bgcolorStyle]
    ].filter(([, value]) => value);

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        colors.forEach(([attribute, value]) => editor.setAttribute(attribute, value));
        const inputCtrl = new webexpress.webui.InputBarcodeCtrl(editor);
        inputCtrl.type = type;
        inputCtrl.level = level;
        inputCtrl.value = val;
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // read-only
        colors.forEach(([attribute, value]) => container.setAttribute(attribute, value));
        const ctrl = new webexpress.webui.BarcodeCtrl(container);
        ctrl.level = level;
        ctrl.type = type;
        ctrl.value = val;
    }

    return container;
});

// Traffic light renderer
webexpress.webui.TableTemplates.register("traffic-light", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if ((val === null || val === undefined || val === "") && !opts.editable) {
        return "";
    }

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";
    const orientation = opts.orientation || "vertical";
    const size = opts.size || "";

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        editor.dataset.orientation = orientation;
        if (size) {
            editor.classList.add("wx-traffic-light-" + size);
        }
        const inputCtrl = new webexpress.webui.InputTrafficLightCtrl(editor);
        inputCtrl.value = val;
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // read-only
        container.dataset.orientation = orientation;
        if (size) {
            container.classList.add("wx-traffic-light-" + size);
        }
        const ctrl = new webexpress.webui.TrafficLightCtrl(container);
        ctrl.value = val;
    }

    return container;
});

// Check renderer: a check mark for a true value, an empty cell for anything else. The
// value arrives as text ("True", "true", "1") or as a boolean, depending on the endpoint.
// opts.icon names another icon than the check mark, opts.label what the mark says.
webexpress.webui.TableTemplates.register("check", (val, table, row, cell, name, opts) => {
    const text = String(val ?? "").trim().toLowerCase();

    if (text !== "true" && text !== "1") {
        return "";
    }

    const container = document.createElement("span");
    container.className = "wx-table-check";
    container.setAttribute("role", "img");
    container.setAttribute("aria-label", opts?.label || (typeof table?._i18n === "function"
        ? table._i18n("webexpress.webui:check.true", "Yes")
        : "Yes"));
    if (opts?.label) {
        container.title = opts.label;
    }

    const icon = webexpress.webui.Icon.create(webexpress.webui.IconSet.resolve(opts?.icon || "check"));
    if (icon) {
        icon.setAttribute("aria-hidden", "true");
        container.appendChild(icon);
    }

    return container;
});

// Editor renderer
webexpress.webui.TableTemplates.register("editor", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if ((val === null || val === undefined || val === "") && !opts.editable) {
        return "";
    }

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        const inputCtrl = new webexpress.webui.EditorCtrl(editor);
        inputCtrl.value = val;
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // the stored value is the editor's working surface, so the cell shows the
        // reading view of it instead of the add-on frames and guard paragraphs
        const ctrl = new webexpress.webui.ContentCtrl(container);
        ctrl.value = val;
    }

    return container;
});

// Color renderer
webexpress.webui.TableTemplates.register("color", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if ((val === null || val === undefined || val === "") && !opts.editable) {
        return "";
    }

    const container = document.createElement("div");
    const editable = opts.editable === true || opts.editable === "true";

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);

        // set name for form submission if available
        if (name) {
            editor.setAttribute("name", name);
        }

        const inputCtrl = new webexpress.webui.InputColorCtrl(editor);
        inputCtrl.value = val;

        editor._wx_controller = inputCtrl;
        container.appendChild(editor);

        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        // read-only view
        if (opts.tooltip) {
            container.dataset.tooltip = opts.tooltip;
        }

        const ctrl = new webexpress.webui.ColorCtrl(container);
        ctrl.value = val;
    }

    return container;
});

// Country renderer - the flag and name of each code read-only, a country picker in edit mode
webexpress.webui.TableTemplates.register("country", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    const editable = opts.editable === true || opts.editable === "true";
    if ((val === null || val === undefined || val === "") && !editable) {
        return "";
    }

    // a server template nests the countries named in the request language; a rest descriptor
    // embeds them as json, where an entry without a label is named by the browser
    let options = [];
    if (opts.children && opts.children.length > 0) {
        options = opts.children.map((child) => ({
            id: child.getAttribute("id"),
            label: child.dataset.label || child.getAttribute("data-label") || ""
        }));
    } else if (opts.options) {
        try {
            options = JSON.parse(opts.options);
        } catch (e) {
            // an unreadable list leaves the picker empty and the read view to the browser's names
        }
    }
    options = options
        .map((option) => ({ id: webexpress.webui.CountryCtrl.normalize(option.id), label: option.label || "" }))
        .filter((option) => option.id);

    const container = document.createElement("div");

    if (editable) {
        const locale = document.documentElement.getAttribute("lang") || navigator.language || "en";
        const names = new Intl.DisplayNames([locale], { type: "region" });
        const items = options
            .map((option) => {
                const label = option.label || names.of(option.id) || option.id;
                // the selection writes the content as markup, the name is plain text
                const content = label.replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;" }[c]));
                return { id: option.id, label: label, content: content, icon: "wx-flag wx-flag-" + option.id.toLowerCase() };
            })
            .sort((a, b) => a.label.localeCompare(b.label, locale));

        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        if (name) {
            editor.setAttribute("name", name);
        }
        if (opts.placeholder) {
            editor.setAttribute("placeholder", opts.placeholder);
        }
        const inputCtrl = new webexpress.webui.InputSelectionCtrl(editor);
        inputCtrl.options = items;
        inputCtrl.multiSelect = opts.multiselection === true || opts.multiselection === "true";
        inputCtrl.value = val;
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        const labels = new Map(options.map((option) => [option.id, option.label]));
        container.className = "wx-country-list";
        for (const code of String(val).split(";")) {
            const normalized = webexpress.webui.CountryCtrl.normalize(code);
            if (!normalized) {
                continue;
            }
            const host = document.createElement("div");
            host.setAttribute("data-value", normalized);
            if (opts.showName === false || opts.showName === "false") {
                host.setAttribute("data-show-name", "false");
            }
            host.textContent = labels.get(normalized) || "";
            container.appendChild(host);
            new webexpress.webui.CountryCtrl(host);
        }
    }

    return container;
});

// E-mail renderer - a link that writes to the address read-only, an e-mail field in edit mode
webexpress.webui.TableTemplates.register("email", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    const editable = opts.editable === true || opts.editable === "true";
    if ((val === null || val === undefined || val === "") && !editable) {
        return "";
    }

    const container = document.createElement("div");

    if (editable) {
        const input = document.createElement("input");
        input.type = "email";
        input.className = "form-control";
        input.id = "wx_" + Math.random().toString(36).slice(2, 7);
        input.setAttribute("autocomplete", "email");
        input.value = val !== null && val !== undefined ? String(val) : "";
        if (opts.placeholder) {
            input.placeholder = opts.placeholder;
        }
        container.appendChild(input);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        container.setAttribute("data-value", String(val));
        new webexpress.webui.EmailCtrl(container);
    }

    return container;
});

// Phone renderer - the flag and a link that dials the number read-only, the phone field in edit mode
webexpress.webui.TableTemplates.register("phone", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    const editable = opts.editable === true || opts.editable === "true";
    if ((val === null || val === undefined || val === "") && !editable) {
        return "";
    }

    const container = document.createElement("div");

    if (editable) {
        const editor = document.createElement("div");
        editor.id = "wx_" + Math.random().toString(36).slice(2, 7);
        if (name) {
            editor.setAttribute("name", name);
        }
        if (opts.country) {
            editor.setAttribute("data-country", opts.country);
        }
        if (opts.placeholder) {
            editor.setAttribute("placeholder", opts.placeholder);
        }
        editor.setAttribute("data-value", val !== null && val !== undefined ? String(val) : "");
        const inputCtrl = new webexpress.webui.InputPhoneCtrl(editor);
        editor._wx_controller = inputCtrl;
        container.appendChild(editor);
        webexpress.webui.TableTemplates.bindInlineEdit(container, row, name);
        new webexpress.webui.SmartEditCtrl(container);
    } else {
        container.setAttribute("data-value", String(val));
        new webexpress.webui.PhoneCtrl(container);
    }

    return container;
});

// Markdown renderer - renders a markdown subset (headings, emphasis, code,
// links and lists) as rich text. The raw value is escaped before the markup
// is rewritten, so markdown data cannot inject HTML. Read-only.
webexpress.webui.TableTemplates.register("markdown", (val, table, row, cell, name, opts) => {
    if (val === null || val === undefined || val === "") {
        return "";
    }

    const escape = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;" }[c]));

    const inline = (s) => s
        .replace(/`([^`]+)`/g, "<code>$1</code>")
        .replace(/\*\*([^*]+)\*\*/g, "<strong>$1</strong>")
        .replace(/__([^_]+)__/g, "<strong>$1</strong>")
        .replace(/\*([^*]+)\*/g, "<em>$1</em>")
        .replace(/_([^_]+)_/g, "<em>$1</em>")
        .replace(/~~([^~]+)~~/g, "<del>$1</del>")
        // escaping keeps the address inside its attribute but says nothing about its scheme
        .replace(/\[([^\]]+)\]\(([^)\s]+)\)/g, (match, text, href) => webexpress.webui.EditorModel.url(href)
            ? "<a href=\"" + href + "\" target=\"_blank\" rel=\"noopener\">" + text + "</a>"
            : text);

    const out = [];
    // null while outside a list, otherwise the pending closing tag
    let listClose = null;
    let listOrdered = false;

    for (const line of escape(val).split(/\r?\n/)) {
        const item = line.match(/^\s*([-*+]|\d+\.)\s+(.*)$/);
        if (item) {
            const ordered = /\d/.test(item[1]);
            if (!listClose || listOrdered !== ordered) {
                if (listClose) {
                    out.push(listClose);
                }
                listOrdered = ordered;
                listClose = ordered ? "</ol>" : "</ul>";
                out.push(ordered ? "<ol>" : "<ul>");
            }
            out.push("<li>" + inline(item[2]) + "</li>");
            continue;
        }
        if (listClose) {
            out.push(listClose);
            listClose = null;
        }

        const heading = line.match(/^(#{1,6})\s+(.*)$/);
        if (heading) {
            // a cell is data, not a section of the page: the heading keeps its look through the
            // size class but stays out of the outline a reader walks
            const level = heading[1].length;
            out.push("<p class=\"h" + level + " wx-table-markdown-heading\">" + inline(heading[2]) + "</p>");
            continue;
        }
        if (line.trim() === "") {
            continue;
        }
        out.push("<p>" + inline(line) + "</p>");
    }
    if (listClose) {
        out.push(listClose);
    }

    const container = document.createElement("div");
    container.className = "wx-table-markdown";
    container.innerHTML = out.join("");

    return container;
});

// Html renderer - renders the cell value as HTML, reduced to what the sanitizer keeps: no
// script, no event handler, no foreign scheme. Data somebody entered belongs in the text or
// markdown template, which never interpret it as markup. Read-only.
webexpress.webui.TableTemplates.register("html", (val, table, row, cell, name, opts) => {
    if (val === null || val === undefined || val === "") {
        return "";
    }

    const container = document.createElement("div");
    container.className = "wx-table-html";
    container.innerHTML = webexpress.webui.Html.sanitize(String(val));

    return container;
});

/**
 * Writes a moment for the reader: in the language of the page, in the time zone of
 * opts.timeZone or else of the browser, the date by the pattern opts.format (yyyy, MM, dd and
 * their short and long forms) or else as the language writes it.
 *
 * @param {Date} moment - The moment.
 * @param {Object} opts - The options of the column: timeZone, format, show ("datetime", "date"
 * or "time") and seconds.
 * @returns {string} The text.
 */
webexpress.webui.TableTemplates.formatMoment = (moment, opts) => {
    const lang = document.documentElement?.getAttribute("lang") || navigator.language || undefined;
    const intl = (options) => {
        try {
            return new Intl.DateTimeFormat(lang, Object.assign({ timeZone: opts.timeZone || undefined }, options));
        } catch (e) {
            // a zone the browser does not know falls back to its own
            return new Intl.DateTimeFormat(undefined, options);
        }
    };

    const seconds = opts.seconds === true || opts.seconds === "true";
    const time = () => intl(Object.assign({ hour: "2-digit", minute: "2-digit" }, seconds ? { second: "2-digit" } : {})).format(moment);
    const date = () => {
        if (!opts.format) {
            return intl({ year: "numeric", month: "2-digit", day: "2-digit" }).format(moment);
        }

        const part = (options, type) => intl(options).formatToParts(moment).find((x) => x.type === type)?.value ?? "";
        const tokens = {
            yyyy: () => part({ year: "numeric" }, "year"),
            yy: () => part({ year: "2-digit" }, "year"),
            MMMM: () => part({ month: "long", day: "numeric" }, "month"),
            MMM: () => part({ month: "short", day: "numeric" }, "month"),
            MM: () => part({ month: "numeric" }, "month").padStart(2, "0"),
            M: () => part({ month: "numeric" }, "month"),
            dd: () => part({ day: "numeric" }, "day").padStart(2, "0"),
            d: () => part({ day: "numeric" }, "day")
        };

        return String(opts.format).replace(/yyyy|yy|MMMM|MMM|MM|M|dd|d/g, (token) => tokens[token]());
    };

    switch (opts.show) {
        case "date":
            return date();
        case "time":
            return time();
        default:
            return `${date()} ${time()}`;
    }
};

// Moment renderer
// The cell carries a moment as ISO 8601 with its offset ("2026-12-22T17:16:54Z"); the reader
// sees it in the own time zone. With opts.relative it reads "3 hours ago" and names the moment
// in the tooltip. A value that is no moment is shown as it is.
webexpress.webui.TableTemplates.register("datetime", (val, table, row, cell, name, opts) => {
    opts = opts || {};

    if (val === null || val === undefined || val === "") {
        return "";
    }

    const moment = new Date(val);
    if (Number.isNaN(moment.getTime())) {
        return String(val);
    }

    const absolute = webexpress.webui.TableTemplates.formatMoment(moment, opts);
    const container = document.createElement("time");
    container.className = "wx-table-datetime";
    container.setAttribute("datetime", moment.toISOString());
    container.textContent = absolute;

    if (opts.relative === true || opts.relative === "true") {
        const elapsed = (moment.getTime() - Date.now()) / 1000;
        const [unit, length] = [["year", 31536000], ["month", 2592000], ["week", 604800], ["day", 86400], ["hour", 3600], ["minute", 60]]
            .find(([, x]) => Math.abs(elapsed) >= x) || ["second", 1];
        const lang = document.documentElement?.getAttribute("lang") || navigator.language || undefined;

        container.textContent = new Intl.RelativeTimeFormat(lang, { numeric: "auto" }).format(Math.trunc(elapsed / length), unit);
        container.title = absolute;
    }

    return container;
});

// Code renderer
// A value written for a machine - a query, a key, an address - in the fixed-width font. It
// stays on one line; the tooltip shows what the cell cuts off.
webexpress.webui.TableTemplates.register("code", (val, table, row, cell, name, opts) => {
    if (val === null || val === undefined || val === "") {
        return "";
    }

    const container = document.createElement("code");
    container.className = "wx-table-code";
    container.textContent = String(val);
    container.title = String(val);

    return container;
});

// Link renderer
// The value is the address the link opens. Only http(s) and relative addresses become a link;
// an address that leaves the site opens in a new tab.
webexpress.webui.TableTemplates.register("link", (val, table, row, cell, name, opts) => {
    const address = String(val ?? "").trim();

    if (address === "") {
        return "";
    }

    const scheme = /^([a-z][a-z0-9+.-]*):/i.exec(address.replace(/[\u0000-\u0020]/g, ""));
    if (scheme && !/^https?$/i.test(scheme[1])) {
        return address;
    }

    const container = document.createElement("a");
    container.className = "wx-table-link";
    container.setAttribute("href", address);
    container.textContent = address;
    container.title = address;

    if (scheme || address.startsWith("//")) {
        container.setAttribute("target", "_blank");
        container.setAttribute("rel", "noopener noreferrer");
    }

    return container;
});
