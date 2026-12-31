namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Represents a value a column of chips knows.
    /// </summary>
    /// <param name="Id">The value as the cells carry it.</param>
    /// <param name="Text">The label, or the key of its translation.</param>
    /// <param name="Color">The color (primary, secondary, success, info, warning, danger or a hex color), or null for the one of the column.</param>
    public sealed record ControlTableTemplateChipItem(string Id, string Text, string Color = null);
}
