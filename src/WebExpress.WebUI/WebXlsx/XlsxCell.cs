using System;
using System.Globalization;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// One cell of a worksheet: a value or a formula, and its format.
    /// <para>
    /// The value accepts the .NET types a cell can represent - text, all numeric types,
    /// <see cref="bool"/>, <see cref="DateTime"/>, <see cref="DateTimeOffset"/>,
    /// <see cref="DateOnly"/>, <see cref="TimeOnly"/>, <see cref="TimeSpan"/>,
    /// <see cref="XlsxRichText"/> and <see cref="XlsxError"/> - and stores anything else as its
    /// invariant text. Dates and times become serial numbers with a date or time format, so
    /// Excel can calculate with them.
    /// </para>
    /// </summary>
    public sealed class XlsxCell
    {
        /// <summary>
        /// The largest number of characters a cell holds.
        /// </summary>
        public const int MaxTextLength = 32767;

        /// <summary>
        /// The largest number of characters of a formula.
        /// </summary>
        public const int MaxFormulaLength = 8192;

        private object _value;
        private string _formula;
        private string _arrayRange;

        /// <summary>
        /// Returns the worksheet the cell belongs to.
        /// </summary>
        public XlsxWorksheet Worksheet { get; }

        /// <summary>
        /// Returns the zero-based row.
        /// </summary>
        public int Row { get; }

        /// <summary>
        /// Returns the zero-based column.
        /// </summary>
        public int Column { get; }

        /// <summary>
        /// Returns the reference of the cell, such as "B2".
        /// </summary>
        public string Reference => XlsxReference.Cell(Row, Column);

        /// <summary>
        /// Gets or sets the value. For a formula cell it is the result shown until Excel has
        /// recalculated, which also is what readers without a formula engine display.
        /// </summary>
        public object Value
        {
            get => _value;
            set => _value = Normalize(value);
        }

        /// <summary>
        /// Gets or sets the formula, with or without the leading "=", for example
        /// <c>SUM(B2:B10)</c>. Functions are written with their English names and arguments are
        /// separated by commas, whatever the language of the reader.
        /// </summary>
        public string Formula
        {
            get => _formula;
            set
            {
                var formula = value?.Trim();

                if (formula?.StartsWith('=') == true)
                {
                    formula = formula[1..].TrimStart();
                }

                if (formula?.Length > MaxFormulaLength)
                {
                    throw new ArgumentException($"A formula holds at most {MaxFormulaLength} characters.", nameof(value));
                }

                _formula = string.IsNullOrEmpty(formula) ? null : formula;
            }
        }

        /// <summary>
        /// Gets or sets the range an array formula spills into, with this cell as its top-left
        /// cell, or null for an ordinary formula.
        /// </summary>
        public string ArrayRange
        {
            get => _arrayRange;
            set
            {
                if (value is null)
                {
                    _arrayRange = null;

                    return;
                }

                var area = XlsxReference.ParseArea(value, nameof(value));

                if (area.FirstRow != Row || area.FirstColumn != Column)
                {
                    throw new ArgumentException("An array formula starts in its top-left cell.", nameof(value));
                }

                _arrayRange = area.Reference;
            }
        }

        /// <summary>
        /// Gets or sets the format, or null to fall back to the format of the row, then of the
        /// column, then the default.
        /// </summary>
        public XlsxStyle Style { get; set; }

        /// <summary>
        /// Returns a value indicating whether the cell holds neither a value nor a formula.
        /// </summary>
        public bool IsEmpty => _formula is null && (_value is null || _value is string { Length: 0 });

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="worksheet">The worksheet.</param>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        internal XlsxCell(XlsxWorksheet worksheet, int row, int column)
        {
            Worksheet = worksheet;
            Row = row;
            Column = column;
        }

        /// <summary>
        /// Sets the value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <param name="style">The format, or null to keep the current one.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxCell SetValue(object value, XlsxStyle style = null)
        {
            Value = value;
            Style = style ?? Style;

            return this;
        }

        /// <summary>
        /// Sets the formula.
        /// </summary>
        /// <param name="formula">The formula.</param>
        /// <param name="cachedResult">The result shown until Excel recalculates, or null.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxCell SetFormula(string formula, object cachedResult = null)
        {
            Formula = formula;
            Value = cachedResult;

            return this;
        }

        /// <summary>
        /// Brings a value into one of the forms the writer knows.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The normalized value.</returns>
        internal static object Normalize(object value)
        {
            var normalized = value switch
            {
                null => null,
                string text => text,
                char ch => ch.ToString(),
                bool flag => flag,
                double number => FromDouble(number),
                float number => FromDouble(number),
                decimal number => (double)number,
                sbyte or byte or short or ushort or int or uint or long or ulong => Convert.ToDouble(value, CultureInfo.InvariantCulture),
                DateTime date => date,
                DateTimeOffset date => date.DateTime,
                DateOnly date => date.ToDateTime(TimeOnly.MinValue),
                TimeOnly time => time,
                TimeSpan span => span,
                XlsxRichText rich => rich,
                XlsxError error => error,
                Enum enumeration => enumeration.ToString(),
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString()
            };

            if (normalized is string { Length: > MaxTextLength })
            {
                throw new ArgumentException($"A cell holds at most {MaxTextLength} characters.", nameof(value));
            }

            return normalized;
        }

        /// <summary>
        /// Maps the floating point values a cell cannot hold to the error Excel shows for them.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <returns>The number or the error.</returns>
        private static object FromDouble(double number)
        {
            return double.IsFinite(number) ? number : XlsxError.Number;
        }

        /// <summary>
        /// Returns the reference and the value.
        /// </summary>
        /// <returns>The description.</returns>
        public override string ToString()
        {
            return _formula is not null ? $"{Reference}: ={_formula}" : $"{Reference}: {_value}";
        }
    }
}
