using System;
using System.Collections.Generic;
using System.Linq;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// One rule of a conditional format. Create it with the factory method of its kind; the
    /// rules of a sheet are evaluated in the order they were added.
    /// </summary>
    public sealed class XlsxConditionalRule
    {
        /// <summary>
        /// Returns the kind of rule.
        /// </summary>
        public XlsxConditionalRuleType Type { get; }

        /// <summary>
        /// Returns the format laid over a matching cell, or null for the kinds that draw their
        /// own (color scale, data bar, icon set).
        /// </summary>
        public XlsxDifferentialStyle Style { get; }

        /// <summary>
        /// Returns the comparison of a <see cref="XlsxConditionalRuleType.CellIs"/> rule.
        /// </summary>
        public XlsxConditionalOperator Operator { get; private init; }

        /// <summary>
        /// Returns the formulas of a comparison or an expression.
        /// </summary>
        public IReadOnlyList<string> Formulas { get; private init; } = [];

        /// <summary>
        /// Returns the text of a text rule.
        /// </summary>
        public string Text { get; private init; }

        /// <summary>
        /// Returns the number of values (or the percentage) a top or bottom rule marks.
        /// </summary>
        public int Rank { get; private init; }

        /// <summary>
        /// Returns a value indicating whether <see cref="Rank"/> is a percentage.
        /// </summary>
        public bool Percent { get; private init; }

        /// <summary>
        /// Returns a value indicating whether a top rule marks the lowest values, or an average
        /// rule the values below the average.
        /// </summary>
        public bool Bottom { get; private init; }

        /// <summary>
        /// Returns a value indicating whether an average rule includes the average itself.
        /// </summary>
        public bool EqualAverage { get; private init; }

        /// <summary>
        /// Returns the number of standard deviations above or below the average an average rule
        /// requires, or 0 for the average itself.
        /// </summary>
        public int StandardDeviations { get; private init; }

        /// <summary>
        /// Returns the period of a date rule.
        /// </summary>
        public XlsxTimePeriod TimePeriod { get; private init; }

        /// <summary>
        /// Returns the thresholds of a color scale, data bar or icon set.
        /// </summary>
        public IReadOnlyList<XlsxConditionalThreshold> Thresholds { get; private init; } = [];

        /// <summary>
        /// Returns the colors of a color scale, one per threshold, or the color of a data bar.
        /// </summary>
        public IReadOnlyList<XlsxColor> Colors { get; private init; } = [];

        /// <summary>
        /// Returns the icons of an icon set rule.
        /// </summary>
        public XlsxIconSetType IconSet { get; private init; }

        /// <summary>
        /// Gets or sets a value indicating whether a data bar or icon set shows the value next
        /// to its graphic.
        /// </summary>
        public bool ShowValue { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the icons are assigned in reverse order.
        /// </summary>
        public bool Reverse { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the rules after this one are skipped for a
        /// cell this rule matches.
        /// </summary>
        public bool StopIfTrue { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="type">The kind of rule.</param>
        /// <param name="style">The format of a matching cell.</param>
        private XlsxConditionalRule(XlsxConditionalRuleType type, XlsxDifferentialStyle style)
        {
            Type = type;
            Style = style;
        }

        /// <summary>
        /// Creates a rule comparing the cell value.
        /// </summary>
        /// <param name="op">The comparison.</param>
        /// <param name="style">The format of a matching cell.</param>
        /// <param name="formula">The (first) operand, such as <c>100</c>, <c>$B$1</c> or <c>"done"</c>.</param>
        /// <param name="formula2">The second operand of a between comparison.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule CellIs(XlsxConditionalOperator op, XlsxDifferentialStyle style, string formula, string formula2 = null)
        {
            ArgumentNullException.ThrowIfNull(style);
            ArgumentException.ThrowIfNullOrWhiteSpace(formula);

            var between = op is XlsxConditionalOperator.Between or XlsxConditionalOperator.NotBetween;

            if (between != (formula2 is not null))
            {
                throw new ArgumentException(between ? "A between comparison needs two operands." : "Only a between comparison takes a second operand.", nameof(op));
            }

            return new XlsxConditionalRule(XlsxConditionalRuleType.CellIs, style)
            {
                Operator = op,
                Formulas = formula2 is null ? [Clean(formula)] : [Clean(formula), Clean(formula2)]
            };
        }

        /// <summary>
        /// Creates a rule decided by a formula, written for the top-left cell of the range,
        /// for example <c>$C2&gt;$D2</c> to mark whole rows.
        /// </summary>
        /// <param name="formula">The formula.</param>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule Expression(string formula, XlsxDifferentialStyle style)
        {
            ArgumentNullException.ThrowIfNull(style);
            ArgumentException.ThrowIfNullOrWhiteSpace(formula);

            return new XlsxConditionalRule(XlsxConditionalRuleType.Expression, style) { Formulas = [Clean(formula)] };
        }

        /// <summary>
        /// Creates a two-color scale from the lowest to the highest value.
        /// </summary>
        /// <param name="minColor">The color of the lowest value.</param>
        /// <param name="maxColor">The color of the highest value.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule ColorScale(XlsxColor minColor, XlsxColor maxColor)
        {
            return ColorScale([XlsxConditionalThreshold.Min, XlsxConditionalThreshold.Max], [minColor, maxColor]);
        }

        /// <summary>
        /// Creates a three-color scale from the lowest over the median to the highest value.
        /// </summary>
        /// <param name="minColor">The color of the lowest value.</param>
        /// <param name="midColor">The color of the median.</param>
        /// <param name="maxColor">The color of the highest value.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule ColorScale(XlsxColor minColor, XlsxColor midColor, XlsxColor maxColor)
        {
            return ColorScale(
                [XlsxConditionalThreshold.Min, XlsxConditionalThreshold.Percentile(50), XlsxConditionalThreshold.Max],
                [minColor, midColor, maxColor]);
        }

        /// <summary>
        /// Creates a color scale with thresholds of its own.
        /// </summary>
        /// <param name="thresholds">Two or three thresholds.</param>
        /// <param name="colors">One color per threshold.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule ColorScale(IReadOnlyList<XlsxConditionalThreshold> thresholds, IReadOnlyList<XlsxColor> colors)
        {
            ArgumentNullException.ThrowIfNull(thresholds);
            ArgumentNullException.ThrowIfNull(colors);

            if (thresholds.Count is not (2 or 3) || colors.Count != thresholds.Count || thresholds.Any(x => x is null))
            {
                throw new ArgumentException("A color scale has two or three thresholds with one color each.", nameof(thresholds));
            }

            return new XlsxConditionalRule(XlsxConditionalRuleType.ColorScale, null) { Thresholds = [.. thresholds], Colors = [.. colors] };
        }

        /// <summary>
        /// Creates a data bar.
        /// </summary>
        /// <param name="color">The color of the bars.</param>
        /// <param name="min">The value of an empty bar, or null for the lowest value.</param>
        /// <param name="max">The value of a full bar, or null for the highest value.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule DataBar(XlsxColor color, XlsxConditionalThreshold min = null, XlsxConditionalThreshold max = null)
        {
            return new XlsxConditionalRule(XlsxConditionalRuleType.DataBar, null)
            {
                Thresholds = [min ?? XlsxConditionalThreshold.Min, max ?? XlsxConditionalThreshold.Max],
                Colors = [color]
            };
        }

        /// <summary>
        /// Creates an icon set. Without thresholds the span between the lowest and highest value
        /// is split into equal percentages.
        /// </summary>
        /// <param name="iconSet">The icons.</param>
        /// <param name="thresholds">One threshold per icon, the first being the lower bound of the first icon.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule Icons(XlsxIconSetType iconSet, params IEnumerable<XlsxConditionalThreshold> thresholds)
        {
            var count = IconCount(iconSet);
            var given = (thresholds ?? []).Where(x => x is not null).ToArray();

            if (given.Length == 0)
            {
                given = [.. Enumerable.Range(0, count).Select(i => XlsxConditionalThreshold.Percent(Math.Round(100.0 * i / count)))];
            }

            if (given.Length != count)
            {
                throw new ArgumentException($"The icon set has {count} icons and needs as many thresholds.", nameof(thresholds));
            }

            return new XlsxConditionalRule(XlsxConditionalRuleType.IconSet, null) { IconSet = iconSet, Thresholds = given };
        }

        /// <summary>
        /// Creates a rule marking the highest values.
        /// </summary>
        /// <param name="rank">The number of values, or the percentage when <paramref name="percent"/> is set.</param>
        /// <param name="style">The format of a matching cell.</param>
        /// <param name="percent">Whether the rank is a percentage.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule Top(int rank, XlsxDifferentialStyle style, bool percent = false)
        {
            return TopBottom(rank, style, percent, false);
        }

        /// <summary>
        /// Creates a rule marking the lowest values.
        /// </summary>
        /// <param name="rank">The number of values, or the percentage when <paramref name="percent"/> is set.</param>
        /// <param name="style">The format of a matching cell.</param>
        /// <param name="percent">Whether the rank is a percentage.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule BottomValues(int rank, XlsxDifferentialStyle style, bool percent = false)
        {
            return TopBottom(rank, style, percent, true);
        }

        /// <summary>
        /// Creates a rule marking values above the average.
        /// </summary>
        /// <param name="style">The format of a matching cell.</param>
        /// <param name="includeAverage">Whether the average itself matches.</param>
        /// <param name="standardDeviations">The number of standard deviations above the average (0 to 3), or 0.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule AboveAverage(XlsxDifferentialStyle style, bool includeAverage = false, int standardDeviations = 0)
        {
            return Average(style, false, includeAverage, standardDeviations);
        }

        /// <summary>
        /// Creates a rule marking values below the average.
        /// </summary>
        /// <param name="style">The format of a matching cell.</param>
        /// <param name="includeAverage">Whether the average itself matches.</param>
        /// <param name="standardDeviations">The number of standard deviations below the average (0 to 3), or 0.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule BelowAverage(XlsxDifferentialStyle style, bool includeAverage = false, int standardDeviations = 0)
        {
            return Average(style, true, includeAverage, standardDeviations);
        }

        /// <summary>
        /// Creates a rule marking values that occur more than once.
        /// </summary>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule Duplicates(XlsxDifferentialStyle style) => Simple(XlsxConditionalRuleType.DuplicateValues, style);

        /// <summary>
        /// Creates a rule marking values that occur exactly once.
        /// </summary>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule Unique(XlsxDifferentialStyle style) => Simple(XlsxConditionalRuleType.UniqueValues, style);

        /// <summary>
        /// Creates a rule marking text that contains a text, ignoring case.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule ContainsText(string text, XlsxDifferentialStyle style) => WithText(XlsxConditionalRuleType.ContainsText, text, style);

        /// <summary>
        /// Creates a rule marking text that does not contain a text, ignoring case.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule NotContainsText(string text, XlsxDifferentialStyle style) => WithText(XlsxConditionalRuleType.NotContainsText, text, style);

        /// <summary>
        /// Creates a rule marking text that begins with a text, ignoring case.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule BeginsWith(string text, XlsxDifferentialStyle style) => WithText(XlsxConditionalRuleType.BeginsWith, text, style);

        /// <summary>
        /// Creates a rule marking text that ends with a text, ignoring case.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule EndsWith(string text, XlsxDifferentialStyle style) => WithText(XlsxConditionalRuleType.EndsWith, text, style);

        /// <summary>
        /// Creates a rule marking empty cells.
        /// </summary>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule Blanks(XlsxDifferentialStyle style) => Simple(XlsxConditionalRuleType.ContainsBlanks, style);

        /// <summary>
        /// Creates a rule marking cells that are not empty.
        /// </summary>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule NoBlanks(XlsxDifferentialStyle style) => Simple(XlsxConditionalRuleType.NotContainsBlanks, style);

        /// <summary>
        /// Creates a rule marking cells holding an error.
        /// </summary>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule Errors(XlsxDifferentialStyle style) => Simple(XlsxConditionalRuleType.ContainsErrors, style);

        /// <summary>
        /// Creates a rule marking cells holding no error.
        /// </summary>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule NoErrors(XlsxDifferentialStyle style) => Simple(XlsxConditionalRuleType.NotContainsErrors, style);

        /// <summary>
        /// Creates a rule marking dates within a period relative to today.
        /// </summary>
        /// <param name="period">The period.</param>
        /// <param name="style">The format of a matching cell.</param>
        /// <returns>The rule.</returns>
        public static XlsxConditionalRule DateIn(XlsxTimePeriod period, XlsxDifferentialStyle style)
        {
            ArgumentNullException.ThrowIfNull(style);

            return new XlsxConditionalRule(XlsxConditionalRuleType.TimePeriod, style) { TimePeriod = period };
        }

        /// <summary>
        /// Returns the number of icons of a set.
        /// </summary>
        /// <param name="iconSet">The icon set.</param>
        /// <returns>The number of icons.</returns>
        internal static int IconCount(XlsxIconSetType iconSet)
        {
            var name = iconSet.ToString();

            return name.StartsWith("Three", StringComparison.Ordinal) ? 3 : name.StartsWith("Four", StringComparison.Ordinal) ? 4 : 5;
        }

        /// <summary>
        /// Creates a top or bottom rule.
        /// </summary>
        /// <param name="rank">The rank.</param>
        /// <param name="style">The format.</param>
        /// <param name="percent">Whether the rank is a percentage.</param>
        /// <param name="bottom">Whether the lowest values are marked.</param>
        /// <returns>The rule.</returns>
        private static XlsxConditionalRule TopBottom(int rank, XlsxDifferentialStyle style, bool percent, bool bottom)
        {
            ArgumentNullException.ThrowIfNull(style);
            ArgumentOutOfRangeException.ThrowIfLessThan(rank, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(rank, percent ? 100 : 1000);

            return new XlsxConditionalRule(XlsxConditionalRuleType.Top10, style) { Rank = rank, Percent = percent, Bottom = bottom };
        }

        /// <summary>
        /// Creates an average rule.
        /// </summary>
        /// <param name="style">The format.</param>
        /// <param name="below">Whether values below the average are marked.</param>
        /// <param name="includeAverage">Whether the average matches.</param>
        /// <param name="standardDeviations">The number of standard deviations.</param>
        /// <returns>The rule.</returns>
        private static XlsxConditionalRule Average(XlsxDifferentialStyle style, bool below, bool includeAverage, int standardDeviations)
        {
            ArgumentNullException.ThrowIfNull(style);
            ArgumentOutOfRangeException.ThrowIfNegative(standardDeviations);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(standardDeviations, 3);

            return new XlsxConditionalRule(XlsxConditionalRuleType.AboveAverage, style)
            {
                Bottom = below,
                EqualAverage = includeAverage,
                StandardDeviations = standardDeviations
            };
        }

        /// <summary>
        /// Creates a rule without parameters.
        /// </summary>
        /// <param name="type">The kind.</param>
        /// <param name="style">The format.</param>
        /// <returns>The rule.</returns>
        private static XlsxConditionalRule Simple(XlsxConditionalRuleType type, XlsxDifferentialStyle style)
        {
            ArgumentNullException.ThrowIfNull(style);

            return new XlsxConditionalRule(type, style);
        }

        /// <summary>
        /// Creates a text rule.
        /// </summary>
        /// <param name="type">The kind.</param>
        /// <param name="text">The text.</param>
        /// <param name="style">The format.</param>
        /// <returns>The rule.</returns>
        private static XlsxConditionalRule WithText(XlsxConditionalRuleType type, string text, XlsxDifferentialStyle style)
        {
            ArgumentNullException.ThrowIfNull(style);
            ArgumentException.ThrowIfNullOrEmpty(text);

            if (text.Length > 255)
            {
                throw new ArgumentException("The text holds at most 255 characters.", nameof(text));
            }

            return new XlsxConditionalRule(type, style) { Text = text };
        }

        /// <summary>
        /// Removes the leading equals sign a formula may carry.
        /// </summary>
        /// <param name="formula">The formula.</param>
        /// <returns>The formula without it.</returns>
        private static string Clean(string formula) => formula.Trim().TrimStart('=');
    }
}
