using System;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a dialog in which a signed-in user replaces their password, on top of the
    /// page they are on.
    /// </summary>
    /// <remarks>
    /// The dialog frames a <see cref="ControlPasswordChange"/> the way
    /// <see cref="ControlModalLogin"/> frames the login: the server emits the dialog sections
    /// around the control, and the JS controller <c>webexpress.webui.ModalPasswordChangeCtrl</c>
    /// lends it the title bar and moves its submit button onto the footer, ahead of the close
    /// button. The fields, the request and what follows success and failure stay the
    /// control's, so the application layer's REST-backed variant is framed unchanged.
    /// A button opens the dialog by its id (<see cref="ActionModal"/>); <see cref="AutoShow"/>
    /// opens it with the page, for a change the application demands.
    /// </remarks>
    public class ControlModalPasswordChange : ControlModal
    {
        private readonly ControlPasswordChange _change;

        /// <summary>
        /// Gets or sets the address the change is posted to.
        /// </summary>
        public Func<IRenderControlContext, IUri> Uri { get => _change.Uri; set => _change.Uri = value; }

        /// <summary>
        /// Gets or sets the login name of the account, which tells password managers which
        /// entry the new password belongs to.
        /// </summary>
        public Func<IRenderControlContext, string> Username { get => _change.Username; set => _change.Username = value; }

        /// <summary>
        /// Gets or sets a text (or an i18n key) shown above the fields, for example why the
        /// password has to be changed now.
        /// </summary>
        public Func<IRenderControlContext, string> Description { get => _change.Description; set => _change.Description = value; }

        /// <summary>
        /// Gets or sets whether the current password is asked for (it is by default).
        /// </summary>
        public Func<IRenderControlContext, bool> RequireCurrentPassword
        {
            get => _change.RequireCurrentPassword;
            set => _change.RequireCurrentPassword = value;
        }

        /// <summary>
        /// Gets or sets the minimum length the browser checks and names below the new password.
        /// </summary>
        public Func<IRenderControlContext, int?> MinimumLength { get => _change.MinimumLength; set => _change.MinimumLength = value; }

        /// <summary>
        /// Gets or sets the address the browser goes to after the change; without one the page reloads.
        /// </summary>
        public Func<IRenderControlContext, IUri> RedirectUri { get => _change.RedirectUri; set => _change.RedirectUri = value; }

        /// <summary>
        /// Gets or sets whether the dialog opens together with the page, for a password the
        /// application requires to be changed before anything else.
        /// </summary>
        public Func<IRenderControlContext, bool> AutoShow { get; set; }

        /// <summary>
        /// Initializes a new instance of the class with a generated id.
        /// </summary>
        public ControlModalPasswordChange()
            : this(DeterministicId.Create())
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The dialog id; the framed control takes it with the suffix <c>_change</c>.</param>
        /// <param name="content">Controls shown below the fields, a hint on good passwords, say.</param>
        public ControlModalPasswordChange(string id, params IControl[] content)
            : this(id, new ControlPasswordChange(id is not null ? $"{id}_change" : null), content)
        {
        }

        /// <summary>
        /// Initializes a new instance of the class around a given control, so a variant of the
        /// control (the application layer's REST-backed one) is framed by the same dialog.
        /// </summary>
        /// <param name="id">The dialog id.</param>
        /// <param name="change">The password change control the dialog frames.</param>
        /// <param name="content">Controls shown below the fields.</param>
        protected ControlModalPasswordChange(string id, ControlPasswordChange change, params IControl[] content)
            : base(id, content)
        {
            _change = change;

            // the dialog's title bar is the control's title, so the caption the control would
            // draw on its card is what the header defaults to
            Header = _ => "webexpress.webui:password.change.title";
        }

        /// <summary>
        /// Converts the dialog to an HTML representation: the dialog sections around the
        /// password change control.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered dialog.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var title = Header?.Invoke(renderContext);
            var size = Size?.Invoke(renderContext) ?? TypeModalSize.Default;
            var closeLabel = CloseLabel?.Invoke(renderContext);
            var scrollable = Scrollable?.Invoke(renderContext) ?? true;
            var autoShow = AutoShow?.Invoke(renderContext) ?? false;

            var header = new HtmlElementTextContentDiv(new HtmlText(I18N.Translate(renderContext, title)))
            {
                Class = "wx-modal-header"
            };

            // the fields lead the content; what a page adds reads below them
            var content = new HtmlElementTextContentDiv(_change.Render(renderContext, visualTree))
            {
                Class = "wx-modal-content"
            };
            content.Add(Content.Select(x => x.Render(renderContext, visualTree)));

            var footer = new HtmlElementTextContentDiv()
            {
                Class = "wx-modal-footer"
            };

            return new HtmlElementInteractiveDialog(header, content, footer)
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-modal-password-change", GetClasses(renderContext)),
                Style = GetStyles(renderContext)
            }
                .AddUserAttribute("data-size", size.ToClass())
                .AddUserAttribute("data-close-label", I18N.Translate(renderContext, closeLabel))
                .AddUserAttribute("data-scrollable", scrollable ? null : "false")
                .AddUserAttribute("data-auto-show", autoShow ? "true" : null);
        }
    }
}
