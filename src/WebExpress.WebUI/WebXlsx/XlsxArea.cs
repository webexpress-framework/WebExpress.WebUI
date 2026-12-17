namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A normalized rectangle of cells, the form every range takes inside the writer.
    /// </summary>
    /// <param name="FirstRow">The zero-based first row.</param>
    /// <param name="FirstColumn">The zero-based first column.</param>
    /// <param name="LastRow">The zero-based last row.</param>
    /// <param name="LastColumn">The zero-based last column.</param>
    internal readonly record struct XlsxArea(int FirstRow, int FirstColumn, int LastRow, int LastColumn)
    {
        /// <summary>
        /// Returns the number of rows.
        /// </summary>
        public int RowCount => LastRow - FirstRow + 1;

        /// <summary>
        /// Returns the number of columns.
        /// </summary>
        public int ColumnCount => LastColumn - FirstColumn + 1;

        /// <summary>
        /// Returns the relative reference.
        /// </summary>
        public string Reference => XlsxReference.Range(FirstRow, FirstColumn, LastRow, LastColumn);

        /// <summary>
        /// Returns the absolute reference.
        /// </summary>
        public string AbsoluteReference => XlsxReference.Range(FirstRow, FirstColumn, LastRow, LastColumn, true);

        /// <summary>
        /// Returns the reference of the top-left cell, which relative formulas of conditional
        /// formats and validations are written against.
        /// </summary>
        public string TopLeft => XlsxReference.Cell(FirstRow, FirstColumn);

        /// <summary>
        /// Determines whether a cell lies in the area.
        /// </summary>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        /// <returns>True when the cell lies inside.</returns>
        public bool Contains(int row, int column)
        {
            return row >= FirstRow && row <= LastRow && column >= FirstColumn && column <= LastColumn;
        }

        /// <summary>
        /// Determines whether two areas share at least one cell.
        /// </summary>
        /// <param name="other">The other area.</param>
        /// <returns>True when they overlap.</returns>
        public bool Intersects(XlsxArea other)
        {
            return FirstRow <= other.LastRow && other.FirstRow <= LastRow
                && FirstColumn <= other.LastColumn && other.FirstColumn <= LastColumn;
        }

        /// <summary>
        /// Returns the relative reference.
        /// </summary>
        /// <returns>The reference.</returns>
        public override string ToString() => Reference;
    }
}
