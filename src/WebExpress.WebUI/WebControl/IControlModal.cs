using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a modal control that extends the base control functionality.
    /// </summary>
    public interface IControlModal : IControl
    {
        /// <summary>
        /// Gets the content.
        /// </summary>
        IEnumerable<IControl> Content { get; }

        /// <summary>
        /// Gets or sets the header.
        /// </summary>
        Func<IRenderControlContext, string> Header { get; }

        /// <summary>
        /// Gets an optional icon shown in front of the header. None by default, so a modal
        /// that implements this interface without it keeps compiling.
        /// </summary>
        Func<IRenderControlContext, IIcon> Icon => null;

        /// <summary>
        /// Gets an optional badge shown directly after the header. None by default, so a modal
        /// that implements this interface without it keeps compiling.
        /// </summary>
        Func<IRenderControlContext, string> Badge => null;

        /// <summary>
        /// Gets the background color of the badge; the neutral secondary fill by default.
        /// </summary>
        Func<IRenderControlContext, PropertyColorBackgroundBadge> BadgeColor => null;

        /// <summary>
        /// Gets or sets the size of the modal dialog.
        /// </summary>
        /// <value>
        /// One of the values of the <see cref="TypeModalSize"/> enumeration, specifying the size of the modal.
        /// </value>
        /// <remarks>
        /// This property allows you to define the size of the modal dialog, such as Default, Small, Large, ExtraLarge, or Fullscreen.
        /// </remarks>
        Func<IRenderControlContext, TypeModalSize> Size { get; }

        /// <summary>
        /// Gets or sets the label for the close button of the modal.
        /// </summary>
        Func<IRenderControlContext, string> CloseLabel { get; }

        /// <summary>
        /// Gets or sets whether the modal body is scrollable (renders the WebExpress
        /// "modal-dialog-scrollable" variant). Defaults to <c>true</c>. Set to <c>false</c>
        /// only when the dialog should grow with its content instead of scrolling; a menu
        /// opened by a control inside the body is positioned against the viewport and is
        /// no longer clipped by the scrollable body, so it is not a reason to opt out.
        /// </summary>
        Func<IRenderControlContext, bool> Scrollable { get; }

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
        IControlModal Add(params IControl[] controls);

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
        IControlModal Add(IEnumerable<IControl> controls);

        /// <summary>
        /// Removes a control from the content of the modal.
        /// </summary>
        /// <param name="control">The control to remove from the content.</param>
        /// <returns>The current instance for method chaining.</returns>
        /// <remarks>
        /// This method allows removing a specific control from the content collection of
        /// the modal.
        /// </remarks>
        IControlModal Remove(IControl control);
    }
}
