using System;
using System.Collections.Generic;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a modal form control for file uploads, providing functionality for 
    /// file validation, processing, and submission.
    /// </summary>
    /// <remarks>This control allows users to upload files through a modal form 
    /// interface. It supports file validation, customizable submit button properties, and 
    /// event handling for file upload confirmation. The control can be configured with 
    /// prologue and epilogue areas, as well as a redirect URI  for post-submission
    /// navigation.
    /// </remarks>
    public class ControlModalFormFileUpload : ControlModalForm, IControlModalFormFileUpload
    {
        /// <summary>
        /// Gets or sets the files that are accepted.
        /// </summary>
        public IEnumerable<string> AcceptFile { get => File.AcceptFile; }

        /// <summary>
        /// Gets or sets the largest file, in bytes, the dialog takes.
        /// </summary>
        public Func<IRenderControlContext, long?> MaxFileSize
        {
            get { return File.MaxFileSize; }
            set { File.MaxFileSize = value; }
        }

        /// <summary>
        /// Event is raised when the form is about to be processed.
        /// </summary>
        public event Action<ControlFormEventFormUpload> UploadForm;

        /// <summary>
        /// Gets or sets the file.
        /// </summary>
        private ControlFormItemInputFile File { get; } = new ControlFormItemInputFile()
        {
            Name = _ => "file",
            Help = _ => "fileupload.file.description",
            Icon = _ => new IconImage(),
            Margin = _ => new PropertySpacingMargin
            (
                PropertySpacing.Space.None,
                PropertySpacing.Space.None,
                PropertySpacing.Space.None,
                PropertySpacing.Space.Three
            )
        };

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
        public Func<IRenderControlContext, string> SubmitButtonLabel
        {
            get { return SubmitButton?.Text; }
            set { SubmitButton.Text = value; }
        }

        /// <summary>
        /// Gets or sets the prologue area.
        /// </summary>
        public ControlFormItem Prologue { get; set; }

        /// <summary>
        /// Gets or sets the epilogue area.
        /// </summary>
        public ControlFormItem Epilogue { get; set; }

        /// <summary>
        /// Gets or sets the submit button.
        /// </summary>
        private ControlFormItemButtonSubmit SubmitButton { get; set; }
            = new ControlFormItemButtonSubmit();

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The control id.</param>
        public ControlModalFormFileUpload(string id)
            : this(id, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The control id.</param>
        /// <param name="content">The form controls.</param>
        public ControlModalFormFileUpload(string id, params ControlFormItem[] content)
            : base(id)
        {
            Add(Prologue);
            Add(File);
            Add(content ?? []);
            Add(Epilogue);
            AddSecondaryButton(SubmitButton);

            Initialize(x =>
            {
                Header = _ => I18N.Translate(x.Context, "webexpress.webui:fileupload.header");
                SubmitButtonLabel = _ => I18N.Translate(x.Context, "webexpress.webui:fileupload.label");
            });


            Icon = _ => new IconUpload();
            SubmitButtonIcon = _ => new IconUpload();
            SubmitButtonColor = _ => new PropertyColorButton(TypeColorButton.Primary);

            File.ValidateItem += OnValidation;
            ProcessForm += OnProcessForm;
        }

        /// <summary>
        /// The interface's event is the public one: a handler registered through the
        /// interface must fire alongside one registered on the class, so both accessors go
        /// to the same delegate.
        /// </summary>
        event Action<ControlFormEventFormUpload> IControlModalFormFileUpload.UploadForm
        {
            add => UploadForm += value;
            remove => UploadForm -= value;
        }

        /// <summary>
        /// Adds one or more accepted file types to the dialog.
        /// </summary>
        /// <param name="types">The extensions or media types, as in the html accept attribute.</param>
        public void AddAcceptFile(params string[] types)
        {
            File.AddAcceptFile(types);
        }

        /// <summary>
        /// Upload the form with data using the specified action.
        /// </summary>
        /// <param name="handler">The action to execute for filling the form.</param>
        /// <returns>The current instance for method chaining.</returns>
        public virtual IControlModalFormFileUpload Upload(Action<ControlFormEventFormUpload> handler)
        {
            UploadForm += handler;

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
            return base.Render(renderContext, visualTree, Items);
        }

        /// <summary>
        /// Validation of the upload file.
        /// </summary>
        /// <param name="eventArgs">The event argument.</param>
        private void OnValidation(ControlFormEventItemValidate<ControlFormInputValueFile> eventArgs)
        {
            var name = File.Name?.Invoke(eventArgs.Context);

            // the dialog exists to deliver a file, so a submission without one is the one
            // error it has to name itself - the input is not marked required, because the
            // message is the dialog's rather than the field's
            eventArgs.Add
            (
                eventArgs.Context.Request.GetParameter(name) is not ParameterFile,
                "webexpress.webui:fileupload.file.validation.error.nofile"
            );
        }

        /// <summary>
        /// Processing of the form.
        /// </summary>
        /// <param name="sender">The trigger of the event.</param>
        /// <param name="e">The event argument.</param>
        private void OnProcessForm(ControlFormEventFormProcess eventArgs)
        {
            var name = File.Name?.Invoke(eventArgs.Context);
            if (eventArgs.Context.Request.GetParameter(name) is ParameterFile file)
            {
                OnUpload(new ControlFormEventFormUpload()
                {
                    File = file
                });
            }
        }

        /// <summary>
        /// Triggers the upload event
        /// </summary>
        /// <param name="eventArgs">The event argument.</param>
        protected virtual void OnUpload(ControlFormEventFormUpload eventArgs)
        {
            UploadForm?.Invoke(eventArgs);
        }
    }
}
