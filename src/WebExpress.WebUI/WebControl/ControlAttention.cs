using System;
using System.Globalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Draws the user's attention to another control with rings that run outwards from its center,
    /// for example to point out a new feature or the next step to take. The target is named by its
    /// id, so it keeps its markup and its layout and may sit anywhere on the page.
    /// </summary>
    /// <remarks>
    /// The rings are decoration and are hidden from assistive technology. What they point out has
    /// to be said in the text of the page as well. Their color is the
    /// <see cref="Control.TextColor"/> of the control.
    /// </remarks>
    public class ControlAttention : Control
    {
        /// <summary>
        /// Gets or sets the id of the control the attention is drawn to. A leading <c>#</c> is
        /// added automatically if omitted. Without a target nothing is shown.
        /// </summary>
        public Func<IRenderControlContext, string> Target { get; set; }

        /// <summary>
        /// Gets or sets the size the rings grow to.
        /// </summary>
        public Func<IRenderControlContext, TypeSizeAttention> Size { get; set; }

        /// <summary>
        /// Gets or sets how many rings are on their way at the same time. A value of zero or less
        /// leaves the default of the client in place, which also caps the number, because more
        /// rings blur into a disc.
        /// </summary>
        public Func<IRenderControlContext, int> Rings { get; set; }

        /// <summary>
        /// Gets or sets how long a ring takes from the center to its full size, in milliseconds.
        /// A value of zero or less leaves the default of the client in place.
        /// </summary>
        public Func<IRenderControlContext, int> Duration { get; set; }

        /// <summary>
        /// Gets or sets how often each ring runs. With zero the rings run until the user clicks or
        /// focuses the target or presses <c>Escape</c>. Without a value the default of the client
        /// applies, which ends within the five seconds WCAG 2.2.2 allows for moving content.
        /// </summary>
        public Func<IRenderControlContext, int?> Repeat { get; set; }

        /// <summary>
        /// Gets or sets whether the rings run even where the system asks for reduced motion. By
        /// default they stand still there, because the user has turned animations off on purpose.
        /// </summary>
        public Func<IRenderControlContext, bool> AlwaysAnimate { get; set; }

        /// <summary>
        /// Gets or sets whether the rings wait to be started, by a <see cref="BindShow"/> or by a
        /// script, instead of starting with the page.
        /// </summary>
        public Func<IRenderControlContext, bool> InitialHidden { get; set; }

        /// <summary>
        /// Gets or sets the binding applied to the host element. A <see cref="BindShow"/> starts
        /// the rings whenever its source raises the configured event.
        /// </summary>
        public Func<IRenderControlContext, IBinding> Bind { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ControlAttention(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var target = Target?.Invoke(renderContext);
            var size = Size?.Invoke(renderContext) ?? TypeSizeAttention.Default;
            var rings = Rings?.Invoke(renderContext) ?? 0;
            var duration = Duration?.Invoke(renderContext) ?? 0;
            var repeat = Repeat?.Invoke(renderContext);
            var alwaysAnimate = AlwaysAnimate?.Invoke(renderContext) ?? false;
            var initialHidden = InitialHidden?.Invoke(renderContext) ?? false;
            var selector = string.IsNullOrWhiteSpace(target) || target.StartsWith('#') ? target : $"#{target}";

            var html = new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-attention", size.ToClass(), GetClasses(renderContext)),
                Style = GetStyles(renderContext),
                Role = Role?.Invoke(renderContext)
            }
                .AddUserAttribute("data-target", string.IsNullOrWhiteSpace(selector) ? null : selector)
                .AddUserAttribute("data-rings", rings > 0 ? rings.ToString(CultureInfo.InvariantCulture) : null)
                .AddUserAttribute("data-duration", duration > 0 ? duration.ToString(CultureInfo.InvariantCulture) : null)
                .AddUserAttribute("data-repeat", repeat >= 0 ? repeat.Value.ToString(CultureInfo.InvariantCulture) : null)
                .AddUserAttribute("data-initial-hidden", initialHidden ? "true" : null)
                .AddUserAttribute("data-wx-motion", alwaysAnimate ? "always" : null);

            Bind?.Invoke(renderContext)?.ApplyUserAttributes(html);

            return html;
        }
    }
}
