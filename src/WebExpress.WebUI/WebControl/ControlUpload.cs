using System;
using System.Globalization;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a control that facilitates file uploads.
    /// </summary>
    public class ControlUpload : Control, IControlUpload
    {
        private readonly ControlForm _form;
        private readonly ControlFormItemInputFile _inputFile;

        /// <summary>
        /// Event to validate the input values.
        /// </summary>
        public event Action<ControlFormEventItemValidate<ControlFormInputValueFile>> ValidateItem;

        /// <summary>
        /// Event is raised when the form is about to be processed.
        /// </summary>
        public event Action<ControlFormEventItemProcess<ControlFormInputValueFile>> ProcessItem;

        /// <summary>
        /// Gets or sets the placeholder text displayed in the file upload area.
        /// </summary>
        public Func<IRenderControlFormContext, string> Placeholder { get; set; }

        /// <summary>
        /// Gets or sets the URI associated with the form.
        /// </summary>
        public Func<IRenderControlFormContext, IUri> Uri { get => _form.Uri; set => _form.Uri = value; }

        /// <summary>
        /// Gets or sets a value indicating whether multiple selections are allowed.
        /// </summary>
        public Func<IRenderControlFormContext, bool> Multiple { get; set; } = _ => true;

        /// <summary>
        /// Gets or sets the accept file types for the upload control.
        /// </summary> 
        public Func<IRenderControlFormContext, string> Accept { get; set; }

        /// <summary>
        /// Gets or sets the largest file, in bytes, the control takes. The browser refuses a larger
        /// one before sending it, and the server checks it again.
        /// </summary>
        public Func<IRenderControlFormContext, long?> MaxFileSize { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether automatic uploads are enabled.
        /// </summary>
        public Func<IRenderControlFormContext, bool> AutoUpload { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the dropzone is displayed in full-screen mode.
        /// </summary>
        public Func<IRenderControlFormContext, bool> FullScreenDropzone { get; set; }

        /// <summary>
        /// Gets or sets whether the page is read again once every file was taken.
        /// </summary>
        public Func<IRenderControlFormContext, bool> ReloadOnSuccess { get; set; }

        /// <summary>
        /// Gets or sets the name of the field of the enclosing form that receives a value of
        /// the server's answer.
        /// </summary>
        public Func<IRenderControlFormContext, string> TargetField { get; set; }

        /// <summary>
        /// Gets or sets which value of the server's answer the field receives ("file" when
        /// unset).
        /// </summary>
        public Func<IRenderControlFormContext, string> TargetProperty { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ControlUpload()
            : this(DeterministicId.Create())
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public ControlUpload(string id)
            : base(id)
        {
            // the name has to be the same in every process: a string hash code is randomized per
            // process, so an upload sent after a restart or to another cluster node would be dropped
            _form = new ControlForm($"upload_{id}");
            _inputFile = new ControlFormItemInputFile("file")
            {
                AcceptSource = x => [Accept?.Invoke(x as IRenderControlFormContext)],
                MaxFileSize = x => MaxFileSize?.Invoke(x as IRenderControlFormContext)
            };

            _inputFile.ValidateItem += OnValidate;
            _inputFile.ProcessItem += OnProcess;
            _form.Add(_inputFile);
        }

        /// <summary>
        /// Checks the form for correctness of the data.
        /// </summary>
        /// <param name="handler">The action to execute for validation the form.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IControlUpload Validate(Action<ControlFormEventItemValidate<ControlFormInputValueFile>> handler)
        {
            ValidateItem += handler;

            return this;
        }

        /// <summary>
        /// Processes the form with the specified handler.
        /// </summary>
        /// <param name="handler">The action to execute for processing the form.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IControlUpload Process(Action<ControlFormEventItemProcess<ControlFormInputValueFile>> handler)
        {
            ProcessItem += handler;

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
            var formRenderContext = new RenderControlFormContext(renderContext, _form);
            var name = _form.Name?.Invoke(formRenderContext) ?? _form.Id;
            var uri = _form.Uri?.Invoke(formRenderContext)?.ToString() ?? formRenderContext.Uri?.ToString();
            var multiple = Multiple?.Invoke(formRenderContext) ?? true;
            var placeholder = Placeholder?.Invoke(formRenderContext) ?? string.Empty;
            var accept = Accept?.Invoke(formRenderContext) ?? string.Empty;
            var autoUpload = AutoUpload?.Invoke(formRenderContext) ?? false;
            var fullScreenDropzone = FullScreenDropzone?.Invoke(formRenderContext) ?? false;

            _form.Render(formRenderContext, visualTree, _form.Items);

            var html = new HtmlElementTextContentDiv()
            {
                Id = Id,
                Class = Css.Concatenate("wx-webui-upload", GetClasses(renderContext)),
                Style = GetStyles(renderContext)
            }
                .AddUserAttribute("data-uri", uri)
                .AddUserAttribute("placeholder", I18N.Translate(formRenderContext, placeholder))
                .AddUserAttribute("data-multiple", !multiple ? "false" : null)
                .AddUserAttribute("data-accept", accept)
                .AddUserAttribute("data-max-size", MaxFileSize?.Invoke(formRenderContext)?.ToString(CultureInfo.InvariantCulture))
                .AddUserAttribute("data-autoupload", autoUpload ? "true" : null)
                .AddUserAttribute("data-fullscreen-dropzone", fullScreenDropzone ? "true" : null)
                .AddUserAttribute("data-reload", ReloadOnSuccess?.Invoke(formRenderContext) == true ? "true" : null)
                .AddUserAttribute("data-target-field", TargetField?.Invoke(formRenderContext))
                .AddUserAttribute("data-target-property", TargetProperty?.Invoke(formRenderContext))
                .AddUserAttribute("name", name);

            return html;
        }

        /// <summary>
        /// Raises the validation event.
        /// </summary>
        /// <param name="eventArgument">The event argument.</param>
        protected virtual void OnValidate(ControlFormEventItemValidate<ControlFormInputValueFile> eventArgument)
        {
            ValidateItem?.Invoke(eventArgument);
        }

        /// <summary>
        /// Raises the process event.
        /// </summary>
        /// <param name="eventArgument">The context in which the control is rendered.</param>
        protected virtual void OnProcess(ControlFormEventItemProcess<ControlFormInputValueFile> eventArgument)
        {
            ProcessItem?.Invoke(eventArgument);
        }
    }
}
