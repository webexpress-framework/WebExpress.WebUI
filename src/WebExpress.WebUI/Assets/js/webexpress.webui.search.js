/**
 * A field where search commands can be entered.
 * The following events are triggered:
 * - webexpress.webui.Event.CHANGE_VALUE_EVENT
 * - webexpress.webui.Event.CHANGE_FILTER_EVENT
 * - webexpress.webui.Event.CHANGE_FAVORITE_EVENT
 * - webexpress.webui.Event.DROPDOWN_SHOW_EVENT
 * - webexpress.webui.Event.DROPDOWN_HIDDEN_EVENT
 */
webexpress.webui.SearchCtrl = class extends webexpress.webui.MenuCtrl {
    // holds the current search value
    _value = "";

    /**
     * Constructor
     * @param {HTMLElement} element - The DOM element for the search control.
     */
    constructor(element) {
        super(element);

        // extract configuration from DOM attributes and children
        const name = element.getAttribute("name");
        const placeholder = element.getAttribute("placeholder") || null;
        const icon = element.dataset.icon || this._iconClass("search");
        const suggestions = this._extractSuggestions(element);
        const footerElem = element.querySelector(".wx-search-footer");
        const footer = footerElem ? footerElem.innerHTML : null;
        this._favorited = element.dataset.favorited === "true";
        this._value = element.dataset.value || "";

        // build the search UI
        this._searchBox = this._createSearchBox();
        this._searchIcon = this._createSearchIcon(icon);
        this._searchInput = this._createSearchInput(name, placeholder);
        this._searchClear = this._createSearchClearButton();
        this._suggestionMenu = this._createSuggestionMenu(suggestions, footer);

        this._searchBox.classList.add("form-control");
        this._searchBox.appendChild(this._searchIcon);
        this._searchBox.appendChild(this._searchInput);
        this._searchBox.appendChild(this._searchClear);

        // allow derived classes to modify the searchBox before adding to DOM
        this._onAfterBuildSearchBox && this._onAfterBuildSearchBox();

        // clean up DOM and add built elements
        element.removeAttribute("name");
        element.removeAttribute("placeholder");
        element.removeAttribute("data-favorited");
        element.innerHTML = "";
        element.classList.add("wx-search");
        element.appendChild(this._searchBox);
        element.appendChild(this._suggestionMenu);

        // set up the native popover for the suggestion menu
        this._initializeMenu(this._searchBox, this._suggestionMenu, this._searchInput);
    }

    /**
     * Extracts suggestions from child <div> elements with the class "wx-search-suggestion".
     * @param {HTMLElement} container - The container element to extract suggestions from.
     * @returns {Array<Object>} An array of suggestion objects.
     */
    _extractSuggestions(container) {
        const suggestions = [];
        container.querySelectorAll("div.wx-search-suggestion").forEach(child => {
            suggestions.push({
                id: child.id || null,
                label: child.textContent.trim(),
                icon: child.dataset.icon || null,
                image: child.dataset.image || null,
                color: child.dataset.color || null,
                favorited: child.dataset.favorited === "true"
            });
        });
        return suggestions;
    }

    /**
     * Creates the search box element.
     * @returns {HTMLElement} The search box element.
     */
    _createSearchBox() {
        const searchBox = document.createElement("div");
        return searchBox;
    }

    /**
     * Creates the search icon element.
     * @param {string} iconClass - The CSS class for the icon.
     * @returns {HTMLElement} The search icon element.
     */
    _createSearchIcon(iconClass) {
        const label = document.createElement("label");
        const icon = document.createElement("i");
        icon.className = iconClass;
        label.appendChild(icon);
        return label;
    }

    /**
     * Creates the search input field.
     * @param {string} name - The name for the input field.
     * @param {string} placeholder - The placeholder text for the input field.
     * @returns {HTMLElement} The search input element.
     */
    _createSearchInput(name, placeholder) {
        const searchInput = document.createElement("input");
        searchInput.type = "text";
        if (name) searchInput.name = name;
        if (placeholder) {
            searchInput.placeholder = placeholder;
        }
        // the field is named by the form label where there is one, else by its placeholder,
        // and as a last resort by what it is
        this._adoptFieldLabel(searchInput, this._element.id, this._element);
        if (!searchInput.hasAttribute("aria-labelledby") && !searchInput.hasAttribute("aria-label")) {
            searchInput.setAttribute("aria-label", placeholder || this._i18n("webexpress.webui:search", "Search"));
        }
        searchInput.value = this._value;

        // update value on input
        searchInput.addEventListener("keyup", () => {
            this.value = searchInput.value;
        });
        searchInput.addEventListener("input", () => {
            this._refreshSuggestions();
        });

        return searchInput;
    }

    /**
     * Creates the clear button for the search field.
     * @returns {HTMLElement} The clear button element.
     */
    _createSearchClearButton() {
        const searchClear = document.createElement("button");
        searchClear.type = "button";
        searchClear.className = "wx-search-clear";
        searchClear.setAttribute("aria-label", this._i18n("webexpress.webui:selection.filter.clear"));
        const icon = document.createElement("i");
        icon.className = this._iconClass("xmark");
        searchClear.appendChild(icon);
        searchClear.style.cursor = "pointer";
        searchClear.addEventListener("click", () => {
            this.value = "";
            this._searchInput.focus();
            this._refreshSuggestions();
        });
        return searchClear;
    }

    /**
     * Creates the suggestion dropdown box with a separator for favorited suggestions.
     * @param {Array<Object>} suggestions - An array of suggestion objects.
     * @param {string|null} footer - Footer HTML to display additional information.
     * @returns {HTMLElement} The suggestion container element.
     * This method can be overridden in subclasses to provide a custom suggestion UI.
     */
    _createSuggestionMenu(suggestions, footer) {
        const suggestionMenu = document.createElement("div");
        suggestionMenu.className = "dropdown-menu";


        const suggestionBox = document.createElement("ul");
        suggestionMenu.appendChild(suggestionBox);

        // store for use in _refreshSuggestions
        this._suggestions = suggestions;
        this._suggestionBox = suggestionBox;

        if (footer) {
            const footerElem = document.createElement("footer");
            // the foot of a menu is no landmark of the page
            footerElem.setAttribute("role", "presentation");
            footerElem.innerHTML = footer;
            suggestionMenu.appendChild(footerElem);
        }

        // pointer activation opens after native light dismissal has finished
        this._searchInput.addEventListener("pointerdown", () => { this._pointerFocus = true; });
        this._searchInput.addEventListener("focus", () => {
            if (!this._pointerFocus) { this._refreshSuggestions(); }
        });
        this._searchInput.addEventListener("click", () => {
            this._pointerFocus = false;
            this._refreshSuggestions();
        });
        this._searchInput.addEventListener("blur", () => { this._pointerFocus = false; });
        this._searchInput.addEventListener("pointercancel", () => { this._pointerFocus = false; });

        return suggestionMenu;
    }

    /**
     * Ensures that derived controls can manage the suggestion list.
     * This method can and should be overridden in subclasses
     * to integrate features such as AJAX/API‑based suggestions.
     */
    _refreshSuggestions() {
        const query = (this._searchInput.value || "").toLowerCase();
        const suggestionBox = this._suggestionBox;
        suggestionBox.innerHTML = "";

        // split suggestions into favorited and non-favorited
        const favoritedSuggestions = this._suggestions.filter(item => item.favorited);
        const nonFavoritedSuggestions = this._suggestions.filter(item => !item.favorited);

        // helper to create a suggestion item
        const createSuggestionItem = (suggestion) => {
            const suggestionItem = document.createElement("li");
            suggestionItem.className = "dropdown-item";
            const container = document.createElement("a");
            container.href = "#";
            // icon or image
            if (suggestion.icon) {
                const icon = document.createElement("i");
                icon.className = suggestion.icon;
                container.appendChild(icon);
            }
            if (suggestion.image) {
                const img = document.createElement("img");
                img.className = "wx-icon";
                img.src = suggestion.image;
                container.appendChild(img);
            }
            // label
            const label = document.createElement("span");
            label.textContent = suggestion.label;
            if (suggestion.color) label.className = suggestion.color;
            container.appendChild(label);

            suggestionItem.appendChild(container);

            // star for favoriting
            if (this._favorited) {
                const favoriteIcon = document.createElement("i");
                favoriteIcon.className = suggestion.favorited ? "wx-icon-light wx-icon-light-star text-warning" : "wx-icon-light wx-icon-light-star text-muted";
                favoriteIcon.style.cursor = "pointer";
                favoriteIcon.addEventListener("click", (event) => {
                    event.stopPropagation();
                    suggestion.favorited = !suggestion.favorited;

                    // fire CHANGE_FAVORITE_EVENT
                    this._dispatch(webexpress.webui.Event.CHANGE_FAVORITE_EVENT, {
                        label: suggestion.label,
                        favorited: suggestion.favorited
                    });
                    this._refreshSuggestions();
                });
                suggestionItem.appendChild(favoriteIcon);
            }

            suggestionItem.addEventListener("click", (event) => {
                event.preventDefault();
                this.value = suggestion.label;
                this._searchInput.focus({ preventScroll: true });
                webexpress.webui.NativeMenu.hide(this._suggestionMenu);
            });
            return suggestionItem;
        };

        // render favorited suggestions always
        favoritedSuggestions.forEach(suggestion => {
            suggestionBox.appendChild(createSuggestionItem(suggestion));
        });

        // separator if both types exist
        if (favoritedSuggestions.length > 0 && nonFavoritedSuggestions.length > 0) {
            const divider = document.createElement("li");
            divider.className = "dropdown-divider";
            suggestionBox.appendChild(divider);
        }

        // render non-favorited suggestions that match query
        nonFavoritedSuggestions
            .filter(item => item.label.toLowerCase().includes(query))
            .forEach(suggestion => {
                suggestionBox.appendChild(createSuggestionItem(suggestion));
            });

        if (suggestionBox.children.length > 0) {
            webexpress.webui.NativeMenu.show(this._suggestionMenu);

        } else {
            webexpress.webui.NativeMenu.hide(this._suggestionMenu);

        }
    }



    /**
     * Gets the current value of the search input.
     * @returns {string} The value of the search input field.
     */
    get value() {
        return this._value;
    }

    /**
     * Sets the value of the search input and triggers a filter change event, beside the value
     * change every field announces.
     * @param {string} value - The new value to set.
     */
    set value(value) {
        if (this._value !== value) {
            this._value = value;
            this._searchInput.value = value;
            this._dispatch(webexpress.webui.Event.CHANGE_VALUE_EVENT, { value: value });
            this._dispatch(webexpress.webui.Event.CHANGE_FILTER_EVENT, { value: value });
        }
    }
};

// Register the class in the controller
webexpress.webui.Controller.registerClass("wx-webui-search", webexpress.webui.SearchCtrl);