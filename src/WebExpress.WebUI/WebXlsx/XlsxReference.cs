using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebUI.WebSpreadsheet;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Builds and reads the A1 references a workbook uses in formulas, ranges and names.
    /// <para>
    /// Positions are zero-based, as everywhere in the framework; the A1 text is what users and
    /// formulas see. The conversion of a single cell is shared with the spreadsheet control
    /// (<see cref="SpreadsheetAddress"/>), so both agree on the limits of a sheet.
    /// </para>
    /// </summary>
    public static class XlsxReference
    {
        /// <summary>
        /// The largest number of rows of a sheet.
        /// </summary>
        public const int MaxRows = SpreadsheetAddress.MaxRows;

        /// <summary>
        /// The largest number of columns of a sheet.
        /// </summary>
        public const int MaxColumns = SpreadsheetAddress.MaxColumns;

        /// <summary>
        /// Returns the letters of a column.
        /// </summary>
        /// <param name="column">The zero-based column.</param>
        /// <returns>The letters, such as "A" or "AB".</returns>
        public static string ColumnName(int column)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, MaxColumns);

            return SpreadsheetAddress.ColumnName(column);
        }

        /// <summary>
        /// Returns the zero-based index of column letters.
        /// </summary>
        /// <param name="letters">The letters, case-insensitive.</param>
        /// <returns>The index.</returns>
        public static int ColumnIndex(string letters)
        {
            var index = SpreadsheetAddress.ColumnIndex(letters?.TrimStart('$'));

            return index < MaxColumns
                ? index
                : throw new ArgumentOutOfRangeException(nameof(letters), "The column lies beyond the last column of a sheet.");
        }

        /// <summary>
        /// Returns the reference of a cell.
        /// </summary>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        /// <param name="absolute">Whether the reference is absolute ($A$1), so it does not move when a formula is copied.</param>
        /// <returns>The reference, such as "B2".</returns>
        public static string Cell(int row, int column, bool absolute = false)
        {
            CheckCell(row, column);

            var rowText = (row + 1).ToString(CultureInfo.InvariantCulture);

            return absolute
                ? "$" + SpreadsheetAddress.ColumnName(column) + "$" + rowText
                : SpreadsheetAddress.ColumnName(column) + rowText;
        }

        /// <summary>
        /// Returns the reference of a rectangular range; a range of one cell is written as that cell.
        /// </summary>
        /// <param name="firstRow">The zero-based first row.</param>
        /// <param name="firstColumn">The zero-based first column.</param>
        /// <param name="lastRow">The zero-based last row.</param>
        /// <param name="lastColumn">The zero-based last column.</param>
        /// <param name="absolute">Whether the reference is absolute.</param>
        /// <returns>The reference, such as "A1:C3".</returns>
        public static string Range(int firstRow, int firstColumn, int lastRow, int lastColumn, bool absolute = false)
        {
            var first = Cell(Math.Min(firstRow, lastRow), Math.Min(firstColumn, lastColumn), absolute);
            var last = Cell(Math.Max(firstRow, lastRow), Math.Max(firstColumn, lastColumn), absolute);

            return first == last ? first : first + ":" + last;
        }

        /// <summary>
        /// Prefixes a reference with its sheet, as a formula on another sheet, a chart or a
        /// defined name needs it.
        /// </summary>
        /// <param name="sheetName">The name of the sheet.</param>
        /// <param name="reference">The reference on that sheet.</param>
        /// <returns>The reference, such as <c>'Sales 2026'!$A$1:$B$4</c>.</returns>
        public static string Qualify(string sheetName, string reference)
        {
            ArgumentException.ThrowIfNullOrEmpty(sheetName);
            ArgumentException.ThrowIfNullOrEmpty(reference);

            // quoting is always valid, and it spares the rules on which names may go unquoted
            return "'" + sheetName.Replace("'", "''") + "'!" + reference;
        }

        /// <summary>
        /// Reads the reference of a cell.
        /// </summary>
        /// <param name="reference">The reference, optionally with $ markers.</param>
        /// <param name="row">Receives the zero-based row.</param>
        /// <param name="column">Receives the zero-based column.</param>
        /// <returns>True if the text names a cell within the limits.</returns>
        public static bool TryParseCell(string reference, out int row, out int column)
        {
            return SpreadsheetAddress.TryParseCell(reference, out row, out column);
        }

        /// <summary>
        /// Reads the reference of a rectangular range or of a single cell.
        /// </summary>
        /// <param name="reference">The reference, without a sheet prefix.</param>
        /// <param name="firstRow">Receives the zero-based first row.</param>
        /// <param name="firstColumn">Receives the zero-based first column.</param>
        /// <param name="lastRow">Receives the zero-based last row.</param>
        /// <param name="lastColumn">Receives the zero-based last column.</param>
        /// <returns>True if the text names a range.</returns>
        public static bool TryParseRange(string reference, out int firstRow, out int firstColumn, out int lastRow, out int lastColumn)
        {
            var success = SpreadsheetAddress.TryParseRange(reference?.Trim(), out var first, out var last);

            (firstRow, firstColumn, lastRow, lastColumn) = success ? (first.Row, first.Column, last.Row, last.Column) : (-1, -1, -1, -1);

            return success;
        }

        /// <summary>
        /// Reads a range or fails with a message naming the parameter.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="parameter">The name of the parameter that carried it.</param>
        /// <returns>The area.</returns>
        internal static XlsxArea ParseArea(string reference, string parameter)
        {
            return TryParseRange(reference, out var r1, out var c1, out var r2, out var c2)
                ? new XlsxArea(r1, c1, r2, c2)
                : throw new ArgumentException($"'{reference}' is not a cell or a range.", parameter);
        }

        /// <summary>
        /// Reads a list of ranges separated by spaces or commas, as conditional formats and
        /// validations apply to.
        /// </summary>
        /// <param name="references">The references.</param>
        /// <param name="parameter">The name of the parameter that carried them.</param>
        /// <returns>The areas, at least one.</returns>
        internal static IReadOnlyList<XlsxArea> ParseAreas(string references, string parameter)
        {
            var parts = (references ?? "").Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries);

            return parts.Length == 0
                ? throw new ArgumentException("At least one range is required.", parameter)
                : parts.Select(x => ParseArea(x, parameter)).ToArray();
        }

        /// <summary>
        /// Splits a reference that may name its sheet, such as <c>'My Sheet'!$A$1:$B$2</c>.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="sheetName">Receives the sheet name, or null when the reference names none.</param>
        /// <param name="range">Receives the reference on the sheet.</param>
        internal static void SplitSheet(string reference, out string sheetName, out string range)
        {
            sheetName = null;
            range = reference?.Trim() ?? "";

            var bang = range.LastIndexOf('!');

            if (bang <= 0)
            {
                return;
            }

            var sheet = range[..bang];
            range = range[(bang + 1)..];
            sheetName = sheet.Length >= 2 && sheet[0] == '\'' && sheet[^1] == '\''
                ? sheet[1..^1].Replace("''", "'")
                : sheet;
        }

        /// <summary>
        /// Checks that a position lies on a sheet.
        /// </summary>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        internal static void CheckCell(int row, int column)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(row);
            ArgumentOutOfRangeException.ThrowIfNegative(column);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, MaxRows);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, MaxColumns);
        }
    }
}
