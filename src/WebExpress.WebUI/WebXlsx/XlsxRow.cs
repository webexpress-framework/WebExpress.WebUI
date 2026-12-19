using System;
using System.Collections.Generic;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// One row of a worksheet: its cells and the settings that apply to the row as a whole.
    /// </summary>
    public sealed class XlsxRow
    {
        private readonly SortedDictionary<int, XlsxCell> _cells = [];
        private double? _height;
        private int _outlineLevel;

        /// <summary>
        /// Returns the worksheet the row belongs to.
        /// </summary>
        public XlsxWorksheet Worksheet { get; }

        /// <summary>
        /// Returns the zero-based index.
        /// </summary>
        public int Index { get; }

        /// <summary>
        /// Gets or sets the height in points (0 to 409), or null for the default height.
        /// </summary>
        public double? Height
        {
            get => _height;
            set
            {
                if (value is { } height && (double.IsNaN(height) || height < 0 || height > 409))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "A row is between 0 and 409 points high.");
                }

                _height = value;
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the row is hidden.
        /// </summary>
        public bool Hidden { get; set; }

        /// <summary>
        /// Gets or sets the outline level (0 to 7) that groups the row with its neighbors.
        /// </summary>
        public int OutlineLevel
        {
            get => _outlineLevel;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 7);

                _outlineLevel = value;
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the group this row summarizes is collapsed.
        /// </summary>
        public bool Collapsed { get; set; }

        /// <summary>
        /// Gets or sets the format of cells of the row that have none of their own, or null.
        /// </summary>
        public XlsxStyle Style { get; set; }

        /// <summary>
        /// Returns the cells that exist, from left to right.
        /// </summary>
        public IEnumerable<XlsxCell> Cells => _cells.Values;

        /// <summary>
        /// Returns a value indicating whether the row carries a setting of its own.
        /// </summary>
        internal bool HasSettings => _height is not null || Hidden || _outlineLevel > 0 || Collapsed || Style is not null;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="worksheet">The worksheet.</param>
        /// <param name="index">The zero-based index.</param>
        internal XlsxRow(XlsxWorksheet worksheet, int index)
        {
            Worksheet = worksheet;
            Index = index;
        }

        /// <summary>
        /// Returns a cell of the row, creating it when it does not exist.
        /// </summary>
        /// <param name="column">The zero-based column.</param>
        /// <returns>The cell.</returns>
        public XlsxCell Cell(int column)
        {
            XlsxReference.CheckCell(Index, column);

            if (!_cells.TryGetValue(column, out var cell))
            {
                cell = new XlsxCell(Worksheet, Index, column);
                _cells.Add(column, cell);
            }

            return cell;
        }

        /// <summary>
        /// Returns a cell of the row, or null when it does not exist.
        /// </summary>
        /// <param name="column">The zero-based column.</param>
        /// <returns>The cell or null.</returns>
        public XlsxCell GetCell(int column)
        {
            return _cells.GetValueOrDefault(column);
        }

        /// <summary>
        /// Removes a cell.
        /// </summary>
        /// <param name="column">The zero-based column.</param>
        /// <returns>True when the cell existed.</returns>
        public bool RemoveCell(int column)
        {
            return _cells.Remove(column);
        }
    }
}
