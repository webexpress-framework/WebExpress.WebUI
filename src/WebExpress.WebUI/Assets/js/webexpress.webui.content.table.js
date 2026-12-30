/**
 * Reads the cells of a table a person wrote, so their column can be ordered by what the texts
 * mean. The author types numbers and dates the way the language of the page writes them, and a
 * column of prices or of deadlines ordered letter by letter is worse than an unordered one.
 */
webexpress.webui.ContentTableValue = class {
    /** What may stand around a number without making it a text: a currency, a percent sign. */
    static UNIT = /^(?:[€$£¥%‰]|EUR|USD|CHF|GBP|JPY)$/i;

    /**
     * Returns the text a cell shows, with its white space folded.
     * @param {HTMLElement} cell - The table cell.
     * @returns {string} The text.
     */
    static text(cell) {
        return (cell?.textContent || "").replace(/[\s\u00a0\u202f]+/g, " ").trim();
    }

    /**
     * Builds the sort keys of a column. More than half of the filled cells decide whether the
     * column holds dates or numbers; the others, a dash or a remark, are ordered as texts behind
     * them, so that a single "open" does not turn a column of prices into a column of words.
     * @param {Array<string>} texts - The texts of the column.
     * @param {string} [language="en"] - The language of the page.
     * @returns {Array<object|null>} One key of `{ rank, value }` per text, null for an empty one.
     */
    static keys(texts, language = "en") {
        const filled = texts.filter(Boolean);
        const values = [this._dates(texts, language), this._numbers(texts, language)]
            .find(list => list.filter(value => value !== null).length * 2 > filled.length);

        return texts.map((text, i) => {
            if (!text) return null;
            const value = values ? values[i] : null;
            return value === null ? { rank: 1, value: text } : { rank: 0, value };
        });
    }

    /**
     * Compares two sort keys. Texts are compared like a person reads them: without regard to
     * case, and a number inside of them by its value.
     * @param {object} a - The one key.
     * @param {object} b - The other key.
     * @param {Intl.Collator} collator - The collation of the page.
     * @returns {number} The order.
     */
    static compare(a, b, collator) {
        if (a.rank !== b.rank) return a.rank - b.rank;
        return a.rank === 0 ? a.value - b.value : collator.compare(a.value, b.value);
    }

    /**
     * Reads a column as numbers. A single separator in front of three digits may group or part
     * decimals; the unambiguous cells of the column decide, and without one the language does.
     * @param {Array<string>} texts - The texts of the column.
     * @param {string} language - The language of the page.
     * @returns {Array<number|null>} The numbers, null for a text that is none.
     */
    static _numbers(texts, language) {
        const read = texts.map(text => {
            const parts = /^([+\-\u2212]?)\s*([^\d\s+\-\u2212.,]*)\s*([+\-\u2212]?)([\d.,'\u2019 ]*\d)\s*(\S*)$/.exec(text);
            if (!parts || parts[1] && parts[3]) return null;
            if ([parts[2], parts[5]].some(unit => unit && !this.UNIT.test(unit))) return null;
            const digits = parts[4].replace(/(\d)['\u2019 ](?=\d{3}(?:\D|$))/g, "$1");
            return /^[\d.,]+$/.test(digits) ? { digits, negative: /[\-\u2212]/.test(parts[1] + parts[3]) } : null;
        });
        const decided = read.map(entry => entry && this._decimal(entry.digits));
        const found = new Set(decided.filter(mark => mark === "." || mark === ","));
        const local = new Intl.NumberFormat(language).formatToParts(1.5).find(part => part.type === "decimal")?.value || ".";
        const usual = found.size === 1 ? [...found][0] : local;

        return read.map((entry, i) => {
            if (!entry) return null;
            const decimal = decided[i] === "?" ? usual : decided[i];
            const [whole, fraction, ...more] = decimal === "" ? [entry.digits] : entry.digits.split(decimal);
            const groups = whole.split(/[.,]/);
            // 1.2.3 is a version and 12,34,5 a list; neither is a number
            if (more.length || /[.,]/.test(fraction || "") || groups.slice(1).some(group => group.length !== 3)) return null;
            const value = Number(groups.join("") + "." + (fraction || "0"));
            return Number.isFinite(value) ? (entry.negative ? -value : value) : null;
        });
    }

    /**
     * Finds the separator in front of the decimals.
     * @param {string} digits - Digits with separators.
     * @returns {string} The separator, empty when there are no decimals and "?" when only the
     * language can tell.
     */
    static _decimal(digits) {
        const marks = digits.match(/[.,]/g) || [];
        if (!marks.length) return "";
        if (new Set(marks).size === 2) return marks.at(-1);
        if (marks.length > 1) return "";
        return /^[1-9]\d{0,2}[.,]\d{3}$/.test(digits) ? "?" : marks[0];
    }

    /**
     * Reads a column as dates, with or without a time of day. Whether 3/4 is in March or in
     * April is decided by the cells that can be read in one way only, else by the language and
     * its region: the same English text names two days in the US and in Great Britain.
     * @param {Array<string>} texts - The texts of the column.
     * @param {string} language - The language of the page, with its region.
     * @returns {Array<number|null>} The moments in milliseconds, null for a text that is no date.
     */
    static _dates(texts, language) {
        const slashes = texts.map(text => /^(\d{1,2})\/(\d{1,2})\/\d{2,4}\b/.exec(text)).filter(Boolean);
        const monthFirst = slashes.some(parts => Number(parts[2]) > 12)
            || !slashes.some(parts => Number(parts[1]) > 12) && this._isMonthFirst(language);
        const months = this._months(language);

        return texts.map(text => {
            const time = /[ T,]+(\d{1,2}):(\d{2})(?::(\d{2})(?:\.\d+)?)?\s*(am|pm|uhr|z)?$/i.exec(text);
            const day = (time ? text.slice(0, time.index) : text).trim();
            let year, month, date, parts;
            if ((parts = /^(\d{4})-(\d{1,2})(?:-(\d{1,2}))?$/.exec(day))) [year, month, date] = [parts[1], parts[2], parts[3] || 1];
            else if ((parts = /^(\d{1,2})\.\s?(\d{1,2})\.\s?(\d{4}|\d{2})$/.exec(day))) [date, month, year] = parts.slice(1);
            else if ((parts = /^(\d{1,2})\/(\d{1,2})\/(\d{4}|\d{2})$/.exec(day))) [month, date, year] = monthFirst ? parts.slice(1) : [parts[2], parts[1], parts[3]];
            else if ((parts = /^(\d{1,2})\.?\s+(\p{L}+)\.?,?\s+(\d{4})$/u.exec(day))) [date, month, year] = [parts[1], months.get(parts[2].toLowerCase()), parts[3]];
            else if ((parts = /^(\p{L}+)\.?\s+(\d{1,2}),?\s+(\d{4})$/u.exec(day))) [month, date, year] = [months.get(parts[1].toLowerCase()), parts[2], parts[3]];
            else return null;

            const full = String(year).length === 2 ? Number(year) + (Number(year) < 70 ? 2000 : 1900) : Number(year);
            const moment = new Date(Date.UTC(full, Number(month) - 1, Number(date)));
            // the 31st of a shorter month would silently become a day of the next one
            if (!month || moment.getUTCMonth() !== Number(month) - 1 || moment.getUTCDate() !== Number(date)) return null;
            if (!time) return moment.getTime();
            const half = (time[4] || "").toLowerCase();
            const hour = half === "am" || half === "pm" ? Number(time[1]) % 12 + (half === "pm" ? 12 : 0) : Number(time[1]);
            return moment.getTime() + ((hour * 60 + Number(time[2])) * 60 + Number(time[3] || 0)) * 1000;
        });
    }

    /**
     * Tells whether a date starts with the month. A language that starts with the year, like
     * Swedish, says nothing about 3/4/2024, which is then read day first like nearly everywhere.
     * @param {string} language - The language of the page, with its region.
     * @returns {boolean} True for month, day, year.
     */
    static _isMonthFirst(language) {
        return new Intl.DateTimeFormat(language, { year: "numeric", month: "numeric", day: "numeric" })
            .formatToParts(new Date(2024, 0, 15)).find(part => part.type !== "literal")?.type === "month";
    }

    /**
     * Returns the names of the months in the language of the page and in English, written out
     * and shortened.
     * @param {string} language - The language of the page.
     * @returns {Map<string, number>} The numbers of the months by their name in lower case.
     */
    static _months(language) {
        const months = new Map();
        for (const name of ["en", language]) {
            for (const width of ["long", "short"]) {
                const alone = new Intl.DateTimeFormat(name, { month: width, timeZone: "UTC" });
                const dated = new Intl.DateTimeFormat(name, { month: width, day: "numeric", timeZone: "UTC" });
                for (let month = 0; month < 12; month++) {
                    const day = new Date(Date.UTC(2024, month, 15));
                    const inside = dated.formatToParts(day).find(part => part.type === "month")?.value || "";
                    for (const text of [alone.format(day), inside]) months.set(text.replace(/\.$/, "").toLowerCase(), month + 1);
                }
            }
        }
        return months;
    }
};

/**
 * Lets the reader order and narrow a table of a document. The author allows either in the
 * editor; the reading view marks the table, and this control adds the search field above it and
 * the sort buttons in its header cells. It moves and hides the rows on the page only: the
 * document stays as it was written, and lifting the order brings the written one back.
 */
webexpress.webui.ContentTableCtrl = class extends webexpress.webui.Ctrl {
    _order = { column: -1, direction: null };

    /**
     * Creates a new instance of the class.
     * @param {HTMLTableElement} element - The table of the reading view.
     */
    constructor(element) {
        super(element);
        this._language = webexpress.webui.I18N.locale || webexpress.webui.I18N.language || "en";
        this._collator = new Intl.Collator(this._language, { numeric: true, sensitivity: "base" });

        const rows = Array.from(element.rows);
        const headed = rows.filter(row => row.parentElement.tagName === "THEAD");
        // an imported table may carry its headings as an ordinary first row
        this._header = headed.at(-1) || (rows.length && this._isHeading(rows[0]) ? rows[0] : null);
        this._rows = rows.filter(row => row !== this._header && !["THEAD", "TFOOT"].includes(row.parentElement.tagName));
        // the rows by the group they belong to, in the order they were written
        this._sections = [...new Set(this._rows.map(row => row.parentElement))]
            .map(parent => ({ parent, rows: this._rows.filter(row => row.parentElement === parent) }));

        if (element.getAttribute("data-sortable") === "true" && this._isSortable()) this._addSorting();
        if (element.getAttribute("data-filterable") === "true" && this._rows.length) this._addFilter();
    }

    /**
     * Tells whether a row consists of heading cells only.
     * @param {HTMLTableRowElement} row - The row.
     * @returns {boolean} True for a heading.
     */
    _isHeading(row) {
        const cells = Array.from(row.cells);
        return cells.length > 0 && cells.every(cell => cell.tagName === "TH");
    }

    /**
     * Tells whether the rows can change places. A cell reaching over several rows or columns, or
     * a heading between the rows, says something about its surroundings that is wrong elsewhere.
     * @returns {boolean} True when the table may be sorted.
     */
    _isSortable() {
        return !!this._header && this._rows.length > 1
            && Array.from(this._element.rows).every(row => Array.from(row.cells).every(cell => cell.colSpan === 1 && cell.rowSpan === 1))
            && !this._rows.some(row => this._isHeading(row));
    }

    /**
     * Gives every heading a button and lets a click anywhere on the heading act like it.
     */
    _addSorting() {
        const cells = Array.from(this._header.cells);
        this._names = cells.map((cell, column) => webexpress.webui.ContentTableValue.text(cell)
            || webexpress.webui.I18N.translate("webexpress.webui:table.column").replace("{n}", String(column + 1)));
        this._buttons = cells.map((cell, column) => {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "wx-content-table-sort";
            button.appendChild(document.createElement("i"));
            cell.classList.add("wx-content-table-sortable");
            cell.appendChild(button);
            cell.addEventListener("click", event => {
                // a link in a heading is followed, and marking its text to copy it is no click
                const selection = event.target.closest?.(".wx-content-table-sort") ? null : window.getSelection?.();
                if (event.target.closest?.("a") || selection && !selection.isCollapsed && cell.contains(selection.anchorNode)) return;
                this.sort(column, { null: "asc", asc: "desc", desc: null }[this._order.column === column ? this._order.direction : null]);
            });
            return button;
        });
        this._showOrder();
    }

    /**
     * Orders the rows by a column. Empty cells stay at the end in either direction, and rows
     * that are alike keep the order they were written in.
     * @param {number} column - The position of the column.
     * @param {"asc"|"desc"|null} direction - The direction, or null for the written order.
     */
    sort(column, direction) {
        if (!this._buttons || !this._buttons[column]) return;
        const Value = webexpress.webui.ContentTableValue;
        this._order = { column, direction: direction || null };
        const sign = direction === "desc" ? -1 : 1;
        const keys = Value.keys(this._rows.map(row => Value.text(row.cells[column])), this._language);
        const keyOf = new Map(this._rows.map((row, i) => [row, keys[i]]));

        this._sections.forEach(({ parent, rows }) => {
            const ordered = direction ? rows.slice().sort((a, b) => {
                const one = keyOf.get(a), other = keyOf.get(b);
                if (!one || !other) return (one ? 0 : 1) - (other ? 0 : 1);
                return sign * Value.compare(one, other, this._collator);
            }) : rows;
            ordered.forEach(row => parent.appendChild(row));
        });
        this._showOrder();
    }

    /**
     * Shows the order at the headings, for the eye and for a screen reader.
     */
    _showOrder() {
        const { column, direction } = this._order;
        this._buttons.forEach((button, i) => {
            const active = i === column ? direction : null;
            const cell = button.parentElement;
            cell.setAttribute("aria-sort", active === "asc" ? "ascending" : active === "desc" ? "descending" : "none");
            button.firstChild.className = webexpress.webui.IconSet.resolve(active === "asc" ? "sort-up" : active === "desc" ? "sort-down" : "sort");
            button.title = webexpress.webui.I18N.translate("webexpress.webui:content.table.sort." + (active === "asc" ? "desc" : active === "desc" ? "none" : "asc"))
                .replace("{name}", this._names[i]);
            button.setAttribute("aria-label", button.title);
        });
    }

    /**
     * Places the search field above the table.
     */
    _addFilter() {
        const text = key => webexpress.webui.I18N.translate("webexpress.webui:content.table.filter" + key);
        this._units = this._filterUnits();
        this._bar = document.createElement("div");
        this._bar.className = "wx-content-table-filter";
        this._bar.setAttribute("role", "search");
        this._input = document.createElement("input");
        this._input.type = "search";
        this._input.className = "form-control form-control-sm";
        this._input.setAttribute("placeholder", text(""));
        this._input.setAttribute("aria-label", text(""));
        this._status = document.createElement("span");
        this._status.className = "wx-content-table-status";
        this._status.setAttribute("role", "status");
        this._input.addEventListener("input", () => this.filter(this._input.value));
        this._input.addEventListener("keydown", event => {
            // the dialog around the table stays open while there is a search to end
            if (event.key !== "Escape" || !this._input.value) return;
            event.preventDefault();
            event.stopPropagation();
            this._input.value = "";
            this.filter("");
        });
        this._bar.appendChild(this._input);
        this._bar.appendChild(this._status);
        this._element.parentNode.insertBefore(this._bar, this._element);
    }

    /**
     * Gathers the rows that are shown or hidden together: a cell reaching over several rows
     * needs all of them, or the cells of the others would slip into its place.
     * @returns {Array<object>} The groups of rows, each with the heading above it.
     */
    _filterUnits() {
        const units = [];
        this._sections.forEach(({ rows }) => {
            let heading = null, open = 0;
            rows.forEach((row, i) => {
                const heads = this._isHeading(row) && open <= i;
                if (heads) heading = { rows: [row], heading: null, members: [] };
                const unit = heads ? heading : open > i ? units.at(-1) : { rows: [], heading, members: null };
                if (!heads) unit.rows.push(row);
                if (unit !== units.at(-1)) units.push(unit);
                if (!heads && heading && !heading.members.includes(unit)) heading.members.push(unit);
                // a span of zero reaches to the end of the group
                open = Math.max(open, ...Array.from(row.cells).map(cell => i + (cell.rowSpan || rows.length - i)));
            });
        });
        return units;
    }

    /**
     * Shows the rows that hold every word of the search, wherever in the row it stands. A
     * heading between the rows stays as long as a row below it is shown.
     * @param {string} term - The words to look for.
     */
    filter(term) {
        if (!this._units) return;
        const fold = value => value.toLocaleLowerCase(this._language);
        const words = fold(String(term || "")).split(/\s+/).filter(Boolean);
        const matches = unit => {
            const text = fold(unit.rows.flatMap(row => Array.from(row.cells)).map(cell => webexpress.webui.ContentTableValue.text(cell)).join(" "));
            return words.every(word => text.includes(word));
        };
        const shown = new Set(this._units.filter(unit => matches(unit)));
        this._units.filter(unit => unit.members?.some(member => shown.has(member))).forEach(unit => shown.add(unit));
        this._units.forEach(unit => unit.rows.forEach(row => { row.hidden = !shown.has(unit); }));

        const count = units => units.filter(unit => !unit.members).reduce((sum, unit) => sum + unit.rows.length, 0);
        this._status.textContent = words.length
            ? webexpress.webui.I18N.translate("webexpress.webui:content.table.filter.count")
                .replace("{count}", String(count([...shown]))).replace("{total}", String(count(this._units)))
            : "";
    }

    /** Removes the search field, which stands beside the table rather than in it. */
    destroy() {
        this._bar?.remove();
        super.destroy();
    }
};

webexpress.webui.Controller.registerClass("wx-webui-content-table", webexpress.webui.ContentTableCtrl);
