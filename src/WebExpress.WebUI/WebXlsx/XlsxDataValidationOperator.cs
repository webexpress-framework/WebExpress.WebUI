namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names how a validated value is compared.
    /// </summary>
    public enum XlsxDataValidationOperator
    {
        /// <summary>
        /// The value lies between the two formulas, both included.
        /// </summary>
        Between,

        /// <summary>
        /// The value lies outside the two formulas.
        /// </summary>
        NotBetween,

        /// <summary>
        /// The value equals the formula.
        /// </summary>
        Equal,

        /// <summary>
        /// The value differs from the formula.
        /// </summary>
        NotEqual,

        /// <summary>
        /// The value is greater than the formula.
        /// </summary>
        GreaterThan,

        /// <summary>
        /// The value is less than the formula.
        /// </summary>
        LessThan,

        /// <summary>
        /// The value is greater than or equal to the formula.
        /// </summary>
        GreaterThanOrEqual,

        /// <summary>
        /// The value is less than or equal to the formula.
        /// </summary>
        LessThanOrEqual
    }
}
