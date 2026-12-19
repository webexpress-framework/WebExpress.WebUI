using System;
using System.Text.RegularExpressions;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A name for a range, a constant or a formula, which formulas use instead of the
    /// reference, such as <c>=SUM(Revenue)</c>.
    /// </summary>
    public sealed partial class XlsxDefinedName
    {
        [GeneratedRegex(@"^[A-Za-z_\\][A-Za-z0-9_.\\]*$", RegexOptions.CultureInvariant)]
        private static partial Regex NamePattern();

        [GeneratedRegex(@"^(\$?[A-Za-z]{1,3}\$?[0-9]+|[Rr][0-9]*([Cc][0-9]*)?|[Cc][0-9]*)$", RegexOptions.CultureInvariant)]
        private static partial Regex ReferenceLikePattern();

        /// <summary>
        /// Returns the name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Returns what the name stands for, such as <c>'Sales'!$B$2:$B$13</c>, without the
        /// leading equals sign.
        /// </summary>
        public string Reference { get; }

        /// <summary>
        /// Returns the sheet the name is visible on, or null for a name of the whole workbook.
        /// </summary>
        public XlsxWorksheet Scope { get; }

        /// <summary>
        /// Gets or sets the comment shown in Excel's name manager, or null.
        /// </summary>
        public string Comment { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the name is hidden from the name manager.
        /// </summary>
        public bool Hidden { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="reference">What the name stands for.</param>
        /// <param name="scope">The sheet the name is visible on, or null.</param>
        internal XlsxDefinedName(string name, string reference, XlsxWorksheet scope)
        {
            if (!IsValidName(name))
            {
                throw new ArgumentException($"'{name}' is not a valid name.", nameof(name));
            }

            ArgumentException.ThrowIfNullOrWhiteSpace(reference);

            Name = name;
            Reference = reference.Trim().TrimStart('=');
            Scope = scope;
        }

        /// <summary>
        /// Determines whether a text may serve as a name: it starts with a letter, an underscore
        /// or a backslash, holds letters, digits, underscores, periods and backslashes, is at
        /// most 255 characters long, cannot be mistaken for a cell reference and does not use
        /// the prefix Excel reserves for its own names.
        /// </summary>
        /// <param name="name">The text.</param>
        /// <returns>True when the text is a valid name.</returns>
        public static bool IsValidName(string name)
        {
            return !string.IsNullOrEmpty(name)
                && name.Length <= 255
                && NamePattern().IsMatch(name)
                && !ReferenceLikePattern().IsMatch(name)
                && !name.StartsWith("_xlnm.", StringComparison.OrdinalIgnoreCase)
                && !name.Equals("TRUE", StringComparison.OrdinalIgnoreCase)
                && !name.Equals("FALSE", StringComparison.OrdinalIgnoreCase);
        }
    }
}
