using System;
using System.Globalization;
using System.Linq;
using System.Text;
using WebExpress.WebUI.WebSpreadsheet;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Translates formulas as Excel stores them into the form the spreadsheet control reads.
    /// <para>
    /// Excel writes a formula filled down a column once and lets the other cells share it, so
    /// a reader has to move its relative references by the distance to each sharing cell. It
    /// also marks functions newer than Excel 2007 with prefixes such as <c>_xlfn.</c>, which
    /// only exist in the file. The formula is scanned token by token rather than with a
    /// pattern, because texts, quoted sheet names and structured references may contain
    /// anything that looks like a reference.
    /// </para>
    /// </summary>
    internal static class XlsxFormula
    {
        private static readonly string[] _prefixes = ["_xlfn.", "_xlws.", "_xlpm.", "_xludf."];

        /// <summary>
        /// Translates a formula.
        /// </summary>
        /// <param name="formula">The formula as stored, without "=".</param>
        /// <param name="rows">The rows to move relative references by.</param>
        /// <param name="columns">The columns to move relative references by.</param>
        /// <returns>The formula without prefixes and with moved references; a reference moved off the grid becomes #REF!.</returns>
        public static string Translate(string formula, int rows, int columns)
        {
            var text = formula ?? "";
            var result = new StringBuilder(text.Length + 8);
            var i = 0;

            while (i < text.Length)
            {
                var ch = text[i];

                if (ch is '"' or '\'')
                {
                    var end = SkipQuoted(text, i);
                    result.Append(text, i, end - i);
                    i = end;
                }
                else if (ch == '[')
                {
                    var end = SkipBracket(text, i);
                    result.Append(text, i, end - i);
                    i = end;
                }
                else if (IsWordChar(ch))
                {
                    var start = i;

                    while (i < text.Length && IsWordChar(text[i]))
                    {
                        i++;
                    }

                    var word = text[start..i];
                    var next = i < text.Length ? text[i] : '\0';

                    if (next is '!' or '(' or '[')
                    {
                        // a sheet, a function or a table, never a reference of its own
                        result.Append(StripPrefixes(word));
                    }
                    else if (next == ':' && ReadWord(text, i + 1) is { } second
                        && ((IsColumn(word) && IsColumn(second)) || (IsRow(word) && IsRow(second))))
                    {
                        // whole columns (A:C) or whole rows (2:5) only form a reference as a pair
                        result.Append(MoveLine(word, rows, columns)).Append(':').Append(MoveLine(second, rows, columns));
                        i += 1 + second.Length;
                    }
                    else if (IsCell(word))
                    {
                        result.Append(MoveCell(word, rows, columns));
                    }
                    else
                    {
                        result.Append(StripPrefixes(word));
                    }
                }
                else
                {
                    result.Append(ch);
                    i++;
                }
            }

            return result.ToString();
        }

        /// <summary>
        /// Moves a cell reference such as B$3.
        /// </summary>
        /// <param name="word">The reference.</param>
        /// <param name="rows">The rows to move by.</param>
        /// <param name="columns">The columns to move by.</param>
        /// <returns>The moved reference, or #REF!.</returns>
        private static string MoveCell(string word, int rows, int columns)
        {
            var columnAbsolute = word[0] == '$';
            var letters = 0;
            var start = columnAbsolute ? 1 : 0;

            while (char.IsAsciiLetter(word[start + letters]))
            {
                letters++;
            }

            var rowPart = word[(start + letters)..];
            var rowAbsolute = rowPart[0] == '$';
            var column = SpreadsheetAddress.ColumnIndex(word.Substring(start, letters)) + (columnAbsolute ? 0 : columns);
            var row = int.Parse(rowAbsolute ? rowPart[1..] : rowPart, CultureInfo.InvariantCulture) - 1 + (rowAbsolute ? 0 : rows);

            if (row < 0 || row >= SpreadsheetAddress.MaxRows || column < 0 || column >= SpreadsheetAddress.MaxColumns)
            {
                return "#REF!";
            }

            return (columnAbsolute ? "$" : "") + SpreadsheetAddress.ColumnName(column)
                + (rowAbsolute ? "$" : "") + (row + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Moves one end of a range of whole columns or rows.
        /// </summary>
        /// <param name="word">The column letters or the row number, optionally with "$".</param>
        /// <param name="rows">The rows to move by.</param>
        /// <param name="columns">The columns to move by.</param>
        /// <returns>The moved end, or #REF!.</returns>
        private static string MoveLine(string word, int rows, int columns)
        {
            var absolute = word[0] == '$';
            var body = absolute ? word[1..] : word;

            if (IsColumn(word))
            {
                var column = SpreadsheetAddress.ColumnIndex(body) + (absolute ? 0 : columns);

                return column < 0 || column >= SpreadsheetAddress.MaxColumns ? "#REF!" : (absolute ? "$" : "") + SpreadsheetAddress.ColumnName(column);
            }

            var row = int.Parse(body, CultureInfo.InvariantCulture) + (absolute ? 0 : rows);

            return row < 1 || row > SpreadsheetAddress.MaxRows ? "#REF!" : (absolute ? "$" : "") + row.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Determines whether a word is a cell reference.
        /// </summary>
        /// <param name="word">The word.</param>
        /// <returns>True for references such as A1 or $B$2 inside the grid.</returns>
        private static bool IsCell(string word) => SpreadsheetAddress.TryParseCell(word, out _, out _);

        /// <summary>
        /// Determines whether a word names a column, such as $C.
        /// </summary>
        /// <param name="word">The word.</param>
        /// <returns>True for one to three letters inside the grid.</returns>
        private static bool IsColumn(string word)
        {
            var body = word.StartsWith('$') ? word[1..] : word;

            return body.Length is > 0 and <= 3 && body.All(char.IsAsciiLetter) && SpreadsheetAddress.ColumnIndex(body) < SpreadsheetAddress.MaxColumns;
        }

        /// <summary>
        /// Determines whether a word names a row, such as $4.
        /// </summary>
        /// <param name="word">The word.</param>
        /// <returns>True for a row number inside the grid.</returns>
        private static bool IsRow(string word)
        {
            var body = word.StartsWith('$') ? word[1..] : word;

            return body.Length is > 0 and <= 7 && body.All(char.IsAsciiDigit)
                && int.Parse(body, CultureInfo.InvariantCulture) is >= 1 and <= SpreadsheetAddress.MaxRows;
        }

        /// <summary>
        /// Removes the prefixes Excel puts before newer functions and parameter names.
        /// </summary>
        /// <param name="word">The word.</param>
        /// <returns>The word as written by a user.</returns>
        private static string StripPrefixes(string word)
        {
            var stripped = true;

            while (stripped)
            {
                stripped = false;

                foreach (var prefix in _prefixes)
                {
                    if (word.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        word = word[prefix.Length..];
                        stripped = true;
                    }
                }
            }

            return word;
        }

        /// <summary>
        /// Reads the word starting at a position.
        /// </summary>
        /// <param name="text">The formula.</param>
        /// <param name="start">The position.</param>
        /// <returns>The word, or null when none starts there.</returns>
        private static string ReadWord(string text, int start)
        {
            var end = start;

            while (end < text.Length && IsWordChar(text[end]))
            {
                end++;
            }

            return end > start ? text[start..end] : null;
        }

        /// <summary>
        /// Finds the end of a text or a quoted sheet name; a doubled quote stands for itself.
        /// </summary>
        /// <param name="text">The formula.</param>
        /// <param name="start">The position of the opening quote.</param>
        /// <returns>The position after the closing quote.</returns>
        private static int SkipQuoted(string text, int start)
        {
            var quote = text[start];
            var i = start + 1;

            while (i < text.Length)
            {
                if (text[i] == quote)
                {
                    if (i + 1 < text.Length && text[i + 1] == quote)
                    {
                        i += 2;
                        continue;
                    }

                    return i + 1;
                }

                i++;
            }

            return text.Length;
        }

        /// <summary>
        /// Finds the end of a bracketed part, such as a structured reference or the index of an
        /// external workbook, which may nest.
        /// </summary>
        /// <param name="text">The formula.</param>
        /// <param name="start">The position of the opening bracket.</param>
        /// <returns>The position after the matching bracket.</returns>
        private static int SkipBracket(string text, int start)
        {
            var depth = 0;

            for (var i = start; i < text.Length; i++)
            {
                switch (text[i])
                {
                    case '\'' when i + 1 < text.Length:
                        // an apostrophe escapes the next character inside a structured reference
                        i++;
                        break;
                    case '[':
                        depth++;
                        break;
                    case ']' when --depth == 0:
                        return i + 1;
                }
            }

            return text.Length;
        }

        /// <summary>
        /// Determines whether a character continues a name, a number or a reference.
        /// </summary>
        /// <param name="ch">The character.</param>
        /// <returns>True for letters, digits and the characters names may hold.</returns>
        private static bool IsWordChar(char ch) => char.IsLetterOrDigit(ch) || ch is '_' or '.' or '$' or '\\' or '?';
    }
}
