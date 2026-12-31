using System;
using System.Collections.Generic;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a modal confirmation form.
    /// </summary>
    public class ControlModalFormConfirm : ControlModalForm
    {
        /// <summary>
        /// Event is triggered when deletion is confirmed.
        /// </summary>
        public event EventHandler<ControlFormEvent> Confirm;

        /// <summary>
        /// Gets or sets the submit button icon.
        /// </summary>
        public Func<IRenderControlContext, IIcon> SubmitButtonIcon
        {
            get { return SubmitButton?.Icon; }
            set { SubmitButton.Icon = value; }
        }

        /// <summary>
        /// Gets or sets the submit button color.
        /// </summary>
        public Func<IRenderControlContext, PropertyColorButton> SubmitButtonColor
        {
            get { return SubmitButton?.Color; }
            set { SubmitButton.Color = value; }
        }

        /// <summary>
        /// Gets or sets the submit button label.
        /// </summary>
        public Func<IRenderControlContext, string> SubmitButtonLabel { get; set; }

        /// <summary>
        /// Gets or sets the content.
        /// </summary>
        public new ControlFormItem Content { get; set; }

        /// <summary>
        /// Gets or sets the submit button.
        /// </summary>
        private ControlFormItemButtonSubmit SubmitButton { get; } = new ControlFormItemButtonSubmit("submit");

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ControlModalFormConfirm()
            : this(DeterministicId.Create())
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id.</param>
        public ControlModalFormConfirm(string id, params IControlFormItem[] content)
            : base(id, content)
        {
            ProcessForm += (argument) =>
            {
                OnConfirm(argument.Context);
            };

            Icon = _ => new IconCircleQuestion();
            AddPrimaryButton(SubmitButton);
        }

        /// <summary>
        /// Triggers the confirm event.
        /// </summary>
        /// <param name="context">The context in which the control is rendered.</param>
        protected virtual void OnConfirm(IRenderControlFormContext context)
        {
            Confirm?.Invoke(this, new ControlFormEvent() { Context = context });
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var content = Content ?? new ControlFormItemStaticText()
            {
                Text = _ => I18N.Translate(renderContext.Request, "webexpress.webui:confirm.description")
            };

            return Render(renderContext, visualTree, [content]);
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <param name="items">The form items.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree, IEnumerable<IControlFormItem> items)
        {
            var header = Header?.Invoke(renderContext);
            var submitButtonLabel = SubmitButtonLabel?.Invoke(renderContext);

            if (string.IsNullOrWhiteSpace(header))
            {
                Header = _ => I18N.Translate(renderContext.Request, "webexpress.webui:confirm.header");
            }

            if (string.IsNullOrWhiteSpace(submitButtonLabel))
            {
                SubmitButtonLabel = _ => I18N.Translate(renderContext.Request, "webexpress.webui:confirm.label");
            }

            RedirectUri ??= _ => renderContext.Request.Uri;
            SubmitButton.Text = _ => submitButtonLabel;

            return base.Render(renderContext, visualTree, items);
        }
    }
}
