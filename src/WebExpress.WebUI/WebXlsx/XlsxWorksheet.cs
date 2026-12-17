using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// One worksheet of a workbook: its cells, rows and columns, and everything placed on or
    /// attached to them - merges, links, notes, validations, conditional formats, filters,
    /// tables, pictures and charts.
    /// <para>
    /// Rows, columns and cells are created on first access and only those that exist are
    /// written, so a sparse sheet stays small. Positions are zero-based; references use the
    /// A1 notation.
    /// </para>
    /// </summary>
    public sealed class XlsxWorksheet
    {
        private readonly SortedDictionary<int, XlsxRow> _rows = [];
        private readonly SortedDictionary<int, XlsxColumn> _columns = [];
        private readonly List<XlsxArea> _merges = [];
        private readonly List<XlsxHyperlink> _hyperlinks = [];
        private readonly Dictionary<(int Row, int Column), XlsxComment> _comments = [];
        private readonly List<XlsxDataValidation> _validations = [];
        private readonly List<XlsxConditionalFormat> _conditionalFormats = [];
        private readonly List<XlsxTable> _tables = [];
        private readonly List<XlsxImage> _images = [];
        private readonly List<XlsxChart> _charts = [];
        private string _name;
        private double _defaultRowHeight = 15;
        private double? _defaultColumnWidth;

        /// <summary>
        /// Returns the workbook the sheet belongs to.
        /// </summary>
        public XlsxWorkbook Workbook { get; }

        /// <summary>
        /// Gets or sets the name shown on the tab, unique within the workbook.
        /// </summary>
        public string Name
        {
            get => _name;
            set
            {
                Workbook.CheckSheetName(value, this);
                _name = value;
            }
        }

        /// <summary>
        /// Gets or sets whether the tab is shown.
        /// </summary>
        public XlsxSheetVisibility Visibility { get; set; }

        /// <summary>
        /// Gets or sets the color of the tab, or null for none.
        /// </summary>
        public XlsxColor? TabColor { get; set; }

        /// <summary>
        /// Returns how the sheet is shown when the file is opened.
        /// </summary>
        public XlsxSheetView View { get; } = new();

        /// <summary>
        /// Returns how the sheet is printed.
        /// </summary>
        public XlsxPageSetup PageSetup { get; } = new();

        /// <summary>
        /// Gets or sets the protection of the sheet, or null when it is not protected.
        /// </summary>
        public XlsxSheetProtection Protection { get; set; }

        /// <summary>
        /// Gets or sets the filter over a range of the sheet, or null. A sheet has at most one;
        /// tables carry filters of their own.
        /// </summary>
        public XlsxAutoFilter AutoFilter { get; set; }

        /// <summary>
        /// Gets or sets the height of rows without one of their own, in points.
        /// </summary>
        public double DefaultRowHeight
        {
            get => _defaultRowHeight;
            set => _defaultRowHeight = value is > 0 and <= 409 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Gets or sets the width of columns without one of their own, in characters, or null
        /// for Excel's default.
        /// </summary>
        public double? DefaultColumnWidth
        {
            get => _defaultColumnWidth;
            set => _defaultColumnWidth = value is null or (>= 0 and <= 255) ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Gets or sets a value indicating whether the summary row of a row group lies below
        /// the group rather than above it.
        /// </summary>
        public bool OutlineSummaryBelow { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the summary column of a column group lies to
        /// the right of the group rather than to the left.
        /// </summary>
        public bool OutlineSummaryRight { get; set; } = true;

        /// <summary>
        /// Returns the rows that exist, from top to bottom.
        /// </summary>
        public IEnumerable<XlsxRow> Rows => _rows.Values;

        /// <summary>
        /// Returns the columns that carry settings, from left to right.
        /// </summary>
        public IEnumerable<XlsxColumn> Columns => _columns.Values;

        /// <summary>
        /// Returns the merged ranges.
        /// </summary>
        public IEnumerable<string> MergedRanges => _merges.Select(x => x.Reference);

        /// <summary>
        /// Returns the hyperlinks.
        /// </summary>
        public IReadOnlyList<XlsxHyperlink> Hyperlinks => _hyperlinks;

        /// <summary>
        /// Returns the notes, from top to bottom and left to right.
        /// </summary>
        public IEnumerable<XlsxComment> Comments => _comments.Values.OrderBy(x => x.Row).ThenBy(x => x.Column);

        /// <summary>
        /// Returns the data validations.
        /// </summary>
        public IReadOnlyList<XlsxDataValidation> DataValidations => _validations;

        /// <summary>
        /// Returns the conditional formats, in the order their rules are evaluated.
        /// </summary>
        public IReadOnlyList<XlsxConditionalFormat> ConditionalFormats => _conditionalFormats;

        /// <summary>
        /// Returns the tables.
        /// </summary>
        public IReadOnlyList<XlsxTable> Tables => _tables;

        /// <summary>
        /// Returns the pictures.
        /// </summary>
        public IReadOnlyList<XlsxImage> Images => _images;

        /// <summary>
        /// Returns the charts.
        /// </summary>
        public IReadOnlyList<XlsxChart> Charts => _charts;

        /// <summary>
        /// Returns the merged ranges as rectangles.
        /// </summary>
        internal IReadOnlyList<XlsxArea> MergedAreas => _merges;

        /// <summary>
        /// Returns a cell, creating it when it does not exist.
        /// </summary>
        /// <param name="reference">The reference, such as "B2".</param>
        /// <returns>The cell.</returns>
        public XlsxCell this[string reference] => Cell(reference);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="workbook">The workbook.</param>
        /// <param name="name">The name, already checked by the workbook.</param>
        internal XlsxWorksheet(XlsxWorkbook workbook, string name)
        {
            Workbook = workbook;
            _name = name;
        }

        /// <summary>
        /// Returns a cell, creating it when it does not exist.
        /// </summary>
        /// <param name="reference">The reference, such as "B2".</param>
        /// <returns>The cell.</returns>
        public XlsxCell Cell(string reference)
        {
            return XlsxReference.TryParseCell(reference, out var row, out var column)
                ? Cell(row, column)
                : throw new ArgumentException($"'{reference}' is not a cell reference.", nameof(reference));
        }

        /// <summary>
        /// Returns a cell, creating it when it does not exist.
        /// </summary>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        /// <returns>The cell.</returns>
        public XlsxCell Cell(int row, int column)
        {
            XlsxReference.CheckCell(row, column);

            return Row(row).Cell(column);
        }

        /// <summary>
        /// Returns a cell, or null when it does not exist.
        /// </summary>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        /// <returns>The cell or null.</returns>
        public XlsxCell GetCell(int row, int column)
        {
            return _rows.GetValueOrDefault(row)?.GetCell(column);
        }

        /// <summary>
        /// Returns a row, creating it when it does not exist.
        /// </summary>
        /// <param name="index">The zero-based row.</param>
        /// <returns>The row.</returns>
        public XlsxRow Row(int index)
        {
            XlsxReference.CheckCell(index, 0);

            if (!_rows.TryGetValue(index, out var row))
            {
                row = new XlsxRow(this, index);
                _rows.Add(index, row);
            }

            return row;
        }

        /// <summary>
        /// Returns a row without creating it.
        /// </summary>
        /// <param name="index">The zero-based row.</param>
        /// <returns>The row, or null.</returns>
        internal XlsxRow FindRow(int index)
        {
            return _rows.GetValueOrDefault(index);
        }

        /// <summary>
        /// Returns the settings of a column, creating them when they do not exist.
        /// </summary>
        /// <param name="index">The zero-based column.</param>
        /// <returns>The column.</returns>
        public XlsxColumn Column(int index)
        {
            XlsxReference.CheckCell(0, index);

            if (!_columns.TryGetValue(index, out var column))
            {
                column = new XlsxColumn(this, index);
                _columns.Add(index, column);
            }

            return column;
        }

        /// <summary>
        /// Returns the settings of a column, creating them when they do not exist.
        /// </summary>
        /// <param name="letters">The column letters, such as "C".</param>
        /// <returns>The column.</returns>
        public XlsxColumn Column(string letters)
        {
            return Column(XlsxReference.ColumnIndex(letters));
        }

        /// <summary>
        /// Returns a range.
        /// </summary>
        /// <param name="reference">The reference, such as "A1:C3".</param>
        /// <returns>The range.</returns>
        public XlsxRange Range(string reference)
        {
            return new XlsxRange(this, XlsxReference.ParseArea(reference, nameof(reference)));
        }

        /// <summary>
        /// Returns a range.
        /// </summary>
        /// <param name="firstRow">The zero-based first row.</param>
        /// <param name="firstColumn">The zero-based first column.</param>
        /// <param name="lastRow">The zero-based last row.</param>
        /// <param name="lastColumn">The zero-based last column.</param>
        /// <returns>The range.</returns>
        public XlsxRange Range(int firstRow, int firstColumn, int lastRow, int lastColumn)
        {
            XlsxReference.CheckCell(firstRow, firstColumn);
            XlsxReference.CheckCell(lastRow, lastColumn);

            return new XlsxRange(this, new XlsxArea(
                Math.Min(firstRow, lastRow), Math.Min(firstColumn, lastColumn),
                Math.Max(firstRow, lastRow), Math.Max(firstColumn, lastColumn)));
        }

        /// <summary>
        /// Writes rows of values, starting at a cell.
        /// </summary>
        /// <param name="rows">The rows; each holds the values of its cells from left to right.</param>
        /// <param name="start">The top-left cell.</param>
        /// <param name="style">The format of the written cells, or null to keep theirs.</param>
        /// <returns>The range that was written.</returns>
        public XlsxRange SetData(IEnumerable<IEnumerable<object>> rows, string start = "A1", XlsxStyle style = null)
        {
            ArgumentNullException.ThrowIfNull(rows);

            if (!XlsxReference.TryParseCell(start, out var firstRow, out var firstColumn))
            {
                throw new ArgumentException($"'{start}' is not a cell reference.", nameof(start));
            }

            var row = firstRow;
            var lastColumn = firstColumn;

            foreach (var values in rows)
            {
                var column = firstColumn;

                foreach (var value in values ?? [])
                {
                    Cell(row, column).SetValue(value, style);
                    column++;
                }

                lastColumn = Math.Max(lastColumn, column - 1);
                row++;
            }

            return Range(firstRow, firstColumn, Math.Max(firstRow, row - 1), lastColumn);
        }

        /// <summary>
        /// Merges a range into one cell, which shows the value of the top-left cell.
        /// </summary>
        /// <param name="range">The range.</param>
        /// <returns>The range.</returns>
        /// <exception cref="InvalidOperationException">The range overlaps a merged range.</exception>
        public XlsxRange Merge(string range)
        {
            var area = XlsxReference.ParseArea(range, nameof(range));

            if (area.RowCount * (long)area.ColumnCount > 1 && !_merges.Contains(area))
            {
                if (_merges.Any(x => x.Intersects(area)))
                {
                    throw new InvalidOperationException($"The range {area} overlaps a merged range.");
                }

                _merges.Add(area);
            }

            return new XlsxRange(this, area);
        }

        /// <summary>
        /// Splits a merged range.
        /// </summary>
        /// <param name="range">The merged range.</param>
        /// <returns>True when the range was merged.</returns>
        public bool Unmerge(string range)
        {
            return _merges.Remove(XlsxReference.ParseArea(range, nameof(range)));
        }

        /// <summary>
        /// Freezes rows at the top and columns at the left, so they stay in view while the sheet
        /// scrolls.
        /// </summary>
        /// <param name="rows">The number of rows.</param>
        /// <param name="columns">The number of columns.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxWorksheet Freeze(int rows, int columns = 0)
        {
            View.FrozenRows = rows;
            View.FrozenColumns = columns;

            return this;
        }

        /// <summary>
        /// Links a cell to an address outside the workbook. A cell without a format of its own
        /// takes the hyperlink format.
        /// </summary>
        /// <param name="reference">The cell or range.</param>
        /// <param name="address">The absolute address (http, https, mailto, ftp, ftps or tel).</param>
        /// <param name="text">The text put into the cell, or null to keep its value - or show the address in an empty cell.</param>
        /// <param name="tooltip">The text shown when the pointer rests on the link, or null.</param>
        /// <returns>The link.</returns>
        public XlsxHyperlink AddHyperlink(string reference, string address, string text = null, string tooltip = null)
        {
            return AddLink(XlsxHyperlink.External(reference, address), text, tooltip);
        }

        /// <summary>
        /// Links a cell to a place inside the workbook. A cell without a format of its own takes
        /// the hyperlink format.
        /// </summary>
        /// <param name="reference">The cell or range.</param>
        /// <param name="location">The place, such as <c>'Summary'!A1</c> or a defined name.</param>
        /// <param name="text">The text put into the cell, or null to keep its value.</param>
        /// <param name="tooltip">The text shown when the pointer rests on the link, or null.</param>
        /// <returns>The link.</returns>
        public XlsxHyperlink AddInternalLink(string reference, string location, string text = null, string tooltip = null)
        {
            return AddLink(XlsxHyperlink.Internal(reference, location), text, tooltip);
        }

        /// <summary>
        /// Removes the hyperlinks of a cell or range.
        /// </summary>
        /// <param name="reference">The reference the links were added with.</param>
        /// <returns>True when a link was removed.</returns>
        public bool RemoveHyperlink(string reference)
        {
            var normalized = XlsxReference.ParseArea(reference, nameof(reference)).Reference;

            return _hyperlinks.RemoveAll(x => x.Reference == normalized) > 0;
        }

        /// <summary>
        /// Attaches a note to a cell, replacing the note it may have.
        /// </summary>
        /// <param name="reference">The cell.</param>
        /// <param name="text">The text.</param>
        /// <param name="author">The author, or null.</param>
        /// <returns>The note.</returns>
        public XlsxComment AddComment(string reference, string text, string author = null)
        {
            ArgumentNullException.ThrowIfNull(text);

            var area = XlsxReference.ParseArea(reference, nameof(reference));
            var comment = new XlsxComment(area.FirstRow, area.FirstColumn, text, author);
            _comments[(area.FirstRow, area.FirstColumn)] = comment;

            return comment;
        }

        /// <summary>
        /// Removes the note of a cell.
        /// </summary>
        /// <param name="reference">The cell.</param>
        /// <returns>True when the cell had a note.</returns>
        public bool RemoveComment(string reference)
        {
            var area = XlsxReference.ParseArea(reference, nameof(reference));

            return _comments.Remove((area.FirstRow, area.FirstColumn));
        }

        /// <summary>
        /// Adds a data validation.
        /// </summary>
        /// <param name="validation">The validation.</param>
        /// <returns>The validation.</returns>
        public XlsxDataValidation AddDataValidation(XlsxDataValidation validation)
        {
            ArgumentNullException.ThrowIfNull(validation);

            _validations.Add(validation);

            return validation;
        }

        /// <summary>
        /// Adds a conditional format.
        /// </summary>
        /// <param name="range">The ranges, separated by spaces.</param>
        /// <param name="rules">The rules.</param>
        /// <returns>The conditional format.</returns>
        public XlsxConditionalFormat AddConditionalFormat(string range, params IEnumerable<XlsxConditionalRule> rules)
        {
            var format = new XlsxConditionalFormat(range).Add(rules);
            _conditionalFormats.Add(format);

            return format;
        }

        /// <summary>
        /// Adds a table.
        /// </summary>
        /// <param name="table">The table.</param>
        /// <returns>The table.</returns>
        /// <exception cref="InvalidOperationException">The table overlaps another table, or its name is taken.</exception>
        public XlsxTable AddTable(XlsxTable table)
        {
            ArgumentNullException.ThrowIfNull(table);

            if (_tables.Any(x => x.Area.Intersects(table.Area)))
            {
                throw new InvalidOperationException($"The table {table.Name} overlaps another table.");
            }

            Workbook.CheckTableName(table.Name);
            _tables.Add(table);

            return table;
        }

        /// <summary>
        /// Writes rows of data below a row of headings and formats them as a table.
        /// </summary>
        /// <param name="name">The name of the table.</param>
        /// <param name="start">The top-left cell of the headings.</param>
        /// <param name="columns">The headings.</param>
        /// <param name="rows">The rows; each holds the values of its cells from left to right.</param>
        /// <returns>The table.</returns>
        public XlsxTable AddTable(string name, string start, IReadOnlyList<string> columns, IEnumerable<IEnumerable<object>> rows)
        {
            ArgumentNullException.ThrowIfNull(columns);

            if (columns.Count == 0)
            {
                throw new ArgumentException("A table has at least one column.", nameof(columns));
            }

            if (!XlsxReference.TryParseCell(start, out var firstRow, out var firstColumn))
            {
                throw new ArgumentException($"'{start}' is not a cell reference.", nameof(start));
            }

            var data = SetData(rows ?? [], XlsxReference.Cell(firstRow + 1, firstColumn));
            var lastRow = Math.Max(firstRow + 1, data.LastRow);
            var range = XlsxReference.Range(firstRow, firstColumn, lastRow, firstColumn + columns.Count - 1);

            return AddTable(new XlsxTable(name, range, columns));
        }

        /// <summary>
        /// Places a picture.
        /// </summary>
        /// <param name="data">The encoded picture (PNG, JPEG, GIF or BMP).</param>
        /// <param name="cell">The cell the top-left corner is anchored to.</param>
        /// <returns>The picture, whose size and offsets can still be changed.</returns>
        public XlsxImage AddImage(byte[] data, string cell)
        {
            var image = new XlsxImage(data, cell);
            _images.Add(image);

            return image;
        }

        /// <summary>
        /// Places a chart.
        /// </summary>
        /// <param name="type">The kind of chart.</param>
        /// <param name="cell">The cell the top-left corner is anchored to.</param>
        /// <returns>The chart, still without series.</returns>
        public XlsxChart AddChart(XlsxChartType type, string cell)
        {
            var chart = new XlsxChart(type, cell);
            _charts.Add(chart);

            return chart;
        }

        /// <summary>
        /// Groups rows one outline level deeper, so they can be collapsed to their summary row.
        /// </summary>
        /// <param name="first">The zero-based first row.</param>
        /// <param name="last">The zero-based last row.</param>
        /// <param name="collapsed">Whether the group starts collapsed.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxWorksheet GroupRows(int first, int last, bool collapsed = false)
        {
            (first, last) = (Math.Min(first, last), Math.Max(first, last));

            for (var index = first; index <= last; index++)
            {
                var row = Row(index);
                row.OutlineLevel = Math.Min(7, row.OutlineLevel + 1);
                row.Hidden |= collapsed;
            }

            var summary = OutlineSummaryBelow ? last + 1 : first - 1;

            if (collapsed && summary >= 0 && summary < XlsxReference.MaxRows)
            {
                Row(summary).Collapsed = true;
            }

            return this;
        }

        /// <summary>
        /// Groups columns one outline level deeper, so they can be collapsed to their summary column.
        /// </summary>
        /// <param name="first">The zero-based first column.</param>
        /// <param name="last">The zero-based last column.</param>
        /// <param name="collapsed">Whether the group starts collapsed.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxWorksheet GroupColumns(int first, int last, bool collapsed = false)
        {
            (first, last) = (Math.Min(first, last), Math.Max(first, last));

            for (var index = first; index <= last; index++)
            {
                var column = Column(index);
                column.OutlineLevel = Math.Min(7, column.OutlineLevel + 1);
                column.Hidden |= collapsed;
            }

            var summary = OutlineSummaryRight ? last + 1 : first - 1;

            if (collapsed && summary >= 0 && summary < XlsxReference.MaxColumns)
            {
                Column(summary).Collapsed = true;
            }

            return this;
        }

        /// <summary>
        /// Widens the columns to their content. Excel cannot measure on opening, so the width is
        /// estimated from the number of characters, the font size and boldness; text in merged
        /// cells is left out because it spans several columns.
        /// </summary>
        /// <param name="minWidth">The narrowest width in characters.</param>
        /// <param name="maxWidth">The widest width in characters.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxWorksheet AutoFitColumns(double minWidth = 4, double maxWidth = 80)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(minWidth);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(maxWidth, 255);
            ArgumentOutOfRangeException.ThrowIfLessThan(maxWidth, minWidth);

            var widths = new Dictionary<int, double>();

            foreach (var row in _rows.Values)
            {
                foreach (var cell in row.Cells)
                {
                    if (cell.IsEmpty || _merges.Any(x => x.Contains(cell.Row, cell.Column)))
                    {
                        continue;
                    }

                    var style = cell.Style ?? row.Style ?? _columns.GetValueOrDefault(cell.Column)?.Style ?? XlsxStyle.Default;
                    var text = cell.Value switch
                    {
                        DateTime date => date.TimeOfDay == TimeSpan.Zero ? "0000-00-00" : "0000-00-00 00:00",
                        double number => number.ToString(style.NumberFormat is null ? "G10" : "N2", CultureInfo.InvariantCulture),
                        _ => XlsxAutoFilter.DisplayText(cell.Value)
                    };
                    var longest = text.Split('\n').Max(x => x.Length);
                    var scale = (style.Font.Size ?? Workbook.DefaultFontSize) / 11.0 * (style.Font.Bold ? 1.1 : 1.0);
                    var width = longest * scale + 1.5;

                    widths[cell.Column] = Math.Max(widths.GetValueOrDefault(cell.Column), width);
                }
            }

            foreach (var (column, width) in widths)
            {
                Column(column).Width = Math.Round(Math.Clamp(width, minWidth, maxWidth), 2);
            }

            return this;
        }

        /// <summary>
        /// Protects the sheet.
        /// </summary>
        /// <param name="password">The password needed to remove the protection, or null.</param>
        /// <returns>The protection, whose permissions can still be changed.</returns>
        public XlsxSheetProtection Protect(string password = null)
        {
            Protection = new XlsxSheetProtection { Password = password };

            return Protection;
        }

        /// <summary>
        /// Defines a name visible on this sheet only.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="reference">What the name stands for.</param>
        /// <returns>The defined name.</returns>
        public XlsxDefinedName DefineName(string name, string reference)
        {
            return Workbook.DefineName(name, reference, this);
        }

        /// <summary>
        /// Returns the rectangle covering every cell that holds a value, a formula or a format.
        /// </summary>
        /// <returns>The rectangle, or null for an empty sheet.</returns>
        internal XlsxArea? UsedArea()
        {
            int? firstRow = null, lastRow = null, firstColumn = null, lastColumn = null;

            foreach (var row in _rows.Values)
            {
                foreach (var cell in row.Cells)
                {
                    if (cell.IsEmpty && cell.Style is null)
                    {
                        continue;
                    }

                    firstRow ??= row.Index;
                    lastRow = row.Index;
                    firstColumn = Math.Min(firstColumn ?? int.MaxValue, cell.Column);
                    lastColumn = Math.Max(lastColumn ?? -1, cell.Column);
                }
            }

            return firstRow is null ? null : new XlsxArea(firstRow.Value, firstColumn.Value, lastRow.Value, lastColumn.Value);
        }

        /// <summary>
        /// Adds a link and fills its cell.
        /// </summary>
        /// <param name="link">The link.</param>
        /// <param name="text">The text for the cell, or null.</param>
        /// <param name="tooltip">The tooltip, or null.</param>
        /// <returns>The link.</returns>
        private XlsxHyperlink AddLink(XlsxHyperlink link, string text, string tooltip)
        {
            link.Tooltip = tooltip;
            _hyperlinks.Add(link);

            var cell = Cell(link.Reference.Split(':')[0]);

            if (text is not null)
            {
                cell.Value = text;
            }
            else if (cell.IsEmpty && link.Address is not null)
            {
                cell.Value = link.Address;
            }

            cell.Style ??= XlsxStyle.Hyperlink;

            return link;
        }
    }
}
