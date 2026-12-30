![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# HoldButtonCtrl

The `HoldButtonCtrl` component renders a hold to confirm button: it counts as clicked only after it has been held down for a given time, which protects destructive or irreversible actions against accidental clicks without opening a confirmation dialog. While the button is held, a fill runs across it; letting go earlier aborts. After a completed hold, a check mark and a confirmation text replace the label, and the button stays in that state unless it is declared repeatable. The component is designed for declarative initialization directly within the HTML markup, using `data-` attributes for configuration.

```
   ┌────────────────┐     ┌────────────────┐     ┌────────────────┐
   │ [icon] [label] │ ──► │▓▓▓▓▓▓▓ [label] │ ──► │  ✓ [confirm]   │
   └────────────────┘     └────────────────┘     └────────────────┘
          idle                  holding               confirmed
```

## Declarative Configuration

The initial state and appearance of the button are defined using standard HTML attributes and `data-` attributes on the host element (e.g., `<button>`). The content of the element is kept as the label.

| Attribute           | Description                                                                        | Example
|---------------------|------------------------------------------------------------------------------------|---------------------------------
| `data-duration`     | Specifies how long the button has to be held, in milliseconds. Default is `1500`.  | `data-duration="3000"`
| `data-confirm-text` | Specifies the text shown after a completed hold. Default is "Confirmed".           | `data-confirm-text="Deleted"`
| `data-repeatable`   | With `true`, the button can be held again 1.5 seconds after a confirmation.        | `data-repeatable="true"`
| `title`             | Replaces the default hint "Press and hold to confirm".                             | `title="Hold to erase"`
| `disabled`          | A standard boolean attribute to render the button in a disabled state.             | `<button disabled>...</button>`
| Element Content     | The label of the button, including icons and images.                               | `<button>Delete</button>`

The hold starts with the primary mouse button, a touch, `Space`, or `Enter`. It aborts on release, on leaving the button, on losing focus, and on `Escape`. A plain click and a double click are swallowed, so a secondary action does not apply to this button.

Nobody has to hold the button to use it: a short press of `Space` or `Enter`, a click of assistive technology, and a call of `click()` count as a press. The first press asks for a second one ("Press again to confirm", also read out), and the second confirms. There is no time limit between them; the first press is forgotten when the button loses the focus, on `Escape`, and on `reset()`. This keeps the button within WCAG 2.1.1, which allows no timing for single keystrokes.

The hold is a safeguard of the user interface only, so the server has to authorize the action as usual.

## Programmatic Control

Once initialized, the button can be controlled programmatically through its controller instance.

| Member        | Description
|---------------|------------------------------------------------------------
| `duration`    | Reads or writes the hold time in milliseconds.
| `confirmText` | Reads or writes the text shown after a completed hold.
| `repeatable`  | Reads or writes whether the button can be confirmed repeatedly.
| `confirmed`   | Tells whether the hold has been completed.
| `armed`       | Tells whether the button was pressed once and waits for the second press.
| `start()`     | Starts the hold.
| `cancel()`    | Aborts a running hold.
| `reset()`     | Takes the confirmation back, so the button can be held again.

### Accessing an Automatically Created Instance

For buttons defined declaratively in HTML, the associated instance is retrieved via the `getInstanceByElement(element)` method of the central `webexpress.webui.Controller`.

```javascript
// find the host element in the DOM
const buttonElement = document.getElementById('myButton');

// retrieve the controller instance associated with the element
const buttonCtrl = webexpress.webui.Controller.getInstanceByElement(buttonElement);

// allow the button to be held again
if (buttonCtrl) {
    buttonCtrl.reset();
}
```

### Manual Instantiation

A button can also be created entirely programmatically and attached to a host element. This is useful for dynamic UI scenarios.

```javascript
// find the host element for the dynamic button
const element = document.getElementById('dynamic-button');

// create a new instance of HoldButtonCtrl manually
const holdButtonCtrl = new webexpress.webui.HoldButtonCtrl(element);
```

## Events

The component dispatches a standardized event to notify the application of a completed hold.

- **`webexpress.webui.Event.CONFIRM_EVENT`**: This event is fired after the hold has completed. The event `detail` object contains a reference to the sender element. The button also raises a regular `click` at that moment, so bound actions and listeners work as on any button.

## Use Case Examples

The following examples illustrate the declarative configuration.

```html
<!-- A destructive action that has to be held -->
<button id="delete-button" type="button" class="wx-webui-button-hold btn btn-danger">
    Delete
</button>

<!-- A longer hold with its own confirmation text -->
<button id="reset-button" type="button" class="wx-webui-button-hold btn btn-warning" data-duration="3000" data-confirm-text="Reset done">
    Reset all settings
</button>

<!-- An action that can be run again and again -->
<button id="sync-button" type="button" class="wx-webui-button-hold btn btn-primary" data-repeatable="true">
    Synchronize
</button>

<!-- A disabled button -->
<button id="disabled-button" type="button" class="wx-webui-button-hold btn btn-danger" disabled>
    Delete
</button>
```