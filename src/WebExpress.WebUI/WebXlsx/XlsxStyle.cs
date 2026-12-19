namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Describes the complete format of a cell: font, fill, border, alignment, protection and
    /// number format.
    /// <para>
    /// A style is an immutable value. Derive a variant with a <c>with</c> expression or one of
    /// the <c>With…</c> methods; equal styles share one entry of the style table, so a style can
    /// be created per cell without bloating the file.
    /// </para>
    /// </summary>
    public sealed record XlsxStyle
    {
        /// <summary>
        /// Returns the style Excel gives a cell that has none.
        /// </summary>
        public static XlsxStyle Default { get; } = new();

        /// <summary>
        /// Returns the style of a hyperlink: the theme's hyperlink color, underlined.
        /// </summary>
        public static XlsxStyle Hyperlink { get; } = new()
        {
            Font = new XlsxFont { Color = XlsxColor.FromTheme(XlsxThemeColor.Hyperlink), Underline = XlsxUnderline.Single }
        };

        /// <summary>
        /// Gets the font.
        /// </summary>
        public XlsxFont Font { get; init; } = XlsxFont.Default;

        /// <summary>
        /// Gets the fill.
        /// </summary>
        public XlsxFill Fill { get; init; } = XlsxFill.None;

        /// <summary>
        /// Gets the borders.
        /// </summary>
        public XlsxBorder Border { get; init; } = XlsxBorder.None;

        /// <summary>
        /// Gets the alignment.
        /// </summary>
        public XlsxAlignment Alignment { get; init; } = XlsxAlignment.Default;

        /// <summary>
        /// Gets the protection.
        /// </summary>
        public XlsxProtection Protection { get; init; } = XlsxProtection.Default;

        /// <summary>
        /// Gets the number format code, or null for General - or, for a date or time value, the
        /// matching format of the reader's locale. See <see cref="XlsxNumberFormat"/> for the
        /// built-in codes.
        /// </summary>
        public string NumberFormat { get; init; }

        /// <summary>
        /// Returns a copy with bold text.
        /// </summary>
        /// <param name="bold">Whether the text is bold.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithBold(bool bold = true) => this with { Font = Font with { Bold = bold } };

        /// <summary>
        /// Returns a copy with italic text.
        /// </summary>
        /// <param name="italic">Whether the text is italic.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithItalic(bool italic = true) => this with { Font = Font with { Italic = italic } };

        /// <summary>
        /// Returns a copy with another text color.
        /// </summary>
        /// <param name="color">The color.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithColor(XlsxColor color) => this with { Font = Font with { Color = color } };

        /// <summary>
        /// Returns a copy with another font face and size.
        /// </summary>
        /// <param name="name">The font name, or null to keep it.</param>
        /// <param name="size">The size in points, or null to keep it.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithFont(string name, double? size = null) => this with { Font = Font with { Name = name ?? Font.Name, Size = size ?? Font.Size } };

        /// <summary>
        /// Returns a copy filled with one color.
        /// </summary>
        /// <param name="color">The color.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithFill(XlsxColor color) => this with { Fill = XlsxFill.Solid(color) };

        /// <summary>
        /// Returns a copy with the same line on all four edges.
        /// </summary>
        /// <param name="style">The line style.</param>
        /// <param name="color">The line color, or null for automatic.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithBorder(XlsxBorderStyle style, XlsxColor? color = null) => this with { Border = XlsxBorder.All(style, color) };

        /// <summary>
        /// Returns a copy with another alignment.
        /// </summary>
        /// <param name="horizontal">The horizontal alignment.</param>
        /// <param name="vertical">The vertical alignment, or null to keep it.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithAlignment(XlsxHorizontalAlignment horizontal, XlsxVerticalAlignment? vertical = null)
        {
            return this with { Alignment = Alignment with { Horizontal = horizontal, Vertical = vertical ?? Alignment.Vertical } };
        }

        /// <summary>
        /// Returns a copy whose text wraps at the cell edge.
        /// </summary>
        /// <param name="wrap">Whether the text wraps.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithWrapText(bool wrap = true) => this with { Alignment = Alignment with { WrapText = wrap } };

        /// <summary>
        /// Returns a copy with another number format.
        /// </summary>
        /// <param name="code">The format code.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithNumberFormat(string code) => this with { NumberFormat = code };

        /// <summary>
        /// Returns a copy that stays editable or becomes read-only on a protected sheet.
        /// </summary>
        /// <param name="locked">Whether the cell is locked.</param>
        /// <returns>The style.</returns>
        public XlsxStyle WithLocked(bool locked) => this with { Protection = Protection with { Locked = locked } };
    }
}
