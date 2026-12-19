using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// The dropdown filters over a range whose first row holds the column headings.
    /// <para>
    /// Excel stores which filters are set, but it does not apply them when it opens a file;
    /// the rows a filter excludes must already be hidden. The writer therefore evaluates the
    /// filters on the values of the cells and hides the rows that fail them, so the sheet opens
    /// in the filtered state the filters describe.
    /// </para>
    /// </summary>
    public sealed class XlsxAutoFilter
    {
        private readonly SortedDictionary<int, XlsxFilterColumn> _columns = [];

        /// <summary>
        /// Returns the range, headings included.
        /// </summary>
        public string Range => Area.Reference;

        /// <summary>
        /// Returns the range as a rectangle.
        /// </summary>
        internal XlsxArea Area { get; }

        /// <summary>
        /// Returns the columns that carry a filter.
        /// </summary>
        public IEnumerable<XlsxFilterColumn> Columns => _columns.Values;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="range">The range, headings included, such as "A1:F200".</param>
        public XlsxAutoFilter(string range)
        {
            Area = XlsxReference.ParseArea(range, nameof(range));
        }

        /// <summary>
        /// Returns the filter of a column, creating it when there is none.
        /// </summary>
        /// <param name="offset">The zero-based position of the column within the range.</param>
        /// <returns>The filter.</returns>
        public XlsxFilterColumn Column(int offset)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(offset);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(offset, Area.ColumnCount);

            if (!_columns.TryGetValue(offset, out var column))
            {
                column = new XlsxFilterColumn(offset);
                _columns.Add(offset, column);
            }

            return column;
        }

        /// <summary>
        /// Keeps only rows whose cell in a column shows one of the values.
        /// </summary>
        /// <param name="offset">The zero-based position of the column within the range.</param>
        /// <param name="values">The values.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxAutoFilter FilterValues(int offset, params IEnumerable<string> values)
        {
            var column = Column(offset);

            foreach (var value in values ?? [])
            {
                if (value is null || value.Length == 0)
                {
                    column.IncludeBlanks = true;
                }
                else
                {
                    column.Values.Add(value);
                }
            }

            return this;
        }

        /// <summary>
        /// Keeps only rows whose cell in a column passes one or two comparisons.
        /// </summary>
        /// <param name="offset">The zero-based position of the column within the range.</param>
        /// <param name="op">The first comparison.</param>
        /// <param name="value">The first operand; text compared with equality may use * and ?.</param>
        /// <param name="op2">The second comparison, or null.</param>
        /// <param name="value2">The second operand.</param>
        /// <param name="and">Whether both comparisons must pass rather than one.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxAutoFilter FilterCustom(int offset, XlsxFilterOperator op, string value, XlsxFilterOperator? op2 = null, string value2 = null, bool and = false)
        {
            var column = Column(offset);

            column.Custom.Clear();
            column.Custom.Add((op, value ?? ""));

            if (op2 is { } second)
            {
                column.Custom.Add((second, value2 ?? ""));
            }

            column.CustomAnd = and;

            return this;
        }

        /// <summary>
        /// Keeps only rows whose cell in a column is among the highest or lowest values.
        /// </summary>
        /// <param name="offset">The zero-based position of the column within the range.</param>
        /// <param name="count">The number of values, or the percentage.</param>
        /// <param name="bottom">Whether the lowest values are kept.</param>
        /// <param name="percent">Whether the count is a percentage.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxAutoFilter FilterTop(int offset, int count, bool bottom = false, bool percent = false)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(count, percent ? 100 : 500);

            var column = Column(offset);
            column.TopCount = count;
            column.Bottom = bottom;
            column.TopPercent = percent;

            return this;
        }

        /// <summary>
        /// Returns the rows of the range that its filters exclude.
        /// </summary>
        /// <param name="sheet">The worksheet holding the values.</param>
        /// <returns>The zero-based rows to hide.</returns>
        internal ISet<int> EvaluateHiddenRows(XlsxWorksheet sheet)
        {
            var hidden = new HashSet<int>();
            var active = _columns.Values.Where(IsActive).ToArray();

            if (active.Length == 0)
            {
                return hidden;
            }

            var firstData = Area.FirstRow + 1;

            foreach (var column in active)
            {
                var sheetColumn = Area.FirstColumn + column.Offset;
                var threshold = column.TopCount is not null ? TopThreshold(sheet, column, sheetColumn, firstData) : null;

                for (var row = firstData; row <= Area.LastRow; row++)
                {
                    if (!Passes(column, sheet.GetCell(row, sheetColumn)?.Value, threshold))
                    {
                        hidden.Add(row);
                    }
                }
            }

            return hidden;
        }

        /// <summary>
        /// Determines whether a filter column restricts anything.
        /// </summary>
        /// <param name="column">The filter column.</param>
        /// <returns>True when it carries a condition.</returns>
        internal static bool IsActive(XlsxFilterColumn column)
        {
            return column.Values.Count > 0 || column.IncludeBlanks || column.Custom.Count > 0 || column.TopCount is not null;
        }

        /// <summary>
        /// Determines the value the highest or lowest values must reach.
        /// </summary>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="column">The filter column.</param>
        /// <param name="sheetColumn">The zero-based column on the sheet.</param>
        /// <param name="firstData">The first row below the headings.</param>
        /// <returns>The threshold, or null when the column holds no numbers.</returns>
        private double? TopThreshold(XlsxWorksheet sheet, XlsxFilterColumn column, int sheetColumn, int firstData)
        {
            var numbers = new List<double>();

            for (var row = firstData; row <= Area.LastRow; row++)
            {
                if (sheet.GetCell(row, sheetColumn)?.Value is double number)
                {
                    numbers.Add(number);
                }
            }

            if (numbers.Count == 0)
            {
                return null;
            }

            numbers.Sort();

            if (!column.Bottom)
            {
                numbers.Reverse();
            }

            var count = column.TopPercent
                ? (int)Math.Ceiling(numbers.Count * column.TopCount.Value / 100.0)
                : column.TopCount.Value;

            return numbers[Math.Clamp(count, 1, numbers.Count) - 1];
        }

        /// <summary>
        /// Determines whether a value passes the filter of its column.
        /// </summary>
        /// <param name="column">The filter column.</param>
        /// <param name="value">The value of the cell.</param>
        /// <param name="threshold">The threshold of a top filter.</param>
        /// <returns>True when the row stays visible.</returns>
        private static bool Passes(XlsxFilterColumn column, object value, double? threshold)
        {
            var text = DisplayText(value);

            if (column.TopCount is not null)
            {
                return value is double number && threshold is { } limit && (column.Bottom ? number <= limit : number >= limit);
            }

            if (column.Custom.Count > 0)
            {
                var results = column.Custom.Select(x => Compare(x.Operator, x.Value, value, text));

                return column.CustomAnd ? results.All(x => x) : results.Any(x => x);
            }

            return text.Length == 0
                ? column.IncludeBlanks
                : column.Values.Any(x => string.Equals(x, text, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Evaluates one custom comparison.
        /// </summary>
        /// <param name="op">The comparison.</param>
        /// <param name="operand">The operand.</param>
        /// <param name="value">The value of the cell.</param>
        /// <param name="text">The text the cell shows.</param>
        /// <returns>True when the comparison passes.</returns>
        private static bool Compare(XlsxFilterOperator op, string operand, object value, string text)
        {
            if (value is double number && double.TryParse(operand, NumberStyles.Float, CultureInfo.InvariantCulture, out var limit))
            {
                return op switch
                {
                    XlsxFilterOperator.Equal => number == limit,
                    XlsxFilterOperator.NotEqual => number != limit,
                    XlsxFilterOperator.GreaterThan => number > limit,
                    XlsxFilterOperator.GreaterThanOrEqual => number >= limit,
                    XlsxFilterOperator.LessThan => number < limit,
                    _ => number <= limit
                };
            }

            if (op is XlsxFilterOperator.Equal or XlsxFilterOperator.NotEqual)
            {
                var pattern = "^" + Regex.Escape(operand).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                var match = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromSeconds(1));

                return op == XlsxFilterOperator.Equal ? match : !match;
            }

            var order = string.Compare(text, operand, StringComparison.OrdinalIgnoreCase);

            return op switch
            {
                XlsxFilterOperator.GreaterThan => order > 0,
                XlsxFilterOperator.GreaterThanOrEqual => order >= 0,
                XlsxFilterOperator.LessThan => order < 0,
                _ => order <= 0
            };
        }

        /// <summary>
        /// Returns the text a filter compares a value with.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The text.</returns>
        internal static string DisplayText(object value)
        {
            return value switch
            {
                null => "",
                string text => text,
                double number => number.ToString("G15", CultureInfo.InvariantCulture),
                bool flag => flag ? "TRUE" : "FALSE",
                DateTime date => date.TimeOfDay == TimeSpan.Zero
                    ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                XlsxRichText rich => rich.PlainText,
                XlsxError error => XlsxXml.ErrorText(error),
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString()
            };
        }
    }
}
