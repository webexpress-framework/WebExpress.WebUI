using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names what the labels of the data points of a chart show; the values combine.
    /// </summary>
    [Flags]
    public enum XlsxChartDataLabels
    {
        /// <summary>
        /// No labels.
        /// </summary>
        None = 0,

        /// <summary>
        /// The value.
        /// </summary>
        Value = 1,

        /// <summary>
        /// The category.
        /// </summary>
        Category = 2,

        /// <summary>
        /// The name of the series.
        /// </summary>
        SeriesName = 4,

        /// <summary>
        /// The share of the whole; pie and doughnut charts only.
        /// </summary>
        Percent = 8
    }
}
