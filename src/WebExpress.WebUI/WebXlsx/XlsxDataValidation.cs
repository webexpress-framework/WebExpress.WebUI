using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A rule restricting what may be entered into a range, optionally with a dropdown list,
    /// an input message and an error message.
    /// <para>
    /// The factory methods cover the kinds Excel offers in its dialog. Their bounds are
    /// formulas, so a bound may be a number, a reference such as <c>$B$1</c> or an expression.
    /// </para>
    /// </summary>
    public sealed class XlsxDataValidation
    {
        /// <summary>
        /// The largest number of characters of an inline list, separators included.
        /// </summary>
        public const int MaxListLength = 255;

        private string _inputTitle;
        private string _inputMessage;
        private string _errorTitle;
        private string _errorMessage;

        /// <summary>
        /// Returns the ranges the rule applies to, separated by spaces.
        /// </summary>
        public string Range { get; }

        /// <summary>
        /// Returns the ranges the rule applies to.
        /// </summary>
        internal IReadOnlyList<XlsxArea> Areas { get; }

        /// <summary>
        /// Gets or sets what the rule accepts.
        /// </summary>
        public XlsxDataValidationType Type { get; set; }

        /// <summary>
        /// Gets or sets how the value is compared with the bounds. Not used for lists and
        /// custom rules.
        /// </summary>
        public XlsxDataValidationOperator Operator { get; set; }

        /// <summary>
        /// Gets or sets the first bound, the list or the custom formula.
        /// </summary>
        public string Formula1 { get; set; }

        /// <summary>
        /// Gets or sets the second bound of <see cref="XlsxDataValidationOperator.Between"/> and
        /// <see cref="XlsxDataValidationOperator.NotBetween"/>.
        /// </summary>
        public string Formula2 { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether an empty cell passes.
        /// </summary>
        public bool AllowBlank { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether a list rule offers its values in a dropdown.
        /// </summary>
        public bool ShowDropDown { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the input message is shown when the cell is
        /// selected.
        /// </summary>
        public bool ShowInputMessage { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether a failing value raises the error message.
        /// </summary>
        public bool ShowErrorMessage { get; set; } = true;

        /// <summary>
        /// Gets or sets how a failing value is handled.
        /// </summary>
        public XlsxDataValidationErrorStyle ErrorStyle { get; set; }

        /// <summary>
        /// Gets or sets the title of the input message (at most 32 characters).
        /// </summary>
        public string InputTitle { get => _inputTitle; set => _inputTitle = Check(value, 32); }

        /// <summary>
        /// Gets or sets the input message (at most 255 characters).
        /// </summary>
        public string InputMessage { get => _inputMessage; set => _inputMessage = Check(value, 255); }

        /// <summary>
        /// Gets or sets the title of the error message (at most 32 characters).
        /// </summary>
        public string ErrorTitle { get => _errorTitle; set => _errorTitle = Check(value, 32); }

        /// <summary>
        /// Gets or sets the error message (at most 255 characters).
        /// </summary>
        public string ErrorMessage { get => _errorMessage; set => _errorMessage = Check(value, 255); }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="range">The ranges, separated by spaces, such as "B2:B100 D2:D100".</param>
        public XlsxDataValidation(string range)
        {
            Areas = XlsxReference.ParseAreas(range, nameof(range));
            Range = string.Join(" ", Areas.Select(x => x.Reference));
        }

        /// <summary>
        /// Creates a rule that accepts one of a fixed list of values, offered in a dropdown.
        /// </summary>
        /// <param name="range">The ranges.</param>
        /// <param name="items">The values; none may contain a comma or a double quote.</param>
        /// <returns>The rule.</returns>
        public static XlsxDataValidation List(string range, params IEnumerable<string> items)
        {
            var values = (items ?? []).Where(x => x is not null).ToArray();

            if (values.Any(x => x.Contains(',') || x.Contains('"')))
            {
                throw new ArgumentException("An inline list item cannot contain a comma or a double quote; use ListFrom with a range.", nameof(items));
            }

            var list = string.Join(",", values);

            if (list.Length > MaxListLength)
            {
                throw new ArgumentException($"An inline list holds at most {MaxListLength} characters; use ListFrom with a range.", nameof(items));
            }

            return new XlsxDataValidation(range) { Type = XlsxDataValidationType.List, Formula1 = "\"" + list + "\"" };
        }

        /// <summary>
        /// Creates a rule that accepts one of the values of a range, offered in a dropdown.
        /// </summary>
        /// <param name="range">The ranges.</param>
        /// <param name="source">The range holding the values, such as <c>'Lists'!$A$1:$A$20</c>, or a defined name.</param>
        /// <returns>The rule.</returns>
        public static XlsxDataValidation ListFrom(string range, string source)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(source);

            return new XlsxDataValidation(range) { Type = XlsxDataValidationType.List, Formula1 = source.TrimStart('=') };
        }

        /// <summary>
        /// Creates a rule that accepts whole numbers.
        /// </summary>
        /// <param name="range">The ranges.</param>
        /// <param name="op">The comparison.</param>
        /// <param name="value">The (first) bound.</param>
        /// <param name="value2">The second bound of a between comparison.</param>
        /// <returns>The rule.</returns>
        public static XlsxDataValidation Whole(string range, XlsxDataValidationOperator op, long value, long? value2 = null)
        {
            return Compare(range, XlsxDataValidationType.Whole, op, Number(value), value2 is { } v ? Number(v) : null);
        }

        /// <summary>
        /// Creates a rule that accepts numbers.
        /// </summary>
        /// <param name="range">The ranges.</param>
        /// <param name="op">The comparison.</param>
        /// <param name="value">The (first) bound.</param>
        /// <param name="value2">The second bound of a between comparison.</param>
        /// <returns>The rule.</returns>
        public static XlsxDataValidation Decimal(string range, XlsxDataValidationOperator op, double value, double? value2 = null)
        {
            return Compare(range, XlsxDataValidationType.Decimal, op, Number(value), value2 is { } v ? Number(v) : null);
        }

        /// <summary>
        /// Creates a rule that accepts dates.
        /// </summary>
        /// <param name="range">The ranges.</param>
        /// <param name="op">The comparison.</param>
        /// <param name="value">The (first) bound.</param>
        /// <param name="value2">The second bound of a between comparison.</param>
        /// <returns>The rule.</returns>
        public static XlsxDataValidation Date(string range, XlsxDataValidationOperator op, DateOnly value, DateOnly? value2 = null)
        {
            // DATE() keeps the bound independent of the date system of the workbook
            static string Formula(DateOnly d) => string.Create(CultureInfo.InvariantCulture, $"DATE({d.Year},{d.Month},{d.Day})");

            return Compare(range, XlsxDataValidationType.Date, op, Formula(value), value2 is { } v ? Formula(v) : null);
        }

        /// <summary>
        /// Creates a rule that accepts times of day.
        /// </summary>
        /// <param name="range">The ranges.</param>
        /// <param name="op">The comparison.</param>
        /// <param name="value">The (first) bound.</param>
        /// <param name="value2">The second bound of a between comparison.</param>
        /// <returns>The rule.</returns>
        public static XlsxDataValidation Time(string range, XlsxDataValidationOperator op, TimeOnly value, TimeOnly? value2 = null)
        {
            static string Formula(TimeOnly t) => string.Create(CultureInfo.InvariantCulture, $"TIME({t.Hour},{t.Minute},{t.Second})");

            return Compare(range, XlsxDataValidationType.Time, op, Formula(value), value2 is { } v ? Formula(v) : null);
        }

        /// <summary>
        /// Creates a rule that restricts the length of a text.
        /// </summary>
        /// <param name="range">The ranges.</param>
        /// <param name="op">The comparison.</param>
        /// <param name="length">The (first) bound.</param>
        /// <param name="length2">The second bound of a between comparison.</param>
        /// <returns>The rule.</returns>
        public static XlsxDataValidation TextLength(string range, XlsxDataValidationOperator op, int length, int? length2 = null)
        {
            return Compare(range, XlsxDataValidationType.TextLength, op, Number(length), length2 is { } v ? Number(v) : null);
        }

        /// <summary>
        /// Creates a rule that accepts values for which a formula returns true. The formula is
        /// written for the top-left cell of the first range; Excel moves it for the others.
        /// </summary>
        /// <param name="range">The ranges.</param>
        /// <param name="formula">The formula, such as <c>ISNUMBER(A2)</c>.</param>
        /// <returns>The rule.</returns>
        public static XlsxDataValidation Custom(string range, string formula)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(formula);

            return new XlsxDataValidation(range) { Type = XlsxDataValidationType.Custom, Formula1 = formula.Trim().TrimStart('=') };
        }

        /// <summary>
        /// Sets the message shown when a cell of the range is selected.
        /// </summary>
        /// <param name="title">The title.</param>
        /// <param name="message">The message.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxDataValidation WithInputMessage(string title, string message)
        {
            InputTitle = title;
            InputMessage = message;
            ShowInputMessage = true;

            return this;
        }

        /// <summary>
        /// Sets the message shown when a value fails the rule.
        /// </summary>
        /// <param name="title">The title.</param>
        /// <param name="message">The message.</param>
        /// <param name="style">How the failing value is handled.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxDataValidation WithErrorMessage(string title, string message, XlsxDataValidationErrorStyle style = XlsxDataValidationErrorStyle.Stop)
        {
            ErrorTitle = title;
            ErrorMessage = message;
            ErrorStyle = style;
            ShowErrorMessage = true;

            return this;
        }

        /// <summary>
        /// Creates a comparing rule and checks that a between comparison has both bounds.
        /// </summary>
        /// <param name="range">The ranges.</param>
        /// <param name="type">The kind of value.</param>
        /// <param name="op">The comparison.</param>
        /// <param name="formula1">The first bound.</param>
        /// <param name="formula2">The second bound.</param>
        /// <returns>The rule.</returns>
        private static XlsxDataValidation Compare(string range, XlsxDataValidationType type, XlsxDataValidationOperator op, string formula1, string formula2)
        {
            var between = op is XlsxDataValidationOperator.Between or XlsxDataValidationOperator.NotBetween;

            if (between != (formula2 is not null))
            {
                throw new ArgumentException(between ? "A between comparison needs two bounds." : "Only a between comparison takes a second bound.", nameof(op));
            }

            return new XlsxDataValidation(range) { Type = type, Operator = op, Formula1 = formula1, Formula2 = formula2 };
        }

        /// <summary>
        /// Writes a number as a formula.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The formula.</returns>
        private static string Number(double value)
        {
            return double.IsFinite(value)
                ? value.ToString("R", CultureInfo.InvariantCulture)
                : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Checks the length Excel accepts for a message.
        /// </summary>
        /// <param name="value">The text.</param>
        /// <param name="max">The largest length.</param>
        /// <returns>The text.</returns>
        private static string Check(string value, int max)
        {
            return value?.Length > max
                ? throw new ArgumentException($"The text holds at most {max} characters.", nameof(value))
                : value;
        }
    }
}
