/**
 * Default action definitions for the WebExpress.WebUI action registry.
 * Provides the built-in actions: modal, frame, split, fullscreen,
 * native-fullscreen, filter, sort, group and hierarchy.
 */
(function () {
    /**
     * Reads a data attribute for the given action prefix (primary/secondary).
     * @param {HTMLElement} element - The source element.
     * @param {string} prefix - "primary" or "secondary".
     * @param {string} name - Attribute suffix (e.g. "target", "uri", "size").
     * @returns {string|null} The attribute value or null.
     */
    function getActionAttribute(element, prefix, name) {
        return element.getAttribute("data-wx-" + prefix + "-" + name) || null;
    }

    /**
     * Returns a copy of the icon a button or menu entry shows in front of its label, or null.
     * A table row is no such opener: the picture in its first cell is the record's.
     * @param {HTMLElement} element - The source element.
     * @returns {HTMLElement|null} The copied icon without the spacing it had beside the label.
     */
    function getOpenerIcon(element) {
        if (!element || !element.children || element.tagName === "TR") {
            return null;
        }

        const icon = [...element.children].find(child =>
            (child.tagName === "I" && [...child.classList].some(cls => cls.startsWith("wx-icon")))
            || (child.tagName === "IMG" && child.classList.contains("wx-icon")));
        if (!icon) {
            return null;
        }

        const copy = icon.cloneNode(true);
        [...copy.classList]
            .filter(cls => /^(ms|me|mx)-\d$/.test(cls))
            .forEach(cls => copy.classList.remove(cls));
        copy.removeAttribute("id");

        return copy;
    }

    // modal action
    webexpress.webui.Actions.register("modal", {
        execute: function (element, prefix, controller) {
            const target = getActionAttribute(element, prefix, "target");
            const uri = getActionAttribute(element, prefix, "uri");
            const size = getActionAttribute(element, prefix, "size");
            const success = getActionAttribute(element, prefix, "success");
            const instance = controller.getInstance(target);

            if (!instance) {
                // no instance found
            } else if (typeof instance.show === "function") {
                if (size) {
                    instance.size = size;
                }
                if (uri) {
                    instance.uri = uri;
                }
                // only a form dialog knows success actions; any other dialog ignores the option
                if (success && "successAction" in instance) {
                    instance.successAction = success;
                }
                // a dialog authored without an icon shows the one of the action that opens it
                if ("openerIcon" in instance) {
                    instance.openerIcon = getOpenerIcon(element);
                }
                instance.show();
            }
        }
    });

    // frame action
    webexpress.webui.Actions.register("frame", {
        execute: function (element, prefix, controller) {
            const target = getActionAttribute(element, prefix, "target");
            const uri = getActionAttribute(element, prefix, "uri");
            const instance = controller.getInstance(target);

            if (!instance) {
                // no instance found
            } else if (uri) {
                instance.uri = uri;
            }
        }
    });

    // split action
    webexpress.webui.Actions.register("split", {
        execute: function (element, prefix, controller) {
            const target = getActionAttribute(element, prefix, "target");
            const instance = controller.getInstance(target);
            if (instance && typeof instance.toggleSidePane === "function") {
                instance.toggleSidePane();
            }
        },
        init: function (element, prefix, controller) {
            document.addEventListener(webexpress.webui.Event.HIDE_EVENT, function (e) {
                if (e.detail.sender === element) {
                    const target = getActionAttribute(element, prefix, "target");
                    const instance = controller.getInstance(target);
                    if (instance) {
                        instance.collapsed = true;
                    }
                }
            });

            document.addEventListener(webexpress.webui.Event.SHOW_EVENT, function (e) {
                if (e.detail.sender === element) {
                    const target = getActionAttribute(element, prefix, "target");
                    const instance = controller.getInstance(target);
                    if (instance) {
                        instance.collapsed = false;
                    }
                }
            });
        }
    });

    // split fit-to-content action: sizes the target split's side pane to its
    // content, mirroring how the "split" action toggles the same target
    webexpress.webui.Actions.register("split-fit", {
        execute: function (element, prefix, controller) {
            const target = getActionAttribute(element, prefix, "target");
            const instance = controller.getInstance(target);
            if (instance && typeof instance.fitSidePaneToContent === "function") {
                instance.fitSidePaneToContent();
            }
        }
    });

    // master-detail selection: hands the item to the composite instead of
    // writing to its frame, so the composite stays the single owner of the
    // selection state
    webexpress.webui.Actions.register("master-detail", {
        execute: function (element, prefix, controller) {
            const target = getActionAttribute(element, prefix, "target");
            const instance = controller.getInstance(target);
            if (instance && typeof instance.select === "function") {
                instance.select({
                    id: getActionAttribute(element, prefix, "item"),
                    uri: getActionAttribute(element, prefix, "uri"),
                    element: element
                });
            }
        }
    });

    // master-detail detail toggle, mirroring how the "split" action toggles a split
    webexpress.webui.Actions.register("master-detail-toggle", {
        execute: function (element, prefix, controller) {
            const target = getActionAttribute(element, prefix, "target");
            const instance = controller.getInstance(target);
            if (instance && typeof instance.toggleDetail === "function") {
                instance.toggleDetail();
            }
        }
    });

    // css fullscreen toggle
    webexpress.webui.Actions.register("fullscreen", {
        execute: function (element, prefix, controller, e) {
            e.preventDefault();
            e.stopPropagation(); // stop bubbling to prevent parent handlers from closing

            const targetSelector = getActionAttribute(element, prefix, "target");
            // default to body if no target is specified
            const targetEl = targetSelector ? document.querySelector(targetSelector) : document.body;

            if (targetEl) {
                controller.toggleFullscreen(targetEl);
            } else {
                console.warn("Fullscreen target not found:", targetSelector);
            }
        },
        init: function (element) {
            element.setAttribute("aria-pressed", "false");
        }
    });

    // native browser fullscreen toggle
    webexpress.webui.Actions.register("native-fullscreen", {
        execute: function (element, prefix, controller, e) {
            e.preventDefault();

            const targetSelector = getActionAttribute(element, prefix, "target");
            const targetEl = targetSelector ? document.querySelector(targetSelector) : document.documentElement;

            if (targetEl) {
                controller.toggleNativeFullscreen(targetEl);
            }
        },
        init: function (element) {
            element.setAttribute("aria-pressed", "false");
        }
    });

    // quickfilter action
    webexpress.webui.Actions.register("filter", {
        execute: function (element, prefix, controller, e) {
            e.preventDefault();
            webexpress.webui.FilterRegistry.forElement(element).toggle(element.dataset.wxFilterId || element.id);
        }
    });

    // arrange actions - choose the sort, grouping or hierarchy of the element's quickbar scope.
    // choosing the active grouping or hierarchy again lifts it, so one button both sets and
    // clears; choosing the active sort again without an authored direction reverses it
    for (const facet of ["sort", "group", "hierarchy"]) {
        webexpress.webui.Actions.register(facet, {
            execute: function (element, prefix, controller, e) {
                e?.preventDefault();

                const registry = webexpress.webui.ArrangeRegistry.forElement(element);
                const option = getActionAttribute(element, prefix, "option");
                const dir = getActionAttribute(element, prefix, "dir");
                const active = registry.get(facet);

                if (facet === "sort") {
                    const reverse = active?.id === option && !dir;
                    registry.set(facet, option, reverse ? (active.dir === "asc" ? "desc" : "asc") : dir);
                } else {
                    registry.set(facet, active?.id === option ? null : option);
                }
            }
        });
    }

    // darkmode toggle action
    webexpress.webui.Actions.register("darkmode", {
        execute: function (element, prefix, controller, e) {
            if (e) {
                e.preventDefault();
            }
            webexpress.webui.DarkMode.toggle();
        }
    });
})();
