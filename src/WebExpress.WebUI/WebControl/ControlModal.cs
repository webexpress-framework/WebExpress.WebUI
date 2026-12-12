using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a modal control that can display content in a modal dialog.
    /// </summary>
    public class ControlModal : Control, IControlModal
    {
        private readonly List<IControl> _content = [];

        /// <summary>
        /// Returns the content.
        /// </summary>
        public IEnumerable<IControl> Content => _content;

        /// <summary>
        /// Gets or sets the header.
        /// </summary>
        public Func<IRenderControlContext, string> Header { get; set; }

        /// <summary>
        /// Gets or sets an optional icon shown in front of the header. It names the kind of
        /// dialog at a glance (a warning, a record type) without lengthening the title; it is
        /// decoration only, so the title alone has to say what the dialog is about.
        /// </summary>
        public Func<IRenderControlContext, IIcon> Icon { get; set; }

        /// <summary>
        /// Gets or sets an optional badge shown directly after the header - a state, a count, a
        /// short verdict about what the dialog shows. Unlike the icon it is text and carries
        /// meaning, so it is read together with the title.
        /// </summary>
        public Func<IRenderControlContext, string> Badge { get; set; }

        /// <summary>
        /// Gets or sets the background color of the badge. Accepts both system colors (e.g.
        /// <see cref="TypeColorBackgroundBadge.Danger"/>) and user-defined colors (e.g.
        /// <c>"gold"</c>). Without one the badge takes the neutral secondary fill.
        /// </summary>
        public Func<IRenderControlContext, PropertyColorBackgroundBadge> BadgeColor { get; set; }

        /// <summary>
        /// Gets or sets the size of the modal dialog.
        /// </summary>
        /// <value>
        /// One of the values of the <see cref="TypeModalSize"/> enumeration, specifying the size of the modal.
        /// </value>
        /// <remarks>
        /// This property allows you to define the size of the modal dialog, such as Default, Small, Large, ExtraLarge, or Fullscreen.
        /// </remarks>
        public Func<IRenderControlContext, TypeModalSize> Size { get; set; }

        /// <summary>
        /// Gets or sets the label for the close button of the modal.
        /// </summary>
        public Func<IRenderControlContext, string> CloseLabel { get; set; } = _ => "webexpress.webui:modal.close.label";

        /// <summary>
        /// Gets or sets whether the modal body is scrollable (renders the WebExpress
        /// "modal-dialog-scrollable" variant). Defaults to <c>true</c>. Set to <c>false</c>
        /// only when the dialog should grow with its content instead of scrolling; a menu
        /// opened by a control inside the body is positioned against the viewport and is
        /// no longer clipped by the scrollable body, so it is not a reason to opt out.
        /// </summary>
        public Func<IRenderControlContext, bool> Scrollable { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ControlModal()
            : this(DeterministicId.Create())
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        /// <param name="content">The content of the html element.</param>
        public ControlModal(string id, params IControl[] content)
            : base(id)
        {
            _content.AddRange(content);
        }

        /// <summary>
        /// Adds one or more controls to the content of the modal.
        /// </summary>
        /// <param name="controls">The controls to add to the modal.</param>
        /// <returns>The current instance for method chaining.</returns>
        /// <remarks>
        /// This method allows adding one or multiple controls to the content collection of
        /// the modal. It is useful for dynamically constructing the user interface by appending
        /// various controls to the panel's content.
        ///
        /// Example usage:
        /// <code>
        /// var modal = new ControlModal();
        /// var text1 = new ControlText { Text = "Save" };
        /// var text2 = new ControlText { Text = "Cancel" };
        /// modal.Add(text1, text2);
        /// </code>
        ///
        /// This method accepts any control that implements the <see cref="IControl"/> interface.
        /// </remarks>
        public IControlModal Add(params IControl[] controls)
        {
            _content.AddRange(controls);

            return this;
        }

        /// <summary>
        /// Adds one or more controls to the content of the modal.
        /// </summary>
        /// <param name="controls">The controls to add to the modal.</param>
        /// <returns>The current instance for method chaining.</returns>
        /// <remarks>
        /// This method allows adding one or multiple controls to the content collection of
        /// the modal. It is useful for dynamically constructing the user interface by appending
        /// various controls to the panel's content.
        ///
        /// Example usage:
        /// <code>
        /// var modal = new ControlModal();
        /// var text1 = new ControlText { Text = "Save" };
        /// var text2 = new ControlText { Text = "Cancel" };
        /// modal.Add(text1, text2);
        /// </code>
        ///
        /// This method accepts any control that implements the <see cref="IControl"/> interface.
        /// </remarks>
        public IControlModal Add(IEnumerable<IControl> controls)
        {
            _content.AddRange(controls);

            return this;
        }

        /// <summary>
        /// Removes a control from the content of the modal.
        /// </summary>
        /// <param name="control">The control to remove from the content.</param>
        /// <returns>The current instance for method chaining.</returns>
        /// <remarks>
        /// This method allows removing a specific control from the content collection of
        /// the modal.
        /// </remarks>
        public IControlModal Remove(IControl control)
        {
            _content.Remove(control);

            return this;
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var size = Size?.Invoke(renderContext) ?? TypeModalSize.Default;
            var closeLabel = CloseLabel?.Invoke(renderContext);
            var scrollable = Scrollable?.Invoke(renderContext) ?? true;

            var header = RenderHeader(renderContext, visualTree);

            var content = new HtmlElementTextContentDiv([.. _content.Select(x => x.Render(renderContext, visualTree))])
            {
                Class = "wx-modal-content"
            };

            var footer = new HtmlElementTextContentDiv()
            {
                Class = "wx-modal-footer"
            };

            var html = new HtmlElementInteractiveDialog(header, content, footer)
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-modal", GetClasses(renderContext))
            }
                .AddUserAttribute("data-size", size.ToClass())
                .AddUserAttribute("data-close-label", I18N.Translate(renderContext, closeLabel));

            // only emit the attribute when opting out; absent means scrollable (the js default)
            if (!scrollable)
            {
                html = html.AddUserAttribute("data-scrollable", "false");
            }

            return html;
        }

        /// <summary>
        /// Renders the header section the client lifts onto the dialog's title bar. Every
        /// dialog control builds its header here, so the title and the optional icon look the
        /// same in each of them.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>
        /// The header section, carrying the icon (if any) ahead of the title and the badge (if
        /// any) behind it.
        /// </returns>
        protected virtual HtmlElementTextContentDiv RenderHeader(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var title = Header?.Invoke(renderContext);
            var icon = Icon?.Invoke(renderContext);

            var header = new HtmlElementTextContentDiv()
            {
                Class = "wx-modal-header"
            };

            if (icon is not null)
            {
                // the icon travels in its own element, which the client places in front of the
                // heading rather than inside it: remote dialogs rewrite the heading with the title
                // of what they load, and the icon has to outlive that. the title reads the same
                // with or without it, so assistive technology is spared the duplicate.
                header.Add(new HtmlElementTextSemanticsSpan(new ControlIcon()
                {
                    Icon = _ => icon
                }.Render(renderContext, visualTree))
                {
                    Class = "wx-modal-icon"
                }
                    .AddUserAttribute("aria-hidden", "true"));
            }

            header.Add(new HtmlText(I18N.Translate(renderContext, title)));

            var badge = Badge?.Invoke(renderContext);

            if (!string.IsNullOrWhiteSpace(badge))
            {
                var badgeColor = BadgeColor?.Invoke(renderContext)
                    ?? new PropertyColorBackgroundBadge(TypeColorBackgroundBadge.Secondary);

                // like the icon, the badge stands beside the heading so a remote dialog's title
                // rewrite keeps it; the client adds it to the dialog's accessible name instead
                header.Add(new HtmlElementTextSemanticsSpan(new HtmlText(I18N.Translate(renderContext, badge)))
                {
                    Class = Css.Concatenate("badge wx-modal-badge", badgeColor.ToClass()),
                    Style = badgeColor.ToStyle()
                });
            }

            return header;
        }
    }
}
