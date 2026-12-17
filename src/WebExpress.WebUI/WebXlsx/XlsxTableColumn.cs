using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// One column of a table: its heading, an optional calculated formula and the aggregate
    /// of the totals row.
    /// </summary>
    public sealed class XlsxTableColumn
    {
        private string _calculatedFormula;
        private string _totalsRowFormula;

        /// <summary>
        /// Gets or sets the heading. The writer puts it into the heading cell, because Excel
        /// requires the two to match.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets the aggregate of the totals row.
        /// </summary>
        public XlsxTotalsRowFunction TotalsRowFunction { get; set; }

        /// <summary>
        /// Gets or sets the text shown in the totals row instead of an aggregate, such as "Total".
        /// </summary>
        public string TotalsRowLabel { get; set; }

        /// <summary>
        /// Gets or sets the formula of a <see cref="XlsxTotalsRowFunction.Custom"/> aggregate.
        /// </summary>
        public string TotalsRowFormula
        {
            get => _totalsRowFormula;
            set => _totalsRowFormula = string.IsNullOrWhiteSpace(value) ? null : value.Trim().TrimStart('=');
        }

        /// <summary>
        /// Gets or sets the formula every data cell of the column carries, or null. A reference
        /// to the same row may be written as <c>[@Price]</c> or <c>[@[Unit Price]]</c>.
        /// </summary>
        public string CalculatedFormula
        {
            get => _calculatedFormula;
            set => _calculatedFormula = string.IsNullOrWhiteSpace(value) ? null : value.Trim().TrimStart('=');
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The heading.</param>
        public XlsxTableColumn(string name)
        {
            Name = name;
        }

        /// <summary>
        /// Returns the SUBTOTAL function number of an aggregate, which ignores the rows a filter
        /// hides, as the totals row of a table does.
        /// </summary>
        /// <param name="function">The aggregate.</param>
        /// <returns>The function number.</returns>
        internal static int SubtotalCode(XlsxTotalsRowFunction function)
        {
            return function switch
            {
                XlsxTotalsRowFunction.Average => 101,
                XlsxTotalsRowFunction.CountNumbers => 102,
                XlsxTotalsRowFunction.Count => 103,
                XlsxTotalsRowFunction.Max => 104,
                XlsxTotalsRowFunction.Min => 105,
                XlsxTotalsRowFunction.StandardDeviation => 107,
                XlsxTotalsRowFunction.Sum => 109,
                XlsxTotalsRowFunction.Variance => 110,
                _ => throw new ArgumentOutOfRangeException(nameof(function))
            };
        }
    }
}
