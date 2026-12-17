namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names an error value a cell can hold.
    /// </summary>
    public enum XlsxError
    {
        /// <summary>
        /// #NULL! - two ranges do not intersect.
        /// </summary>
        Null,

        /// <summary>
        /// #DIV/0! - a division by zero.
        /// </summary>
        DivisionByZero,

        /// <summary>
        /// #VALUE! - an argument of the wrong type.
        /// </summary>
        Value,

        /// <summary>
        /// #REF! - a reference that no longer exists.
        /// </summary>
        Reference,

        /// <summary>
        /// #NAME? - a name that is not defined.
        /// </summary>
        Name,

        /// <summary>
        /// #NUM! - a number that cannot be represented.
        /// </summary>
        Number,

        /// <summary>
        /// #N/A - a value that is not available.
        /// </summary>
        NotAvailable,

        /// <summary>
        /// #GETTING_DATA - a value that is still being loaded.
        /// </summary>
        GettingData
    }
}
