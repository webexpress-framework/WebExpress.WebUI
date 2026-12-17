namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names the reading order of cell content.
    /// </summary>
    public enum XlsxReadingOrder
    {
        /// <summary>
        /// The direction follows the first strong character of the content.
        /// </summary>
        Context,

        /// <summary>
        /// Content reads from left to right.
        /// </summary>
        LeftToRight,

        /// <summary>
        /// Content reads from right to left.
        /// </summary>
        RightToLeft
    }
}
