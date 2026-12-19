namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// One part of a rich text.
    /// </summary>
    /// <param name="Text">The text.</param>
    /// <param name="Font">The font, or null for the font of the cell.</param>
    public sealed record XlsxRichTextRun(string Text, XlsxFont Font);
}
