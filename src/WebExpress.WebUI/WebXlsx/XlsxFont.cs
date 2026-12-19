namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Describes the font of a cell, of a run of rich text or of a conditional format.
    /// <para>
    /// A font is an immutable value: change it with a <c>with</c> expression. Equal fonts are
    /// written once, however many cells use them.
    /// </para>
    /// </summary>
    public sealed record XlsxFont
    {
        /// <summary>
        /// Returns the font that leaves everything at the workbook default.
        /// </summary>
        public static XlsxFont Default { get; } = new();

        /// <summary>
        /// Gets the font name, or null for the default font of the workbook. A conditional
        /// format ignores it, because Excel does not let a rule change the face.
        /// </summary>
        public string Name { get; init; }

        /// <summary>
        /// Gets the size in points, or null for the default size of the workbook. A conditional
        /// format ignores it.
        /// </summary>
        public double? Size { get; init; }

        /// <summary>
        /// Gets a value indicating whether the text is bold.
        /// </summary>
        public bool Bold { get; init; }

        /// <summary>
        /// Gets a value indicating whether the text is italic.
        /// </summary>
        public bool Italic { get; init; }

        /// <summary>
        /// Gets the underline.
        /// </summary>
        public XlsxUnderline Underline { get; init; }

        /// <summary>
        /// Gets a value indicating whether the text is struck through.
        /// </summary>
        public bool Strike { get; init; }

        /// <summary>
        /// Gets the text color, or null for the automatic color.
        /// </summary>
        public XlsxColor? Color { get; init; }

        /// <summary>
        /// Gets the position relative to the baseline.
        /// </summary>
        public XlsxFontVerticalAlign VerticalAlign { get; init; }

        /// <summary>
        /// Gets a value indicating whether the outline of each character is drawn. Only Excel
        /// for Mac renders it.
        /// </summary>
        public bool Outline { get; init; }

        /// <summary>
        /// Gets a value indicating whether the text casts a shadow. Only Excel for Mac renders it.
        /// </summary>
        public bool Shadow { get; init; }
    }
}
