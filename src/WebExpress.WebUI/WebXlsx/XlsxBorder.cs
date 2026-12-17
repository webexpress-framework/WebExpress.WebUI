namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Describes the borders of a cell.
    /// <para>
    /// Excel draws a border shared by two cells from either cell, so a line between two cells
    /// needs to be set on one side only.
    /// </para>
    /// </summary>
    public sealed record XlsxBorder
    {
        /// <summary>
        /// Returns the border without any line.
        /// </summary>
        public static XlsxBorder None { get; } = new();

        /// <summary>
        /// Gets the left edge, or null for none.
        /// </summary>
        public XlsxBorderEdge Left { get; init; }

        /// <summary>
        /// Gets the right edge, or null for none.
        /// </summary>
        public XlsxBorderEdge Right { get; init; }

        /// <summary>
        /// Gets the top edge, or null for none.
        /// </summary>
        public XlsxBorderEdge Top { get; init; }

        /// <summary>
        /// Gets the bottom edge, or null for none.
        /// </summary>
        public XlsxBorderEdge Bottom { get; init; }

        /// <summary>
        /// Gets the diagonal line, drawn in the directions <see cref="DiagonalUp"/> and
        /// <see cref="DiagonalDown"/> select, or null for none.
        /// </summary>
        public XlsxBorderEdge Diagonal { get; init; }

        /// <summary>
        /// Gets a value indicating whether the diagonal rises from bottom left to top right.
        /// </summary>
        public bool DiagonalUp { get; init; }

        /// <summary>
        /// Gets a value indicating whether the diagonal falls from top left to bottom right.
        /// </summary>
        public bool DiagonalDown { get; init; }

        /// <summary>
        /// Creates a border with the same line on all four edges.
        /// </summary>
        /// <param name="style">The line style.</param>
        /// <param name="color">The line color, or null for automatic.</param>
        /// <returns>The border.</returns>
        public static XlsxBorder All(XlsxBorderStyle style, XlsxColor? color = null)
        {
            var edge = new XlsxBorderEdge(style, color);

            return new XlsxBorder { Left = edge, Right = edge, Top = edge, Bottom = edge };
        }
    }
}
