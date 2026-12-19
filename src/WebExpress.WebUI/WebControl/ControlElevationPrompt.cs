using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Asks the user to confirm a privileged action before the page they navigated to opens.
    /// A request a control sends is confirmed by the transport; a navigation has no script
    /// waiting for its answer, so this control stands in for the page and opens the same prompt.
    /// Once the user confirmed it, the page is loaded again and opens.
    /// </summary>
    /// <remarks>
    /// The challenge is not rendered into the page: the script asks the server for it, with the
    /// header that tells it a prompt can be shown. A page that is cached or opened a second time
    /// therefore never offers a challenge that was already spent.
    /// </remarks>
    public class ControlElevationPrompt : Control
    {
        /// <summary>
        /// Gets or sets the page that needs the confirmation; the requested page when not set.
        /// </summary>
        public Func<IRenderControlContext, IUri> Uri { get; set; }

        /// <summary>
        /// Gets or sets where the user goes who does not want to confirm; the root of the
        /// application when not set.
        /// </summary>
        public Func<IRenderControlContext, IUri> ReturnUri { get; set; }

        /// <summary>
        /// Gets or sets the name of the action to confirm, as text or an internationalization key.
        /// </summary>
        public Func<IRenderControlContext, string> ActionName { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The control id.</param>
        public ControlElevationPrompt(string id = null) : base(id)
        {
        }

        /// <summary>
        /// Converts the control to html.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>The prompt host.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var application = renderContext.PageContext?.ApplicationContext;
            var uri = Uri?.Invoke(renderContext)?.ToString() ?? renderContext.Uri?.ToString();
            var returnUri = ReturnUri?.Invoke(renderContext)?.ToString() ?? application?.Route?.ToUri()?.ToString() ?? "/";

            return new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-elevation-prompt", GetClasses(renderContext)),
                Style = GetStyles(renderContext)
            }
                .AddUserAttribute("data-wx-uri", uri)
                .AddUserAttribute("data-wx-action", I18N.Translate(renderContext, ActionName?.Invoke(renderContext)))
                .AddUserAttribute("data-wx-return", returnUri);
        }
    }
}
