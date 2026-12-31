using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a template that shows the value of a cell as a coloured chip, for example a
    /// state. Label and color come from the items; a value that is no item is shown as it is.
    /// The template is read-only.
    /// </summary>
    public class ControlTableTemplateChip : IControlTableTemplate
    {
        /// <summary>
        /// Gets or sets the unique identifier for the object.
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// Gets or sets the values the column knows, with their label and color.
        /// </summary>
        public Func<IRenderControlContext, IEnumerable<ControlTableTemplateChipItem>> Items { get; set; }

        /// <summary>
        /// Gets or sets the color of a chip whose item names none, for example "success".
        /// </summary>
        public Func<IRenderControlContext, string> Color { get; set; }

        /// <summary>
        /// Gets or sets whether the chips are filled with their color.
        /// </summary>
        public Func<IRenderControlContext, bool> Solid { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ControlTableTemplateChip(string id = null)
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
                .AddUserAttribute("data-type", "chip")
                .AddUserAttribute("data-color", Color?.Invoke(renderContext))
                .AddUserAttribute("data-solid", Solid?.Invoke(renderContext) == true ? "true" : null)
                .AddUserAttribute("data-items", Items is null ? null : JsonSerializer.Serialize((Items(renderContext) ?? []).Select(x => new
                {
                    id = x.Id,
                    label = I18N.Translate(renderContext, x.Text),
                    color = x.Color
                })));
        }
    }
}
