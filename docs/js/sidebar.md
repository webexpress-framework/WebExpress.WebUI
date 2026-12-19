![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# SidebarCtrl

The `SidebarCtrl` component controls a responsive sidebar for web applications. It uses CSS classes prefixed with `wx-sidebar-` and uses native popovers and CSS anchors for overlay panels. The sidebar is flexibly configurable and automatically adapts to the window size, switching between compact and expanded view based on a set breakpoint.

```
   normal view
   ┌─────────────────────────────────────────┐
   │ [header]                                │<--- Header
   │ [icon] [link]                           │<--- Link
   │ [icon] [link]                       [x] │<--- removeable Link
   │ [icon] [link]                           │
   ├─────────────────────────────────────────┤<--- Separator
   │ [panel]                                 │<--- Panel
   │                                         │
   │ [footer]                                │<--- Footer
   └─────────────────────────────────────────┘

   compact view
   ┌──────────┐
   │ [icon]   │<--- Link
   │ [icon]   │
   │ [icon]   │
   ├──────────┤<--- Separator
   │ [icon]   │<--- Panel as overlay
   │          │
   │ [footer] │<--- Footer
   └──────────┘
```

## Configuration

The sidebar is initialized at the host element using child elements and attributes. Several child element types are supported:

|Element Class           |Description
|------------------------|-------------------------------------------------------------
|`.wx-sidebar-link`      |Navigation entries or action links
|`.wx-sidebar-separator` |Visual separator for structuring
|`.wx-sidebar-header`    |Section header within the sidebar
|`.wx-sidebar-panel`     |Panel with overlay functionality for additional content
|`.wx-sidebar-children`  |Nested container inside a link that turns it into a collapsible group
|`.wx-sidebar-options`   |Nested container inside a link holding the entries of its "..." options menu

Supported attributes:

|Attribute                     |Description
|------------------------------|-------------------------------------------------------------
|`data-mode`                   |Controls compact mode ("hide" hides the element, "overlay" shows an overlay, "icon" keeps a link in the rail as its icon)
|`data-icon`                   |Icon class for the element (e.g. `cog`)
|`data-image`                  |Image URL for the element
|`data-label`                  |Label text of the element
|`data-uri`                    |Target URI for links
|`data-tooltip`                |Tooltip text for the element
|`data-removeable`             |Indicates whether the element can be removed
|`data-color-css`              |Framework css class for the link text color (e.g. `text-danger`)
|`data-color-style`            |Inline style for a custom link text color (e.g. `color:#ffffff;`)
|`data-background-color-css`   |Framework css class for the link background (e.g. `bg-primary`)
|`data-background-color-style` |Inline style for a custom link background (e.g. `background:#6f42c1;`)
|`data-badge`                  |Badge text at the trailing edge of the link (e.g. an unread count)
|`data-badge-color`            |Badge color css class, derived from the C# `BadgeColor` property for a system color (e.g. `text-bg-danger`)
|`data-badge-style`            |Inline badge style, derived from the C# `BadgeColor` property for a user-defined color (e.g. `background:#7c3aed;`)
|`data-breakpoint`             |Pixel value for switching between compact and normal view
|`data-hover-expanded`         |Set to `"false"` to disable the hover flyout in compact mode (enabled by default)
|`data-scroll-active`          |Set to `"false"` to disable scrolling the first active item into view (enabled by default)
|`data-persist-expanded`       |Set to `"false"` to stop remembering the open and closed groups across pages (enabled by default for a sidebar with an id)

## Functionality

The SidebarCtrl component parses the child elements, handles rendering and manages event handling. It reacts dynamically to window size changes and automatically adjusts the display:

- **Responsive Display:** The sidebar checks whether the window is smaller than the specified breakpoint and then switches to compact mode. In compact mode, elements with `data-mode="hide"` (the default of links, headers and separators) are hidden, panels with `data-mode="overlay"` can be displayed as overlays when clicked.
- **Rail Icons:** A link with `data-mode="icon"` (`TypeSidebarMode.Icon` in C#) stays in the rail as its icon alone, centred and named by a tooltip (its own `data-tooltip`, else its label); the label remains readable to assistive technology, while the badge, the "..." menu, the caret and a group's subtree wait for the expanded sidebar. A link without an icon shows the first letter of its label. Meant for the few entries that navigate between the main areas of a page.
- **Rail Toolbar:** In the rail the footer toolbar stacks its tools one above the other, each in full view; the overflow control measures a column downwards, so a single tool is never folded into a "more" menu of its own. The pane holding the rail does not scroll sideways.
- **Hover Flyout:** While the sidebar is reduced to its rail, resting the pointer on its item area for `SidebarCtrl.HOVER_OPEN_DELAY` (300 ms) reveals the full content as an offcanvas flyout that floats above the adjacent content; leaving it closes it after `SidebarCtrl.HOVER_CLOSE_DELAY` (250 ms), unless the pointer comes back in time. A pointer only crossing the rail therefore opens nothing. Resting on an icon of the rail shows its name and leaves the flyout shut (the icon is a destination of its own), and a press anywhere in the rail drops a pending open, so a click lands where it was aimed. Hovering the footer toolbar does not trigger the flyout; once it is open, moving between the items and the toolbar keeps it open until the pointer leaves the sidebar. Choosing a navigation entry or the split toggle inside the flyout, or pressing Escape, dismisses it; the reduced state is measured afresh on closing, so a pane widened from inside the flyout shows the expanded sidebar at once. The rail keeps its place in the layout (the element is lifted into a fixed overlay pinned over the rail), so the surrounding content never reflows. The behavior can be disabled via `data-hover-expanded="false"` (`HoverExpanded` in C#).
- **Active Item Visibility:** After the items are built, the first active item is scrolled into the sidebar's visible area so the current location stays visible. If the active item sits inside a collapsed group, its ancestor groups are expanded first; the scroll is confined to the sidebar so the surrounding page does not move. The behavior can be disabled via `data-scroll-active="false"` (`ScrollActiveIntoView` in C#).
- **Remembered Groups:** The links of a tree are navigations, so a branch the reader opened by hand would close again with every page. A sidebar with an id therefore remembers each group the reader opens or closes with its caret (or its row, for a group without a target) in the local storage under `wx-sidebar-expanded-{sidebar id}`, keyed by the id of the group's row (the `.wx-sidebar-link` id), and builds the group that way again on the next page, over its `data-expanded`. A group the reader never touched keeps its rendered state, a row without an id is not remembered, and the branch holding the active item is still opened (see above). At most `SidebarCtrl.EXPANDED_LIMIT` (500) groups are kept; the ones touched longest ago are forgotten first. A storage that is unavailable remembers nothing. The behavior can be disabled via `data-persist-expanded="false"` (`PersistExpanded` in C#).
- **Overlay Panel:** Panels in overlay mode open an overlay window when clicked, positioned using CSS Anchor Positioning. The overlay can be closed by clicking outside or pressing the Escape key.
- **Toolbar:** A toolbar at the bottom of the sidebar is automatically detected and integrated.
- **Removable Elements:** Elements with `data-removeable="true"` receive a button for removal from the sidebar.
- **Row Height:** The item area scrolls, and nothing in it compresses to make room, so rows of every kind — flat links, group heads and nested tree rows — are equally tall and equally spaced. This has to be stated in css because a link carries `overflow: hidden` for its ellipsis, and an overflow other than `visible` switches off the automatic minimum size that otherwise stops a flex item from shrinking; without it a long list squeezed the plain rows while the groups, which set no overflow, kept their height.
- **Tree Structure:** A link that carries a nested `.wx-sidebar-children` container becomes a collapsible group: the row gets a caret that expands and collapses the subtree without following the link. Every other row of the same structure gets a bullet in the caret's slot, marking it as a terminal node and lining its label up with the group rows beside it. "The same structure" is a **section** — the run of rows between two headers or separators — and the rule is all-or-nothing within it: a section that holds no group at all is a flat menu with no carets to line up with, so its rows stay unmarked, while a flat block of navigation links above a tree does not grow bullets just because the tree below it has branches. Rows inside a group are always marked, whether or not their own level branches further.
- **Options Menu:** A link may carry a trailing "..." menu built from a nested `.wx-sidebar-options` container of dropdown items (`.wx-dropdown-item`, `.wx-dropdown-divider`, `.wx-dropdown-header`). The menu is revealed only on hover and is omitted entirely when the link declares no options; it applies to flat links and nested tree items alike.
- **Item Colors:** A link row can be tinted through the `data-color-*` (text) and `data-background-color-*` (background) attributes, using either a framework css class or an inline style for a custom value.
- **Event Handling:** The following events are triggered:
  - `webexpress.webui.Event.REMOVE_EVENT` (when an element is removed)
  - `webexpress.webui.Event.SHOW_EVENT` (when the sidebar or an overlay is shown)
  - `webexpress.webui.Event.HIDE_EVENT` (when the sidebar or an overlay is hidden)
  - `webexpress.webui.Event.BREAKPOINT_CHANGE_EVENT` (when switching between compact and expanded view)

## Programmatic Control

After initialization, the sidebar can also be controlled via its controller instance. Main methods are:

- `expand()`: Switches the sidebar to expanded view.
- `reduce()`: Switches the sidebar to compact view.
- `destroy()`: Removes resources and the footer element.

Example for programmatic control:

```javascript
const sidebarElement = document.getElementById('main-sidebar');
const sidebarCtrl = webexpress.webui.Controller.getInstanceByElement(sidebarElement);

if (sidebarCtrl) {
    // activate compact view
    sidebarCtrl.reduce();

    // activate expanded view
    sidebarCtrl.expand();
}
```

## Use Case Example

The following example shows the declaration of a sidebar with various element types and overlay functionality:

```html
<div id="main-sidebar"
     class="wx-webui-sidebar"
     data-breakpoint="800">

    <div class="wx-sidebar-header" data-label="Navigation"></div>
    <div class="wx-sidebar-link" data-icon="home" data-label="Home" data-uri="/"></div>
    <div class="wx-sidebar-link" data-icon="user" data-label="Profile" data-uri="/profile" data-removeable="true"></div>

    <!-- a link tinted with a background color and carrying a hover-revealed "..." menu -->
    <div class="wx-sidebar-link" data-icon="inbox" data-label="Inbox" data-uri="/inbox"
         data-background-color-css="bg-primary">
        <div class="wx-sidebar-options">
            <div class="wx-dropdown-item" data-icon="pen" data-uri="/inbox/edit">Edit</div>
            <div class="wx-dropdown-divider"></div>
            <div class="wx-dropdown-item" data-icon="trash" data-uri="/inbox/delete">Delete</div>
        </div>
    </div>

    <div class="wx-sidebar-separator"></div>
    <div class="wx-sidebar-panel" data-icon="cog" data-label="Settings" data-mode="overlay">
        <div>
            <!-- Panel content for overlay -->
            <form>
                <label for="setting1">Setting 1</label>
                <input type="checkbox" id="setting1" />
            </form>
        </div>
    </div>
    <div class="wx-sidebar-toolbar">
        <!-- Toolbar content -->
        <button type="button">Support</button>
    </div>
</div>
```

## Events

The SidebarCtrl component triggers the following events:

- **REMOVE_EVENT:** When an element is removed.
- **SHOW_EVENT:** When the sidebar or an overlay is shown.
- **HIDE_EVENT:** When the sidebar or an overlay is hidden.
- **BREAKPOINT_CHANGE_EVENT:** When switching between compact and expanded state.

## Summary

SidebarCtrl offers a structured and responsive sidebar with overlay panels, toolbar integration, removable elements, and extensive event handling. It is ideally suited for adaptive navigation structures in modern web applications.