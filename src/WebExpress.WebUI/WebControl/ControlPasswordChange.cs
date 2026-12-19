using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a control in which a signed-in user replaces their password: the current
    /// password, the new one and its repetition, sent as JSON to an endpoint the application
    /// names.
    /// </summary>
    /// <remarks>
    /// The server renders a host element carrying the configuration; the JS controller
    /// <c>webexpress.webui.PasswordChangeCtrl</c> builds the fields, checks what the browser
    /// can check (every field filled, the repetition equal, the minimum length, a new password
    /// that differs from the current one) and posts
    /// <c>{ currentPassword, newPassword, confirmPassword }</c> to <see cref="Uri"/>. The
    /// endpoint answers <c>{ success, message, field }</c>, which is what the application
    /// layer's <c>RestApiPasswordChange</c> writes; a refusal is shown above the fields and
    /// the field it names is marked. On success the page reloads, or follows
    /// <see cref="RedirectUri"/>.
    ///
    /// On its own the control draws a card with a heading; inside the body of a dialog it
    /// renders plain and hands its submit button to the dialog's footer, which is how
    /// <see cref="ControlModalPasswordChange"/> frames it.
    /// </remarks>
    public class ControlPasswordChange : Control
    {
        /// <summary>
        /// Gets or sets the address the change is posted to. Without one the control has
        /// nowhere to send the change and says so when submitted; the application layer's
        /// variant takes its address from a data service instead.
        /// </summary>
        public Func<IRenderControlContext, IUri> Uri { get; set; }

        /// <summary>
        /// Gets or sets the login name of the account. It is not shown; it fills a hidden
        /// field that tells password managers which entry the new password belongs to.
        /// </summary>
        public Func<IRenderControlContext, string> Username { get; set; }

        /// <summary>
        /// Gets or sets the title (or an i18n key) of the card the control draws on its own.
        /// Framed by a dialog, the dialog's title bar names it instead.
        /// </summary>
        public Func<IRenderControlContext, string> Title { get; set; }

        /// <summary>
        /// Gets or sets the outline level of the card's heading, so the control fits the
        /// outline of the page it is placed on; the second level when not set.
        /// </summary>
        public Func<IRenderControlContext, int?> HeadingLevel { get; set; }

        /// <summary>
        /// Gets or sets a text (or an i18n key) shown above the fields, for example why the
        /// password has to be changed now.
        /// </summary>
        public Func<IRenderControlContext, string> Description { get; set; }

        /// <summary>
        /// Gets or sets whether the current password is asked for. It is by default, because
        /// a session left open must not be enough to take over the account; an application
        /// that has confirmed the user otherwise (a one-time link, say) can leave it out.
        /// </summary>
        public Func<IRenderControlContext, bool> RequireCurrentPassword { get; set; }

        /// <summary>
        /// Gets or sets the minimum length the browser checks and names below the new
        /// password. It is a convenience only: the endpoint decides.
        /// </summary>
        public Func<IRenderControlContext, int?> MinimumLength { get; set; }

        /// <summary>
        /// Gets or sets the address the browser goes to after the change. Without one the
        /// page the user is on reloads.
        /// </summary>
        public Func<IRenderControlContext, IUri> RedirectUri { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The control id.</param>
        public ControlPasswordChange(string id = null)
            : base(id)
        {
        }

        /// <summary>
        /// Converts the control to an HTML representation: the host element the JS
        /// controller builds the fields in.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var title = Title?.Invoke(renderContext);
            var description = Description?.Invoke(renderContext);
            var headingLevel = HeadingLevel?.Invoke(renderContext);
            var requireCurrent = RequireCurrentPassword?.Invoke(renderContext) ?? true;
            var minimumLength = MinimumLength?.Invoke(renderContext);

            return new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-password-change", GetClasses(renderContext)),
                Style = GetStyles(renderContext),
            }
                .AddUserAttribute("data-uri", Uri?.Invoke(renderContext)?.ToString())
                .AddUserAttribute("data-username", Username?.Invoke(renderContext))
                .AddUserAttribute("data-title", string.IsNullOrEmpty(title) ? null : I18N.Translate(renderContext, title))
                .AddUserAttribute("data-heading-level", headingLevel?.ToString())
                .AddUserAttribute("data-description", string.IsNullOrEmpty(description) ? null : I18N.Translate(renderContext, description))
                .AddUserAttribute("data-require-current", requireCurrent ? null : "false")
                .AddUserAttribute("data-minimum-length", minimumLength > 0 ? minimumLength.ToString() : null)
                .AddUserAttribute("data-redirect", RedirectUri?.Invoke(renderContext)?.ToString());
        }
    }
}
