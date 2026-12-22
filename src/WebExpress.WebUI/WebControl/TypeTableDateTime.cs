namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Names the part of a moment a table cell shows.
    /// </summary>
    public enum TypeTableDateTime
    {
        /// <summary>
        /// The date and the time.
        /// </summary>
        DateTime,

        /// <summary>
        /// The date only.
        /// </summary>
        Date,

        /// <summary>
        /// The time only.
        /// </summary>
        Time
    }

    /// <summary>
    /// Provides extension methods for <see cref="TypeTableDateTime"/>.
    /// </summary>
    public static class TypeTableDateTimeExtensions
    {
        /// <summary>
        /// Returns the value the client-side renderer reads.
        /// </summary>
        /// <param name="show">The part of the moment.</param>
        /// <returns>The value.</returns>
        public static string ToValue(this TypeTableDateTime show)
        {
            return show switch
            {
                TypeTableDateTime.Date => "date",
                TypeTableDateTime.Time => "time",
                _ => "datetime"
            };
        }
    }
}
