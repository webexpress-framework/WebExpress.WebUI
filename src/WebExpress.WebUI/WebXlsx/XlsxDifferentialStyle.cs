namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Describes the format a conditional formatting rule lays over the format of a cell. Only
    /// what is set here changes; everything else keeps the cell's own format.
    /// </summary>
    public sealed record XlsxDifferentialStyle
    {
        /// <summary>
        /// Gets the font changes, or null for none. Face and size are ignored, because Excel does
        /// not let a rule change them.
        /// </summary>
        public XlsxFont Font { get; init; }

        /// <summary>
        /// Gets the fill color, or null to keep the fill.
        /// </summary>
        public XlsxColor? FillColor { get; init; }

        /// <summary>
        /// Gets the border changes, or null for none.
        /// </summary>
        public XlsxBorder Border { get; init; }

        /// <summary>
        /// Gets the number format, or null to keep it.
        /// </summary>
        public string NumberFormat { get; init; }

        /// <summary>
        /// Returns the style Excel offers as "light red fill with dark red text".
        /// </summary>
        public static XlsxDifferentialStyle LightRed { get; } = new()
        {
            Font = new XlsxFont { Color = XlsxColor.FromRgb(0x9C, 0x00, 0x06) },
            FillColor = XlsxColor.FromRgb(0xFF, 0xC7, 0xCE)
        };

        /// <summary>
        /// Returns the style Excel offers as "yellow fill with dark yellow text".
        /// </summary>
        public static XlsxDifferentialStyle LightYellow { get; } = new()
        {
            Font = new XlsxFont { Color = XlsxColor.FromRgb(0x9C, 0x57, 0x00) },
            FillColor = XlsxColor.FromRgb(0xFF, 0xEB, 0x9C)
        };

        /// <summary>
        /// Returns the style Excel offers as "green fill with dark green text".
        /// </summary>
        public static XlsxDifferentialStyle LightGreen { get; } = new()
        {
            Font = new XlsxFont { Color = XlsxColor.FromRgb(0x00, 0x61, 0x00) },
            FillColor = XlsxColor.FromRgb(0xC6, 0xEF, 0xCE)
        };

        /// <summary>
        /// Creates a style that only fills the cell.
        /// </summary>
        /// <param name="color">The fill color.</param>
        /// <returns>The style.</returns>
        public static XlsxDifferentialStyle Fill(XlsxColor color) => new() { FillColor = color };
    }
}
