using System;
using System.Collections.Generic;
using System.Globalization;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Renders a button that triggers its primary action only after it has been held down for a
    /// while, which protects destructive or irreversible actions against accidental clicks without
    /// the detour of a confirmation dialog.
    /// </summary>
    /// <remarks>
    /// The secondary action is not available on this button, because a double click would bypass
    /// the hold.
    /// </remarks>
    public class ControlButtonHold : ControlButton
    {
        /// <summary>
        /// Gets or sets how long the button has to be held, in milliseconds. A value of zero or
        /// less leaves the default of the client in place.
        /// </summary>
        public Func<IRenderControlContext, int> Duration { get; set; }

        /// <summary>
        /// Gets or sets what the button says once the hold has completed, so it can
        /// name the outcome, for example that something was deleted. Without a value the client
        /// shows its general confirmation.
        /// </summary>
        public Func<IRenderControlContext, string> ConfirmText { get; set; }

        /// <summary>
        /// Gets or sets whether the button can be held again after a while, for actions that are
        /// meant to be run repeatedly. By default it stays confirmed, so a one-off action cannot
        /// be triggered twice.
        /// </summary>
        public Func<IRenderControlContext, bool> Repeatable { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        /// <param name="content">The child controls to be added to the button.</param>
        public ControlButtonHold(string id = null, params IControl[] content)
            : base(id, content)
        {
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <param name="content">The content to be rendered within the button.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree, IEnumerable<IControl> content)
        {
            var html = base.Render(renderContext, visualTree, content) as HtmlElement;
            var duration = Duration?.Invoke(renderContext) ?? 0;

            var confirmText = ConfirmText?.Invoke(renderContext);

            html.Class = Css.Concatenate("wx-webui-button-hold", html.Class);
            html.AddUserAttribute("data-duration", duration > 0 ? duration.ToString(CultureInfo.InvariantCulture) : null);

            html.AddUserAttribute("data-confirm-text", string.IsNullOrWhiteSpace(confirmText) ? null : I18N.Translate(renderContext.Request.Culture, confirmText));

            html.AddUserAttribute("data-repeatable", Repeatable?.Invoke(renderContext) == true ? "true" : null);

            return html;
        }
    }
}
