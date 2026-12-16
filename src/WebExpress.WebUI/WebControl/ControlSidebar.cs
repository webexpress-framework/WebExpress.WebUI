using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a responsive sidebar UI control that hosts customizable sidebar items.
    /// </summary>
    public class ControlSidebar : Control, IControlSidebar
    {
        private readonly List<IControlSidebarItem> _items = [];
        private readonly List<IControlToolbarItem> _toolbarItems = [];

        /// <summary>
        /// Returns the list of sidebar items.
        /// </summary>
        /// <value>
        /// A list of <see cref="IControlToolbarItem"/> representing the items in the toolbar.
        /// </value>
        public virtual IEnumerable<IControlSidebarItem> Items => _items;

        /// <summary>
        /// Returns the collection of controls that make up the toolbar (footer) section.
        /// </summary>
        public virtual IEnumerable<IControlToolbarItem> ToolbarItems => _toolbarItems;

        /// <summary>
        /// Gets or sets the breakpoint value that determines when the layout switches between
        /// reduced and extended behavior.
        /// </summary>
        public virtual Func<IRenderControlContext, int> Breakpoint { get; set; } = _ => -1;

        /// <summary>
        /// Gets or sets whether hovering the collapsed rail reveals the full sidebar as an
        /// offcanvas flyout until the pointer leaves. Enabled by default; disable it when the
        /// reduced rail should stay static on hover, for example when the surrounding layout
        /// already provides its own way to expand the sidebar.
        /// </summary>
        public virtual Func<IRenderControlContext, bool> HoverExpanded { get; set; } = _ => true;

        /// <summary>
        /// Gets or sets whether the first active item is scrolled into view once the sidebar is
        /// built, expanding its ancestor groups so the current location stays visible. Enabled by
        /// default; disable it when the initial scroll position must not be changed.
        /// </summary>
        public virtual Func<IRenderControlContext, bool> ScrollActiveIntoView { get; set; } = _ => true;

        /// <summary>
        /// Gets or sets whether the sidebar remembers the groups the reader opened or closed with
        /// their caret and builds them that way again on the next page. The states are kept in the
        /// browser's local storage under the sidebar's id and the ids of the group rows, so only a
        /// sidebar with an id and groups whose rows have ids are remembered. A group the reader
        /// never touched keeps its rendered state. Enabled by default; disable it when every page
        /// must show the tree exactly as rendered.
        /// </summary>
        public virtual Func<IRenderControlContext, bool> PersistExpanded { get; set; } = _ => true;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        /// <param name="items">Die Toolitems</param>
        public ControlSidebar(string id = null, params IControlSidebarItem[] items)
            : base(id)
        {
            _items.AddRange(items);
        }

        /// <summary>
        /// Adds one or more sidebar items to the sidebar.
        /// </summary>
        /// <param name="items">The sidebar items to add.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlSidebar Add(params IControlSidebarItem[] items)
        {
            _items.AddRange(items);

            return this;
        }

        /// <summary>
        /// Adds one or more sidebar items to the sidebar.
        /// </summary>
        /// <param name="items">The sidebar items to add.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlSidebar Add(IEnumerable<IControlSidebarItem> items)
        {
            _items.AddRange(items);

            return this;
        }

        /// <summary>
        /// Removes a sidebar item from the sidebar.
        /// </summary>
        /// <param name="item">The sidebar item to remove.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlSidebar Remove(IControlSidebarItem item)
        {
            _items.Remove(item);

            return this;
        }

        /// <summary>
        /// Adds one or more controls to the sidebar toolbar (footer).
        /// </summary>
        /// <param name="items">The toolbar items to add.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlSidebar Add(params IControlToolbarItem[] items)
        {
            _toolbarItems.AddRange(items);

            return this;
        }

        /// <summary>
        /// Adds one or more controls to the sidebar toolbar (footer).
        /// </summary>
        /// <param name="items">The toolbar items to add.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlSidebar Add(IEnumerable<IControlToolbarItem> items)
        {
            _toolbarItems.AddRange(items);

            return this;
        }

        /// <summary>
        /// Removes a control from the sidebar toolbar (footer).
        /// </summary>
        /// <param name="item">The toolbar item to remove.</param>
        /// <returns>The current instance for method chaining.</returns>
        public IControlSidebar Remove(IControlToolbarItem item)
        {
            _toolbarItems.Remove(item);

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
            return Render(renderContext, visualTree, Items);
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <param name="items">The items to be included in the dropdown.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public virtual IHtmlNode Render
        (
            IRenderControlContext renderContext,
            IVisualTreeControl visualTree,
            IEnumerable<IControlSidebarItem> items
        )
        {
            var enable = Enable?.Invoke(renderContext) ?? true;
            var role = Role?.Invoke(renderContext);
            var brakpoint = Breakpoint?.Invoke(renderContext) ?? -1;
            var hoverExpanded = HoverExpanded?.Invoke(renderContext) ?? true;
            var scrollActiveIntoView = ScrollActiveIntoView?.Invoke(renderContext) ?? true;
            var persistExpanded = PersistExpanded?.Invoke(renderContext) ?? true;

            if (!enable)
            {
                return null;
            }

            // the sidebar is the navigation landmark of the page, named so a reader can jump
            // to it and tell it from the other navigation blocks
            var html = new HtmlElementSectionNav()
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-sidebar", GetClasses(renderContext)),
                Style = GetStyles(renderContext),
                Role = role
            }
                .AddUserAttribute("aria-label", I18N.Translate(renderContext, "webexpress.webui:sidebar.label"))
                .Add(items.Select(x => x.Render(renderContext, visualTree)))
                .Add
                (
                    _toolbarItems.Count != 0
                    ? new HtmlElementTextContentDiv()
                    {
                        Class = "wx-sidebar-toolbar"
                    }
                        .Add(_toolbarItems.Select(x => x.Render(renderContext, visualTree)))
                    : null
                )
                .AddUserAttribute("data-breakpoint", brakpoint >= 0
                    ? brakpoint.ToString()
                    : null)
                // the client enables these behaviors by default, so only the opt-out is emitted
                .AddUserAttribute("data-hover-expanded", hoverExpanded ? null : "false")
                .AddUserAttribute("data-scroll-active", scrollActiveIntoView ? null : "false")
                .AddUserAttribute("data-persist-expanded", persistExpanded ? null : "false");

            return html;
        }
    }
}
