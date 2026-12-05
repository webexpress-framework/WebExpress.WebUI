using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// One choice of a quicksort, quickgroup or quickhierarchy item. The option is view
    /// configuration only: it names the field the records are arranged by, so the same records
    /// can be ordered, grouped or nested differently without the data model knowing.
    /// </summary>
    public abstract class ControlQuickbarArrangeOption
    {
        /// <summary>
        /// Returns the id of the option, which the arrangement of a scope remembers and which a
        /// REST endpoint receives to look up its own definition of the option.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Gets or sets the label of the option.
        /// </summary>
        public Func<IRenderControlContext, string> Text { get; set; }

        /// <summary>
        /// Gets or sets the icon of the option.
        /// </summary>
        public Func<IRenderControlContext, IIcon> Icon { get; set; }

        /// <summary>
        /// Gets or sets the section the option is listed under in the chip's menu, as a label or
        /// an internationalization key. Options sharing a section are listed together under it,
        /// in the order the first of them appears; an option without one is listed without a
        /// heading.
        /// </summary>
        public Func<IRenderControlContext, string> Section { get; set; }

        /// <summary>
        /// Returns the css name of the item kind the option belongs to, such as quicksort.
        /// </summary>
        protected abstract string Kind { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the option.</param>
        protected ControlQuickbarArrangeOption(string id)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

            Id = id;
        }

        /// <summary>
        /// Renders the option as the element the client captures into the options of its scope.
        /// </summary>
        /// <param name="renderContext">The context in which the option is rendered.</param>
        /// <returns>The HTML node of the option.</returns>
        public virtual IHtmlNode Render(IRenderControlContext renderContext)
        {
            var icon = Icon?.Invoke(renderContext);
            var html = new HtmlElementFieldButton(new HtmlText(I18N.Translate(renderContext, Text?.Invoke(renderContext)) ?? Id))
            {
                Type = "button",
                Class = $"wx-{Kind}-option"
            }
                .AddUserAttribute("data-id", Id)
                .AddUserAttribute("data-icon", (icon as Icon)?.Class)
                .AddUserAttribute("data-image", (icon as ImageIcon)?.Uri?.ToString())
                .AddUserAttribute("data-section", I18N.Translate(renderContext, Section?.Invoke(renderContext)));

            ApplyAttributes(html);

            return html;
        }

        /// <summary>
        /// Adds the attributes that are particular to the kind of the option.
        /// </summary>
        /// <param name="html">The element of the option.</param>
        protected abstract void ApplyAttributes(IHtmlNode html);
    }
}
