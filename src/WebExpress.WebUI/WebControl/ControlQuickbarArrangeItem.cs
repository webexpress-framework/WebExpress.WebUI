using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// The common base of the quickbar items that arrange records rather than filter them:
    /// quicksort, quickgroup and quickhierarchy. Each offers a set of options of which one, or
    /// none, is active per scope; the client renders the item as a dropdown chip.
    /// </summary>
    /// <typeparam name="TOption">The kind of option the item offers.</typeparam>
    public abstract class ControlQuickbarArrangeItem<TOption> : IControlQuickbarItem
        where TOption : ControlQuickbarArrangeOption
    {
        private readonly List<TOption> _options = [];

        /// <summary>
        /// Returns the id of the item.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Gets or sets the label of the chip, shown together with the active option.
        /// </summary>
        public Func<IRenderControlContext, string> Text { get; set; }

        /// <summary>
        /// Gets or sets the icon of the chip; each kind has its own when unset.
        /// </summary>
        public Func<IRenderControlContext, IIcon> Icon { get; set; }

        /// <summary>
        /// Returns the options of the item.
        /// </summary>
        public IEnumerable<TOption> Options => _options;

        /// <summary>
        /// Returns the css name of the item kind, such as quicksort.
        /// </summary>
        protected abstract string Kind { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the item.</param>
        protected ControlQuickbarArrangeItem(string id = null)
        {
            Id = id;
        }

        /// <summary>
        /// Adds one or more options.
        /// </summary>
        /// <param name="options">The options to add.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual ControlQuickbarArrangeItem<TOption> Add(params TOption[] options)
        {
            _options.AddRange(options);

            return this;
        }

        /// <summary>
        /// Renders the item as the element the client captures.
        /// </summary>
        /// <param name="renderContext">The context in which the item is rendered.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The HTML node of the item.</returns>
        public virtual IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var icon = Icon?.Invoke(renderContext);

            var html = new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = $"wx-{Kind}"
            }
                .AddUserAttribute("data-text", I18N.Translate(renderContext, Text?.Invoke(renderContext)))
                .AddUserAttribute("data-icon", (icon as Icon)?.Class)
                .AddUserAttribute("data-image", (icon as ImageIcon)?.Uri?.ToString())
                .Add(_options.Select(x => x.Render(renderContext)));

            ApplyAttributes(html, renderContext);

            return html;
        }

        /// <summary>
        /// Adds attributes a derived item needs, such as the endpoint its options come from.
        /// </summary>
        /// <param name="html">The element of the item.</param>
        /// <param name="renderContext">The context in which the item is rendered.</param>
        protected virtual void ApplyAttributes(IHtmlNode html, IRenderControlContext renderContext)
        {
        }
    }
}
