namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names the kind of a conditional formatting rule.
    /// </summary>
    public enum XlsxConditionalRuleType
    {
        /// <summary>
        /// The cell value is compared with one or two formulas.
        /// </summary>
        CellIs,

        /// <summary>
        /// A formula decides; it is evaluated relative to the top-left cell of the range.
        /// </summary>
        Expression,

        /// <summary>
        /// The cell is filled with a color taken from a scale between two or three colors.
        /// </summary>
        ColorScale,

        /// <summary>
        /// A bar proportional to the value is drawn in the cell.
        /// </summary>
        DataBar,

        /// <summary>
        /// An icon chosen by the value is drawn in the cell.
        /// </summary>
        IconSet,

        /// <summary>
        /// The highest or lowest values of the range.
        /// </summary>
        Top10,

        /// <summary>
        /// Values above or below the average of the range.
        /// </summary>
        AboveAverage,

        /// <summary>
        /// Values that occur more than once in the range.
        /// </summary>
        DuplicateValues,

        /// <summary>
        /// Values that occur exactly once in the range.
        /// </summary>
        UniqueValues,

        /// <summary>
        /// Text that contains a given text.
        /// </summary>
        ContainsText,

        /// <summary>
        /// Text that does not contain a given text.
        /// </summary>
        NotContainsText,

        /// <summary>
        /// Text that begins with a given text.
        /// </summary>
        BeginsWith,

        /// <summary>
        /// Text that ends with a given text.
        /// </summary>
        EndsWith,

        /// <summary>
        /// Empty cells.
        /// </summary>
        ContainsBlanks,

        /// <summary>
        /// Cells that are not empty.
        /// </summary>
        NotContainsBlanks,

        /// <summary>
        /// Cells holding an error.
        /// </summary>
        ContainsErrors,

        /// <summary>
        /// Cells holding no error.
        /// </summary>
        NotContainsErrors,

        /// <summary>
        /// Dates within a period relative to today.
        /// </summary>
        TimePeriod
    }
}
