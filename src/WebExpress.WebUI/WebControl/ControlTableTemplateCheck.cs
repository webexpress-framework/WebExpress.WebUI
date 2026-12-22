using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a template that renders a boolean cell of a table as a check mark: a
    /// true value ("True", "true" or "1") shows the mark, any other value an empty cell.
    /// The template is read-only.
    /// </summary>
    public class ControlTableTemplateCheck : IControlTableTemplate
    {
        /// <summary>
        /// Gets or sets the unique identifier for the object.
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// Gets or sets the name of the icon that marks a true value, for example "star", or null for the check mark.
        /// </summary>
        public Func<IRenderControlContext, string> Icon { get; set; }

        /// <summary>
        /// Gets or sets what the mark says to a screen reader and in the tooltip, or null for "Yes".
        /// </summary>
        public Func<IRenderControlContext, string> Label { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ControlTableTemplateCheck(string id = null)
        {
            Id = id;
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public virtual IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return new HtmlElement("template")
            {
                Id = Id
            }
                .AddUserAttribute("data-type", "check")
                .AddUserAttribute("data-icon", Icon?.Invoke(renderContext))
                .AddUserAttribute("data-label", I18N.Translate(renderContext, Label?.Invoke(renderContext)));
        }
    }
}
