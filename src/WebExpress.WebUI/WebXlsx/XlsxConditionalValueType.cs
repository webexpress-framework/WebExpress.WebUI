namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names how a threshold of a color scale, data bar or icon set is given.
    /// </summary>
    public enum XlsxConditionalValueType
    {
        /// <summary>
        /// The lowest value of the range.
        /// </summary>
        Min,

        /// <summary>
        /// The highest value of the range.
        /// </summary>
        Max,

        /// <summary>
        /// A fixed number.
        /// </summary>
        Number,

        /// <summary>
        /// A percentage of the span between the lowest and the highest value.
        /// </summary>
        Percent,

        /// <summary>
        /// A percentile of the values.
        /// </summary>
        Percentile,

        /// <summary>
        /// The result of a formula.
        /// </summary>
        Formula
    }
}
