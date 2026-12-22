using System;
using System.Globalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a template that shows a moment in the language and the time zone of the reader.
    /// The cell carries it as <see cref="ToValue"/> writes it. The template is read-only.
    /// </summary>
    public class ControlTableTemplateDateTime : IControlTableTemplate
    {
        /// <summary>
        /// Gets or sets the unique identifier for the object.
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// Gets or sets the IANA name of the time zone, or null for the one of the browser.
        /// </summary>
        public Func<IRenderControlContext, string> TimeZone { get; set; }

        /// <summary>
        /// Gets or sets the pattern of the date, for example "dd.MM.yyyy", or null for the way the language of the page writes it.
        /// </summary>
        public Func<IRenderControlContext, string> Format { get; set; }

        /// <summary>
        /// Gets or sets what of the moment is shown.
        /// </summary>
        public Func<IRenderControlContext, TypeTableDateTime> Show { get; set; }

        /// <summary>
        /// Gets or sets whether the time names the seconds.
        /// </summary>
        public Func<IRenderControlContext, bool> Seconds { get; set; }

        /// <summary>
        /// Gets or sets whether the cell tells how long ago the moment was, with the moment itself in the tooltip.
        /// </summary>
        public Func<IRenderControlContext, bool> Relative { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ControlTableTemplateDateTime(string id = null)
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
                .AddUserAttribute("data-type", "datetime")
                .AddUserAttribute("data-time-zone", TimeZone?.Invoke(renderContext))
                .AddUserAttribute("data-format", Format?.Invoke(renderContext))
                .AddUserAttribute("data-show", Show?.Invoke(renderContext).ToValue())
                .AddUserAttribute("data-seconds", Seconds?.Invoke(renderContext) == true ? "true" : null)
                .AddUserAttribute("data-relative", Relative?.Invoke(renderContext) == true ? "true" : null);
        }

        /// <summary>
        /// Writes a moment the way a cell of the template carries it: ISO 8601 in universal time.
        /// </summary>
        /// <param name="moment">The moment; one that does not say so is taken as universal time.</param>
        /// <returns>The value of the cell, or null.</returns>
        public static string ToValue(DateTime? moment)
        {
            if (moment is not { } value)
            {
                return null;
            }

            var universal = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;

            return universal.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        }
    }
}
