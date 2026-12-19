using System;
using System.Globalization;
using WebExpress.WebUI.WebPdf;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Represents a color of a spreadsheet: a fixed RGB value, a theme color with an optional
    /// tint, or the automatic color Excel picks itself.
    /// <para>
    /// The type is a value with structural equality, because the writer folds equal styles into
    /// one entry of the style table, and a color is part of almost every style.
    /// </para>
    /// </summary>
    public readonly record struct XlsxColor
    {
        /// <summary>
        /// Returns black.
        /// </summary>
        public static XlsxColor Black { get; } = FromRgb(0, 0, 0);

        /// <summary>
        /// Returns white.
        /// </summary>
        public static XlsxColor White { get; } = FromRgb(255, 255, 255);

        /// <summary>
        /// Returns the automatic color, which Excel resolves to the window text color.
        /// </summary>
        public static XlsxColor Automatic { get; } = new(null, null, 0, true);

        /// <summary>
        /// Returns the RGB value as six uppercase hexadecimal digits, or null for a theme or
        /// automatic color.
        /// </summary>
        public string Rgb { get; }

        /// <summary>
        /// Returns the theme color, or null for a fixed or automatic color.
        /// </summary>
        public XlsxThemeColor? Theme { get; }

        /// <summary>
        /// Returns the tint applied to a theme color, from -1 (darkest) to 1 (lightest).
        /// </summary>
        public double Tint { get; }

        /// <summary>
        /// Returns a value indicating whether this is the automatic color.
        /// </summary>
        public bool IsAutomatic { get; }

        /// <summary>
        /// Initializes a new instance of the struct.
        /// </summary>
        /// <param name="rgb">The RGB digits.</param>
        /// <param name="theme">The theme color.</param>
        /// <param name="tint">The tint.</param>
        /// <param name="automatic">Whether the color is automatic.</param>
        private XlsxColor(string rgb, XlsxThemeColor? theme, double tint, bool automatic)
        {
            Rgb = rgb;
            Theme = theme;
            Tint = tint;
            IsAutomatic = automatic;
        }

        /// <summary>
        /// Creates a fixed color.
        /// </summary>
        /// <param name="r">The red component.</param>
        /// <param name="g">The green component.</param>
        /// <param name="b">The blue component.</param>
        /// <returns>The color.</returns>
        public static XlsxColor FromRgb(byte r, byte g, byte b)
        {
            return new XlsxColor($"{r:X2}{g:X2}{b:X2}", null, 0, false);
        }

        /// <summary>
        /// Creates a theme color.
        /// </summary>
        /// <param name="theme">The theme color.</param>
        /// <param name="tint">The tint from -1 (darker) to 1 (lighter); 0 keeps the color.</param>
        /// <returns>The color.</returns>
        public static XlsxColor FromTheme(XlsxThemeColor theme, double tint = 0)
        {
            if (double.IsNaN(tint) || tint < -1 || tint > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(tint), "The tint must lie between -1 and 1.");
            }

            return new XlsxColor(null, theme, tint, false);
        }

        /// <summary>
        /// Reads a css color value, for example <c>#0d6efd</c>, <c>#fff</c>,
        /// <c>rgb(13, 110, 253)</c> or <c>navy</c>.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <param name="color">The color that was read.</param>
        /// <returns>True when the value names a visible color.</returns>
        /// <remarks>
        /// The notations are the ones the spreadsheet control stores, so a workbook built in the
        /// browser converts without a translation table of its own. An eight digit value is read
        /// as css reads it - red, green, blue, alpha - not in Excel's alpha-first order.
        /// </remarks>
        public static bool TryParse(string value, out XlsxColor color)
        {
            color = default;

            if (!PdfColor.TryParse(value, out var parsed))
            {
                return false;
            }

            color = FromRgb(parsed.R, parsed.G, parsed.B);

            return true;
        }

        /// <summary>
        /// Reads a css color value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The color.</returns>
        /// <exception cref="FormatException">The value names no color.</exception>
        public static XlsxColor Parse(string value)
        {
            return TryParse(value, out var color)
                ? color
                : throw new FormatException($"'{value}' is not a color.");
        }

        /// <summary>
        /// Converts a css color value implicitly.
        /// </summary>
        /// <param name="value">The value.</param>
        public static implicit operator XlsxColor(string value) => Parse(value);

        /// <summary>
        /// Returns the color in a readable notation.
        /// </summary>
        /// <returns>The color, for example <c>#0D6EFD</c> or <c>Accent1+0.4</c>.</returns>
        public override string ToString()
        {
            if (IsAutomatic)
            {
                return "auto";
            }

            if (Theme is { } theme)
            {
                return Tint == 0 ? theme.ToString() : $"{theme}{Tint.ToString("+0.###;-0.###", CultureInfo.InvariantCulture)}";
            }

            return $"#{Rgb}";
        }
    }
}
