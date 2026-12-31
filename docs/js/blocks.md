![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# InputBlocksCtrl

The `InputBlocksCtrl` component is a form input that edits a sequence of steps graphically, for users who should not have to learn a notation: the rules of an automation, the steps of a process, a recipe. A step is a card that reads as a sentence; a decision or a loop is a card with lanes for its branches; a condition is assembled from rules of operand, operator and value. The framework gives the tree no meaning: the consumer declares the kinds of steps, and translates the submitted tree into whatever it stores and back. The component is initialized declaratively from `data-` attributes, which the server-side `ControlFormItemInputBlocks` writes, and its pure tree operations are available without the DOM through `BlocksModel`.

```
   ┌────────────────────────────────────────────┐
   │ ▸ Say      Loudly: Done                    │
   │ ▾ If       Status is Done                  │
   │   ┌─ If ────────────────────────────────┐  │
   │   │ ▸ Say  Softly: {{key}}              │  │
   │   │ + Add step                          │  │
   │   └─────────────────────────────────────┘  │
   │ + Add step                                 │
   └────────────────────────────────────────────┘
```

| Component         | Marker class            | Purpose
|-------------------|-------------------------|---------------------------------------------------------------
| `InputBlocksCtrl` | `wx-webui-input-blocks` | Edits the tree; the browser side of `ControlFormItemInputBlocks`.
| `BlocksModel`     | —                       | Reads, writes and changes the tree, without the DOM.

The tutorial page *Controls → WebUI → Form → Blocks* of [WebExpress.Tutorial.WebUI](https://github.com/webexpress-framework/WebExpress.Tutorial.WebUI#readme) walks through the control step by step: the plan of a voyage built from steps, a decision and a loop, with every property shown live.

## Declaring the Types (C#)

What a user may place is declared on the server, once per kind of step. A type names its fields, its branches (a decision has *if*, *else if* and *else*; a loop has one), the category it is listed under in the palette, and the sentence a collapsed card reads as. The input then receives the types together with the catalogs every condition and text field draws from: the operands and operators of the rules, and the values a text may insert.

```csharp
var say = new ControlFormItemInputBlockType("say", "Say something")
{
    Category = "Talk",
    Icon = new IconComment(),
    Description = "Writes a text.",
    Summary = "{tone}: {text}"                       // a collapsed card reads as this sentence
};
say.Fields.Add(new ControlFormItemInputBlockField("tone", "Tone", TypeBlockField.Select));
say.Fields[0].Options.Add(new ControlFormItemInputBlockOption("loud", "Loudly"));
say.Fields.Add(new ControlFormItemInputBlockField("text", "Text") { Required = true, Insertions = true });

var when = new ControlFormItemInputBlockType("if", "If") { Category = "Flow", Summary = "{condition}" };
var then = new ControlFormItemInputBlockBranch("if", "If");
then.Fields.Add(new ControlFormItemInputBlockField("condition", "Condition", TypeBlockField.Condition));
when.Branches.Add(then);
when.Branches.Add(new ControlFormItemInputBlockBranch("elseif", "Else if") { Repeatable = true, Optional = true });
when.Branches.Add(new ControlFormItemInputBlockBranch("else", "Else") { Optional = true });

var input = new ControlFormItemInputBlocks("flow", say, when)
{
    Label = _ => "Steps",
    Placeholder = _ => "No steps yet."
};
input.Operands.Add(new ControlFormItemInputBlockOption("status", "Status", "Record"));
input.Operators.Add(new ControlFormItemInputBlockOption("eq", "is"));
input.Operators.Add(new ControlFormItemInputBlockOption("empty", "is empty") { Unary = true });
input.Insertions.Add(new ControlFormItemInputBlockOption("{{key}}", "Key of the record"));
```

Texts are internationalization keys or plain text; they are translated when the editor is rendered.

### Field Kinds

A field's kind decides the input a card draws for it and what the field holds in the tree. Every kind keeps what the user typed as it stands, so an unfinished entry is never lost on the way. An option of a `Select` may carry an `Icon`; an `ImageIcon` shows its picture, such as the portrait of an account. In `data-types` they are the option's `icon` (a CSS class) and `image` (an address).

| Field kind  | Input                       | Value in the tree
|-------------|-----------------------------|----------------------------------------------------------------
| `Text`      | One line                    | string
| `Multiline` | Several lines               | string
| `Number`    | A number, decimals included | string (an unfinished entry is not lost)
| `Select`    | One of the options          | the option's value; a stored value no option names is kept
| `Switch`    | A switch                    | boolean
| `Condition` | Rules, or a free expression | `{ mode, match, rules: [{ left, op, right }], expression }`

### Branches and Hidden Types

Branches give a card lanes of their own. How many of a branch a card carries follows from two marks, and the order follows from the declaration, never from what the user added last.

- A branch that is neither optional nor repeatable exists once and cannot be removed.
- An optional branch is added and removed by the user; a repeatable one may occur several times.
- Branches keep the order they are declared in, so "else if" always stands before "else".
- A lane takes every type unless it names some: `Accepts` of a branch lists the types that branch takes, `Accepts` of the control those of the top lane. The palette offers no other, and no other can be dropped there; a loaded block that stands elsewhere is still shown.
- A type marked `Hidden` is left out of the palette, but its blocks are still shown and edited: the place for a step a consumer could not read into a structured block.

## Declarative Configuration

On the page, the editor is a host element with the marker class, whose `data-` attributes carry what the server declared. `ControlFormItemInputBlocks` writes them; a page without the C# control may write them by hand.

| Attribute         | Description                                                                         | Example
|-------------------|-------------------------------------------------------------------------------------|--------------------------------------
| `name`            | The name the tree is submitted under.                                               | `name="flow"`
| `data-types`      | The types as JSON: `key`, `label`, `category`, `summary`, `fields`, `branches`.     | `data-types='[{"key":"say",…}]'`
| `data-accepts`    | The keys of the types the top lane takes as JSON; left out, it takes every type. A branch carries the same list as `accepts`. | `data-accepts='["step"]'`
| `data-operands`   | The operands of a condition's rules as JSON (`value`, `text`).                      | `data-operands='[{"value":"status","text":"Status"}]'`
| `data-operators`  | The operators as JSON; `unary` marks one that takes no value.                       | `data-operators='[{"value":"empty","text":"is empty","unary":true}]'`
| `data-insertions` | The values a text field with insertions offers, as JSON.                            | `data-insertions='[{"value":"{{key}}","text":"Key"}]'`
| `data-value`      | The tree the editor opens with, as JSON.                                            | `data-value='[]'`
| `placeholder`     | The hint an empty editor shows.                                                     | `placeholder="No steps yet."`
| `disabled`        | Shows the tree without letting it be changed (also the class `disabled`).           | `<div … disabled>`

## The Value

Whatever the user does ends up in one value: the tree as JSON. It is submitted through a single hidden input named like the control; the inputs inside the cards carry no names, so a form reads only that one field.

```json
[
  { "type": "if", "fields": {}, "branches": [
      { "key": "if", "fields": { "condition": { "mode": "rules", "match": "all",
          "rules": [{ "left": "status", "op": "eq", "right": "Done" }], "expression": "" } },
        "blocks": [{ "type": "say", "fields": { "tone": "loud", "text": "Done: {{key}}" }, "branches": [] }] },
      { "key": "else", "fields": {}, "blocks": [] } ] }
]
```

Opening and drawing a card never changes the value: a field the stored tree lacks, such as a condition never set, is shown with its defaults and enters the value only when the user changes it. A rest form that loads its record writes the value through the control's `value` setter, which takes the JSON text or the parsed list; writing back the reported value announces no change.

## Programmatic Control

Once initialized, the editor is reached through its controller instance: the tree is read and replaced through `value`, a block is added by its type, and `blockCount` tells how many blocks the tree holds at every depth.

| Member                      | Description
|-----------------------------|--------------------------------------------------------------------------
| `value`                     | Gets the tree as the consumer reads it; sets it from JSON text or a list.
| `blockCount`                | The number of blocks, nested ones included.
| `add(typeKey, list, index)` | Adds a block of a type, at the end of the top lane unless a lane and place are named; it opens to its fields. Returns the block, or `null` for an unknown type or a disabled editor.
| `destroy()`                 | Releases the editor.

### Accessing an Automatically Created Instance

For editors rendered by the server, the associated instance is retrieved via the `getInstanceByElement(element)` method of the central `webexpress.webui.Controller`.

```javascript
// find the host element in the DOM
const element = document.getElementById('flow');

// retrieve the controller instance associated with the element
const blocks = webexpress.webui.Controller.getInstanceByElement(element);

// add a step and read the tree
if (blocks) {
    blocks.add('say');
    console.log(blocks.value);
}
```

### Manual Instantiation

An editor can also be created entirely programmatically on a host element that carries the attributes above. This is useful where the types are only known in the browser.

```javascript
// prepare the host element
const host = document.createElement('div');
host.setAttribute('name', 'flow');
host.dataset.types = JSON.stringify([{ key: 'say', label: 'Say', category: 'Talk', summary: '{text}',
    fields: [{ name: 'text', label: 'Text', kind: 'text', required: true }], branches: [] }]);
document.getElementById('editor-container').appendChild(host);

// create a new instance of InputBlocksCtrl manually
const blocks = new webexpress.webui.InputBlocksCtrl(host);
```

## Interaction

The editor is operated with the mouse or the keyboard, without any notation. The cards, their buttons and the palette cover everything a tree can do.

- A click on a card opens it to its fields; a new card opens by itself.
- Every lane ends with *Add step*, which opens the palette: a search and the types by category. A card's buttons move it up and down, insert a step below it, copy it and remove it.
- Cards are dragged through the [drag-and-drop protocol](dragdrop.md): above or below another card, or into a lane. A card is never dropped into its own branches.
- A card with an empty required field is framed in the warning colour and names the field.
- A text field with `Insertions` offers a menu that places a value where the caret is.
- A condition offers *Write as expression* for what rules cannot say, and *Assemble from rules* back.

## BlocksModel

The `BlocksModel` holds the operations on the tree as static methods without the DOM, so a consumer can read, check and change a tree on its own, and tests can run without a page. The editor itself uses nothing else.

| Method                           | Description
|----------------------------------|------------------------------------------------------------------
| `parse(value)`                   | Reads the JSON text or a list; every block gets an id of the page (`_id`).
| `toJson(tree)`                   | Writes the tree without the ids.
| `count(tree)`                    | The number of blocks, nested ones included.
| `create(type)`                   | A new block with the defaults of its fields and its required branches.
| `duplicate(block)`               | A copy of a block with new ids.
| `condition(value)`               | A condition value with what is missing filled in; the argument stays unchanged.
| `locate(tree, id)`               | `{ block, list, index, parent, branch }` of a block.
| `remove(tree, id)`               | Takes a block out of the tree.
| `move(tree, id, list, index)`    | Moves a block; refused into its own branches.
| `shift(tree, id, step)`          | Moves a block one place up (-1) or down (1).
| `addable(type, block)`           | The branches a user may still add.
| `addBranch(type, block, key)`    | Adds a branch at its declared place.
| `removable(type, block, branch)` | Whether a branch may be removed.
| `missing(type, block)`           | The labels of empty required fields.
| `summary(type, block, context)`  | The type's summary with its `{field}` placeholders filled.
| `conditionText(value, context)`  | A condition as a sentence.

## Events

The component dispatches a single, standardized event to notify the application of changes, so a page can follow the tree without polling the value.

- **`webexpress.webui.Event.CHANGE_VALUE_EVENT`**: This event is fired after every change of the tree, by the user or through `add`. The event `detail` object carries `{ value }`, the tree after the change. Opening or closing a card is no change and fires nothing.

## Use Case Examples

The following examples illustrate the declarative configuration for typical editors.

```html
<!-- an editor the server rendered: the types and catalogs come from ControlFormItemInputBlocks -->
<div id="flow" class="wx-webui-input-blocks" name="flow" placeholder="No steps yet."
     data-types='[{"key":"say","label":"Say","category":"Talk","summary":"{text}","fields":[{"name":"text","label":"Text","kind":"text","required":true}],"branches":[]}]'
     data-value='[{"type":"say","fields":{"text":"Hello"},"branches":[]}]'>
</div>

<!-- a read-only view of a stored tree -->
<div id="flow-view" class="wx-webui-input-blocks" name="flow" disabled
     data-types='[…]' data-value='[…]'>
</div>
```
