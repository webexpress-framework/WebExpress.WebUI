using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// The white space around a printed page, in inches as SpreadsheetML stores it. The
    /// defaults are Excel's "Normal" margins.
    /// </summary>
    public sealed record XlsxPageMargins
    {
        /// <summary>
        /// Gets the left margin.
        /// </summary>
        public double Left { get; init; } = 0.7;

        /// <summary>
        /// Gets the right margin.
        /// </summary>
        public double Right { get; init; } = 0.7;

        /// <summary>
        /// Gets the top margin.
        /// </summary>
        public double Top { get; init; } = 0.75;

        /// <summary>
        /// Gets the bottom margin.
        /// </summary>
        public double Bottom { get; init; } = 0.75;

        /// <summary>
        /// Gets the distance of the header from the top edge.
        /// </summary>
        public double Header { get; init; } = 0.3;

        /// <summary>
        /// Gets the distance of the footer from the bottom edge.
        /// </summary>
        public double Footer { get; init; } = 0.3;

        /// <summary>
        /// Creates margins given in millimeters.
        /// </summary>
        /// <param name="left">The left margin.</param>
        /// <param name="right">The right margin.</param>
        /// <param name="top">The top margin.</param>
        /// <param name="bottom">The bottom margin.</param>
        /// <param name="header">The distance of the header from the top edge.</param>
        /// <param name="footer">The distance of the footer from the bottom edge.</param>
        /// <returns>The margins.</returns>
        public static XlsxPageMargins FromMillimeters(double left, double right, double top, double bottom, double header = 8, double footer = 8)
        {
            static double Inches(double mm) => double.IsFinite(mm) && mm >= 0 ? mm / 25.4 : throw new ArgumentOutOfRangeException(nameof(mm));

            return new XlsxPageMargins
            {
                Left = Inches(left),
                Right = Inches(right),
                Top = Inches(top),
                Bottom = Inches(bottom),
                Header = Inches(header),
                Footer = Inches(footer)
            };
        }
    }
}
