namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names how a custom filter of an auto filter compares.
    /// </summary>
    public enum XlsxFilterOperator
    {
        /// <summary>
        /// The value equals the operand; the operand may use * and ? as wildcards.
        /// </summary>
        Equal,

        /// <summary>
        /// The value differs from the operand.
        /// </summary>
        NotEqual,

        /// <summary>
        /// The value is greater than the operand.
        /// </summary>
        GreaterThan,

        /// <summary>
        /// The value is greater than or equal to the operand.
        /// </summary>
        GreaterThanOrEqual,

        /// <summary>
        /// The value is less than the operand.
        /// </summary>
        LessThan,

        /// <summary>
        /// The value is less than or equal to the operand.
        /// </summary>
        LessThanOrEqual
    }
}
