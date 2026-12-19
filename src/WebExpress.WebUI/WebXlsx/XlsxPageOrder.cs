namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names the order in which a sheet larger than one page is printed.
    /// </summary>
    public enum XlsxPageOrder
    {
        /// <summary>
        /// Pages are printed down the rows first, then across.
        /// </summary>
        DownThenOver,

        /// <summary>
        /// Pages are printed across the columns first, then down.
        /// </summary>
        OverThenDown
    }
}
