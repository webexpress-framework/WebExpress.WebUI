using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A non-clickable heading within a sidebar, used to label a group of entries.
    /// </summary>
    public class ControlSidebarItemHeader : IControlSidebarItem
    {
        private readonly string _id;

        /// <summary>
        /// Returns the unique identifier for the entity.
        /// </summary>
        public string Id => _id;

        /// <summary>
        /// Gets or sets the label.
        /// </summary>
        public Func<IRenderControlContext, string> Text { get; set; }

        /// <summary>
        /// Gets or sets a tooltip text.
        /// </summary>
        public Func<IRenderControlContext, string> Tooltip { get; set; }

        /// <summary>
        /// Gets or sets the link color.
        /// </summary>
        public Func<IRenderControlContext, PropertyColorText> Color { get; set; }

        /// <summary>
        /// Gets or sets the badge text shown after the header text, for example a state of
        /// what the header names. When null or empty no badge is rendered.
        /// </summary>
        public Func<IRenderControlContext, string> Badge { get; set; }

        /// <summary>
        /// Gets or sets the badge background color. Without one the badge takes the muted
        /// colors of the sidebar.
        /// </summary>
        public Func<IRenderControlContext, PropertyColorBackgroundBadge> BadgeColor { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the feature is disabled.
        /// </summary>
        public Func<IRenderControlContext, bool> Disabled { get; set; } = _ => false;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ControlSidebarItemHeader(string id = null)
        {
            _id = id;
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public virtual IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return Render(renderContext, visualTree, Text?.Invoke(renderContext));
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <param name="text">The header text to be rendered.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public virtual IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree, string text)
        {
            var tooltip = Tooltip?.Invoke(renderContext);
            var color = Color?.Invoke(renderContext);
            var disabled = Disabled?.Invoke(renderContext) ?? false;
            var badge = Badge?.Invoke(renderContext);
            var badgeColor = BadgeColor?.Invoke(renderContext);

            return new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = "wx-sidebar-header"
            }
                .AddUserAttribute("data-label", I18N.Translate(renderContext, text))
                .AddUserAttribute("data-title", I18N.Translate(renderContext, tooltip))
                .AddUserAttribute("data-color-css", color?.ToClass())
                .AddUserAttribute("data-color-style", color?.ToStyle())
                .AddUserAttribute("data-badge", string.IsNullOrEmpty(badge) ? null : I18N.Translate(renderContext, badge))
                .AddUserAttribute("data-badge-color", string.IsNullOrEmpty(badge) ? null : badgeColor?.ToClass())
                .AddUserAttribute("data-badge-style", string.IsNullOrEmpty(badge) ? null : badgeColor?.ToStyle())
                .AddUserAttribute(disabled ? "disabled" : null);
        }
    }
}
