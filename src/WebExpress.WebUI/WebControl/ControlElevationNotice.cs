using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Tells the user that the page works under a confirmed privileged action and offers to
    /// give the confirmation up. Elevated rights the user cannot see are rights they
    /// forget to give back; on a shared computer the next person would inherit them.
    /// </summary>
    /// <remarks>
    /// The notice names no end: every use of the confirmation extends it, so a time shown would
    /// be outdated by the next click. On giving up, the script leaves for <see cref="ReturnUri"/>:
    /// the page that needed the rights would only ask again.
    /// </remarks>
    public class ControlElevationNotice : Control
    {
        /// <summary>
        /// Gets or sets the name of the confirmed action, as text or an internationalization key.
        /// </summary>
        public Func<IRenderControlContext, string> ActionName { get; set; }

        /// <summary>
        /// Gets or sets where the user goes after giving the rights up; the root of the
        /// application when not set.
        /// </summary>
        public Func<IRenderControlContext, IUri> ReturnUri { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The control id.</param>
        public ControlElevationNotice(string id = null) : base(id)
        {
        }

        /// <summary>
        /// Converts the control to html. The content is built by the script; without the
        /// application there is nothing to give up, and nothing is rendered.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>The notice host, or null without an application.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var application = renderContext.PageContext?.ApplicationContext;

            if (application is null)
            {
                return null;
            }

            var returnUri = ReturnUri?.Invoke(renderContext)?.ToString() ?? application.Route?.ToUri()?.ToString() ?? "/";

            return new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-elevation-notice", GetClasses(renderContext)),
                Style = GetStyles(renderContext)
            }
                .AddUserAttribute("role", "status")
                .AddUserAttribute("data-wx-application", application.ApplicationId)
                .AddUserAttribute("data-wx-action", I18N.Translate(renderContext, ActionName?.Invoke(renderContext)))
                .AddUserAttribute("data-wx-return", returnUri);
        }
    }
}
