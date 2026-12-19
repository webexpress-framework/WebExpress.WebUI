using System.Collections.Generic;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// The filter set on one column of an auto filter: a list of values, up to two custom
    /// comparisons, or a top/bottom selection.
    /// </summary>
    public sealed class XlsxFilterColumn
    {
        /// <summary>
        /// Returns the zero-based position of the column within the filtered range.
        /// </summary>
        public int Offset { get; }

        /// <summary>
        /// Returns the values that stay visible, compared with the text the cell shows.
        /// </summary>
        public IList<string> Values { get; } = [];

        /// <summary>
        /// Gets or sets a value indicating whether empty cells stay visible as well.
        /// </summary>
        public bool IncludeBlanks { get; set; }

        /// <summary>
        /// Returns the custom comparisons, at most two.
        /// </summary>
        public IList<(XlsxFilterOperator Operator, string Value)> Custom { get; } = [];

        /// <summary>
        /// Gets or sets a value indicating whether a row must pass both custom comparisons
        /// rather than one of them.
        /// </summary>
        public bool CustomAnd { get; set; }

        /// <summary>
        /// Gets or sets the number of top or bottom values that stay visible, or null.
        /// </summary>
        public int? TopCount { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether <see cref="TopCount"/> selects the lowest values.
        /// </summary>
        public bool Bottom { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether <see cref="TopCount"/> is a percentage.
        /// </summary>
        public bool TopPercent { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the dropdown button of the column is hidden.
        /// </summary>
        public bool HideButton { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="offset">The zero-based position within the range.</param>
        internal XlsxFilterColumn(int offset)
        {
            Offset = offset;
        }
    }
}
