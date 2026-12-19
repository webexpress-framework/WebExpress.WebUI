using System;
using System.Collections.Generic;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// How a worksheet is printed: paper, orientation, scaling, margins, headers, print area,
    /// repeated titles and page breaks.
    /// </summary>
    public sealed class XlsxPageSetup
    {
        private int _scale = 100;
        private XlsxPageMargins _margins = new();
        private string _printArea;
        private (int First, int Last)? _titleRows;
        private (int First, int Last)? _titleColumns;

        /// <summary>
        /// Gets or sets the paper size.
        /// </summary>
        public XlsxPaperSize PaperSize { get; set; }

        /// <summary>
        /// Gets or sets the orientation.
        /// </summary>
        public XlsxPageOrientation Orientation { get; set; }

        /// <summary>
        /// Gets or sets the scale in percent (10 to 400). Ignored while the sheet is fitted to
        /// pages.
        /// </summary>
        public int Scale
        {
            get => _scale;
            set
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(value, 10);
                ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 400);

                _scale = value;
            }
        }

        /// <summary>
        /// Gets the number of pages the sheet is fitted to across, or null when it is not
        /// fitted. Zero leaves the direction free.
        /// </summary>
        public int? FitToWidth { get; private set; }

        /// <summary>
        /// Gets the number of pages the sheet is fitted to down, or null when it is not
        /// fitted. Zero leaves the direction free.
        /// </summary>
        public int? FitToHeight { get; private set; }

        /// <summary>
        /// Gets or sets the margins.
        /// </summary>
        public XlsxPageMargins Margins
        {
            get => _margins;
            set => _margins = value ?? new XlsxPageMargins();
        }

        /// <summary>
        /// Returns the headers and footers.
        /// </summary>
        public XlsxHeaderFooter HeaderFooter { get; } = new();

        /// <summary>
        /// Gets or sets a value indicating whether the content is centered between the left and
        /// right margins.
        /// </summary>
        public bool CenterHorizontally { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the content is centered between the top and
        /// bottom margins.
        /// </summary>
        public bool CenterVertically { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the grid lines are printed.
        /// </summary>
        public bool PrintGridLines { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the row and column headings are printed.
        /// </summary>
        public bool PrintHeadings { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the sheet is printed in black and white.
        /// </summary>
        public bool BlackAndWhite { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the sheet is printed in draft quality.
        /// </summary>
        public bool Draft { get; set; }

        /// <summary>
        /// Gets or sets the number of the first page, or null to start at one.
        /// </summary>
        public int? FirstPageNumber { get; set; }

        /// <summary>
        /// Gets or sets the order in which the pages of a large sheet are printed.
        /// </summary>
        public XlsxPageOrder PageOrder { get; set; }

        /// <summary>
        /// Gets or sets the range that is printed, such as "A1:F40", or null for the used
        /// range.
        /// </summary>
        public string PrintArea
        {
            get => _printArea;
            set => _printArea = value is null ? null : XlsxReference.ParseArea(value, nameof(value)).Reference;
        }

        /// <summary>
        /// Gets the zero-based rows repeated at the top of every page, or null.
        /// </summary>
        public (int First, int Last)? TitleRows => _titleRows;

        /// <summary>
        /// Gets the zero-based columns repeated at the left of every page, or null.
        /// </summary>
        public (int First, int Last)? TitleColumns => _titleColumns;

        /// <summary>
        /// Returns the zero-based rows a new page starts at.
        /// </summary>
        public ISet<int> RowBreaks { get; } = new SortedSet<int>();

        /// <summary>
        /// Returns the zero-based columns a new page starts at.
        /// </summary>
        public ISet<int> ColumnBreaks { get; } = new SortedSet<int>();

        /// <summary>
        /// Returns a value indicating whether the page setup differs from Excel's defaults.
        /// </summary>
        internal bool HasPageSetup => PaperSize != XlsxPaperSize.Default || Orientation != XlsxPageOrientation.Default
            || _scale != 100 || FitToWidth is not null || FirstPageNumber is not null || BlackAndWhite || Draft
            || PageOrder != XlsxPageOrder.DownThenOver;

        /// <summary>
        /// Shrinks the sheet so that it fits a number of pages.
        /// </summary>
        /// <param name="width">The pages across, or 0 to leave the width free.</param>
        /// <param name="height">The pages down, or 0 to leave the height free.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxPageSetup FitToPages(int width = 1, int height = 0)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(width);
            ArgumentOutOfRangeException.ThrowIfNegative(height);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 32767);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(height, 32767);

            FitToWidth = width;
            FitToHeight = height;

            return this;
        }

        /// <summary>
        /// Stops fitting the sheet to pages, so that <see cref="Scale"/> applies again.
        /// </summary>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxPageSetup NoFitToPages()
        {
            FitToWidth = null;
            FitToHeight = null;

            return this;
        }

        /// <summary>
        /// Repeats rows at the top of every printed page.
        /// </summary>
        /// <param name="first">The zero-based first row.</param>
        /// <param name="last">The zero-based last row.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxPageSetup RepeatRows(int first, int last)
        {
            XlsxReference.CheckCell(first, 0);
            XlsxReference.CheckCell(last, 0);
            _titleRows = (Math.Min(first, last), Math.Max(first, last));

            return this;
        }

        /// <summary>
        /// Repeats columns at the left of every printed page.
        /// </summary>
        /// <param name="first">The zero-based first column.</param>
        /// <param name="last">The zero-based last column.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxPageSetup RepeatColumns(int first, int last)
        {
            XlsxReference.CheckCell(0, first);
            XlsxReference.CheckCell(0, last);
            _titleColumns = (Math.Min(first, last), Math.Max(first, last));

            return this;
        }

        /// <summary>
        /// Stops repeating rows and columns.
        /// </summary>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxPageSetup NoRepeat()
        {
            _titleRows = null;
            _titleColumns = null;

            return this;
        }
    }
}
