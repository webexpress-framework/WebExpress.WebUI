using System;
using WebExpress.WebCore.WebUri;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a control that supports upload functionality.
    /// </summary>
    public interface IControlUpload : IControl
    {
        /// <summary>
        /// Gets the placeholder text displayed in the file upload area.
        /// </summary>
        Func<IRenderControlFormContext, string> Placeholder { get; }

        /// <summary>
        /// Gets the URI associated with the form.
        /// </summary>
        Func<IRenderControlFormContext, IUri> Uri { get; }

        /// <summary>
        /// Gets a value indicating whether multiple selections are allowed.
        /// </summary>
        Func<IRenderControlFormContext, bool> Multiple { get; }

        /// <summary>
        /// Gets or sets the accept file types for the upload control.
        /// </summary> 
        Func<IRenderControlFormContext, string> Accept { get; }

        /// <summary>
        /// Gets the largest file, in bytes, the control takes.
        /// </summary>
        Func<IRenderControlFormContext, long?> MaxFileSize { get; }

        /// <summary>
        /// Gets a value indicating whether automatic uploads are enabled.
        /// </summary>
        Func<IRenderControlFormContext, bool> AutoUpload { get; }

        /// <summary>
        /// Gets or sets a value indicating whether the dropzone is displayed in full-screen mode.
        /// </summary>
        Func<IRenderControlFormContext, bool> FullScreenDropzone { get; }

        /// <summary>
        /// Gets whether the page is read again once every file was taken.
        /// </summary>
        Func<IRenderControlFormContext, bool> ReloadOnSuccess { get; }

        /// <summary>
        /// Gets the name of the form field that receives a value of the server's answer.
        /// </summary>
        Func<IRenderControlFormContext, string> TargetField { get; }

        /// <summary>
        /// Gets which value of the server's answer the field receives.
        /// </summary>
        Func<IRenderControlFormContext, string> TargetProperty { get; }

        /// <summary>
        /// Checks the form for correctness of the data.
        /// </summary>
        /// <param name="handler">The action to execute for validation the form.</param>
        /// <returns>The current instance for method chaining.</returns>
        IControlUpload Validate(Action<ControlFormEventItemValidate<ControlFormInputValueFile>> handler);

        /// <summary>
        /// Processes the form with the specified handler.
        /// </summary>
        /// <param name="handler">The action to execute for processing the form.</param>
        /// <returns>The current instance for method chaining.</returns>
        IControlUpload Process(Action<ControlFormEventItemProcess<ControlFormInputValueFile>> handler);
    }
}
