namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names how a sheet is displayed.
    /// </summary>
    public enum XlsxViewMode
    {
        /// <summary>
        /// The ordinary grid.
        /// </summary>
        Normal,

        /// <summary>
        /// The pages as they are printed, with headers and margins.
        /// </summary>
        PageLayout,

        /// <summary>
        /// The grid with the page breaks drawn over it.
        /// </summary>
        PageBreakPreview
    }
}
