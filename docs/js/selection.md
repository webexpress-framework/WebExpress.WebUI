![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# SelectionCtrl

The `SelectionCtrl` component is a read-only control used to display a static list of items. It is designed to visually represent a set of options and highlight which ones are "selected" without providing any user interaction for changing that selection.

All items are rendered in a single, flat `<ul>` list. This makes it an ideal choice for displaying data, such as the tags assigned to a blog post or the roles of a user, in a clear and non-interactive way.

```
   ┌────────────────────────────────────────────────────────┐
   │ ┌─────────────────┐ ┌─────────────────┐ ┌────────────┐ │
   │ │ [icon] Option A │ │ [icon] Option B │ │ [icon] ... │ │
   │ └─────────────────┘ └─────────────────┘ └────────────┘ │
   └────────────────────────────────────────────────────────┘
```

## Configuration

The component is initialized declaratively. The host element defines the control, and its child elements define the available options.

| Attribute    | Description
|--------------|--------------------------------------------------------------------------------------
| `data-value` | A semicolon-separated list of option IDs that should be initially marked as selected.

Each available option is defined by an element with the class `.wx-selection-item`.

- **ID**: The `id` of the element serves as the unique value of the option.
- **`data-label`**: The text label for the item. If not provided, the element's text content is used.
- **`data-icon` / `data-image`**: An icon class or image URL for the item.
- **`data-label-color`**: A CSS class to apply to the list item, allowing for custom styling (e.g., colored tags).
- **`disabled`**: Marks the item with a disabled style.

## Functionality

- **Static List Display**: Renders all provided options in a simple `<ul>` list. The list is not filterable or sortable by the user.
- **Selection Highlighting**: Items whose IDs are present in the `value` property are given a `.selected` CSS class for visual distinction.
- **Read-Only by Design**: There are no user interactions for selecting or deselecting items. Changes to the selection can only be made programmatically.
- **State Management**: The component reads its initial configuration from the DOM. The `options` and `value` properties can be manipulated via JavaScript after initialization, which will trigger a re-render.

## Programmatic Control

After initialization, the component's state can be accessed and modified through its JavaScript instance.

### Accessing an Automatically Created Instance

```javascript
// find the host element in the DOM
const element = document.getElementById('my-selection-list');

// retrieve the controller instance associated with the element
const selectionCtrl = webexpress.webui.Controller.getInstanceByElement(element);

if (selectionCtrl) {
    // get the currently marked items (array of IDs)
    const currentSelection = selectionCtrl.value;

    // set a new selection to be highlighted
    // this will re-render the list
    selectionCtrl.value = ['item-1', 'item-3'];
}
```

## Use Case Example

The following HTML demonstrates how to display a list of user roles, with "Administrator" and "Editor" marked as selected.

```html
<!--
    The host element defines the read-only selection list.
    The 'data-value' attribute specifies which items are highlighted.
-->
<div id="user-roles-display"
     class="wx-webui-selection"
     data-value="role-admin;role-editor">

    <!-- Each option is declared as a child element. -->
    <div id="role-admin" class="wx-selection-item" data-icon="user-shield">Administrator</div>
    <div id="role-editor" class="wx-selection-item" data-icon="user-pen">Editor</div>
    <div id="role-viewer" class="wx-selection-item" data-icon="user">Viewer</div>
    <div id="role-guest" class="wx-selection-item" data-icon="circle-question" disabled>Guest (Disabled)</div>
</div>
```

# InputSelectionCtrl

The `InputSelectionCtrl` is a versatile dropdown selection component that supports both single and multi-select modes, customizable options with icons and images, filtering, and structural elements like headers and dividers. It is designed to be highly configurable through declarative HTML attributes and provides a rich user experience for selecting items from a list.

The component's value is managed internally and synchronized with a hidden input field, making it fully compatible with standard HTML form submissions.

```
   ┌────────────────────────────────────────────┐
   │                                            │
   │ [[Icon] Option A [x]] [[Icon] Option C [x]]│  // Display area with selected items
   │                                            │
   └────────────────────────────────────────────┘
   ┌────────────────────────────────────────────┐
   │  [Filter Input...]                     [x] │  // Dropdown menu
   │ ────────────────────────────────────────── │
   │ [Header Text]                              │
   │   [Icon] Option B                          │
   │ ────────────────────────────────────────── │
   │   [Icon] Option D                          │
   │ ────────────────────────────────────────── │
   │ [Footer Content]                           │
   └────────────────────────────────────────────┘
```

## Configuration

The component is initialized on a host element and configured using `data-` attributes.

|Attribute               |Description                                                                             |Example
|------------------------|----------------------------------------------------------------------------------------|----------------------------------
|`name`                  |The name for the hidden input field used for form submission.                           |`name="categories"`
|`data-value`            |A semicolon-separated list of IDs for the initial selection.                            |`data-value="id2;id3"`
|`data-multiselection`   |Set to `"true"` to enable multi-select mode.                                            |`data-multiselection="true"`
|`data-sticky-selection` |Set to `"true"` to prevent deselection of items in single-select mode.                  |`data-sticky-selection="true"`
|`placeholder`           |The text displayed when no items are selected.                                          |`placeholder="Select an item..."`
|`data-depends-on`       |The `name` of another field of the same form whose value narrows the offered options.   |`data-depends-on="country"`
|`data-maxitems`         |How many options the menu lists at once, 25 by default. The search finds the others.    |`data-maxitems="50"`
|`disabled`              |Set as attribute, class or `aria-disabled` to show the value without letting it change. |`disabled`

### Options and Structural Elements

Options and other list items are defined as child elements of the host container.

- **Item (`.wx-selection-item`)**: Represents a selectable option.
  - `id`: The unique value of the item.
  - `data-label`: The text label for the item.
  - `data-icon` / `data-image`: An icon class or image URL for the item.
  - `data-label-color`: A CSS class to apply to the selected item's tag.
  - `disabled`: Marks the item as non-selectable.
  - `data-render`: A JavaScript function string for custom rendering of the item in the dropdown list.
  - `data-requires`: A semicolon-separated list of values of the `data-depends-on` field for which this option is offered. Without the attribute the option is always offered.
- **Header (`.wx-selection-header`)**: A non-selectable header to group options.
- **Divider (`.wx-selection-divider`)**: A visual separator line.
- **Footer (`.wx-selection-footer`)**: A static footer section at the bottom of the dropdown.

## Functionality

- **Single and Multi-Select**: Can be configured for both modes. In single-select mode, choosing a new item replaces the current one.
- **Filtering**: A built-in search box allows users to filter the list of options in real-time.
- **Long Lists**: The menu lists the first `data-maxitems` options and says that there are more; the search looks through all of them. The variant of WebExpress.WebApp asks its service instead: every search sends the term as `q`, and stored values the answer leaves out are asked for once as `ids=a;b`.
- **Rich Content**: Options can include icons, images, and custom HTML structures.
- **Custom Rendering**: A `data-render` attribute allows for a completely custom JavaScript-driven rendering for each option in the dropdown.
- **Form Integration**: The component automatically manages a hidden `<input>` field, storing the selected values as a semicolon-separated string.
- **Dynamic Updates**: Both the available `options` and the selected `value` can be get and set programmatically.
- **Dependent Options**: With `data-depends-on` the control follows another field of the same form and offers only the options whose `data-requires` names the value chosen there.

### A Choice Built by a Script

`InputSelectionCtrl.create(options)` answers an element that is read and written like a `<select>` but opens the searchable menu. A script that draws its own form uses it wherever it would create a native select.

```javascript
const choice = webexpress.webui.InputSelectionCtrl.create({
    label: "Interval",
    choices: [{ value: "day", text: "Day" }, { value: "week", text: "Week" }],
    value: "week"
});
choice.addEventListener("change", () => load(choice.value));
```

- `choices` takes texts or `{ value, text, icon, image, group, disabled }`; it can be set again later. Entries naming a `group` stand under its heading.
- An entry with an empty `value` is the state without a choice: its text is the placeholder, and removing the chosen entry leads back to it. Without such an entry the first one is chosen.
- `stickySelection` says outright whether the chosen entry stays (`true`) or can be removed (`false`). Nothing is then chosen until a value or the user does, and the `placeholder` is shown.
- `search` is called with the term of the filter when the entries are found elsewhere, usually by the server. It assigns what it finds to `choices`; the menu shows that as it is. An answer has to name the chosen entry as well, otherwise it is no longer chosen.
- `multiple` lets the user choose several entries. `values` is then the list of them in the order they were chosen, `value` joins it with semicolons, and nothing is chosen by itself.
- `value`, `disabled` and `focus()` behave as on a select. `change` bubbles and is raised for a choice of the user only, not when a script sets the value.
- Further options: `id` (of the button, for a label), `name` (submits with a form), `className`, `placeholder`, `disabled`.

### Dependent Options

Two fields of one form can describe a pairing of which not every combination is valid. Only one side of such a pairing can be settled on the server before the form is submitted — the other is being chosen in the same dialog — so offering an impossible combination and refusing the submission afterwards tells the user too late. `data-depends-on` lets the second field narrow itself while the first one is answered.

```html
<div class="wx-webui-input-selection" name="state" data-depends-on="country">
    <div id="bavaria" class="wx-selection-item" data-requires="de">Bavaria</div>
    <div id="texas"   class="wx-selection-item" data-requires="us">Texas</div>
    <div id="unknown" class="wx-selection-item">Not listed</div>
</div>
```

The rules are:

- **A field that has not been answered narrows nothing.** All options are offered until the depended-on field carries a value, so a form that fills its fields one after another — a REST form loading its row from a service, for example — does not lose the value of the dependent field on the way, whichever order the two arrive in.
- **An option without `data-requires` is always offered**, whatever is chosen. That is how an entry that does not take part in the pairing (a "none of these" entry, for example) is declared.
- **Values are compared case-insensitively**, so the two fields need not agree on casing.
- **A value that is no longer offered is dropped**, because the control must not submit what it does not offer. The selection is then empty and the placeholder is shown; with `data-sticky-selection` the first still-offered option takes its place instead, since a sticky selection may not be emptied.
- **The dependency is watched on the form**, not on the depended-on element, so it also works when that field is rendered after this one, and when its value is written programmatically rather than by the user.

The depended-on field is addressed by the `name` it submits under. Any form field works — an `<input>`, a `<select>`, or another `InputSelectionCtrl`.

## Programmatic Control

The component's instance can be accessed to manipulate its state after initialization.

### Accessing an Automatically Created Instance

```javascript
// find the host element in the DOM
const element = document.getElementById('my-selection');

// retrieve the controller instance associated with the element
const selectionCtrl = webexpress.webui.Controller.getInstanceByElement(element);

if (selectionCtrl) {
    // get the current selection (array of IDs)
    const currentSelection = selectionCtrl.value;

    // set a new selection programmatically using an array of IDs
    selectionCtrl.value = ['id1', 'id4'];

    // set a new selection using an array of objects
    // objects that are not already registered as options are added automatically.
    // the display label is resolved from 'label', 'name', 'text', or 'title' (in that order).
    selectionCtrl.value = [
        { id: 'game-1', name: 'The Secret of Monkey Island', releaseYear: 1990 },
        { id: 'game-2', name: 'Monkey Island 2: LeChuck\'s Revenge', releaseYear: 1991 }
    ];

    // update the available options
    selectionCtrl.options = [
        { id: 'new1', label: 'New Option 1' },
        { id: 'new2', label: 'New Option 2', icon: 'star' }
    ];
}
```

An option object may carry `color`, a css class for the chip of the selected item, and `style`, an inline style declaration for a user-defined chip color. The style is assigned through the CSSOM, so it passes a content security policy that blocks style attributes in markup. A chip filled through a `text-bg-*` class or a style gives its remove button the text color of the fill.

### Accepted Value Formats

The `value` setter accepts the following formats:

|Format               |Example                           |Description
|---------------------|----------------------------------|-------------------------------------------------------------
|Array of IDs         |`['id1', 'id2']`                  |Selects items whose IDs match.
|Array of objects     |`[{ id: 'id1', name: 'Item 1' }]` |Extracts IDs; stores display metadata for rendering selected items. Does not add entries to the dropdown options.
|Semicolon-separated  |`'id1;id2'`                       |Splits by `;` and selects matching items.
|Single ID string     |`'id1'`                           |Selects a single item.
|`null` / `undefined` |`null`                            |Clears the selection.

## Events

The component dispatches several events to allow for external interactions.

- `webexpress.webui.Event.CHANGE_VALUE_EVENT`: Fired when the selection changes.
- `webexpress.webui.Event.CHANGE_FILTER_EVENT`: Fired when the user types in the filter input.
- `webexpress.webui.Event.DROPDOWN_SHOW_EVENT`: Fired when the dropdown menu becomes visible.
- `webexpress.webui.Event.DROPDOWN_HIDDEN_EVENT`: Fired when the dropdown menu is hidden.

## Use Case Example

```html
<div id="category-selection"
     class="wx-webui-input-selection"
     name="categories"
     data-value="cat-2"
     data-multiselection="true"
     placeholder="Select categories...">

    <div class="wx-selection-header">Group 1</div>
    <div id="cat-1" class="wx-selection-item" data-icon="label">Category 1</div>
    <div id="cat-2" class="wx-selection-item" data-icon="label" data-label-color="bg-primary">Category 2</div>
    <div class="wx-selection-divider"></div>
    <div class="wx-selection-header">Group 2</div>
    <div id="cat-3" class="wx-selection-item" data-icon="label" disabled>Category 3 (Disabled)</div>
    <div id="cat-4"
         class="wx-selection-item"
         data-render="(item) => `<strong>${item.label}</strong><br><small>Custom Render</small>`"
         data-label="Category 4">
    </div>
    <div class="wx-selection-footer">
        <a href="#">Add New...</a>
    </div>
</div>
```