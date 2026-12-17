namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names the aggregate shown in the totals row of a table column.
    /// </summary>
    public enum XlsxTotalsRowFunction
    {
        /// <summary>
        /// No aggregate.
        /// </summary>
        None,

        /// <summary>
        /// The sum.
        /// </summary>
        Sum,

        /// <summary>
        /// The average.
        /// </summary>
        Average,

        /// <summary>
        /// The number of non-empty cells.
        /// </summary>
        Count,

        /// <summary>
        /// The number of cells holding a number.
        /// </summary>
        CountNumbers,

        /// <summary>
        /// The smallest value.
        /// </summary>
        Min,

        /// <summary>
        /// The largest value.
        /// </summary>
        Max,

        /// <summary>
        /// The sample standard deviation.
        /// </summary>
        StandardDeviation,

        /// <summary>
        /// The sample variance.
        /// </summary>
        Variance,

        /// <summary>
        /// A formula of its own, given in the column.
        /// </summary>
        Custom
    }
}
