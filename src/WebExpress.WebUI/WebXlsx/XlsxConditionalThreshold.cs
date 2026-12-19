using System;
using System.Globalization;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A threshold of a color scale, a data bar or an icon set.
    /// </summary>
    /// <param name="Type">How the threshold is given.</param>
    /// <param name="Value">The number, percentage, percentile or formula; null for the lowest and highest value.</param>
    public sealed record XlsxConditionalThreshold(XlsxConditionalValueType Type, string Value = null)
    {
        /// <summary>
        /// Returns the threshold at the lowest value of the range.
        /// </summary>
        public static XlsxConditionalThreshold Min { get; } = new(XlsxConditionalValueType.Min);

        /// <summary>
        /// Returns the threshold at the highest value of the range.
        /// </summary>
        public static XlsxConditionalThreshold Max { get; } = new(XlsxConditionalValueType.Max);

        /// <summary>
        /// Creates a threshold at a fixed number.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The threshold.</returns>
        public static XlsxConditionalThreshold Number(double value) => new(XlsxConditionalValueType.Number, Format(value));

        /// <summary>
        /// Creates a threshold at a percentage of the span between the lowest and highest value.
        /// </summary>
        /// <param name="value">The percentage, 0 to 100.</param>
        /// <returns>The threshold.</returns>
        public static XlsxConditionalThreshold Percent(double value) => new(XlsxConditionalValueType.Percent, Format(value));

        /// <summary>
        /// Creates a threshold at a percentile of the values.
        /// </summary>
        /// <param name="value">The percentile, 0 to 100.</param>
        /// <returns>The threshold.</returns>
        public static XlsxConditionalThreshold Percentile(double value) => new(XlsxConditionalValueType.Percentile, Format(value));

        /// <summary>
        /// Creates a threshold at the result of a formula.
        /// </summary>
        /// <param name="formula">The formula.</param>
        /// <returns>The threshold.</returns>
        public static XlsxConditionalThreshold Formula(string formula)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(formula);

            return new(XlsxConditionalValueType.Formula, formula.Trim().TrimStart('='));
        }

        /// <summary>
        /// Writes a number in the invariant notation formulas use.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The text.</returns>
        private static string Format(double value)
        {
            return double.IsFinite(value)
                ? value.ToString("R", CultureInfo.InvariantCulture)
                : throw new ArgumentOutOfRangeException(nameof(value));
        }
    }
}
