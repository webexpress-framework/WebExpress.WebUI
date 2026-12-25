/**
 * Plugin for inserting emojis.
 * Provides a categorized dropdown picker with search for common emojis.
 */
webexpress.webui.EditorPlugins.register("emojis", 2000, {
    _emojis: {
        "Faces": ["😀", "😃", "😄", "😁", "😆", "😅", "😂", "🤣", "😊", "😇", "🙂", "🙃", "😉", "😌", "😍", "😘", "😗", "😙", "😋", "😛", "😝", "😜", "🤓", "😎", "😒", "😞", "😔", "😢", "😭", "😤", "😠", "😡", "🤬", "😈", "👿", "💀", "☠️", "😱", "😨", "😰", "😥", "😓", "🤗", "🤔", "🤭", "🤫", "🤥", "😶", "😐", "😑", "😬", "🙄", "😯", "😦", "😧", "😮", "😲", "🥱", "😴", "🤤", "😪", "😵", "🤯", "🥴", "😷", "🤒", "🤕", "🤢", "🤮", "🥵", "🥶", "🥳", "🤩", "😸", "😹", "😺", "😻", "😼", "😽", "🙀", "😿", "😾"],
        "Hands": ["👋", "🤚", "🖐", "🖖", "👌", "✌️", "🤞", "🤘", "🤙", "👈", "👉", "👆", "🖕", "👇", "☝️", "👍", "👎", "👊", "🤛", "🤜", "👏", "👐", "🤝", "🙏", "💪", "🦶", "🦵", "✍️", "🤳", "💅"],
        "Hearts": ["❤️", "🧡", "💛", "💚", "💙", "💜", "🖤", "🤍", "🤎", "💔", "❣️", "💕", "💞", "💓", "💗", "💖", "💘", "💝", "💟", "♥️"],
        "Animals": ["🐶", "🐱", "🐭", "🐹", "🐰", "🦊", "🐻", "🐼", "🐨", "🐯", "🦁", "🐮", "🐷", "🐸", "🐵", "🐔", "🐧", "🐦", "🐤", "🦆", "🦅", "🦉", "🐺", "🐗", "🐴", "🦄", "🐝", "🐛", "🦋", "🐌", "🐞", "🐜", "🐢", "🐍", "🦎", "🐙", "🦑", "🦐", "🦀", "🐡", "🐠", "🐟", "🐬", "🐳", "🐋", "🦈", "🐊"],
        "Food": ["🍏", "🍎", "🍐", "🍊", "🍋", "🍌", "🍉", "🍇", "🍓", "🍈", "🍒", "🍑", "🍍", "🥝", "🍅", "🍆", "🥑", "🥦", "🥒", "🌶", "🌽", "🥕", "🥔", "🍠", "🥐", "🍞", "🥖", "🥨", "🧀", "🥚", "🍳", "🥞", "🥓", "🍔", "🍟", "🍕", "🌭", "🥪", "🌮", "🌯", "🍿", "🧂", "🥤", "🍺", "🍻", "🥂", "🍷", "🍸", "🍹", "☕", "🍵", "🧃", "🍰", "🎂", "🍩", "🍪", "🍫", "🍬", "🍭", "🍮"],
        "Objects": ["📱", "📲", "💻", "⌨️", "🖥", "🖨", "🖱", "🖲", "💽", "💾", "💿", "📀", "📷", "📸", "📹", "🎥", "📞", "☎️", "📺", "📻", "🎙", "⏰", "🔔", "📢", "🔑", "🗝", "🔒", "🔓", "📦", "📫", "📝", "📁", "📂", "📊", "📈", "📉", "📌", "📎", "🔗", "✂️", "📐", "📏", "🔧", "🔨", "⚙️", "🔩", "💡", "🔦", "🔋", "🔌"],
        "Symbols": ["✅", "❌", "⭐", "🌟", "💯", "🔥", "💧", "🎯", "💬", "💭", "🗯", "♻️", "⚠️", "🚫", "❓", "❗", "💤", "🎵", "🎶", "➕", "➖", "➗", "✖️", "♾", "💲", "©️", "®️", "™️", "🔴", "🟠", "🟡", "🟢", "🔵", "🟣", "⚫", "⚪", "🟤", "🔶", "🔷", "▶️", "⏸", "⏹", "⏺"],
        "Nature": ["🌸", "💐", "🌷", "🌹", "🥀", "🌺", "🌻", "🌼", "🌾", "🍀", "🍁", "🍂", "🍃", "🌿", "☀️", "🌤", "⛅", "🌥", "☁️", "🌦", "🌧", "⛈", "🌩", "🌈", "❄️", "☃️", "⛄", "🌊", "🌍", "🌎", "🌏", "⭐", "🌙", "🌛", "🌜"]
    },
    /**
     * Creates toolbar controls for the plugin.
     * returns a DOM node (button group) that will be inserted into the editor toolbar.
     * @param {object} editor - the editor instance
     * @returns {HTMLElement} toolbar group element
     */
    createToolbar: function(editor) {
        // create button group
        const group = document.createElement("div");
        group.className = "wx-editor-btn-group";

        // create trigger button
        const btn = document.createElement("button");
        btn.className = "wx-editor-btn dropdown-toggle";
        btn.type = "button";
        btn.title = webexpress.webui.I18N.translate("webexpress.webui:editor.insert.emoji");
        btn.setAttribute("aria-label", btn.title);
        btn.innerHTML = `<i class="${webexpress.webui.IconSet.resolve("smile")}"></i>`;

        btn.setAttribute("aria-expanded", "false");

        // create dropdown content
        const dropdown = this._createDropdown(editor);

        group.appendChild(btn);
        group.appendChild(dropdown);

        webexpress.webui.NativeMenu.bind(btn, dropdown);
        return group;
    },

    /**
     * Representative glyph shown on each category tab.
     */
    _categoryIcons: {
        "Faces": "😀", "Hands": "👋", "Hearts": "❤️", "Animals": "🐶",
        "Food": "🍎", "Objects": "📱", "Symbols": "✅", "Nature": "🌸"
    },

    /**
     * Resolves the name a category is shown and searched under.
     * @param {string} category - emoji category key
     * @returns {string} the localized name
     */
    _categoryLabel: function(category) {
        return webexpress.webui.I18N.translate("webexpress.webui:editor.emoji.cat." + category.toLowerCase());
    },

    /**
     * Describes an emoji in the page's language.
     * @param {string} emoji - the emoji character
     * @returns {string} the localized name, with its synonyms
     */
    _label: function(emoji) {
        return webexpress.webui.I18N.translate("webexpress.webui:editor.emoji.name." + emoji);
    },

    /**
     * Finds emojis by name or character. The english names count in every language, because they
     * are what authors know from the short codes of other applications.
     * @param {string} text - search text
     * @returns {Array<string>} the matching emojis, each once
     */
    find: function(text) {
        const query = text.toLowerCase();
        return [...new Set(Object.values(this._emojis).flat())].filter(emoji => emoji.includes(query) ||
            this._label(emoji).toLowerCase().includes(query) ||
            webexpress.webui.I18N.translate("webexpress.webui:editor.emoji.name." + emoji, "en").toLowerCase().includes(query));
    },

    /**
     * Builds the dropdown menu containing search, category tabs and emoji grid.
     * @param {object} editor - the editor instance
     * @returns {HTMLElement} dropdown menu element
     */
    _createDropdown: function(editor) {
        const menu = document.createElement("div");
        menu.className = "dropdown-menu shadow wx-emoji-picker";

        // sticky search bar
        const searchWrap = document.createElement("div");
        searchWrap.className = "wx-emoji-search-wrap";

        const searchIcon = document.createElement("i");
        searchIcon.className = webexpress.webui.IconSet.resolve("search") + " wx-emoji-search-icon";
        searchWrap.appendChild(searchIcon);

        const searchInput = document.createElement("input");
        searchInput.type = "text";
        // an id rather than a name: the toolbar sits inside the form, and a named field would be posted with it
        searchInput.id = editor._uiContainer.id + "-emoji-search";
        searchInput.autocomplete = "off";
        searchInput.className = "wx-emoji-search";
        searchInput.placeholder = webexpress.webui.I18N.translate("webexpress.webui:editor.emoji.search");
        searchInput.setAttribute("aria-label", webexpress.webui.I18N.translate("webexpress.webui:editor.emoji.search.label"));
        searchWrap.appendChild(searchInput);
        menu.appendChild(searchWrap);

        // category tabs (icon based)
        const tabs = document.createElement("div");
        tabs.className = "wx-emoji-tabs";

        // scrollable content with a sticky category title
        const content = document.createElement("div");
        // the shared scroll region keeps the menu itself from scrolling a second time
        content.className = "wx-emoji-content wx-dropdown-scroll";

        const title = document.createElement("div");
        title.className = "wx-emoji-cat-title";
        content.appendChild(title);

        const grid = document.createElement("div");
        grid.className = "wx-emoji-grid";
        content.appendChild(grid);

        const categories = Object.keys(this._emojis);
        const selectCategory = (category, tabBtn) => {
            searchInput.value = "";
            tabs.querySelectorAll(".wx-emoji-tab").forEach(b => b.classList.remove("active"));
            if (tabBtn) {
                tabBtn.classList.add("active");
            }
            this._renderCategory(title, grid, category, editor, menu);
            content.scrollTop = 0;
        };

        categories.forEach((category, index) => {
            const tab = document.createElement("button");
            tab.type = "button";
            tab.className = "wx-emoji-tab";
            tab.textContent = this._categoryIcons[category] || (this._emojis[category][0] || "•");
            tab.dataset.category = category;
            tab.title = this._categoryLabel(category);
            tab.setAttribute("aria-label", tab.title);

            if (index === 0) {
                tab.classList.add("active");
                this._renderCategory(title, grid, category, editor, menu);
            }

            tab.addEventListener("click", () => selectCategory(category, tab));
            tabs.appendChild(tab);
        });

        // wire search input
        searchInput.addEventListener("input", () => {
            const query = searchInput.value.trim().toLowerCase();
            if (query.length === 0) {
                const activeTab = tabs.querySelector(".wx-emoji-tab.active") || tabs.querySelector(".wx-emoji-tab");
                const cat = activeTab ? activeTab.dataset.category : categories[0];
                this._renderCategory(title, grid, cat, editor, menu);
            } else {
                this._renderSearchResults(title, grid, query, editor, menu);
            }
        });
        searchInput.addEventListener("click", (e) => e.stopPropagation());

        menu.appendChild(tabs);
        menu.appendChild(content);

        // keep the dropdown open while interacting inside it
        menu.addEventListener("click", (e) => e.stopPropagation());

        return menu;
    },

    /**
     * Renders search results matching the query across all categories.
     * @param {HTMLElement} title - the category title element
     * @param {HTMLElement} grid - the emoji grid element
     * @param {string} query - lowercase search query
     * @param {object} editor - the editor instance
     * @param {HTMLElement} menu - dropdown menu element
     */
    _renderSearchResults: function(title, grid, query, editor, menu) {
        grid.innerHTML = "";
        title.textContent = webexpress.webui.I18N.translate("webexpress.webui:editor.emoji.search.label");

        const categories = Object.keys(this._emojis).filter(category => this._categoryLabel(category).toLowerCase().startsWith(query));
        const found = new Set([...this.find(query), ...categories.flatMap(category => this._emojis[category])]);
        found.forEach(emoji => grid.appendChild(this._createEmojiButton(emoji, editor, menu)));

        if (!found.size) {
            const msg = document.createElement("div");
            msg.className = "wx-emoji-empty";
            msg.textContent = webexpress.webui.I18N.translate("webexpress.webui:editor.emoji.notfound");
            grid.appendChild(msg);
        }
    },

    /**
     * Renders a grid of emojis for the given category.
     * @param {HTMLElement} title - the category title element
     * @param {HTMLElement} grid - the emoji grid element
     * @param {string} category - emoji category key
     * @param {object} editor - the editor instance
     * @param {HTMLElement} menu - dropdown menu element (used to close dropdown)
     */
    _renderCategory: function(title, grid, category, editor, menu) {
        grid.innerHTML = "";
        title.textContent = this._categoryLabel(category);
        this._emojis[category].forEach(emoji => {
            grid.appendChild(this._createEmojiButton(emoji, editor, menu));
        });
    },

    /**
     * Creates a single emoji button element.
     * @param {string} emoji - the emoji character
     * @param {object} editor - the editor instance
     * @param {HTMLElement} menu - dropdown menu element
     * @returns {HTMLElement} the button element
     */
    _createEmojiButton: function(emoji, editor, menu) {
        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = "wx-emoji-btn";
        btn.textContent = emoji;

        const name = this._label(emoji);
        btn.title = name;
        btn.setAttribute("aria-label", name);

        // keep the editor caret alive so the emoji is inserted at the cursor
        btn.addEventListener("mousedown", (e) => {
            e.preventDefault();
            if (typeof editor._saveCurrentSelection === "function") {
                editor._saveCurrentSelection();
            }
        });

        btn.addEventListener("click", () => {
            editor.execCommand("insertText", emoji);
            webexpress.webui.NativeMenu.hide(menu);
        });

        return btn;
    }
});