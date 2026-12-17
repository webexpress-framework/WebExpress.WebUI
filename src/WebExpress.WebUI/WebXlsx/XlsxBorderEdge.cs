namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Describes one line of a cell border.
    /// </summary>
    /// <param name="Style">The line style.</param>
    /// <param name="Color">The line color, or null for automatic.</param>
    public sealed record XlsxBorderEdge(XlsxBorderStyle Style, XlsxColor? Color = null);
}
