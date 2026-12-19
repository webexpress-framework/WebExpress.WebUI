namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names what a data validation accepts.
    /// </summary>
    public enum XlsxDataValidationType
    {
        /// <summary>
        /// Any value; useful to show an input message only.
        /// </summary>
        Any,

        /// <summary>
        /// Whole numbers.
        /// </summary>
        Whole,

        /// <summary>
        /// Numbers.
        /// </summary>
        Decimal,

        /// <summary>
        /// One value of a list, offered in a dropdown.
        /// </summary>
        List,

        /// <summary>
        /// Dates.
        /// </summary>
        Date,

        /// <summary>
        /// Times of day.
        /// </summary>
        Time,

        /// <summary>
        /// Text whose length satisfies the condition.
        /// </summary>
        TextLength,

        /// <summary>
        /// Values for which a formula returns true.
        /// </summary>
        Custom
    }
}
