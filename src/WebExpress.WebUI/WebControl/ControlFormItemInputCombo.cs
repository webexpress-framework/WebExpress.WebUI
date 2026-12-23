using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a combobox input control within a form.
    /// </summary>
    /// <remarks>
    /// This control allows users to select one item from a dropdown list. The list is the one of
    /// <see cref="ControlFormItemInputSelection"/>: it carries a search field and shows the first
    /// entries of a long list only. In contrast to that control a value is always chosen, unless
    /// an item with an empty value or a placeholder says otherwise.
    /// </remarks>
    public class ControlFormItemInputCombo : ControlFormItemInput<ControlFormInputValueString>, IControlFormItemInputComboBox
    {
        private readonly List<ControlFormItemInputComboItem> _items = [];

        /// <summary>
        /// Returns the combobox items.
        /// </summary>
        public IEnumerable<ControlFormItemInputComboItem> Items => _items;

        /// <summary>
        /// Gets or sets a placeholder text.
        /// </summary>
        public Func<IRenderControlContext, string> Placeholder { get; set; }

        /// <summary>
        /// Initializes a new instance of the class with an automatically assigned ID.
        /// </summary>
        public ControlFormItemInputCombo()
            : this(DeterministicId.Create())
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        /// <param name="items">The ComboBox entries.</param>
        public ControlFormItemInputCombo(string id, params ControlFormItemInputComboItem[] items)
            : base(id)
        {
            _items.AddRange(items);
        }

        /// <summary>
        /// Adds one or more items to the options.
        /// </summary>
        /// <param name="items">The items to add to the selection options.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlFormItemInputComboBox Add(params ControlFormItemInputComboItem[] items)
        {
            _items.AddRange(items);

            return this;
        }

        /// <summary>
        /// Removes an item from the options.
        /// </summary>
        /// <param name="item">The item to remove from the selection options.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlFormItemInputComboBox Remove(ControlFormItemInputComboItem item)
        {
            _items.Remove(item);

            return this;
        }

        /// <summary>
        /// Determines whether a label element may point at the field. The client moves the id onto the
        /// hidden input that posts the value, which is no labelable element, so the caption is a span.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <returns>True if a label element may point at the field.</returns>
        public override bool IsLabelable(IRenderControlFormContext renderContext)
        {
            return false;
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var value = renderContext.GetValue<ControlFormInputValueString>(this)?.Text;
            var name = Name?.Invoke(renderContext);
            var disabled = Disabled?.Invoke(renderContext) ?? false;
            var placeholder = Placeholder?.Invoke(renderContext);
            var role = Role?.Invoke(renderContext);

            // an item without a value is the choice of nothing: it is offered by removing the chosen one
            var choices = Items
                .SelectMany(x => x.SubItems.Any() ? x.SubItems : [x])
                .Select(x => (Value: x.Value?.Invoke(renderContext), Text: x.Text?.Invoke(renderContext)))
                .ToList();
            var empty = choices.FirstOrDefault(x => string.IsNullOrEmpty(x.Value));
            var optional = choices.Any(x => string.IsNullOrEmpty(x.Value));

            if (string.IsNullOrWhiteSpace(placeholder))
            {
                placeholder = empty.Text;

                // without an invitation to choose the first item is chosen, as a combobox does
                if (string.IsNullOrWhiteSpace(value) && !optional)
                {
                    value = choices.FirstOrDefault().Value;
                }
            }

            var html = new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-input-selection", GetClasses(renderContext), disabled ? "disabled" : null),
                Style = GetStyles(renderContext),
                Role = role
            }
                .AddUserAttribute("name", name)
                .AddUserAttribute("data-required", RequiredMark(renderContext))
                .AddUserAttribute("placeholder", I18N.Translate(renderContext, placeholder))
                .AddUserAttribute("data-sticky-selection", optional ? null : "true")
                .AddUserAttribute("data-value", string.IsNullOrWhiteSpace(value) ? null : value);

            foreach (var item in Items)
            {
                if (item.SubItems.Any())
                {
                    html.Add(new HtmlElementTextContentDiv(new HtmlText(I18N.Translate(renderContext, item.Text?.Invoke(renderContext))))
                    {
                        Class = "wx-selection-header"
                    });
                }

                foreach (var choice in item.SubItems.Any() ? item.SubItems : [item])
                {
                    var choiceValue = choice.Value?.Invoke(renderContext);

                    if (!string.IsNullOrEmpty(choiceValue))
                    {
                        html.Add(new ControlFormItemInputSelectionItem(choiceValue) { Text = choice.Text }.Render(renderContext, visualTree));
                    }
                }
            }

            return html;
        }

        /// <summary>
        /// Creates an value from the specified string representation.
        /// </summary>
        /// <param name="value">
        /// The string representation of the value to be converted. Cannot be null.
        /// </param>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <returns>
        /// The value created from the specified string representation.
        /// </returns>
        protected override ControlFormInputValueString CreateValue(string value, IRenderControlFormContext renderContext)
        {
            return new ControlFormInputValueString(value);
        }
    }
}
