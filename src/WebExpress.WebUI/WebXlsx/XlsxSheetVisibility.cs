namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names whether a sheet tab is shown.
    /// </summary>
    public enum XlsxSheetVisibility
    {
        /// <summary>
        /// The tab is shown.
        /// </summary>
        Visible,

        /// <summary>
        /// The tab is hidden; the user can unhide it in Excel.
        /// </summary>
        Hidden,

        /// <summary>
        /// The tab is hidden and only a macro or this library can show it again.
        /// </summary>
        VeryHidden
    }
}
