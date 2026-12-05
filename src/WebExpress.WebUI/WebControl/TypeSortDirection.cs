namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// The direction in which records are ordered.
    /// </summary>
    public enum TypeSortDirection
    {
        /// <summary>
        /// From the smallest value up, records without a value last.
        /// </summary>
        Ascending,

        /// <summary>
        /// From the largest value down, records without a value last.
        /// </summary>
        Descending
    }

    /// <summary>
    /// Converts sort directions to the tokens the client and the REST endpoints exchange.
    /// </summary>
    public static class TypeSortDirectionExtensions
    {
        /// <summary>
        /// Returns the token of the direction, as the d parameter of a query carries it.
        /// </summary>
        /// <param name="direction">The direction.</param>
        /// <returns>"asc" or "desc".</returns>
        public static string ToValue(this TypeSortDirection direction)
        {
            return direction == TypeSortDirection.Descending ? "desc" : "asc";
        }
    }
}
