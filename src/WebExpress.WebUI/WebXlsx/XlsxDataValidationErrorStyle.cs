namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names how Excel reacts to a value that fails a validation.
    /// </summary>
    public enum XlsxDataValidationErrorStyle
    {
        /// <summary>
        /// The value is refused.
        /// </summary>
        Stop,

        /// <summary>
        /// The user is warned and may keep the value.
        /// </summary>
        Warning,

        /// <summary>
        /// The user is informed and the value is kept.
        /// </summary>
        Information
    }
}
