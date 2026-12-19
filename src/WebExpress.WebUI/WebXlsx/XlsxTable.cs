using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A table (Excel's "Format as Table"): a range with headings, banded rows, filter buttons
    /// and an optional totals row, which formulas address by name, such as
    /// <c>Sales[Amount]</c>.
    /// <para>
    /// Excel insists that the heading cells hold the column names. The writer puts the names
    /// into those cells, fills the totals row and the calculated columns, so the table only
    /// needs its columns described. A table without columns takes them from its heading cells.
    /// </para>
    /// </summary>
    public sealed partial class XlsxTable
    {
        [GeneratedRegex(@"\[@\[([^\]]+)\]\]|\[@([^\[\]]+)\]", RegexOptions.CultureInvariant)]
        private static partial Regex ThisRowPattern();

        private bool _showTotalsRow;

        /// <summary>
        /// Returns the name, unique within the workbook.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Returns the range, headings and totals row included.
        /// </summary>
        public string Range => Area.Reference;

        /// <summary>
        /// Returns the range as a rectangle.
        /// </summary>
        internal XlsxArea Area { get; private set; }

        /// <summary>
        /// Returns the columns, from left to right.
        /// </summary>
        public IList<XlsxTableColumn> Columns { get; } = [];

        /// <summary>
        /// Gets or sets the name of a built-in table style, such as <c>TableStyleLight9</c> or
        /// <c>TableStyleMedium2</c>, or null for none.
        /// </summary>
        public string StyleName { get; set; } = "TableStyleMedium2";

        /// <summary>
        /// Gets or sets a value indicating whether the first row holds the headings.
        /// </summary>
        public bool ShowHeaderRow { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the table ends in a totals row.
        /// </summary>
        /// <remarks>
        /// As in Excel, switching the totals row on adds a row below the data and switching it
        /// off removes that row again, so the data rows are never taken over by totals. A range
        /// that already holds its totals row is therefore given without it.
        /// </remarks>
        /// <exception cref="InvalidOperationException">The table already ends in the last row of the sheet.</exception>
        public bool ShowTotalsRow
        {
            get => _showTotalsRow;
            set
            {
                if (value == _showTotalsRow)
                {
                    return;
                }

                if (value && Area.LastRow >= XlsxReference.MaxRows - 1)
                {
                    throw new InvalidOperationException($"The table {Name} ends in the last row of the sheet and has no room for a totals row.");
                }

                Area = Area with { LastRow = Area.LastRow + (value ? 1 : -1) };
                _showTotalsRow = value;
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether rows are banded.
        /// </summary>
        public bool ShowRowStripes { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether columns are banded.
        /// </summary>
        public bool ShowColumnStripes { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the first column is emphasized.
        /// </summary>
        public bool ShowFirstColumn { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the last column is emphasized.
        /// </summary>
        public bool ShowLastColumn { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the headings carry filter buttons.
        /// </summary>
        public bool ShowFilterButtons { get; set; } = true;

        /// <summary>
        /// Gets or sets the id the writer assigns, unique within the workbook.
        /// </summary>
        internal int Id { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The name; letters, digits, underscores and periods, starting with a letter or underscore.</param>
        /// <param name="range">The range of headings and data, such as "A1:D20"; a totals row is added below it.</param>
        /// <param name="columns">The column headings, or none to take them from the heading cells.</param>
        public XlsxTable(string name, string range, params IEnumerable<string> columns)
        {
            if (!XlsxDefinedName.IsValidName(name) || name.Contains(' '))
            {
                throw new ArgumentException($"'{name}' is not a valid table name.", nameof(name));
            }

            Name = name;
            Area = XlsxReference.ParseArea(range, nameof(range));

            foreach (var column in columns ?? [])
            {
                Columns.Add(new XlsxTableColumn(column));
            }

            if (Columns.Count > 0 && Columns.Count != Area.ColumnCount)
            {
                throw new ArgumentException($"The range has {Area.ColumnCount} columns, but {Columns.Count} were named.", nameof(columns));
            }
        }

        /// <summary>
        /// Returns the rows of data, without headings and totals row.
        /// </summary>
        /// <returns>The zero-based first and last row; last is below first when the table has no data row.</returns>
        internal (int First, int Last) DataRows()
        {
            return (Area.FirstRow + (ShowHeaderRow ? 1 : 0), Area.LastRow - (ShowTotalsRow ? 1 : 0));
        }

        /// <summary>
        /// Returns the reference of a column as a formula writes it.
        /// </summary>
        /// <param name="column">The column name.</param>
        /// <returns>The reference, such as <c>Sales[[Amount]]</c>.</returns>
        internal string ColumnReference(string column)
        {
            return $"{Name}[[{EscapeColumn(column)}]]";
        }

        /// <summary>
        /// Rewrites the "this row" shorthand the Excel interface shows into the form the file
        /// stores, because Excel does not accept the shorthand in a file.
        /// </summary>
        /// <param name="formula">The formula.</param>
        /// <returns>The formula as stored.</returns>
        internal string ExpandThisRow(string formula)
        {
            return ThisRowPattern().Replace(formula, m =>
            {
                var column = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;

                return $"{Name}[[#This Row],[{column}]]";
            });
        }

        /// <summary>
        /// Escapes the characters a column name cannot carry unmarked within a structured reference.
        /// </summary>
        /// <param name="column">The column name.</param>
        /// <returns>The escaped name.</returns>
        private static string EscapeColumn(string column)
        {
            return Regex.Replace(column, @"(['\[\]#])", "'$1", RegexOptions.CultureInvariant);
        }
    }
}
