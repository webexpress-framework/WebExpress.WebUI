![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# Slot

`webexpress.webui.Slot` lets a control place part of itself somewhere else on the page once it lives in the browser, for example the switch of a view in the header of the tab the view lives in. It is the client side counterpart of the sections fragments are rendered into:

|                 |Fragment (server)                                      |Slot (browser)
|-----------------|-------------------------------------------------------|------------------------------------------------------
|Target           |a section, `[Section<SectionTabToolbarPrimary>]`       |an element marked `data-wx-slot="tab-toolbar"`
|Narrowing        |`[Scope<T>]`, by type                                  |the nearest enclosing scope offering the slot
|Content          |new markup the server renders                          |a live node a control built, with its listeners
|Condition        |`[Condition<T>]`, evaluated once while rendering       |the visibility of the source, followed all the time

A fragment cannot carry a node a controller built in the browser (a view switch wired to its views, a pager bound to a table), and its condition is evaluated once; the slot moves the live node and shows it while its source is visible. A slot is named after the section it stands for where there is one, so both land in the same place: the tab control renders the toolbar of the sections `SectionTabToolbar*` and, behind it, the slot `tab-toolbar`.

## Slots

Any element marked `data-wx-slot="<name>"` is a slot. An element with the class `wx-slot` is a landing area only and takes no room while nothing is shown in it. A control that renders its DOM from state (see [StateCtrl and Renderer](state.md)) renders its slot with `keep`, so the nodes placed in it survive the next render:

```javascript
h("div", { key: "slot", class: "wx-slot", dataset: { wxSlot: "tab-toolbar" }, keep: true })
```

A slot belongs to the nearest ancestor marked `data-wx-slot-scope`, or to the document when there is none. The tab control is a scope, so its slot serves its own panes and not those of an enclosing tab.

|Slot          |Offered by                                  |Place
|--------------|--------------------------------------------|----------------------------------------------------------
|`tab-toolbar` |`TabCtrl` and the REST `TabCtrl` of WebApp  |beside the tabs, behind the toolbar and the add button

## Targets

|Target         |Resolves to
|---------------|---------------------------------------------------------------------------------------
|`slot:<name>`  |the slot of that name owned by the nearest enclosing scope of the source, then a slot of the document
|anything else  |a css selector resolved in the document, such as `#page-tools`

On the server the targets are built by `WebExpress.WebUI.WebControl.SlotTarget`: `SlotTarget.TabToolbar`, `SlotTarget.Named(name)`, `SlotTarget.Element(id)`.

## Programmatic Use

```javascript
const handle = webexpress.webui.Slot.contribute(sourceElement, "slot:tab-toolbar", node, { order: 0 });
if (handle === null) {
    // no such target: the node is left where it is
}

// later, when the control is disposed
handle.release();
```

|Member                                      |Description
|--------------------------------------------|-----------------------------------------------------------------
|`resolve(source, target)`                   |Returns the target element, or `null`.
|`contribute(source, target, node, options)` |Moves `node` into the target, wrapped in a `.wx-slot-item`, and returns `{ slot, element, release() }`, or `null` when the target does not exist. `options.order` ranks the contribution among the others of the slot (lower first, default 0); equal ranks follow the document order of their sources.
|`refresh()`                                 |Shows or hides every contribution with its source again; releases those whose source left the document.

## Visibility

A contribution is shown while its source has a box: once the source or one of its ancestors is `display: none` (a tab pane that is not active, a closed dialog, a collapsed section), the wrapper is hidden. The slot follows the boxes through a `ResizeObserver` and refreshes on `SELECTED_TAB_EVENT` and `CHANGE_VISIBILITY_EVENT`. A source hidden by `visibility` or `opacity` keeps its box and its contribution. A slot showing at least one contribution carries `data-wx-slot-occupied`.

## Users

- [View](view.md): `data-switch-target` places the toolbar with the switch (`ControlView.SwitchTarget`).
- [Kanban](kanban.md) and the dashboard: `data-menu-target` places the board `…` menu (`ControlDataKanban.MenuTarget`, `ControlDataDashboard.MenuTarget`), behind the view switch.
- The scrum backlog (WebApp): `data-menu-target` places its `…` menu (`ControlDataScrumBacklog.MenuTarget`: create a sprint, edit and complete the active sprint or start the next planned one) and drops the toolbar row above the sprints; without the target the row stays.
