using System;
using System.Collections.Generic;
using System.Linq;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// The conditional formatting of one or more ranges: rules that change how a cell looks
    /// depending on its value.
    /// </summary>
    public sealed class XlsxConditionalFormat
    {
        private readonly List<XlsxConditionalRule> _rules = [];

        /// <summary>
        /// Returns the ranges, separated by spaces.
        /// </summary>
        public string Range { get; }

        /// <summary>
        /// Returns the ranges.
        /// </summary>
        internal IReadOnlyList<XlsxArea> Areas { get; }

        /// <summary>
        /// Returns the rules in the order they are evaluated.
        /// </summary>
        public IReadOnlyList<XlsxConditionalRule> Rules => _rules;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="range">The ranges, separated by spaces.</param>
        public XlsxConditionalFormat(string range)
        {
            Areas = XlsxReference.ParseAreas(range, nameof(range));
            Range = string.Join(" ", Areas.Select(x => x.Reference));
        }

        /// <summary>
        /// Adds rules.
        /// </summary>
        /// <param name="rules">The rules.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxConditionalFormat Add(params IEnumerable<XlsxConditionalRule> rules)
        {
            ArgumentNullException.ThrowIfNull(rules);

            _rules.AddRange(rules.Where(x => x is not null));

            return this;
        }
    }
}
