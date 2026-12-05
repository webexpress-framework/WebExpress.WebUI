using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a dashboard control that can contain multiple widgets.
    /// </summary>
    public class ControlDashboard : Control, IControlDashboard
    {
        private readonly List<IControlDashboardColumn> _columns = [];
        private readonly List<IControlDashboardWidget> _widgets = [];

        /// <summary>
        /// Returns the collection of widgets.
        /// </summary>
        public IEnumerable<IControlDashboardWidget> Widgets => _widgets;

        /// <summary>
        /// Gets or sets whether the board takes the height its host offers
        /// instead of growing with its longest column.
        /// </summary>
        /// <remarks>
        /// A board that grows is the right shape for one block among others on a
        /// page. Where the board *is* the view, it is the wrong one: the page
        /// scrolls around it and takes the "…" menu above the columns along, so
        /// the way to add a column or a widget leaves the screen. Filling bounds
        /// the board, and the widgets scroll below a menu bar that stays.
        ///
        /// A host that is a flex column - which the WebApp content panel becomes
        /// on its own for a filling control - drives the height. A host that hands
        /// nothing down falls back to the self-imposed default of the
        /// <c>--wx-dashboard-height</c> custom property, never to the content: the
        /// columns only scroll while the board is bounded.
        /// </remarks>
        public Func<IRenderControlContext, bool> Fill { get; set; } = _ => false;

        /// <summary>
        /// Gets or sets the outline level of the column titles; the widget titles sit one level
        /// below them. Fifth by default, so a page that places the dashboard right under a
        /// shallower heading sets the level that keeps its outline without a gap.
        /// </summary>
        public Func<IRenderControlContext, int?> HeadingLevel { get; set; }

        /// <summary>
        /// Gets or sets the binding of the board to other controls: a <see cref="BindSearch"/>
        /// and a <see cref="BindQuickbar"/> hand their query to the widgets whose type is
        /// registered as queryable, which draw themselves again when it changes.
        /// </summary>
        public Func<IRenderControlContext, IBinding> Bind { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        /// <param name="items">The widget items to be added.</param>
        public ControlDashboard(string id = null, params IControlDashboardWidget[] items)
            : base(id)
        {
            _widgets.AddRange(items);
        }

        /// <summary>
        /// Adds one or more columns to the dashboard control.
        /// </summary>
        /// <param name="columns">
        /// An array of columns to add to the dashboard.
        /// </param>
        /// <returns>
        /// The updated dashboard control instance with the specified columns added.
        /// </returns>
        public virtual IControlDashboard Add(params IControlDashboardColumn[] columns)
        {
            _columns.AddRange(columns);
            return this;
        }


        /// <summary>
        /// Adds one or more widgets to the dashboard.
        /// </summary>
        /// <param name="widgets">The widgets to be added.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IControlDashboard Add(params IControlDashboardWidget[] widgets)
        {
            _widgets.AddRange(widgets);

            return this;
        }

        /// <summary>
        /// Adds one or more columns to the dashboar controld.
        /// </summary>
        /// <param name="columns">
        /// An array of columns to add to the dashboard.
        /// </param>
        /// <returns>
        /// The updated dashboard control instance with the specified columns added.
        /// </returns>
        public virtual IControlDashboard Add(IEnumerable<IControlDashboardColumn> columns)
        {
            _columns.AddRange(columns);
            return this;
        }

        /// <summary>
        /// Adds one or more widgets to the dashboard.
        /// </summary>
        /// <param name="widgets">The widgets to be added.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IControlDashboard Add(IEnumerable<IControlDashboardWidget> widgets)
        {
            _widgets.AddRange(widgets);

            return this;
        }

        /// <summary>
        /// Removes all columns from the dashboard control.
        /// </summary>
        /// <returns>
        /// The current instance of the dashboard control, allowing for method 
        /// chaining.
        /// </returns>
        public virtual IControlDashboard ClearColumns()
        {
            _columns.Clear();

            return this;
        }

        /// <summary>
        /// Clears all widgets from the dashboard.
        /// </summary>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IControlDashboard Clear()
        {
            _widgets.Clear();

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
            return Render(renderContext, visualTree, _columns, _widgets);
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <param name="columns">The collection of columns to be rendered within the dashboard.</param>
        /// <param name="widgets">The collection of widgets to be rendered within the dashboard.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public virtual IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree, IEnumerable<IControlDashboardColumn> columns, IEnumerable<IControlDashboardWidget> widgets)
        {
            var html = new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-dashboard", (Fill?.Invoke(renderContext) ?? false) ? "wx-fill" : null, GetClasses(renderContext)),
                Style = GetStyles(renderContext)
            }
                .AddUserAttribute("data-heading-level", HeadingLevel?.Invoke(renderContext)?.ToString())
                .Add(columns.Select(x => x.Render(renderContext, visualTree)))
                .Add(widgets.Select(x => x.Render(renderContext, visualTree)));

            Bind?.Invoke(renderContext)?.ApplyUserAttributes(html);

            return html;
        }
    }
}
