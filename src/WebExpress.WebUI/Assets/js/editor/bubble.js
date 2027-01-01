/**
 * Plugin for the floating bubble menu.
 *
 * The bubble has two parts that appear depending on the current selection:
 *  - a formatting section (bold, italic, underline, strike, link, clear) shown
 *    whenever text of the document is selected, and
 *  - a context section (a single "more actions" button opening a flyout) shown
 *    whenever the caret/selection sits on a context-aware element: an
 *    instruction text, an image or a link. The flyout is
 *    fed from the plugins' getContextMenuItems(), so every plugin that exposes
 *    context commands automatically contributes its specific commands.
 *
 * Positioning rule: the bubble is always placed BELOW the selection (or below
 * the context element when the selection is collapsed). It is clamped against
 * the viewport bottom but never flipped above.
 */
webexpress.webui.EditorPlugins.register("bubble", 5000, {
    _bubbleEl: null,
    _flyoutEl: null,
    _currentEditor: null,
    _contextTarget: null,

    /**
     * Translation helper.
     * @param {string} key - The i18n key.
     * @param {string} fallback - Text to use when no translation is found.
     * @returns {string}
     */
    _i18n: function(key, fallback) {
        const text = webexpress.webui.I18N.translate(key);
        // translate answers a missing key with the key itself, which would never reach the fallback
        return text !== key ? text : (fallback ?? text);
    },

    /**
     * Initializes the plugin for a single editor instance.
     * @param {object} editor - The editor instance.
     */
    init: function(editor) {
        this._ensureBubble();
        const editorElem = editor.getEditorElement();

        // selectionchange is global; we filter for ranges inside THIS editor
        editor.listen(document, "selectionchange", () => {
            editor.defer(() => this._onSelectionChange(editor), 0);
        });

        // keep bubble glued to the selection on scroll / resize
        editor.listen(window, "scroll", () => {
            if (this._currentEditor === editor) {
                this._reposition();
            }
        }, true);
        editor.listen(window, "resize", () => {
            if (this._currentEditor === editor) {
                this._reposition();
            }
        });

        // hide when the editor loses focus, unless focus moved into the bubble or to another region;
        // the regions take the focus, and only focusout reaches the surface from them
        editor.listen(editorElem, "focusout", () => {
            editor.defer(() => {
                if (this._currentEditor !== editor) {
                    return;
                }
                const active = document.activeElement;
                if (editorElem.contains(active)) {
                    return;
                }
                if (this._bubbleEl && this._bubbleEl.contains(active)) {
                    return;
                }
                if (this._flyoutEl && this._flyoutEl.contains(active)) {
                    return;
                }
                this._hide();
            }, 150);
        });

        // hide on outside click
        editor.listen(document, "mousedown", (e) => {
            if (this._currentEditor !== editor) {
                return;
            }
            if (this._bubbleEl && this._bubbleEl.contains(e.target)) {
                return;
            }
            if (this._flyoutEl && this._flyoutEl.contains(e.target)) {
                return;
            }
            if (editorElem.contains(e.target)) {
                return;
            }
            this._hide();
        }, true);
        return () => { this._hide(); this._bubbleEl?.remove(); this._flyoutEl?.remove(); };
    },

    /**
     * Selection change handler scoped to a single editor. Decides whether the
     * bubble should be visible (text selection and/or context element) and, if
     * so, rebuilds and positions it.
     * @param {object} editor - The editor whose selection state is checked.
     */
    _onSelectionChange: function(editor) {
        if (editor.disabled || editor._destroyed) { this._hide(); return; }
        // while the context flyout is open the user is interacting with the
        // menu (some plugin actions move the selection); don't rebuild or hide. The same
        // holds for a control of the bubble that takes the focus and the selection with it.
        if (this._flyoutEl || this._holdsSlider()) {
            return;
        }
        const state = this._computeState(editor);
        if (!state) {
            if (this._currentEditor === editor) {
                this._hide();
            }
            return;
        }
        this._currentEditor = editor;
        this._rebuild(editor, state);
        this._position(state.rect);
        this._syncButtonStates();
    },

    /**
     * Computes the bubble state for the editor that owns the current selection.
     * @param {object} editor - The editor instance.
     * @returns {{hasSelection:boolean, hasContext:boolean, rect:DOMRect, target:HTMLElement}|null}
     */
    _computeState: function(editor) {
        const editorElem = editor.getEditorElement();
        const sel = window.getSelection();
        if (!sel || sel.rangeCount === 0) {
            return null;
        }
        if (!editorElem.contains(sel.anchorNode)) {
            return null;
        }

        const range = sel.getRangeAt(0);
        let hasSelection = !sel.isCollapsed && (range.toString() || "").trim().length > 0 && this._holdsText(editor);

        const target = this._resolveTarget(sel, editor);
        const contextEl = this._contextElement(editor, target);
        const hasContext = !!contextEl;
        if (contextEl?.matches(".wx-editor-instruction")) hasSelection = false;

        if (!hasSelection && !hasContext) {
            return null;
        }

        let rect = null;
        if (hasSelection) {
            rect = range.getBoundingClientRect();
        }
        if ((!rect || (!rect.width && !rect.height)) && contextEl) {
            rect = contextEl.getBoundingClientRect();
        }
        if (!rect || (!rect.width && !rect.height)) {
            return null;
        }

        this._contextTarget = target;
        return { hasSelection: hasSelection, hasContext: hasContext, rect: rect, target: target };
    },

    /**
     * Returns whether the selection holds text of the document. The title of an add-on and what
     * it shows read as text to the browser, but there is nothing in them to format.
     * @param {object} editor - The editor whose model is asked.
     * @returns {boolean} True when a formatting command finds text.
     */
    _holdsText: function(editor) {
        const root = editor.getEditorElement();
        const selection = editor._view.selection(root);
        if (!selection) {
            // the model knows no place within an add-on, so an end beyond it decides
            const { anchorNode, focusNode } = window.getSelection();
            return [anchorNode, focusNode].some(node => webexpress.webui.EditorSelection.isEditable(node, root));
        }
        const from = Math.min(selection.anchor, selection.focus);
        const to = Math.max(selection.anchor, selection.focus);
        return webexpress.webui.EditorModel.entries(editor._state.doc).some(entry => entry.node.type === "text" && entry.end > from && entry.start < to);
    },

    /**
     * Resolves the element a selection points at, handling inline atomics
     * (instruction text, date controls, inline add-ons) that are selected as a
     * whole: in that case the anchor is the parent with an offset bracketing the
     * atomic, so we inspect the adjacent child nodes.
     * @param {Selection} sel - The current selection.
     * @param {object} editor - The editor whose model identifies selected atomic content.
     * @returns {HTMLElement|null}
     */
    _resolveTarget: function(sel, editor) {
        const selection = editor._view.selection(editor.getEditorElement());
        if (selection) {
            const from = Math.min(selection.anchor, selection.focus);
            const to = Math.max(selection.anchor, selection.focus);
            const selectedAtom = editor._view.points.find(point => point.atom && point.start === from && point.end === to);
            if (selectedAtom) return selectedAtom.atom;
        }
        let node = sel.anchorNode;
        if (!node) {
            return null;
        }
        if (node.nodeType === Node.ELEMENT_NODE) {
            const kids = node.childNodes;
            const candidates = [kids[sel.anchorOffset], kids[sel.anchorOffset - 1]];
            for (const c of candidates) {
                if (c && c.nodeType === Node.ELEMENT_NODE) {
                    return c;
                }
            }
            return node;
        }
        return node.parentElement;
    },

    /**
     * Returns the nearest context-aware element for the given target, or null.
     * This detection is intentionally side-effect free (unlike some plugins'
     * getContextMenuItems) so it is safe to run on every selection change. A
     * picture or a link an add-on shows is none of the document's.
     * @param {object} editor - The editor instance.
     * @param {HTMLElement} target - The element at the selection anchor.
     * @returns {HTMLElement|null}
     */
    _contextElement: function(editor, target) {
        if (!target || !target.closest) {
            return null;
        }
        const root = editor.getEditorElement();
        const own = element => element && webexpress.webui.EditorSelection.isEditable(element, root) ? element : null;
        const candidates = [
            target.closest(".wx-editor-instruction"),
            target.closest(".wx-editor-comment"),
            target.closest(".wx-editor-date"),
            target.tagName === "IMG" ? own(target) : null,
            own(target.closest("a"))
        ];
        for (const c of candidates) {
            if (c && root.contains(c)) {
                return c;
            }
        }
        return null;
    },

    /**
     * Lazily builds the singleton bubble DOM element.
     */
    _ensureBubble: function() {
        if (this._bubbleEl) {
            return;
        }

        const bubble = document.createElement("div");
        bubble.className = "wx-editor-bubble shadow";
        bubble.setAttribute("role", "toolbar");
        bubble.style.display = "none";
        bubble.style.position = "fixed";
        bubble.style.zIndex = "2150";

        // clicking anywhere in the bubble must not steal the editor selection
        bubble.addEventListener("mousedown", (e) => {
            if (!e.target.closest("input, textarea, select")) {
                e.preventDefault();
            }
        });

        document.body.appendChild(bubble);
        this._bubbleEl = bubble;
    },


    /**
     * (Re)builds the bubble content for the current state.
     * @param {object} editor - The editor instance.
     * @param {object} state - The computed bubble state.
     */
    _rebuild: function(editor, state) {
        const bubble = this._bubbleEl;
        bubble.innerHTML = "";

        if (state.hasSelection) {
            bubble.appendChild(this._makeBtn("bold",
                this._i18n("webexpress.webui:editor.bold", "Bold"),
                () => { this._execOnCurrent("bold"); this._reposition(); }));
            bubble.appendChild(this._makeBtn("italic",
                this._i18n("webexpress.webui:editor.italic", "Italic"),
                () => { this._execOnCurrent("italic"); this._reposition(); }));
            bubble.appendChild(this._makeBtn("underline",
                this._i18n("webexpress.webui:editor.underline", "Underline"),
                () => { this._execOnCurrent("underline"); this._reposition(); }));
            bubble.appendChild(this._makeBtn("strikethrough",
                this._i18n("webexpress.webui:editor.strike", "Strike"),
                () => { this._execOnCurrent("strikeThrough"); this._reposition(); }));
            bubble.appendChild(this._makeSep());
            bubble.appendChild(this._makeBtn("link",
                this._i18n("webexpress.webui:editor.insert.link", "Insert Link"),
                () => { this._openLinkDialog(); }));
            if (editor._plugins.some(plugin => typeof plugin.openComment === "function")) {
                bubble.appendChild(this._makeBtn("comment",
                    this._i18n("webexpress.webui:editor.comment.title", "Comment"),
                    () => { this._execOnCurrent("comment"); this._hide(); }));
            }
            bubble.appendChild(this._makeBtn("eraser",
                this._i18n("webexpress.webui:editor.clearformat", "Clear Format"),
                () => { this._execOnCurrent("removeFormat"); this._reposition(); }));
        }

        if (state.hasContext) {
            if (state.hasSelection) {
                bubble.appendChild(this._makeSep());
            }
            if (state.target?.matches("img,.wx-editor-instruction")) {
                const edit = this._collectContextItems(editor, state.target).find(item => typeof item.action === "function");
                if (edit) {
                    bubble.appendChild(this._makeBtn(edit.icon, edit.label, () => this._runAction(editor, edit.action)));
                }
            }
            if (state.target?.tagName === "IMG") {
                bubble.appendChild(this._makeImageSize(editor, state.target));
            }
            const ctxBtn = this._makeBtn("more",
                this._i18n("webexpress.webui:editor.actions", "Actions"),
                () => this._toggleFlyout(editor, state.target));
            ctxBtn.classList.add("wx-editor-bubble-context-btn");
            bubble.appendChild(ctxBtn);
        }
    },

    /**
     * Builds a single toolbar button for the bubble.
     * @param {string} icon - Symbolic icon name.
     * @param {string} title - Tooltip / aria-label.
     * @param {Function} onActivate - Click handler.
     * @returns {HTMLButtonElement}
     */
    _makeBtn: function(icon, title, onActivate) {
        const b = document.createElement("button");
        b.type = "button";
        b.className = "wx-editor-bubble-btn";
        b.title = title;
        b.setAttribute("aria-label", title);
        if (webexpress.webui.EditorCtrl.formatMark(icon)) {
            b.dataset.command = icon;
            b.setAttribute("aria-pressed", "false");
        }
        b.innerHTML = `<i class="${webexpress.webui.IconSet.resolve(icon)}"></i>`;
        // keep the editor selection alive and up to date for execCommand
        b.addEventListener("mousedown", (e) => {
            e.preventDefault();
            if (this._currentEditor && typeof this._currentEditor._saveCurrentSelection === "function") {
                this._currentEditor._saveCurrentSelection();
            }
        });
        b.addEventListener("click", (e) => {
            e.preventDefault();
            onActivate();
        });
        return b;
    },

    /**
     * Tells whether a slider of the bubble is in use.
     * @returns {boolean} True while it has the focus.
     */
    _holdsSlider: function() {
        const active = document.activeElement;
        return !!active && active.type === "range" && !!this._bubbleEl?.contains(active);
    },

    /**
     * Builds the size slider of a selected picture. The picture follows while the slider is
     * dragged, and letting go records one undoable change.
     * @param {object} editor - The editor instance.
     * @param {HTMLImageElement} image - The selected picture.
     * @returns {HTMLElement} The control.
     */
    _makeImageSize: function(editor, image) {
        // the id survives the redraw a change causes, the element need not
        const id = editor.nodeId(image);
        const stored = image.style.width;
        const height = image.style.height;
        const size = new webexpress.webui.EditorImageSize();
        size.width = stored;
        const initial = size.input.value;
        let keyboard = false;

        size.input.addEventListener("keydown", () => keyboard = true);
        size.input.addEventListener("pointerdown", () => keyboard = false);
        size.input.addEventListener("input", () => {
            // back at the start means untouched, which may be a size the slider cannot express
            if (size.input.value === initial) {
                size.width = stored;
            }
            image.style.width = size.width;
            image.style.height = size.input.value === initial ? height : "";
        });
        size.input.addEventListener("change", () => {
            webexpress.webui.EditorImage.update(editor, id, { width: size.width, height: "" });
            editor.defer(() => this._reselectImage(editor, id, size.input, keyboard), 0);
        });

        const control = document.createElement("span");
        control.className = "wx-editor-bubble-size";
        control.appendChild(size.input);
        control.appendChild(size.output);
        return control;
    },

    /**
     * Selects a resized picture again and redraws the bubble beneath it.
     * @param {object} editor - The editor instance.
     * @param {string} id - The id of the picture's node.
     * @param {HTMLInputElement} input - The slider that was used.
     * @param {boolean} keyboard - Whether it was moved by keyboard, which keeps the focus.
     */
    _reselectImage: function(editor, id, input, keyboard) {
        const root = editor.getEditorElement();
        const image = Array.from(root.querySelectorAll("img")).find(x => editor.nodeId(x) === id);

        input.blur();
        if (!image) {
            return;
        }

        root.focus({ preventScroll: true });
        webexpress.webui.EditorImage.select(editor, image);
        this._currentEditor = editor;
        this._onSelectionChange(editor);

        if (keyboard) {
            this._bubbleEl.querySelector("input[type=range]")?.focus({ preventScroll: true });
        }
    },

    /**
     * Creates a vertical separator for the bubble.
     * @returns {HTMLElement}
     */
    _makeSep: function() {
        const sep = document.createElement("span");
        sep.className = "wx-editor-bubble-sep";
        return sep;
    },

    /**
     * Executes a document command on the current editor.
     * @param {string} cmd - Command name.
     */
    _execOnCurrent: function(cmd) {
        if (!this._currentEditor) {
            return;
        }
        this._currentEditor.execCommand(cmd);
    },

    // ------------------------------------------------------------------
    // Context flyout
    // ------------------------------------------------------------------

    /**
     * Toggles the context flyout, (re)building it from the plugins'
     * getContextMenuItems for the current target.
     * @param {object} editor - The editor instance.
     * @param {HTMLElement} target - The element at the selection anchor.
     */
    _toggleFlyout: function(editor, target) {
        if (this._flyoutEl && this._flyoutEl.style.display !== "none") {
            this._closeFlyout();
            return;
        }
        const items = this._collectContextItems(editor, target || this._contextTarget);
        if (!items.length) {
            return;
        }
        this._openFlyout(editor, items);
    },

    /**
     * Collects context menu items from every plugin that exposes them. A
     * separator is inserted between groups contributed by different plugins.
     * @param {object} editor - The editor instance.
     * @param {HTMLElement} target - The context target element.
     * @returns {Array<object>}
     */
    _collectContextItems: function(editor, target) {
        const plugins = editor._plugins || [];
        let items = [];
        plugins.forEach((p) => {
            if (typeof p.getContextMenuItems !== "function") {
                return;
            }
            let got = [];
            try {
                got = p.getContextMenuItems(editor, target) || [];
            } catch (_) {
                got = [];
            }
            if (got.length) {
                if (items.length) {
                    items.push({ separator: true });
                }
                items = items.concat(got);
            }
        });
        return items;
    },

    /**
     * Builds and shows the context flyout below the bubble.
     * @param {object} editor - The editor instance.
     * @param {Array<object>} items - Context menu descriptors.
     */
    _openFlyout: function(editor, items) {
        this._closeFlyout();

        const menu = document.createElement("div");
        menu.className = "wx-editor-bubble-menu shadow";
        menu.style.position = "fixed";
        menu.style.zIndex = "2160";

        menu.addEventListener("mousedown", (e) => {
            if (!e.target.closest("input, textarea, select, label")) {
                e.preventDefault();
            }
        });

        items.forEach((item) => this._renderFlyoutItem(menu, item, editor));

        webexpress.webui.EditorPopup.mount(menu, editor);
        this._flyoutEl = menu;
        this._positionFlyout();
    },

    /**
     * Renders a single context menu item into the flyout.
     * @param {HTMLElement} menu - The flyout container.
     * @param {object} item - The item descriptor.
     * @param {object} editor - The editor instance.
     */
    _renderFlyoutItem: function(menu, item, editor) {
        if (!item) {
            return;
        }
        if (item.separator) {
            const div = document.createElement("div");
            div.className = "wx-editor-bubble-menu-divider";
            menu.appendChild(div);
            return;
        }
        if (item.type === "custom-element" && item.element) {
            const wrap = document.createElement("div");
            wrap.className = "wx-editor-bubble-menu-custom";
            wrap.appendChild(item.element);
            // land inside the open palette (e.g. the colour row) when nested
            const host = menu._activePalette || menu;
            host.appendChild(wrap);
            return;
        }
        if (item.type === "color") {
            const swatch = document.createElement("button");
            swatch.type = "button";
            swatch.className = "wx-editor-bubble-swatch";
            swatch.style.backgroundColor = item.value;
            swatch.title = item.value;
            swatch.addEventListener("click", (e) => {
                e.preventDefault();
                this._runAction(editor, item.action);
            });
            // colors render into the most recently opened palette row, or the menu
            const host = menu._activePalette || menu;
            host.appendChild(swatch);
            return;
        }
        if (item.submenu && item.submenu.length) {
            const row = this._makeFlyoutRow(item.label, item.icon);
            const palette = document.createElement("div");
            palette.className = "wx-editor-bubble-menu-palette";
            if (item.submenuClass) {
                palette.classList.add(item.submenuClass);
            }
            palette.style.display = "none";
            // capture the palette so nested color/custom items land inside it
            const prev = menu._activePalette;
            menu._activePalette = palette;
            item.submenu.forEach((sub) => this._renderFlyoutItem(menu, sub, editor));
            menu._activePalette = prev;
            row.addEventListener("click", (e) => {
                e.preventDefault();
                palette.style.display = palette.style.display === "none" ? "flex" : "none";
                this._positionFlyout();
            });
            menu.appendChild(row);
            menu.appendChild(palette);
            return;
        }

        // normal action item; inside a submenu it belongs to the submenu's palette, not to the menu
        const row = this._makeFlyoutRow(item.label, item.icon);
        row.addEventListener("click", (e) => {
            e.preventDefault();
            this._runAction(editor, item.action);
        });
        (menu._activePalette || menu).appendChild(row);
    },

    /**
     * Creates a clickable flyout row with an optional icon.
     * @param {string} label - The row label.
     * @param {string} icon - Optional icon reference.
     * @returns {HTMLButtonElement}
     */
    _makeFlyoutRow: function(label, icon) {
        const row = document.createElement("button");
        row.type = "button";
        row.className = "wx-editor-bubble-menu-item";
        if (icon) {
            const i = document.createElement("i");
            i.className = webexpress.webui.IconSet.resolve(icon);
            row.appendChild(i);
        }
        const span = document.createElement("span");
        span.textContent = label || "";
        row.appendChild(span);
        return row;
    },

    /**
     * Runs a context action. The transaction it dispatches announces the change itself; an
     * action that only opens a dialog changes nothing and must not announce anything.
     * @param {object} editor - The editor instance.
     * @param {Function} action - The action callback.
     */
    _runAction: function(editor, action) {
        if (editor.disabled || editor._destroyed) return;
        if (typeof action === "function") {
            try {
                action();
            } catch (err) {
                console.warn("bubble context action failed", err);
            }
        }
        this._closeFlyout();
        this._reposition();
    },

    /**
     * Positions the flyout directly below the bubble.
     */
    _positionFlyout: function() {
        if (!this._flyoutEl || !this._bubbleEl) {
            return;
        }
        webexpress.webui.EditorPopup.place(this._flyoutEl, this._bubbleEl.getBoundingClientRect());
    },

    /**
     * Closes and removes the context flyout.
     */
    _closeFlyout: function() {
        if (this._flyoutEl && this._flyoutEl.parentNode) {
            this._flyoutEl.parentNode.removeChild(this._flyoutEl);
        }
        this._flyoutEl = null;
    },

    /**
     * Opens the link dialog through the media plugin if present, otherwise via a prompt.
     */
    _openLinkDialog: function() {
        const editor = this._currentEditor;
        if (!editor) {
            return;
        }
        editor._saveCurrentSelection?.();
        const media = (editor._plugins || []).find(p => typeof p?.openLink === "function");
        if (media) {
            media.openLink(editor);
        } else {
            const url = prompt(this._i18n("webexpress.webui:editor.link.url.label", "URL"));
            if (url) {
                editor.execCommand("createLink", url);
            }
        }
        this._hide();
    },

    /**
     * Hides the bubble and its flyout. The editor is let go as well, because the selection it
     * still holds would bring a dismissed bubble back on the next scroll or resize.
     */
    _hide: function() {
        this._closeFlyout();
        this._currentEditor = null;
        webexpress.webui.EditorPopup.hide(this._bubbleEl);
    },

    /**
     * Recomputes the state and repositions the bubble; hides it when nothing
     * applies anymore.
     */
    _reposition: function() {
        // the bubble must not move while the picture grows, or the slider slides away
        // under the pointer
        if (!this._bubbleEl || !this._currentEditor || this._holdsSlider()) {
            return;
        }
        const state = this._computeState(this._currentEditor);
        if (!state) {
            this._hide();
            return;
        }
        this._position(state.rect);
        this._positionFlyout();
        this._syncButtonStates();
    },

    /**
     * Positions the bubble below the given rect. Always below - never flipped.
     * @param {DOMRect} rect - The anchor rectangle (selection or context element).
     */
    _position: function(rect) {
        if (!this._bubbleEl || !rect) {
            return;
        }
        webexpress.webui.EditorPopup.mount(this._bubbleEl, this._currentEditor);
        this._bubbleEl.style.display = "flex";
        const bRect = this._bubbleEl.getBoundingClientRect();
        const margin = 8;

        let left = rect.left + rect.width / 2 - bRect.width / 2;
        left = Math.max(margin, Math.min(window.innerWidth - bRect.width - margin, left));

        let top = rect.bottom + margin;
        if (top + bRect.height > window.innerHeight - margin) {
            top = Math.max(margin, window.innerHeight - bRect.height - margin);
        }

        this._bubbleEl.style.left = left + "px";
        this._bubbleEl.style.top = top + "px";
    },

    /**
     * Reflects the active formatting state (bold / italic / ...) on the toolbar buttons.
     */
    _syncButtonStates: function() {
        if (!this._bubbleEl || !this._currentEditor) {
            return;
        }
        this._bubbleEl.querySelectorAll("[data-command]").forEach((btn) => {
            const active = this._currentEditor.queryCommandState(btn.dataset.command);
            btn.classList.toggle("active", active);
            btn.setAttribute("aria-pressed", String(active));
        });
    }
});
