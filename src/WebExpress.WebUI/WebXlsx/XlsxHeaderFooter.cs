using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// The headers and footers of the printed pages of a worksheet.
    /// <para>
    /// A header is a format string with Excel's codes: <c>&amp;L</c>, <c>&amp;C</c> and
    /// <c>&amp;R</c> start the left, center and right section, <see cref="PageNumber"/>,
    /// <see cref="PageCount"/>, <see cref="Date"/>, <see cref="Time"/>, <see cref="FileName"/>
    /// and <see cref="SheetName"/> insert fields, and <c>&amp;B</c> / <c>&amp;I</c> toggle bold
    /// and italic. <see cref="Compose"/> builds the string from three sections, and
    /// <see cref="Literal"/> protects text that contains an ampersand of its own.
    /// </para>
    /// </summary>
    public sealed class XlsxHeaderFooter
    {
        /// <summary>
        /// The largest number of characters of one header or footer.
        /// </summary>
        public const int MaxLength = 255;

        /// <summary>
        /// The code of the page number.
        /// </summary>
        public const string PageNumber = "&P";

        /// <summary>
        /// The code of the number of pages.
        /// </summary>
        public const string PageCount = "&N";

        /// <summary>
        /// The code of the print date.
        /// </summary>
        public const string Date = "&D";

        /// <summary>
        /// The code of the print time.
        /// </summary>
        public const string Time = "&T";

        /// <summary>
        /// The code of the file name.
        /// </summary>
        public const string FileName = "&F";

        /// <summary>
        /// The code of the sheet name.
        /// </summary>
        public const string SheetName = "&A";

        private string _oddHeader;
        private string _oddFooter;
        private string _evenHeader;
        private string _evenFooter;
        private string _firstHeader;
        private string _firstFooter;

        /// <summary>
        /// Gets or sets the header of every page, or of odd pages when
        /// <see cref="DifferentOddEven"/> is set.
        /// </summary>
        public string OddHeader { get => _oddHeader; set => _oddHeader = Check(value); }

        /// <summary>
        /// Gets or sets the footer of every page, or of odd pages when
        /// <see cref="DifferentOddEven"/> is set.
        /// </summary>
        public string OddFooter { get => _oddFooter; set => _oddFooter = Check(value); }

        /// <summary>
        /// Gets or sets the header of even pages.
        /// </summary>
        public string EvenHeader { get => _evenHeader; set => _evenHeader = Check(value); }

        /// <summary>
        /// Gets or sets the footer of even pages.
        /// </summary>
        public string EvenFooter { get => _evenFooter; set => _evenFooter = Check(value); }

        /// <summary>
        /// Gets or sets the header of the first page.
        /// </summary>
        public string FirstHeader { get => _firstHeader; set => _firstHeader = Check(value); }

        /// <summary>
        /// Gets or sets the footer of the first page.
        /// </summary>
        public string FirstFooter { get => _firstFooter; set => _firstFooter = Check(value); }

        /// <summary>
        /// Gets or sets a value indicating whether even pages have headers of their own.
        /// </summary>
        public bool DifferentOddEven { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the first page has headers of its own.
        /// </summary>
        public bool DifferentFirst { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether headers scale with the sheet when it is
        /// printed smaller or larger.
        /// </summary>
        public bool ScaleWithDocument { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether headers align with the page margins.
        /// </summary>
        public bool AlignWithMargins { get; set; } = true;

        /// <summary>
        /// Returns a value indicating whether any header or footer is set.
        /// </summary>
        internal bool IsEmpty => _oddHeader is null && _oddFooter is null && _evenHeader is null
            && _evenFooter is null && _firstHeader is null && _firstFooter is null;

        /// <summary>
        /// Builds a header from up to three sections.
        /// </summary>
        /// <param name="left">The left section with codes, or null.</param>
        /// <param name="center">The center section with codes, or null.</param>
        /// <param name="right">The right section with codes, or null.</param>
        /// <returns>The format string.</returns>
        public static string Compose(string left = null, string center = null, string right = null)
        {
            return (string.IsNullOrEmpty(left) ? "" : "&L" + left)
                + (string.IsNullOrEmpty(center) ? "" : "&C" + center)
                + (string.IsNullOrEmpty(right) ? "" : "&R" + right);
        }

        /// <summary>
        /// Protects text so that its ampersands are printed instead of being read as codes.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The protected text.</returns>
        public static string Literal(string text)
        {
            return text?.Replace("&", "&&");
        }

        /// <summary>
        /// Checks the length Excel accepts.
        /// </summary>
        /// <param name="value">The format string.</param>
        /// <returns>The format string, or null for an empty one.</returns>
        private static string Check(string value)
        {
            if (value?.Length > MaxLength)
            {
                throw new ArgumentException($"A header or footer holds at most {MaxLength} characters.", nameof(value));
            }

            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
