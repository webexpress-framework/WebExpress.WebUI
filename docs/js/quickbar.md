![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# Quickbar

The Quickbar is the bar above a table or list from which a user reshapes the view in a click. It unites four kinds of items under one operating concept:

|Kind            |Decides                                   |Example
|----------------|------------------------------------------|---------
|Quickfilter     |which records are visible                 |Favorites, Assigned to me, Archived
|Quicksort       |the order of the records                  |by update date, by priority, alphabetically
|Quickgroup      |the sections the records fall into        |by assignee, by status
|Quickhierarchy  |the tree the records form                 |by parent, along "blocks" links

During a standup a team lead filters for active tasks, groups them by assignee and orders them by urgency; an architect lifts the grouping and traces the same tasks as dependency chains. The hierarchy is a view configuration, not a property of the data model: an option names the field (or, on the server, the relation) that holds the parent, so the same records form a parent/child tree in one view and a dependency chain in the next.

```
   ┌─────────────────────────────────────────────────────────────────────────┐
   │ [All] [Active] [Mine x]  [Sort: Urgency v][↓]  [Group: Assignee v]  [+] │
   └─────────────────────────────────────────────────────────────────────────┘
```

The bar holds no data. It keeps what the user chose in two registries per scope, and every table or list bound to the scope follows them:

- **`webexpress.webui.FilterRegistry`** keeps the active filters. Changes are announced with `CHANGE_FILTER_EVENT` (`{ scope, activeFilters }`) and remembered under `wx_quickfilters[:scope]`.
- **`webexpress.webui.ArrangeRegistry`** keeps one option per facet - `sort`, `group` and `hierarchy` - chosen from the options the bar's items defined. Changes are announced with `CHANGE_ARRANGE_EVENT` (`{ scope, facet, arrange, refresh }`) and remembered under `wx_quickbar[:scope]`; only options the bar still offers are restored.

Both registries persist in localStorage with a debounced write and validate what they restore, so a removed or tampered entry falls back to the default.

## Initialization

Initialization is handled declaratively by adding the `wx-webui-quickbar` class to a host element. The control automatically connects to the registries of its scope and listens for state changes.

Within the host element, you can define static filter buttons. These are elements with the class `wx-quickfilter-button` that carry standard WebExpress action attributes. When the control initializes, it parses these static configurations, removes the initial static DOM nodes, and dynamically re-renders them as fully functional `wx-webui-button` instances alongside any currently active filter chips.

|Attribute                 |Description
|--------------------------|-----------
|`wx-webui-quickbar`       |The controller class required on the host element to instantiate the Quickbar control.
|`wx-quicksort`, `wx-quickgroup`, `wx-quickhierarchy`|Class of a child holding the options of an arrange item (see [Arrange items](#arrange-items)). `data-text` and `data-icon` label the chip; `data-rest-uri` loads the options from the endpoint of the records instead.
|`wx-quickfilter-button`   |Class used on child elements to define static filter buttons. These will be parsed and re-rendered dynamically.
|`wx-quickfilter-avatar`   |Class used on a child element to define an avatar filter toggle (filter by a person). Carries `data-name`, an optional `data-image`, `data-initials` and `data-color`.
|`wx-quickfilter-dropdown` |Class used on a child container holding `wx-quickfilter-dropdown-option` children, re-rendered as a single-choice option dropdown.
|`wx-quickfilter-add`      |Class used on a child element that creates a new filter rather than applying one. It carries no filter target, is never shown active, and is re-rendered at the trailing edge of the bar after every filter chip.
|`wx-quickfilter-edit-action`|Class of a hidden prototype element carrying the authored `EditAction`. The client copies its action attributes onto the edit entry of every user-defined chip.
|`data-wx-primary-action`  |`filter` for a filter button; the element id is the id of the filter it toggles.
|`data-wx-primary-group`   |Optional. Assigns the filter to a specific group. Groups can be configured in the registry to be exclusive.
|`data-wx-primary-reset`   |Optional boolean (`true`). If set, the button acts as a reset trigger for its assigned group and will appear active when no other filters in that group are active.
|`data-icon`               |Optional. The icon rendered ahead of the label of a button or dropdown option, as a CSS class (e.g., `star`). Authored in C# through the `Icon` property (`IIcon`); an image icon is emitted as `data-image` instead.
|`data-image`              |Optional. An image uri rendered in place of a CSS icon.
|`data-color`              |Optional. The chip color as a button css class (e.g., `btn-danger`), derived from the C# `BackgroundColor` property for a system color. The chip keeps its outline-to-filled behavior in that hue.
|`data-color-value`        |Optional. A raw css color (e.g., `#7c3aed`), derived from the C# `BackgroundColor` property for a user-defined color; the client feeds it into the chip accent.
|`data-badge`              |Optional. The badge text rendered at the trailing edge of a button or dropdown option, typically a result count. Authored in C# through the `Badge` property.
|`data-badge-color`        |Optional. The badge color css class (e.g., `text-bg-danger`), derived from the C# `BadgeColor` property for a system color.
|`data-badge-style`        |Optional. An inline badge style (e.g., `background:#7c3aed;`), derived from the C# `BadgeColor` property for a user-defined color.

### Data Binding

A table or list follows the bar of its scope through `data-wx-bind="quickbar"` (`BindQuickbar` in C#). The bind calls the control's `filter(ids, definitions)` when the filters change - the ids for a control that sends them to a server, the definitions for one that evaluates a filter's `field` and `value` itself (`ActionFilter.Field`/`Value`; see [table](table.md#filtering-the-rows)) and `setSort(option)`, `setGroup(option)` and `setHierarchy(option)` when the arrangement changes; an arrangement that is already chosen is applied right after the control is constructed. The bar needs no source attribute, because both registries announce on the document with the scope in `detail.scope`.

A client-side table or list (`wx-webui-table`, `wx-webui-list`) arranges its rows itself and keeps them in their source order, so lifting a sort, grouping or hierarchy restores what was authored. A REST table or list (`wx-webapp-table`, `wx-webapp-list`) sends the arrangement to its endpoint as `o`/`d`, `g` and `h` and draws the result as the server arranged it, because a page holds only part of the result.

## Arrange items

`ControlQuicksortItem`, `ControlQuickgroupItem` and `ControlQuickhierarchyItem` each offer a set of options, of which one or none is active per scope. The client renders each as a dropdown chip that names the active option and offers the way back to none; the chip of an active sort carries a button that reverses the direction.

```csharp
new ControlQuickbar("tasks-bar")
    .Add(new ControlQuicksortItem("sort")
        .Add(new ControlQuicksortOption("urgency") { Text = _ => "Urgency", Field = "urgency", Direction = TypeSortDirection.Descending },
             new ControlQuicksortOption("updated") { Text = _ => "Updated", Field = "updated" }))
    .Add(new ControlQuickgroupItem("group")
        .Add(new ControlQuickgroupOption("assignee") { Text = _ => "Assignee", Field = "assignee" }))
    .Add(new ControlQuickhierarchyItem("tree")
        .Add(new ControlQuickhierarchyOption("parent") { Text = _ => "Parent", ParentField = "parent" },
             new ControlQuickhierarchyOption("deps") { Text = _ => "Dependencies", ParentField = "blockedBy" }));
```

|Option                      |Renders as                                  |Meaning
|----------------------------|--------------------------------------------|-------
|`ControlQuicksortOption`    |`button.wx-quicksort-option[data-id][data-field][data-dir]`|Orders by `Field` (default: the id), starting in `Direction`.
|`ControlQuickgroupOption`   |`button.wx-quickgroup-option[data-id][data-field]`|Groups by the values of `Field`; a record with several values appears in each group, one without a value in a last group.
|`ControlQuickhierarchyOption`|`button.wx-quickhierarchy-option[data-id][data-parent]`|Nests by `ParentField`, the field holding the parent id - or several, comma-separated, as in a dependency chain.

A client-side table resolves a field to the fields a row carries (`ControlTableRow.Fields`, rendered as `data-wx-fields`), then to the column of that id. A list resolves it to the fields of an item (`ControlListItem.Fields`), then to a property path such as `content`. A record whose match lies below a record the search hides keeps that record visible as dimmed context (`wx-table-row-context`, `wx-list-item-context`), so the path to every match stays intact.

In WebExpress.WebApp, `ControlDataQuicksortItem`, `ControlDataQuickgroupItem` and `ControlDataQuickhierarchyItem` take their options from the endpoint of the records (`RestEndpoint`), which declares them once; see the [arrangement of REST endpoints](../../../WebExpress.WebApp/docs/arrange.md).

### Defaults, switch and user-defined options

An arrange item can carry more properties, all optional:

|Property     |Renders as                         |Meaning
|-------------|-----------------------------------|-------
|`Default`    |`data-default`                     |The option active on the first visit. It applies once the option is known (a REST option loads later) and only while the user has not chosen for the facet; switching the facet off is a choice and is remembered as one.
|`Toggle`     |`data-toggle="true"`               |A switch before the chip lifts the arrangement in one click and brings back the option chosen last (else the default, else the first) in the next. The last choice is remembered across visits.
|`AddAction`  |hidden `.wx-quickbar-arrange-add`  |An action, typically an `ActionModal` to the application's editor, offered as the last entry of the chip's menu.
|`EditAction` |hidden `.wx-quickbar-arrange-edit` |An action offered beside every option the endpoint marks `custom`; the client appends `?id=<option>` to its uri and repeats the id as `data-wx-option`.
|`ManageAction`|hidden `.wx-quickbar-arrange-manage`|An action offered as *Manage…* below the options, typically the application's dialog listing the user's options. While an option marked `custom` is active, the client appends `?id=<option>`, so the dialog opens on it.
|`Searchable` |`data-searchable="true"`           |The menu carries a search field narrowing the options by their label (ignoring case); sections without a match and *None* are hidden while it holds text.
|`AllowFavorites`|`data-allow-favorites="true"`   |Every option carries a favorite toggle (a star). Favorite options are listed first, under *Favorites*; the toggle chooses nothing and keeps the menu open. The favorites are kept with the arrangement in the browser (`isFavorite`, `getFavorites`, `toggleFavorite` on the registry).

An option names its **section** (`Section` on an authored option, `section` in a REST definition): the menu lists the options under their sections as headings, in the order the first option of each appears; options without one are listed without a heading.

As with user-defined filters, the editor belongs to the application. Once its dialog stored, changed or deleted an option, it calls `reloadArrange(facet, activateId)` on the bar, which loads the options of the facet again, drops those the endpoint no longer offers and optionally makes one active:

```javascript
const bar = document.querySelector(".wx-webapp-quickbar");
webexpress.webui.Controller.getInstanceByElement(bar).reloadArrange("hierarchy", createdId);
```

The registry offers the same operations to code: `setDefault(facet, id)`, `toggle(facet)`, `getLast(facet)` and `removeOptions(facet, ids)`. When an option kept its id but its definition changed - a stored path that was edited while it is the active one - choosing it again changes nothing, so the editor calls `refresh(facet)`: it announces the unchanged arrangement with `refresh: true`, the quickbar re-queries its ViewState and a control that follows the scope calls its `load()` instead of its setter.

### Actions

Any button can choose an arrangement of its scope through `ActionSort`, `ActionGroup` or `ActionHierarchy` (`data-wx-primary-action="sort|group|hierarchy"` with `data-wx-primary-option`). Choosing the active grouping or hierarchy again lifts it; choosing the active sort again reverses it unless the action names a direction (`data-wx-primary-dir`).

### Registry API

```javascript
const registry = webexpress.webui.ArrangeRegistry.forElement(element);

registry.defineOptions("group", [{ id: "assignee", label: "Assignee", field: "assignee" }]);
registry.set("group", "assignee");          // choose an option
registry.set("sort", "urgency", "desc");    // choose an order and its direction
registry.set("hierarchy", null);            // lift the hierarchy
registry.getState();                        // { sort, group, hierarchy }
```

`webexpress.webui.Arrange` holds the pure functions the table and list share - `hierarchy`, `sort`, `group` and `flatten` over view nodes - for controls of an application that want to arrange their records the same way.

## Functionality

When a user interacts with a Quickfilter button, the action delegates the request to the central filter registry. The registry updates its internal state, applying group exclusivity rules if necessary, and schedules a debounced write of the new state to localStorage.

Once the state is updated, the registry dispatches a global `webexpress.webui.Event.CHANGE_FILTER_EVENT`. The `QuickbarCtrl` listens to this event and completely re-renders its content. During the render cycle, it first recreates all predefined static buttons, automatically highlighting them as active if their corresponding filter is enabled (or if they serve as a reset button for a currently empty group). Afterwards, it generates removable chips for any active filters that are not already represented by a static button. These chips feature a close icon that directly triggers the deactivation of the respective filter.

Because the component relies entirely on the central registry and events, you can place the Quickfilter UI anywhere on the page, and it will always remain perfectly synchronized with other filter controls and data views.

## Filter item types

Authored in C# through `ControlQuickbar` and its items, a single bar can mix several item kinds, all backed by the same registry and the same `ActionFilter`:

- **`ControlQuickfilterItemButton`** — a one-click chip that toggles a single filter. Carries an optional `Icon` (an `IIcon`, rendered as a css icon or an image) ahead of the label, an optional `Badge` (for example a result count) with an optional `BadgeColor` at the trailing edge, and an optional `BackgroundColor` that colors the chip while keeping its outline-to-filled behavior.
- **`ControlQuickfilterItemAvatar`** — an avatar chip used to filter by a person; the client renders the image when supplied, otherwise the `Icon`, otherwise the initials on the person's color. The avatar shows active while its filter is set.
- **`ControlQuickfilterItemDropdown`** — a single-choice dropdown of related options (each a `ControlQuickfilterItemDropdownItem`, with an optional `Icon`, `Badge` and `BadgeColor` per option). Group the options exclusively, and the toggle shows the active option's label and closes on select.
- **`ControlQuickfilterItemMultiSelect`** — a multi-select dropdown (also built from `ControlQuickfilterItemDropdownItem`). Several options may be active at once, the menu stays open while values are picked, and the toggle shows the count of active options as a badge next to the label.
- **`ControlQuickfilterItemAdd`** — a chip that creates a new filter instead of applying one. It carries no filter id, never shows active and always trails the bar, so the affordance keeps its position while filters come and go. Give it a `PrimaryAction` — typically an `ActionModal` — to open the application's filter dialog. Without an `Icon` a plus is drawn, and without a `Text` the chip stays icon-only, announcing itself through its `Tooltip` (or the translated default).
- **`ControlDataQuickfilterItemDropdown`** *(WebExpress.WebApp)* — a dropdown (or multi-select, via `Multiple`) whose options are loaded from a REST endpoint (`RestEndpoint`) through the service layer rather than authored statically. Use it inside a `ControlDataQuickbar`. Its menu carries a search box that re-queries the endpoint (`GET {uri}?q=…`), so huge option sets are filtered on the server instead of loaded in full.

All items render as chips matching the one-click button, so a mixed bar looks consistent.

## User-defined filters

Besides the filters an application defines, a bar may carry filters its users define themselves. A filter the endpoint marks with `custom` renders an options menu on its chip, offering to change and to delete it; a filter of the application carries no menu, because only the user's own filters are hers to manage.

### The editor belongs to the application

What a filter selects is the application's business, so **WebExpress ships no editor for it**. Both creating and editing run through an ordinary action, so the dialog behind them is the application's own modal:

- **Creating** — the add chip carries the authored `PrimaryAction`, typically an `ActionModal` pointing at the application's dialog.
- **Editing** — the quickfilter carries an `EditAction`. The client copies it onto the *Edit* entry in the options menu of every user-defined chip, appending `?id=<filter>` to the action uri and repeating the id in `data-wx-filter`, so the dialog knows which filter it opens on. Without an `EditAction` the menu offers the removal alone.

Point the `EditAction` uri at the quickfilter endpoint and the dialog can load the filter straight from it: a `GET` carrying an `id` is answered with **that single filter** in the record shape a form binds to — `{ "data": { "id", "name", "icon", "color", "criteria" } }` — instead of the whole bar. It is the same shape a write takes back, so the dialog reads exactly what it will send. An unknown id is answered with `404`, and a read without an id returns the bar as before. The default picks the filter out of `RetrieveItems`, so an endpoint needs no extra code; one that keeps more about a filter overrides `RetrieveItem`.

```csharp
var quickfilter = new ControlDataQuickbar("myQuickfilter")
{
    EditAction = _ => new ActionModal("filtereditor", pageContext.Route.ToUri())
}
    .DataService<MyFilterEndpoint>();

quickfilter.Add(new ControlQuickfilterItemAdd("newfilter")
{
    Tooltip = _ => "Create a new filter",
    PrimaryAction = _ => new ActionModal("filtereditor")
});
```

The dialog hands its values back by calling `saveFilter(values)` on the quickfilter, which persists them through the service and refreshes every bound control at once. The values are the display of the filter - `name`, `icon`, `color` - and its **criteria**. The criteria are opaque to the framework: the text travels unchanged between the application's dialog and its endpoint, so it is free to store a query, an expression or a serialized object of its own in it.

```javascript
// inside the application's modal
const bar = document.querySelector(".wx-webapp-quickbar");
webexpress.webui.Controller.getInstanceByElement(bar).saveFilter({
    id: filterId,            // null creates a filter
    name: "My filter",
    color: "#7c3aed",
    criteria: "author:me"    // whatever the application makes of it
});
```

An application that would rather do the persisting itself can skip that and call `removeFilter(id)`, write to `webexpress.webui.FilterRegistry` directly, or reload the bar through `update()`.

Creating, changing and deleting go through the service of the `ControlDataQuickbar`, which extends the read endpoint by three verbs:

|Verb    |Meaning
|--------|-------
|`GET`   |Returns the whole bar, or - when the request carries an `id` - that single filter as `{data:{…}}` for the edit dialog to load.
|`POST`  |Creates a filter from the payload. The endpoint owns the id and returns the created filter, which the client adopts.
|`PUT`   |Changes the filter named by the payload's `id` and returns it in its updated shape.
|`DELETE`|Removes the filter named by the `id` query parameter, falling back to the payload.

An endpoint opts into user-defined filters by overriding `CreateItem`, `UpdateItem` and `DeleteItem` on `RestApiQuickfilter<TIndexItem>`. The defaults accept nothing and answer `501`, so every existing read-only endpoint stays as it was.

```csharp
protected override RestApiQuickfilterItem CreateItem(IQueryContext context, IRequest request, RestApiQuickfilterPayload payload)
{
    var filter = _store.Add(request.GetUser(), payload.Name, payload.Criteria);

    return new RestApiQuickfilterItem()
    {
        Id = filter.Id,
        Name = filter.Name,
        Criteria = filter.Criteria,
        Custom = true
    };
}
```

Every change takes effect at once, without a reload. The client writes the result of the call into its own configurations and into the filter registry, which announces the change through `webexpress.webui.Event.CHANGE_FILTER_DEFINITION_EVENT`. A second bar on the page - or any other surface bound to the registry - adopts the change from that event; the control that caused it recognises its own origin and does not reload. A newly created filter is also activated straight away, because defining it is what the user asked for.

The filters a `ControlDataQuickbar` loads through its own service are described by `RestApiQuickfilterItem` objects. Besides `Id` and `Name` an item carries an optional `Icon` (an `IIcon`, serialized into a CSS class or image uri), an optional `Color` (a `PropertyColorButton`, serialized into the `color` css class or the raw `colorValue`), an optional `Badge` text and an optional `BadgeColor` (serialized into the `badgeColor` css class or the `badgeStyle` inline style), so REST-loaded chips and dropdown options show the same visuals as their statically authored counterparts.

```csharp
new ControlQuickbar()
    .Add
    (
        new ControlQuickfilterItemButton("status")
        {
            Text = _ => "Status",
            Icon = _ => new IconHome(),
            Badge = _ => "3",
            BadgeColor = _ => new PropertyColorBackgroundBadge(TypeColorBackgroundBadge.Danger),
            BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Success),
            PrimaryAction = _ => new ActionFilter()
        },
        new ControlQuickfilterItemDropdown("sprint")
        {
            Text = _ => "Sprint",
            Icon = _ => new IconCalendar()
        }
            .Add(new ControlQuickfilterItemDropdownItem("sprint-current")
            {
                Text = _ => "Current",
                Badge = _ => "14",
                PrimaryAction = _ => new ActionFilter() { Group = "sprint", Exclusive = true }
            })
            .Add(new ControlQuickfilterItemDropdownItem("sprint-next")
            {
                Text = _ => "Next",
                PrimaryAction = _ => new ActionFilter() { Group = "sprint", Exclusive = true }
            }),
        new ControlQuickfilterItemAvatar("assignee-guybrush")
        {
            Text = _ => "Guybrush Threepwood",
            Initials = _ => "GT",
            Color = _ => "#1d4ed8",
            PrimaryAction = _ => new ActionFilter() { Group = "assignee" }
        },
        new ControlQuickfilterItemAdd("newfilter")
        {
            Tooltip = _ => "Create a new filter",
            PrimaryAction = _ => new ActionModal("filtermodal")
        }
    );
```

## Programmatic Control

The component's visual state is driven entirely by the registry, but the UI controller instance itself can still be accessed programmatically if you need to manually trigger updates or interact with the DOM element.

### Accessing an Automatically Created Instance

```javascript
// find the host element in the DOM
const element = document.getElementById('my-quickfilter');

// retrieve the controller instance associated with the element
const quickfilterCtrl = webexpress.webui.Controller.getInstanceByElement(element);
```

### Manual Instantiation

```javascript
// find the container element
const container = document.getElementById('dynamic-quickfilter');

// create a new instance of QuickbarCtrl manually
const dynamicQuickfilterCtrl = new webexpress.webui.QuickbarCtrl(container);
```

## Use Case Example

The following example demonstrates how to set up a Quickfilter container with a set of predefined static buttons. It includes a reset button for a specific group, and an individual filter button.

```html
<!-- 
  The host element initializes the QuickbarCtrl. 
  It listens to registry events and manages the display of buttons and chips.
-->
<div id="main-filter" class="wx-webui-quickbar">
    
    <!-- A static button acting as a default/reset for the "status" group -->
    <button id="status_all"
            class="wx-quickfilter-button"
            data-wx-primary-action="filter"
            data-wx-primary-group="status"
            data-wx-primary-reset="true">
        All Statuses
    </button>

    <!-- A static button activating a specific filter in the "status" group -->
    <button id="status_active"
            class="wx-quickfilter-button"
            data-wx-primary-action="filter"
            data-wx-primary-group="status">
        Active Only
    </button>

    <!-- An arrange item: the records can be grouped by their assignee -->
    <div class="wx-quickgroup" data-text="Group">
        <button class="wx-quickgroup-option" data-id="assignee" data-field="assignee">Assignee</button>
    </div>

    <!-- A chip opening a dialog in which a new filter is defined -->
    <button class="wx-quickfilter-add"
            title="Create a new filter"
            data-wx-primary-action="modal"
            data-wx-primary-target="#filtermodal">
    </button>
    
</div>

<!-- 
  A table following the bar: it receives the active filters through filter()
  and arranges its rows when the bar chooses a sort, grouping or hierarchy.
-->
<div class="wx-webui-table" data-wx-bind="quickbar">
    <!-- columns and rows; a row carries its arranging fields as data-wx-fields -->
</div>
```

## Independent bars

Applications with multiple results on one page can assign each quickbar a stable scope name. The same scope on a binding connects the control to that bar. Definitions, active values, and browser persistence are isolated by scope. Use distinct scopes for independent views and reuse a scope when several controls share a selection. The ID sent to a data endpoint remains the original filter ID.

```csharp
var quickfilter = new ControlDataQuickbar("inventory-filters")
{
    Scope = _ => "inventory"
};

var table = new ControlDataTable("inventory-table")
{
    Bind = _ => new Binding().Add(new BindQuickbar { Scope = "inventory" })
};
```

Controls with no scope continue to use the document registries. For HTML integrations, set `data-wx-quickbar-scope` on both hosts and `data-wx-bind="quickbar"` on the results control. Filter and arrange events include the scope in `detail.scope`. A quickbar attached to a ViewState also needs its own resource state if the resulting query is meant to be independent; inside a ViewState it writes `filter`, `orderBy`, `orderDir`, `groupBy` and `hierarchy` into the shared state, so the resource has to declare them (`.Filter().OrderBy().OrderDir().GroupBy().Hierarchy()`).
