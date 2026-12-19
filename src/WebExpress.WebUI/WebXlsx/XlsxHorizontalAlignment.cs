namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names the horizontal alignment of cell content.
    /// </summary>
    public enum XlsxHorizontalAlignment
    {
        /// <summary>
        /// Text to the left, numbers to the right, as Excel does by default.
        /// </summary>
        General,

        /// <summary>
        /// Content to the left edge.
        /// </summary>
        Left,

        /// <summary>
        /// Content centered in the cell.
        /// </summary>
        Center,

        /// <summary>
        /// Content to the right edge.
        /// </summary>
        Right,

        /// <summary>
        /// Content repeated until the cell is full.
        /// </summary>
        Fill,

        /// <summary>
        /// Wrapped text spread to both edges.
        /// </summary>
        Justify,

        /// <summary>
        /// Content centered across the selection of adjacent empty cells, without merging them.
        /// </summary>
        CenterContinuous,

        /// <summary>
        /// Each line spread evenly across the cell.
        /// </summary>
        Distributed
    }
}
