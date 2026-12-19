using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// The settings of one column of a worksheet.
    /// </summary>
    public sealed class XlsxColumn
    {
        private double? _width;
        private int _outlineLevel;

        /// <summary>
        /// Returns the worksheet the column belongs to.
        /// </summary>
        public XlsxWorksheet Worksheet { get; }

        /// <summary>
        /// Returns the zero-based index.
        /// </summary>
        public int Index { get; }

        /// <summary>
        /// Returns the letters of the column.
        /// </summary>
        public string Name => XlsxReference.ColumnName(Index);

        /// <summary>
        /// Gets or sets the width as Excel shows it in its column width dialog - the number of
        /// digits of the default font that fit (0 to 255) - or null for the default width.
        /// </summary>
        public double? Width
        {
            get => _width;
            set
            {
                if (value is { } width && (double.IsNaN(width) || width < 0 || width > 255))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "A column is between 0 and 255 characters wide.");
                }

                _width = value;
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the column is hidden.
        /// </summary>
        public bool Hidden { get; set; }

        /// <summary>
        /// Gets or sets the outline level (0 to 7) that groups the column with its neighbors.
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
        /// Gets or sets a value indicating whether the group this column summarizes is collapsed.
        /// </summary>
        public bool Collapsed { get; set; }

        /// <summary>
        /// Gets or sets the format of cells of the column that have none of their own and whose
        /// row has none either, or null.
        /// </summary>
        public XlsxStyle Style { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="worksheet">The worksheet.</param>
        /// <param name="index">The zero-based index.</param>
        internal XlsxColumn(XlsxWorksheet worksheet, int index)
        {
            Worksheet = worksheet;
            Index = index;
        }
    }
}
