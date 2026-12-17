using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// The way a worksheet is shown when the file is opened: frozen panes, zoom, grid and the
    /// selected cell.
    /// </summary>
    public sealed class XlsxSheetView
    {
        private int _frozenRows;
        private int _frozenColumns;
        private int _zoom = 100;
        private string _activeCell;
        private string _topLeftCell;

        /// <summary>
        /// Gets or sets the number of rows that stay in place while the sheet scrolls.
        /// </summary>
        public int FrozenRows
        {
            get => _frozenRows;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value, XlsxReference.MaxRows);

                _frozenRows = value;
            }
        }

        /// <summary>
        /// Gets or sets the number of columns that stay in place while the sheet scrolls.
        /// </summary>
        public int FrozenColumns
        {
            get => _frozenColumns;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value, XlsxReference.MaxColumns);

                _frozenColumns = value;
            }
        }

        /// <summary>
        /// Gets or sets the zoom in percent (10 to 400).
        /// </summary>
        public int Zoom
        {
            get => _zoom;
            set
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(value, 10);
                ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 400);

                _zoom = value;
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the grid lines are shown.
        /// </summary>
        public bool ShowGridLines { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the row and column headings are shown.
        /// </summary>
        public bool ShowHeadings { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether zero values are shown; otherwise their cells
        /// look empty.
        /// </summary>
        public bool ShowZeros { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether formulas are shown instead of their results.
        /// </summary>
        public bool ShowFormulas { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the outline symbols of grouped rows and columns
        /// are shown.
        /// </summary>
        public bool ShowOutlineSymbols { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the sheet runs from right to left, as for
        /// Arabic or Hebrew.
        /// </summary>
        public bool RightToLeft { get; set; }

        /// <summary>
        /// Gets or sets how the sheet is displayed.
        /// </summary>
        public XlsxViewMode Mode { get; set; }

        /// <summary>
        /// Gets or sets the cell that is selected, or null for the first cell.
        /// </summary>
        public string ActiveCell
        {
            get => _activeCell;
            set => _activeCell = value is null ? null : XlsxReference.ParseArea(value, nameof(value)).TopLeft;
        }

        /// <summary>
        /// Gets or sets the cell shown in the top-left corner of the window, or null for the
        /// first cell. With frozen panes it is the first cell of the scrolling part.
        /// </summary>
        public string TopLeftCell
        {
            get => _topLeftCell;
            set => _topLeftCell = value is null ? null : XlsxReference.ParseArea(value, nameof(value)).TopLeft;
        }
    }
}
