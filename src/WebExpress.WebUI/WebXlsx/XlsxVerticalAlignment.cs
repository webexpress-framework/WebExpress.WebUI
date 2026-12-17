namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names the vertical alignment of cell content.
    /// </summary>
    public enum XlsxVerticalAlignment
    {
        /// <summary>
        /// Content at the bottom edge, as Excel does by default.
        /// </summary>
        Bottom,

        /// <summary>
        /// Content centered in the cell.
        /// </summary>
        Center,

        /// <summary>
        /// Content at the top edge.
        /// </summary>
        Top,

        /// <summary>
        /// Lines spread to fill the cell height.
        /// </summary>
        Justify,

        /// <summary>
        /// Lines spread evenly across the cell height.
        /// </summary>
        Distributed
    }
}
