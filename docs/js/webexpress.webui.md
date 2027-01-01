![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# webexpress.webui.js

The file `webexpress.webui.js` is the core of the WebExpress.WebUI JavaScript framework. It defines the central infrastructure for managing UI controls, registering actions, handling events, and providing shared services such as internationalization and syntax highlighting. All classes and singletons live under the `webexpress.webui` namespace.

## Overview

|Class / Singleton                   |Type      |Description
|------------------------------------|----------|----------------------------------------------------------
|`webexpress.webui.Controller`       |Singleton |Central controller that monitors the DOM, manages control instances, and delegates actions.
|`webexpress.webui.FilterRegistry`   |Singleton |Manages client-side quick-filter state with group constraints and localStorage persistence.
|`webexpress.webui.I18N`             |Singleton |Internationalization helper for translations with automatic language detection.
|`webexpress.webui.Syntax`           |Singleton |Registry for language-specific syntax-highlighting configurations.
|`webexpress.webui.Actions`          |Singleton |Dynamic registry for action plugins that can be extended from external files.
|`webexpress.webui.EditorPlugins`    |Singleton |Registry for WYSIWYG editor plugins with priority-based ordering.
|`webexpress.webui.EditorAddOns`     |Singleton |Registry for editor add-ons that can be inserted via the editor plugin.
|`webexpress.webui.EditorShortcuts`  |Singleton |Registry for editor slash commands and inline triggers.
|`webexpress.webui.DialogPanels`     |Singleton |Registry for modal dialog panel definitions.
|`webexpress.webui.DashboardWidgets` |Singleton |Registry for dashboard widget definitions.
|`webexpress.webui.TableTemplates`   |Singleton |Registry for table cell renderer templates.
|`webexpress.webui.IconSet`          |Singleton |Resolves an icon reference - a symbolic name, a class string or a legacy FontAwesome class - to the CSS classes of the active icon set.
|`webexpress.webui.Transport`        |Singleton |The one door of the controls to the network: one result contract for every request, and an adapter an application installs in place of plain `fetch`.
|`webexpress.webui.Ctrl`             |Class     |Abstract base class for all UI controls.
|`webexpress.webui.MenuCtrl`         |Class     |Base class for controls with native anchored popover menus.
|`webexpress.webui.Event`            |Class     |Utility class that defines all event name constants.

## Controller

The `Controller` is a singleton that monitors changes in the DOM via a `MutationObserver` and automatically creates instances of registered control classes when matching elements appear. It also handles the delegation of primary and secondary actions and manages fullscreen toggling.

### Methods

|Method                                             |Description
|---------------------------------------------------|------------------------------------------------------------------
|`registerClass(selector, ClassConstructor)`        |Registers a class constructor for a CSS selector. When the DOM contains an element with this selector as a class, an instance of the class is created automatically.
|`createInstances(element)`                         |Creates instances for new DOM elements (depth-first). Called automatically by the MutationObserver.
|`createInstanceByClassType(classType, element)`    |Creates an instance from a registered class type and binds it to the given element. Returns the instance or `null`.
|`removeInstances(element)`                         |Removes instances for removed DOM elements and their descendants.
|`getInstance(selector, ClassConstructor?)`         |Retrieves an instance by CSS selector. Optionally restricts to a specific class constructor.
|`getInstanceByElement(element, ClassConstructor?)` |Retrieves an instance by DOM element reference.
|`getClosestInstance(element, ClassConstructor?)`   |Traverses up the DOM tree from the given element and returns the closest control instance.
|`toggleFullscreen(el)`                             |Toggles CSS-based fullscreen state for the provided element.
|`toggleNativeFullscreen(el)`                       |Toggles native browser fullscreen for the provided element.

### Declarative Action Binding

HTML elements can trigger registered actions via `data-wx-primary-action` (click) and `data-wx-secondary-action` (dblclick) attributes. The Controller resolves the action name from the `webexpress.webui.Actions` registry and invokes the corresponding `execute` callback. Additional parameters are passed through arbitrary `data-wx-{prefix}-*` attributes.

```html
<!-- primary action triggers on click -->
<button data-wx-primary-action="modal"
        data-wx-primary-target="#myModal"
        data-wx-primary-uri="/api/data"
        data-wx-primary-size="lg">
    Open Modal
</button>

<!-- secondary action triggers on double-click -->
<tr data-wx-secondary-action="frame"
    data-wx-secondary-target="#detailFrame"
    data-wx-secondary-uri="/details/42">
    ...
</tr>
```

An element that carries a primary action is operable by keyboard. The browser provides that for a button and for a link with an address. For a link without one and for a tile card (`.wx-tile-card`) the Controller adds it: a tab stop, the role `button` (`menuitem` inside a menu), and the keys Enter and Space, which run the action like a click. An element with a `tabindex` of its own and a card that holds focusable controls are left as they are.

### Start and Return of the Focus

`webexpress.webui.FocusEntry` puts the focus where a user starts in a region whose content may still be loading, such as a dialog or the step of a wizard. It takes the first field that is visible and enabled, and the element its fallback names when there is none. A field that arrives later still takes the focus, until the user presses a key or clicks. `ModalCtrl` and `RestWizardCtrl` use it, so their content must not move the focus itself.

```javascript
const entry = new webexpress.webui.FocusEntry(region, () => region.querySelector("button"));
entry.begin();
// when the region is closed or replaced
entry.end();
```

### Dismiss Actions

Dismiss actions are handled directly by the Controller, independently of the Actions registry:

|Attribute                             |Description
|--------------------------------------|---------------------------------------------------------
|`data-wx-dismiss="fullscreen"`        |Exits CSS-based fullscreen on click.
|`data-wx-dismiss="native-fullscreen"` |Exits native browser fullscreen on click.

### Data Binding

The `data-wx-bind` attribute connects a UI element to event-driven data sources. Binds are registered
as plugins in `webexpress.webui.Binds` (see [Binds](#binds)) and can be freely extended.

| Bind Type  | Description
|------------|------------------------------------------------------------
| `search`   | Listens for `CHANGE_FILTER_EVENT` on the source element and calls `instance.search(query, searchType)`.
| `paging`   | Listens for `CHANGE_PAGE_EVENT` on the source element and calls `instance.paging(page)`.
| `filter`   | Listens for global `CHANGE_FILTER_EVENT` and calls `instance.filter(activeFilters)`.
| `darkmode` | Syncs icon and text of the element to the current dark-mode state.
| `hide`     | Hides the element (or its enclosing `fieldset.wx-form-group`) when the source value matches.
| `disable`  | Disables the element (or its enclosing `fieldset.wx-form-group`) when the source value matches.
| `show`     | Calls `instance.show()` on the bound control when the source raises `SELECT_ITEM_EVENT` (configurable). Primary use case: re-open a dismissed [`PanelDismissibleCtrl`](panel.dismissible.md) on list / tile / tree selection. It also starts the rings of an [`AttentionCtrl`](attention.md).

```html
<div id="myTable"
     class="wx-webui-table"
     data-wx-bind="search, quickbar"
     data-wx-source-search="#searchBox">
</div>
```

## Actions

The `Actions` singleton provides a dynamic registry for action plugins. Actions are loaded from external files (e.g., `action/default.js`) and can be freely extended without modifying the framework core.

### Methods

| Method                          | Description
|---------------------------------|--------------------------------------------------------------
| `register(name, definition)`    | Registers an action under the given name. The definition must contain an `execute` function.
| `get(name)`                     | Returns the action definition for the given name, or `null`.
| `has(name)`                     | Returns `true` if an action is registered under the given name.
| `getAll()`                      | Returns an array of all registered action names.
| `unregister(name)`              | Removes the action registered under the given name.
| `clear()`                       | Removes all registered actions.

### Action Definition Contract

```javascript
webexpress.webui.Actions.register("my-action", {
    /**
     * Called when the action is triggered (click for primary, dblclick for secondary).
     * @param {HTMLElement} element - The element that triggered the action.
     * @param {string} prefix - "primary" or "secondary".
     * @param {object} controller - The Controller singleton.
     * @param {Event} event - The original DOM event.
     */
    execute: function (element, prefix, controller, event) {
        // action logic
    },

    /**
     * Optional one-time initialization hook, called once per element binding.
     * @param {HTMLElement} element - The bound element.
     * @param {string} prefix - "primary" or "secondary".
     * @param {object} controller - The Controller singleton.
     */
    init: function (element, prefix, controller) {
        // setup logic (e.g., aria attributes)
    }
});
```

### Built-in Actions

The following actions are registered in `action/default.js`:

|Action Name         |Description                                               |Supported Attributes
|--------------------|----------------------------------------------------------|-------------------------------------
|`modal`             |Shows a modal dialog instance.                            |`target`, `uri`, `size`
|`frame`             |Sets the URI on a frame control instance.                 |`target`, `uri`
|`split`             |Toggles the side pane of a split control.                 |`target`
|`fullscreen`        |Toggles CSS-based fullscreen for the target element.      |`target`
|`native-fullscreen` |Toggles native browser fullscreen for the target element. |`target`
|`filter`            |Toggles a quick-filter in the `FilterRegistry`.           |_(uses element ID)_

### Example: Registering a Custom Action

```javascript
// file: action/custom.js
webexpress.webui.Actions.register("redirect", {
    execute: function (element, prefix, controller, event) {
        event.preventDefault();
        const uri = element.getAttribute("data-wx-" + prefix + "-uri");
        if (uri) {
            window.location.href = uri;
        }
    }
});
```

```html
<a data-wx-primary-action="redirect"
   data-wx-primary-uri="/dashboard">
    Go to Dashboard
</a>
```

## Binds

The `Binds` singleton provides a dynamic registry for bind plugins. Binds are loaded from external
files (e.g., `bind/default.js`) and can be freely extended without modifying the framework core.
Each bind is established once per element when the `data-wx-bind` attribute is processed.

### Methods

|Method                       |Description
|-----------------------------|--------------------------------------------------------------
|`register(name, definition)` |Registers a bind under the given name. The definition must contain a `bind` function.
|`get(name)`                  |Returns the bind definition for the given name, or `null`.
|`has(name)`                  |Returns `true` if a bind is registered under the given name.
|`getAll()`                   |Returns an array of all registered bind names.
|`unregister(name)`           |Removes the bind registered under the given name.
|`clear()`                    |Removes all registered binds.

### Bind Definition Contract

```javascript
webexpress.webui.Binds.register("my-bind", {
    /**
     * Called once when the binding is established for an element.
     * @param {HTMLElement} element    - The element carrying all data-wx-bind-* attributes.
     * @param {object}      controller - The Controller singleton.
     */
    bind: function (element, controller) {
        // setup logic: attach event listeners, read data-wx-bind-* attributes, etc.
    }
});
```

### Built-in Binds

The following binds are registered in `bind/default.js`:

|Bind Name   |Source Attribute         |Extra Attributes                   | Description
|------------|-------------------------|-----------------------------------|--------------------------------------------
|`search`    |`data-wx-source-search`  |–                                  | Forwards `CHANGE_FILTER_EVENT` → `instance.search(query, searchType)`.
|`paging`    |`data-wx-source-paging`  |–                                  | Forwards `CHANGE_PAGE_EVENT` → `instance.paging(page)`.
|`filter`    |–                        |–                                  | Reacts to global `CHANGE_FILTER_EVENT` → `instance.filter(activeFilters)`.
|`darkmode`  |–                        |`data-wx-bind-icon-light`, `data-wx-bind-icon-dark`, `data-wx-bind-text-light`, `data-wx-bind-text-dark` | Syncs icon and text to the current dark-mode state.
|`hide`      |`data-wx-source-hide`    |`data-wx-bind-value-hide`          | Hides the element (or `fieldset.wx-form-group`) when the source value equals the trigger value.
|`disable`   |`data-wx-source-disable` |`data-wx-bind-value-disable`       | Disables the element (or `fieldset.wx-form-group`) when the source value equals the trigger value.

#### `hide` bind — conditional visibility

When the source element's value equals `data-wx-bind-value-hide` the target gains the `d-none` class
and `aria-hidden="true"`. If the bound element is inside a `fieldset.wx-form-group` the whole
fieldset is toggled so the label and help text are hidden together with the input.

```html
<!-- hide the second field when the type selector is set to "internal" -->
<select id="type">
  <option value="external">External</option>
  <option value="internal">Internal</option>
</select>

<input id="url"
       type="text"
       data-wx-bind="hide"
       data-wx-source-hide="#type"
       data-wx-bind-value-hide="internal">
```

#### `disable` bind — conditional disabling

When the source element's value equals `data-wx-bind-value-disable` the target gains `disabled=true`
and `aria-disabled="true"`. For a `fieldset.wx-form-group` the native `disabled` attribute is set,
which automatically propagates to all descendant form controls.

```html
<!-- disable the email field when "no notification" is chosen -->
<select id="notify">
  <option value="yes">Yes</option>
  <option value="no">No</option>
</select>

<input id="email"
       type="email"
       data-wx-bind="disable"
       data-wx-source-disable="#notify"
       data-wx-bind-value-disable="no">
```

Both binds can be combined on the same element:

```html
<input id="email"
       type="email"
       data-wx-bind="hide, disable"
       data-wx-source-hide="#showEmail"
       data-wx-bind-value-hide="false"
       data-wx-source-disable="#notify"
       data-wx-bind-value-disable="no">
```

#### C# usage

The corresponding C# classes `BindHide` and `BindDisable` emit the required attributes automatically:

```csharp
// hide the field when the source value equals "internal"
Bind = new Binding().Add(new BindHide { Source = "type", Value = "internal" });

// disable the field when the source value equals "no"
Bind = new Binding().Add(new BindDisable { Source = "notify", Value = "no" });

// combine both on one element
Bind = new Binding()
    .Add(new BindHide    { Source = "showEmail", Value = "false" })
    .Add(new BindDisable { Source = "notify",    Value = "no" });
```

### Example: Registering a Custom Bind

```javascript
// file: bind/custom.js
webexpress.webui.Binds.register("highlight", {
    bind: function (element) {
        const sourceElement = document.querySelector(
            element.getAttribute("data-wx-source-highlight")
        );
        if (!sourceElement) return;

        const color = element.getAttribute("data-wx-bind-highlight-color") || "yellow";

        const sync = () => {
            element.style.backgroundColor =
                sourceElement.value.trim() !== "" ? color : "";
        };

        sync();
        sourceElement.addEventListener("input", sync);
    }
});
```

```html
<input id="name" type="text">
<div data-wx-bind="highlight"
     data-wx-source-highlight="#name"
     data-wx-bind-highlight-color="lightblue">
    I turn blue when the name field is filled.
</div>
```

The `Actions` singleton provides a dynamic registry for action plugins. Actions are loaded from external files (e.g., `action/default.js`) and can be freely extended without modifying the framework core.

### Methods

|Method                       |Description
|-----------------------------|--------------------------------------------------------------
|`register(name, definition)` |Registers an action under the given name. The definition must contain an `execute` function.
|`get(name)`                  |Returns the action definition for the given name, or `null`.
|`has(name)`                  |Returns `true` if an action is registered under the given name.
|`getAll()`                   |Returns an array of all registered action names.
|`unregister(name)`           |Removes the action registered under the given name.
|`clear()`                    |Removes all registered actions.

### Action Definition Contract

```javascript
webexpress.webui.Actions.register("my-action", {
    /**
     * Called when the action is triggered (click for primary, dblclick for secondary).
     * @param {HTMLElement} element - The element that triggered the action.
     * @param {string} prefix - "primary" or "secondary".
     * @param {object} controller - The Controller singleton.
     * @param {Event} event - The original DOM event.
     */
    execute: function (element, prefix, controller, event) {
        // action logic
    },

    /**
     * Optional one-time initialization hook, called once per element binding.
     * @param {HTMLElement} element - The bound element.
     * @param {string} prefix - "primary" or "secondary".
     * @param {object} controller - The Controller singleton.
     */
    init: function (element, prefix, controller) {
        // setup logic (e.g., aria attributes)
    }
});
```

### Built-in Actions

The following actions are registered in `action/default.js`:

|Action Name         |Description                                               |Supported Attributes
|--------------------|----------------------------------------------------------|-------------------------------------
|`modal`             |Shows a modal dialog instance.                            |`target`, `uri`, `size`
|`frame`             |Sets the URI on a frame control instance.                 |`target`, `uri`
|`split`             |Toggles the side pane of a split control.                 |`target`
|`fullscreen`        |Toggles CSS-based fullscreen for the target element.      |`target`
|`native-fullscreen` |Toggles native browser fullscreen for the target element. |`target`
|`filter`            |Toggles a quick-filter in the `FilterRegistry`.           |_(uses element ID)_

### Example: Registering a Custom Action

```javascript
// file: action/custom.js
webexpress.webui.Actions.register("redirect", {
    execute: function (element, prefix, controller, event) {
        event.preventDefault();
        const uri = element.getAttribute("data-wx-" + prefix + "-uri");
        if (uri) {
            window.location.href = uri;
        }
    }
});
```

```html
<a data-wx-primary-action="redirect"
   data-wx-primary-uri="/dashboard">
    Go to Dashboard
</a>
```

## FilterRegistry

The `FilterRegistry` singleton manages client-side quick-filter state. It supports group constraints, exclusive filters, reset filters, and persists state to localStorage.

### Methods

|Method                     |Description
|---------------------------|--------------------------------------------------------------
|`registerFilters(filters)` |Registers an array of filter definitions.
|`init()`                   |Initializes state from localStorage and broadcasts the initial state.
|`activate(id)`             |Activates a filter by ID, enforcing group exclusivity constraints.
|`deactivate(id)`           |Deactivates a filter by ID.
|`toggle(id)`               |Toggles the state of a filter.
|`clearGroup(group)`        |Clears all active filters within a specific group.
|`clearAll()`               |Clears all currently active filters.
|`getActiveFilters()`       |Returns an array of all currently active filter IDs.
|`getFilterConfig(id)`      |Returns the configuration for a specific filter ID.
|`getAllKnownFilters()`     |Returns all registered filter configurations.

### Filter Definition

Each filter object supports the following properties:

|Property    |Type      |Description
|------------|----------|-----------------------------------------------
|`id`        |`string`  |Unique identifier for the filter.
|`name`      |`string`  |Display name for the filter.
|`group`     |`string`  |Optional group name for mutual exclusion.
|`exclusive` |`boolean` |When `true`, activating this filter deactivates other filters in the same group.
|`reset`     |`boolean` |When `true`, activating this filter clears all other filters in its group.

## I18N

The `I18N` singleton provides internationalization support with module-scoped translation keys. The language
follows the `lang` attribute the server renders on `<html>` (the request culture, which the user may have chosen
with `?lang=`), so client texts match the server-rendered page; the browser language is only the fallback when the
attribute is missing. Format dates and numbers with `I18N.locale`, the language with the region the page names (`en-GB`), rather than
`undefined` for the same reason.

### Methods

|Method                           |Description
|---------------------------------|--------------------------------------------------------------
|`register(lang, module, values)` |Registers a key-value map of translations for a language and module.
|`setLanguage(language)`          |Sets the current language code.
|`translate(key)`                 |Returns the translated text for a `module:key`, falling back to English and then to the key itself. A value without a module is returned unchanged.

### Usage

```javascript
// register translations
webexpress.webui.I18N.register("en", "myapp", {
    "greeting": "Hello",
    "farewell": "Goodbye"
});

webexpress.webui.I18N.register("de", "myapp", {
    "greeting": "Hallo",
    "farewell": "Auf Wiedersehen"
});

// retrieve translation with module prefix
const text = webexpress.webui.I18N.translate("myapp:greeting"); // "Hello" or "Hallo"
```

Within controls that extend `Ctrl`, use the built-in `_i18n` helper:

```javascript
const label = this._i18n("webexpress.webui:calendar.may", "May");
```

## Transport

A control that talks to a server - the frame loading a page, the modal form submitting, the inline
editor storing a value, the upload - never calls `fetch` itself. It asks the `Transport`, and the
transport answers with one result shape whatever happened. A request never rejects: an abort, a
network failure and a refused status are all results, so a control has one path to write and
nothing to catch.

```javascript
const result = await webexpress.webui.Transport.request("/api/thing", { method: "POST", body: json });
// { ok, status, data, error, response, contentType }
//   ok          true on a 2xx answer
//   data        the body: the parsed json for application/json, { text } for anything else,
//               on success and failure alike - a refused form still carries the page it answered with
//   error       null, or { kind, status, message, retriable } with kind "http" | "network" | "parse" | "abort"
```

### Methods

|Method                          |Description
|--------------------------------|--------------------------------------------------------------
|`request(url, init)`            |Performs a request; `init` is the fetch init (method, headers, body, signal, credentials).
|`upload(url, body, options)`    |Uploads a body with progress: `options.onProgress(percent)`, `options.signal`, `options.method`.
|`use(adapter)`                  |Installs an adapter; `null` restores the built-in one.
|`builtIn`                       |The built-in adapter, for an installed adapter that wraps rather than replaces it.
|`fail(kind, status, message, retriable)` |Builds a failed result in the contract's shape.

### The adapter

The built-in adapter (`webexpress.webui.FetchTransport`) is plain `fetch`, with `XMLHttpRequest`
for uploads because only that reports progress. It announces every non-abort failure on the
document as `webexpress.webui.transport.error`, so a page without a service layer still sees
its failures in one place.

An application replaces it to route the controls' requests through its own layer. That is what
keeps the WebUI independent of any application: it knows an adapter with a `request` method and
an optional `upload`, nothing more. WebExpress.WebApp installs its service layer this way, so a
frame or a dialog on a WebApp page reports on the same error channel as every data control:

```javascript
webexpress.webui.Transport.use({
    intercepts: true,
    request: (url, init) => webexpress.webapp.ServiceRegistry.request(url, init),
    upload: (url, body, options) => webexpress.webui.Transport.builtIn.upload(url, body, { ...options, report: false })
});
```

A concern that belongs to every request goes in a middleware rather than into an adapter, so
an application's adapter and the concern do not have to know each other.
`intercept(middleware)` installs `middleware(next, url, init)`. It answers with the result
shape, and `next(url, init)` hands the request on, so it can be called again to send the
request once more. The confirmation of privileged actions (`webexpress.webui.Elevation`, see
[Elevation](elevation.md)) is such a middleware.

A network layer that sends requests of its own, not through `request()`, hands its sending to
`through(url, init, send)`. That way the middlewares see those requests as well. The WebApp
service layer does this for every query and write of its data controls. Its adapter declares
`intercepts: true`, so a request of a WebUI control does not pass the middlewares twice.

## Syntax

The `Syntax` singleton manages registration and retrieval of syntax-highlighting configurations for different programming languages.

### Methods

|Method                              |Description
|------------------------------------|--------------------------------------------------------------
|`register(language, alias, syntax)` |Registers a syntax configuration for a language and optional alias.
|`get(language)`                     |Returns the syntax configuration for a language, or `null`.

### Usage

```javascript
webexpress.webui.Syntax.register("javascript", "js", {
    keywords: ["const", "let", "var", "function", "return"],
    types: ["string", "number", "boolean"],
    // ...
});

const config = webexpress.webui.Syntax.get("js"); // same as get("javascript")
```

## EditorPlugins

The `EditorPlugins` singleton is a priority-based registry for WYSIWYG editor plugins. Each plugin can provide lifecycle hooks for toolbar creation, content change handling, and context menus.

### Methods

|Method                                 |Description
|---------------------------------------|--------------------------------------------------------------
|`register(name, definition)`           |Registers a plugin with default position (10).
|`register(name, position, definition)` |Registers a plugin with an explicit position for ordering.
|`getAll()`                             |Returns all plugin definitions sorted by position.

### Plugin Definition

```javascript
webexpress.webui.EditorPlugins.register("my-plugin", 500, {
    init: function (editor) { },
    createToolbar: function (editor) { return document.createElement("div"); },
    onContentChange: function (editor) { },
    getContextMenuItems: function (editor, target) { return []; }
});
```

## EditorAddOns

The `EditorAddOns` singleton manages editor add-ons that can be inserted into content via the editor add-ons plugin.

### Methods

|Method                     |Description
|---------------------------|--------------------------------------------------------------
|`register(id, definition)` |Registers an add-on with properties like `label`, `icon`, `category`, and `renderer`.
|`get(id)`                  |Returns the add-on definition, or `undefined`.
|`getAll()`                 |Returns all registered add-on definitions.
|`unregister(id)`           |Removes an add-on. Returns `true` if removed.
|`clear()`                  |Clears all registered add-ons.

## DialogPanels

The `DialogPanels` singleton stores panel definitions by a modal key. Multiple panels can be registered under the same key.

### Methods

|Method                      |Description
|----------------------------|--------------------------------------------------------------
|`register(modalKey, panel)` |Registers a panel definition under a modal key.
|`get(modalKey)`             |Returns all panel definitions for a key (shallow copies).
|`unregister(modalKey)`      |Removes all panels registered under a key.
|`clear()`                   |Clears the entire registry.

## DashboardWidgets

The `DashboardWidgets` singleton manages dashboard widget definitions. The `DashboardCtrl` looks a widget up by id to render its card and, when the board is configurable, to build its settings form. Which widget types a board may *add* is decided by the server (`availableWidgets` in the REST payload), not by the registry.

### Methods

|Method                     |Description
|---------------------------|--------------------------------------------------------------
|`register(id, definition)` |Registers a widget with a unique ID and definition.
|`get(id)`                  |Returns the widget definition, or `null`.
|`getAll()`                 |Returns all registered widget definitions.

### Definition

|Field          |Description
|---------------|--------------------------------------------------------------
|`title`        |Display title (usually an i18n string).
|`icon`         |Symbolic icon name shown in the header and the add menu.
|`description`  |Optional line shown under the add-menu entry.
|`removable`    |`false` hides the **Delete** entry for this type (default `true`).
|`configurable` |`false` hides the **Settings** entry for this type (default `true`).
|`settings`     |Optional array of settings fields appended to the settings dialog after the shared name and color.
|`queryable`    |`true` (or a function of the widget returning `true`) when the widget follows the search box and the quickbar bound to the board; see *Query* below.
|`render`       |`function(container, data, query)` that builds the widget body. `data.title` / `data.color` carry the name and accent, `data.params` the persisted settings, `query` the board's current query.

Each `settings` field is `{ key, label, type, default? }` with `type` one of `text`, `number` (`min` / `max` / `step`), `select` (`options: [{ value, label }]`), `checkbox` or `color`. Edited values are written back into the widget's `params` as strings.

```javascript
webexpress.webui.DashboardWidgets.register("widget_scrum_velocity", {
    title: webexpress.webui.I18N.translate("webexpress.webapp:dashboard.widget.scrum_velocity.title"),
    icon: "chart-column",
    settings: [
        { key: "maxSprints", label: "Number of sprints", type: "number", min: 1, max: 20, default: "6" }
    ],
    render: function (container, data) {
        // data.params.maxSprints, data.title, data.color …
    }
});
```

### Query

A board takes the term of a search box and the selection of a quickbar through the standard binds (`BindSearch`, `BindQuickbar`): `DashboardCtrl` offers `search(term, type)` and `filter(filters)` and keeps the result as its `query`:

|Field        |Description
|-------------|--------------------------------------------------------------
|`search`     |The term or expression of the search box, `""` when empty.
|`searchType` |`basic` for a plain term, `wql` for an expression.
|`filters`    |The active quickfilter ids, sorted. Until the quickbar names them, they are read from the filter registry of the board's scope.
|`revision`   |Counts the changes; a repeated selection (the definition of an active filter changed) has a new revision.

Every renderer receives the query as its third argument. When it changes, the board empties the bodies of the **queryable** widgets and calls their `render` again; other widgets and the rest of the board stay. The board carries the class `wx-dashboard-queryable` while it holds a queryable widget and each such card `wx-dashboard-widget-queryable`, so a page can show its query surface only while there is something it would narrow (`.host:not(:has(.wx-dashboard-queryable)) .search { display: none; }`). What the query means is the widget's business: it typically sends it along when it asks the server for its content.

```javascript
webexpress.webui.DashboardWidgets.register("widget_open_tickets", {
    title: "Open tickets",
    queryable: true,
    render: function (container, data, query) {
        // ask the server for the tickets matching query.search / query.filters
    }
});
```

See the [DashboardCtrl](../../../WebExpress.WebApp/docs/js/dashboard.md) documentation for the board menus, the column and widget "…" menus and the REST contract.

## TableTemplates

The `TableTemplates` singleton provides a central registry for table cell renderer templates. Each template is a function that receives cell data and returns a DOM node or string.

### Methods

|Method                                        |Description
|----------------------------------------------|--------------------------------------------------------------
|`register(type, rendererFn, defaultOptions?)` |Registers a renderer function for a cell type (e.g., `"date"`, `"currency"`).
|`get(type)`                                   |Returns `{ fn, options }` for the given type, or `null`.
|`has(type)`                                   |Returns `true` if a renderer is registered for the type.
|`unregister(type)`                            |Removes a renderer by type.
|`clear()`                                     |Clears the entire registry.

### Usage

```javascript
webexpress.webui.TableTemplates.register("currency", function (val, table, row, cell, name, opts) {
    const span = document.createElement("span");
    span.textContent = parseFloat(val).toFixed(opts.decimals || 2) + " " + (opts.symbol || "€");
    return span;
}, { decimals: 2, symbol: "€" });
```

## IconSet

The `IconSet` singleton turns an icon reference into the CSS classes that draw it.
The framework ships one set - the light set - whose drawings live under
`Assets/icons` and are applied as CSS masks by `webexpress.webui.icon.css`.

An icon is identified by its **symbolic name**, which is the file name of its
drawing without the extension: `"anchor"`, `"calendar-day"`, `"user-pen"`.
Resolving `"anchor"` yields the class pair `wx-icon-light wx-icon-light-anchor`;
the first class carries the mask geometry and the sizing, the second selects the
drawing.

`resolve` also accepts a string that is already a resolved class pair, and a
legacy FontAwesome class such as `"fas fa-calendar-days"`. The latter is kept on
purpose: such strings survive in stored dashboards, add-on definitions and other
user data written before the set changed, and are mapped onto the current name
(here, `calendar`).

### Methods

|Method            |Description
|------------------|--------------------------------------------------------------
|`resolve(icon)`   |Returns the CSS class string for an icon reference - a symbolic name, an already resolved class string, or a legacy FontAwesome class. Returns `""` for an empty reference.

### Usage from controls

Controls should not build class names themselves - the inherited `_iconClass()`
helper on [`Ctrl`](#ctrl) forwards to the singleton:

```javascript
const xmark = document.createElement("i");
xmark.className = this._iconClass("xmark");
// -> "wx-icon-light wx-icon-light-xmark"
```

Stand-alone code (binds, utilities) calls the singleton directly:

```javascript
const moonIcon = webexpress.webui.IconSet.resolve("moon");
```

Anything that builds a whole icon element should go through
[`Icon.create`](#icon) instead, which resolves the reference itself and decides
between an `<i>` and an `<img>`.

## Ctrl

The `Ctrl` class is the abstract base class for all WebExpress.WebUI controls. It provides common lifecycle methods and utility functions. It cannot be instantiated directly.

### Methods

|Method                          |Description
|--------------------------------|--------------------------------------------------------------
|`render()`                      |Renders the control. Must be implemented in the derived class.
|`update()`                      |Updates the control. By default calls `render()`.
|`destroy()`                     |Destroys the control and performs cleanup.
|`_detachElement(element)`       |Detaches an element from the DOM while preserving event listeners.
|`_dispatch(type, detail)`       |Dispatches a custom event from the control's element.
|`_i18n(key, fallback)`          |Returns the translated text for an i18n key, or the fallback.
|`_isVisible()`                  |Returns `true` if the control's element is currently visible.
|`_iconClass(icon)`              |Resolves an icon reference to the CSS classes of the active icon set - see [IconSet](#iconset).

### Usage

```javascript
webexpress.webui.MyCtrl = class extends webexpress.webui.Ctrl {
    constructor(element) {
        super(element);
        this.render();
    }

    render() {
        this._element.innerHTML = "<p>" + this._i18n("myapp:hello", "Hello") + "</p>";
    }
}

// register the control for automatic instantiation
webexpress.webui.Controller.registerClass("wx-webui-myctrl", webexpress.webui.MyCtrl);
```

## NativeMenu and MenuCtrl

`NativeMenu.bind(anchor, menu, invoker = anchor)` assigns a unique CSS anchor, adds
`popover="auto"` to the menu and connects a button with `popovertarget`. The browser
handles the top layer, light dismissal, Escape and focus restoration. CSS owns all
placement through `anchor-name`, `position-anchor`, `position-area` and
`position-try-fallbacks: flip-block`.

`NativeMenu.show(menu)` and `NativeMenu.hide(menu)` serve keyboard navigation,
typeahead and selection commits using the native Popover API. They never measure
or move the menu. `MenuCtrl._initializeMenu(anchor, menu, invoker)` also publishes
`DROPDOWN_SHOW_EVENT` and `DROPDOWN_HIDDEN_EVENT` for native lifecycle changes.


## Event

The `Event` class defines all event name constants used across the framework. Use these constants when dispatching or listening for events.

### Constants

|Constant                  |Value                                   |Description
|--------------------------|----------------------------------------|---------------------------------------------
|`CHANGE_VISIBILITY_EVENT` |`webexpress.webui.change.visibility`    |Visibility of an element changed.
|`CLICK_EVENT`             |`webexpress.webui.click`                |An element was clicked.
|`DOUBLE_CLICK_EVENT`      |`webexpress.webui.dbclick`              |An element was double-clicked.
|`CHANGE_FILTER_EVENT`     |`webexpress.webui.change.filter`        |A filter state changed.
|`DROPDOWN_SHOW_EVENT`     |`webexpress.webui.dropdown.show`        |A dropdown menu was shown.
|`DROPDOWN_HIDDEN_EVENT`   |`webexpress.webui.dropdown.hidden`      |A dropdown menu was hidden.
|`CHANGE_FAVORITE_EVENT`   |`webexpress.webui.change.favorite`      |A favorite state changed.
|`COLUMN_REORDER_EVENT`    |`webexpress.webui.table.column.reorder` |Table columns were reordered.
|`COLUMN_SEARCH_EVENT`     |`webexpress.webui.table.column.search`  |A search/filter was applied to a column.
|`ROW_REORDER_EVENT`       |`webexpress.webui.table.row.reorder`    |Table rows were reordered.
|`SELECT_ROW_EVENT`        |`webexpress.webui.table.select.row`     |A table row was selected.
|`TABLE_SORT_EVENT`        |`webexpress.webui.table.sorted`         |A table was sorted.
|`CHANGE_VALUE_EVENT`      |`webexpress.webui.change.value`         |The value of an input or control changed.
|`MOVE_EVENT`              |`webexpress.webui.move`                 |An item was moved.
|`CHANGE_PAGE_EVENT`       |`webexpress.webui.change.page`          |The page in a pagination control changed.
|`MODAL_SHOW_EVENT`        |`webexpress.webui.modal.show`           |A modal was shown.
|`MODAL_HIDE_EVENT`        |`webexpress.webui.modal.hide`           |A modal was hidden.
|`DATA_REQUESTED_EVENT`    |`webexpress.webui.data.requested`       |Data was requested.
|`DATA_ARRIVED_EVENT`      |`webexpress.webui.data.arrived`         |Requested data has arrived.
|`TASK_START_EVENT`        |`webexpress.webui.task.start`           |A task started.
|`TASK_UPDATE_EVENT`       |`webexpress.webui.task.update`          |A task was updated.
|`TASK_FINISH_EVENT`       |`webexpress.webui.task.finish`          |A task finished.
|`SIZE_CHANGE_EVENT`       |`webexpress.webui.size.change`          |The size of an element changed.
|`HIDE_EVENT`              |`webexpress.webui.hide`                 |An element was hidden.
|`SHOW_EVENT`              |`webexpress.webui.show`                 |An element was shown.
|`UPDATED_EVENT`           |`webexpress.webui.updated`              |An element was updated.
|`ADD_EVENT`               |`webexpress.webui.add`                  |An item was added.
|`REMOVE_EVENT`            |`webexpress.webui.remove`               |An item was removed.
|`START_INLINE_EDIT_EVENT` |`webexpress.webui.inlineedit.start`     |Inline editing started.
|`SAVE_INLINE_EDIT_EVENT`  |`webexpress.webui.inlineedit.save`      |Inline editing was saved.
|`END_INLINE_EDIT_EVENT`   |`webexpress.webui.inlineedit.end`       |Inline editing ended.
|`FILE_SELECTED_EVENT`     |`webexpress.webui.file.selected`        |A file was selected.
|`UPLOAD_SUCCESS_EVENT`    |`webexpress.webui.upload.success`       |A file upload completed successfully.
|`UPLOAD_ERROR_EVENT`      |`webexpress.webui.upload.error`         |A file upload failed.
|`UPLOAD_PROGRESS_EVENT`   |`webexpress.webui.upload.progress`      |Upload progress was updated.
|`TILE_SEARCH_EVENT`       |`webexpress.webui.tile.search`          |A tile search was performed.
|`TILE_SORT_EVENT`         |`webexpress.webui.tile.sort`            |Tiles were sorted.
|`BREAKPOINT_CHANGE_EVENT` |`webexpress.webui.breakpoint.change`    |A responsive breakpoint changed.
|`WS_OPEN_EVENT`           |`webexpress.webui.websocket.open`       |A WebSocket connection was opened.
|`WS_MESSAGE_EVENT`        |`webexpress.webui.websocket.message`    |A WebSocket message was received.
|`WS_CLOSE_EVENT`          |`webexpress.webui.websocket.close`      |A WebSocket connection was closed.
|`WS_ERROR_EVENT`          |`webexpress.webui.websocket.error`      |A WebSocket error occurred.
|`SELECT_ITEM_EVENT`       |`webexpress.webui.select.item`          |An item was selected.
|`UPDATE_PAGINATION_EVENT` |`webexpress.webui.update.pagination`    |Pagination was updated.
|`SELECTED_TAB_EVENT`      |`webexpress.webui.tab.selected`         |A tab was selected.
|`CHANGE_DARKMODE_EVENT`   |`webexpress.webui.change.darkmode`      |The dark mode was toggled.

### Usage

```javascript
// listen for an event
document.addEventListener(webexpress.webui.Event.CHANGE_VALUE_EVENT, (e) => {
    console.log("Value changed:", e.detail);
});

// dispatch an event from a control
this._dispatch(webexpress.webui.Event.CLICK_EVENT, { item: selectedItem });
```


## Browser UI preferences

`webexpress.webui.LocalStorage` provides `getItem(key)`, `setItem(key, value)`,
`getJson(key)` and `setJson(key, value)` for optional UI preferences. Reads return
`null` when storage is blocked, absent or (for JSON) malformed. Failed writes
leave the UI usable; `setItem` and `setJson` return `false` then, so a caller
whose previous value must not outlive the failed write can remove it. A null or
empty key disables persistence. Structured state
is plain JSON, without URI encoding. Controls validate the values they restore.

Preferences remain on the current origin across browser sessions until the user
clears site storage. They are never sent as UI cookies. Existing UI cookies are
not read or migrated; the next interaction records the preference in localStorage.
Authentication cookies and application-owned server theme selection are independent.

| State | localStorage key |
| --- | --- |
| Light/dark scheme | `wx_darkmode` |
| Active quickfilter identifiers | `wx_quickfilters` (JSON array) |
| Quickbar arrangement (sort, grouping, hierarchy) | `wx_quickbar` or `wx_quickbar:<scope>` (JSON object) |
| Splitter size and collapsed state | `wx-split-{id}` |
| Active view | `data-persist-key` or `wx_view_state_{id}` |
| Active tab | `data-persist-key` or `wx-tab:{id}` |
| Calendar presentation | `data-persist-key` or `wx-schedule-view:{id}` |
| List order, tile order/visibility, table layout | `data-persist-key` or the control id |
| Section folding | `wx-section:{id}` (honors `data-persist="false"`) |
| WebApp file presentation | `data-persist-key` or `wx_file_view_{id}` |
| WebApp AdvancedSearch mode | `data-persist-key` or `wx_search_mode_{id}` |
| WebApp comment sort direction | `wx_comment_sort_dir` |

Give controls stable, unique ids across page loads, or an explicit stable
`data-persist-key` where supported. Controls without either do not share a fallback
key. The color scheme, quickfilters and comment sort direction are origin-wide.
Stored selections that no longer exist fall back to the declared defaults.
