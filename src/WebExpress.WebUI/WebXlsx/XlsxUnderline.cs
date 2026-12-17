namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names the underline of a font.
    /// </summary>
    public enum XlsxUnderline
    {
        /// <summary>
        /// No underline.
        /// </summary>
        None,

        /// <summary>
        /// One line under the text.
        /// </summary>
        Single,

        /// <summary>
        /// Two lines under the text.
        /// </summary>
        Double,

        /// <summary>
        /// One line across the full cell width, as accounting formats use it.
        /// </summary>
        SingleAccounting,

        /// <summary>
        /// Two lines across the full cell width.
        /// </summary>
        DoubleAccounting
    }
}
