using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Renders the quickbar above a table or list: one place from which a user reshapes the
    /// view in a click. Quickfilter items decide which records are visible, quicksort items
    /// their order, quickgroup items the sections they fall into and quickhierarchy items the
    /// tree they form. The bar holds no data itself; it keeps the chosen view in the registries
    /// of its scope, and every control bound to that scope follows it.
    /// </summary>
    public class ControlQuickbar : Control, IControlQuickbar
    {
        private readonly List<IControlQuickbarItem> _items = [];

        /// <summary>
        /// Returns the items of the quickbar.
        /// </summary>
        public IEnumerable<IControlQuickbarItem> Items => _items;

        /// <summary>
        /// Gets or sets the action that edits a user-defined filter, typically an
        /// <see cref="ActionModal"/> opening the application's filter dialog.
        /// What a filter selects is the application's business, so the framework
        /// ships no editor: the options menu of a user-defined chip triggers this
        /// action, with the id of the filter appended to its uri.
        /// </summary>
        public Func<IRenderControlContext, IAction> EditAction { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ControlQuickbar(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Adds one or more items to the quickfilter control.
        /// </summary>
        /// <param name="items">The items to add.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IControlQuickbar Add(params IControlQuickbarItem[] items)
        {
            _items.AddRange(items);

            return this;
        }

        /// <summary>
        /// Adds one or more items to the quickfilter control.
        /// </summary>
        /// <param name="items">The items to add.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IControlQuickbar Add(IEnumerable<IControlQuickbarItem> items)
        {
            _items.AddRange(items);

            return this;
        }

        /// <summary>
        /// Removes the specified control from the quickfilter control.
        /// </summary>
        /// <param name="item">The control to remove.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IControlQuickbar Remove(IControlQuickbarItem item)
        {
            _items.Remove(item);

            return this;
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var html = new HtmlElementTextContentDiv()
            {
                Id = Id,
                // filter is not a role; the chips form a named group
                Class = "wx-webui-quickbar",
                Role = "group"
            }
                .AddUserAttribute("data-wx-quickbar-scope", Scope?.Invoke(renderContext))
                .AddUserAttribute("aria-label", I18N.Translate(renderContext, "webexpress.webui:quickbar.label"))
                .Add(_items.Select(x => x.Render(renderContext, visualTree)))
                .Add(RenderEditAction(renderContext));

            return html;
        }

        /// <summary>
        /// Gets or sets the scope that keeps two bars on one page apart: the filter, sort,
        /// grouping and hierarchy of a scope, their persistence and the controls bound to it.
        /// </summary>
        public Func<IRenderControlContext, string> Scope { get; set; }

        /// <summary>
        /// Renders the authored edit action as the prototype the client copies onto the menu of
        /// every user-defined chip.
        /// </summary>
        /// <remarks>
        /// The action is authored once but belongs to every user-defined chip, and those exist only
        /// on the client; it therefore travels as a hidden element the client reads.
        ///
        /// Every rendering of a quickfilter has to emit it. A derived control that builds its own
        /// element must call this as well, otherwise the chips it produces offer removing but no
        /// editing — the client shows that entry only when it found the prototype.
        /// </remarks>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <returns>The prototype, or null when no edit action was authored.</returns>
        protected IHtmlNode RenderEditAction(IRenderControlContext renderContext)
        {
            var editAction = EditAction?.Invoke(renderContext);

            if (editAction is null)
            {
                return null;
            }

            var prototype = new HtmlElementTextContentDiv()
            {
                Class = "wx-quickfilter-edit-action",
                Style = "display:none"
            };

            editAction.ApplyUserAttributes(prototype, TypeAction.Primary);

            return prototype;
        }
    }
}
