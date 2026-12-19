namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Describes how content is placed within a cell.
    /// </summary>
    public sealed record XlsxAlignment
    {
        /// <summary>
        /// Returns the alignment Excel uses by default.
        /// </summary>
        public static XlsxAlignment Default { get; } = new();

        /// <summary>
        /// Gets the horizontal alignment.
        /// </summary>
        public XlsxHorizontalAlignment Horizontal { get; init; }

        /// <summary>
        /// Gets the vertical alignment.
        /// </summary>
        public XlsxVerticalAlignment Vertical { get; init; }

        /// <summary>
        /// Gets a value indicating whether text wraps at the cell edge. Excel does not grow the
        /// row on its own when the file is opened, so a wrapped row needs an explicit height
        /// to show more than one line.
        /// </summary>
        public bool WrapText { get; init; }

        /// <summary>
        /// Gets a value indicating whether the text shrinks until it fits the cell width.
        /// </summary>
        public bool ShrinkToFit { get; init; }

        /// <summary>
        /// Gets the indent in steps of about three characters (0 to 250). Excel honors it only
        /// for left, right and distributed alignment.
        /// </summary>
        public int Indent { get; init; }

        /// <summary>
        /// Gets the rotation of the text: 0 to 90 degrees counterclockwise, -1 to -90 degrees
        /// clockwise, or 255 for letters stacked vertically.
        /// </summary>
        public int TextRotation { get; init; }

        /// <summary>
        /// Gets the reading order.
        /// </summary>
        public XlsxReadingOrder ReadingOrder { get; init; }

        /// <summary>
        /// Gets a value indicating whether the last line of distributed text is spread as well.
        /// </summary>
        public bool JustifyLastLine { get; init; }
    }
}
