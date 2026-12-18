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
        /// Gets or sets the action that creates a new option, typically an <c>ActionModal</c>
        /// opening the application's own editor. The client offers it as the last entry of the
        /// chip's menu. What an option means is the application's business, so the framework
        /// ships no editor for it.
        /// </summary>
        public Func<IRenderControlContext, IAction> AddAction { get; set; }

        /// <summary>
        /// Gets or sets the action that changes an option the user defined. The client offers it
        /// beside every option the endpoint marks as <c>custom</c>, appending <c>?id=</c> with
        /// the option's id to the action uri, so the dialog knows which option it opens on.
        /// </summary>
        public Func<IRenderControlContext, IAction> EditAction { get; set; }

        /// <summary>
        /// Gets or sets the action that manages the options the user defines, typically an
        /// <c>ActionModal</c> opening the application's own dialog. The client offers it as the
        /// last entry of the chip's menu; while an option the endpoint marks as <c>custom</c> is
        /// active, it appends <c>?id=</c> with that option's id, so the dialog opens on it.
        /// </summary>
        public Func<IRenderControlContext, IAction> ManageAction { get; set; }

        /// <summary>
        /// Gets or sets whether the chip's menu carries a search field narrowing its options by
        /// their label.
        /// </summary>
        public Func<IRenderControlContext, bool> Searchable { get; set; }

        /// <summary>
        /// Gets or sets whether the options can be marked as favorites. Favorite options are
        /// listed first, in a section of their own; the favorites are remembered by the browser
        /// with the rest of the arrangement of the scope.
        /// </summary>
        public Func<IRenderControlContext, bool> AllowFavorites { get; set; }

        /// <summary>
        /// Gets or sets the id of the option that is active on the first visit, before the user
        /// chose anything. A choice the user made - none included - always wins over it.
        /// </summary>
        public Func<IRenderControlContext, string> Default { get; set; }

        /// <summary>
        /// Gets or sets whether the chip carries a switch that lifts the arrangement in one click
        /// and brings back the option chosen last (or the default) in the next.
        /// </summary>
        public Func<IRenderControlContext, bool> Toggle { get; set; }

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
                .AddUserAttribute("data-default", Default?.Invoke(renderContext))
                .AddUserAttribute("data-toggle", Toggle?.Invoke(renderContext) == true ? "true" : null)
                .AddUserAttribute("data-searchable", Searchable?.Invoke(renderContext) == true ? "true" : null)
                .AddUserAttribute("data-allow-favorites", AllowFavorites?.Invoke(renderContext) == true ? "true" : null)
                .Add(_options.Select(x => x.Render(renderContext)));

            foreach (var prototype in new[]
            {
                RenderAction(AddAction?.Invoke(renderContext), "wx-quickbar-arrange-add"),
                RenderAction(EditAction?.Invoke(renderContext), "wx-quickbar-arrange-edit"),
                RenderAction(ManageAction?.Invoke(renderContext), "wx-quickbar-arrange-manage")
            }.Where(x => x is not null))
            {
                html.Add(prototype);
            }

            ApplyAttributes(html, renderContext);

            return html;
        }

        /// <summary>
        /// Renders a hidden prototype carrying an authored action. The menu entries that run it
        /// exist only on the client, so the client copies the action attributes from here.
        /// </summary>
        /// <param name="action">The action, or null.</param>
        /// <param name="css">The class that tells the client which action it is.</param>
        /// <returns>The prototype, or null without an action.</returns>
        private static IHtmlNode RenderAction(IAction action, string css)
        {
            if (action is null)
            {
                return null;
            }

            var prototype = new HtmlElementTextContentDiv()
            {
                Class = css,
                Style = "display:none"
            };

            action.ApplyUserAttributes(prototype, TypeAction.Primary);

            return prototype;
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
