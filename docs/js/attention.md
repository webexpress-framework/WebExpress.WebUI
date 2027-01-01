![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# AttentionCtrl

The `AttentionCtrl` component draws the user's eye to another control: rings, a thin and a thick one in turn, run outwards from the center of the target and fade on their way. Use it to point out a new feature, the next step to take, or the control a message talks about. The target is named by a selector, so it keeps its markup and its layout and may sit anywhere on the page.

```
                                         .  -  .
                       .-.             /   .-.   \
   ┌────────┐      ┌──(───)─┐      ┌──|───(───)───|─┐
   │ [save] │ ──►  │ [save] │ ──►  │  |  [save]   | │
   └────────┘      └──(───)─┘      └──|───(───)───|─┘
                       '-'             \   '-'   /
                                         '  -  '
     target         first ring          more rings
```

The rings lie in the browser's top layer and are anchored to the target with CSS anchor positioning, as menus and tooltips are. No scrolling or clipping ancestor cuts them off, they show above an open dialog, and they let every click through to the target. While the target is scrolled out of sight, its rings are hidden as well.

## Declarative Configuration

The component is configured with `data-` attributes on an empty host element. The place of the host does not matter, as long as it is not inside an element that is hidden itself.

| Attribute             | Description                                                                                                    | Example
|-----------------------|----------------------------------------------------------------------------------------------------------------|------------------------------
| `data-target`         | The CSS selector of the element the attention is drawn to. Without a match nothing is shown.                   | `data-target="#save"`
| `data-rings`          | Specifies how many rings are on their way at the same time, up to `5`. Default is `3`.                         | `data-rings="2"`
| `data-duration`       | Specifies how long a ring takes from the center to its full size, in milliseconds. Default is `1200`.          | `data-duration="2000"`
| `data-repeat`         | Specifies how often each ring runs. With `0` the rings run until the user reaches the target. Default is `3`.  | `data-repeat="0"`
| `data-initial-hidden` | With `true`, the rings wait for `show()` or a `show` bind instead of starting with the page.                   | `data-initial-hidden="true"`
| `data-wx-motion`      | With `always`, the rings run even where the system asks for reduced motion. See [Reduced motion](#reduced-motion). | `data-wx-motion="always"`

The appearance is set with classes on the host element.

| Class                                | Description
|--------------------------------------|------------------------------------------------------------
| `wx-attention-sm`, `wx-attention-lg` | Smaller rings for an icon, larger ones for a panel. Without a class they suit a button or an input.
| `text-danger`, `text-success`, ...   | The rings take the text color of the host. Without a class they use the primary color.

### Reduced motion

The rings follow the setting of the system. Where the user has turned animations off - in Windows under "Accessibility", "Visual effects" - the rings stand still around the target for the same time. With `data-wx-motion="always"` they run in any case, as the slides of the carousel do.

### When the rings start

The rings start once the target is in sight. Rings for a target further down the page, in a closed tab or in a closed dialog wait until the user gets there, and waiting uses up none of their runs.

### When the rings end

The rings end as soon as one of these happens:

- Each ring has run as often as `data-repeat` says.
- The user clicks the target, moves the focus to it or into it, or types in it. A target that has the focus already when the rings start, such as the first control of a dialog, does not end them by that alone.
- The user presses `Escape`. The key still does what else it does, such as closing a dialog.
- `hide()` is called.

## Programmatic Control

Once initialized, the component can be controlled programmatically through its controller instance.

| Member      | Description
|-------------|------------------------------------------------------------
| `isVisible` | Tells whether the rings are running. It is `false` while they wait for the target to come into sight.
| `show()`    | Starts the rings, from the first one on if they are running already. The target is looked up on every call, so it may have been built or replaced in the meantime.
| `hide()`    | Stops the rings, or the wait for the target.
| `toggle()`  | Stops the rings if they run or wait, and starts them otherwise.

```javascript
// find the host element in the DOM
const element = document.getElementById('hint');

// retrieve the controller instance associated with the element
const attentionCtrl = webexpress.webui.Controller.getInstanceByElement(element);

// draw the eye to the target
if (attentionCtrl) {
    attentionCtrl.show();
}
```

## Events

- **`webexpress.webui.Event.SHOW_EVENT`**: This event is fired when the rings start to run, which may be some time after `show()` if the target was out of sight.
- **`webexpress.webui.Event.HIDE_EVENT`**: This event is fired when running rings end, for whatever reason. A wait that is given up is not announced.

## Starting the rings from another control

The [`show` bind](webexpress.webui.md#data-binding) calls `show()` whenever a source element raises an event, so a "Show me" button needs no script. The bind listens for `SELECT_ITEM_EVENT` unless another event is named.

```html
<button id="show-me" type="button" class="btn btn-link">Where do I save?</button>
<button id="save" type="button" class="btn btn-primary">Save</button>

<div class="wx-webui-attention"
     data-target="#save"
     data-initial-hidden="true"
     data-wx-bind="show"
     data-wx-source-show="#show-me"
     data-wx-bind-event-show="click"></div>
```

## Accessibility

- The rings are decoration and are hidden from assistive technology. What they point out has to be said in the text of the page as well, and the focus is not moved.
- Moving content that starts on its own and runs for more than five seconds needs a way to stop it (WCAG 2.2.2). The defaults end after 4.4 seconds. Longer rings can be stopped with `Escape`; say so on the page if you use `data-repeat="0"`.
- For users who prefer reduced motion the rings stand still. Override that with `data-wx-motion="always"` only where the movement matters, and keep the default `data-repeat` there, so the rings end by themselves.
- Draw attention to one thing at a time. Several targets that pulse at once point nowhere.

## Use Case Examples

```html
<!-- Points out a new feature when the page opens -->
<div class="wx-webui-attention" data-target="#export"></div>

<!-- Stays until the user has reached the field that is missing -->
<div class="wx-webui-attention text-danger" data-target="#email" data-repeat="0"></div>

<!-- Runs even where the system asks for reduced motion -->
<div class="wx-webui-attention" data-target="#help" data-wx-motion="always"></div>

<!-- A single, slow and large ring around a panel -->
<div class="wx-webui-attention wx-attention-lg" data-target="#summary" data-rings="1" data-duration="2500"></div>
```

## C# Counterpart

`ControlAttention` renders the host element. The target takes the id of the control, with or without a leading `#`.

```csharp
new ControlButton("show-me") { Text = _ => "Where do I save?" };

new ControlButton("save") { Text = _ => "Save" };

new ControlAttention()
{
    Target = _ => "save",
    TextColor = _ => new PropertyColorText(TypeColorText.Danger),
    Size = _ => TypeSizeAttention.Large,
    Repeat = _ => 0,
    AlwaysAnimate = _ => true,
    InitialHidden = _ => true,
    Bind = _ => new Binding().Add(new BindShow { Source = "show-me", Event = "click" })
};
```
