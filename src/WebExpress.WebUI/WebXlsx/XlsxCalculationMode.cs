namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names when Excel recalculates the formulas of a workbook.
    /// </summary>
    public enum XlsxCalculationMode
    {
        /// <summary>
        /// After every change.
        /// </summary>
        Automatic,

        /// <summary>
        /// After every change, except data tables.
        /// </summary>
        AutomaticNoTable,

        /// <summary>
        /// Only when the user asks for it.
        /// </summary>
        Manual
    }
}
