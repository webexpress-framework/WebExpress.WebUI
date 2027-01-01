namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// The size the rings of an attention control grow to. <see cref="Default"/> reaches beyond a
    /// button or an input; the other steps suit an icon and a whole panel.
    /// </summary>
    public enum TypeSizeAttention
    {
        /// <summary>
        /// The default size.
        /// </summary>
        Default,

        /// <summary>
        /// Small size.
        /// </summary>
        Small,

        /// <summary>
        /// Large size.
        /// </summary>
        Large
    }

    /// <summary>
    /// Provides extension methods for the <see cref="TypeSizeAttention"/> enum.
    /// </summary>
    public static class TypeSizeAttentionExtensions
    {
        /// <summary>
        /// Converts the size to its CSS modifier class. The stylesheet draws the default size
        /// without a modifier, so that size emits no class.
        /// </summary>
        /// <param name="size">The size.</param>
        /// <returns>The CSS class, or an empty string for the default.</returns>
        public static string ToClass(this TypeSizeAttention size)
        {
            return size switch
            {
                TypeSizeAttention.Small => "wx-attention-sm",
                TypeSizeAttention.Large => "wx-attention-lg",
                _ => string.Empty,
            };
        }
    }
}
