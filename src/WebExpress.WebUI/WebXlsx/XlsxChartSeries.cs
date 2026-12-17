using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// One series of a chart: a name and the ranges of its categories and values.
    /// <para>
    /// The ranges are references into the workbook, so the chart follows the cells when the
    /// reader changes them. A reference without a sheet, such as <c>B2:B13</c>, means the sheet
    /// the chart is placed on.
    /// </para>
    /// </summary>
    public sealed class XlsxChartSeries
    {
        /// <summary>
        /// Gets or sets the name shown in the legend, or null.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets the cell holding the name, which takes precedence over
        /// <see cref="Name"/>, or null.
        /// </summary>
        public string NameReference { get; set; }

        /// <summary>
        /// Gets or sets the range of the categories - the x values of a scatter chart - or null.
        /// </summary>
        public string Categories { get; set; }

        /// <summary>
        /// Gets or sets the range of the values - the y values of a scatter chart.
        /// </summary>
        public string Values { get; set; }

        /// <summary>
        /// Gets or sets the color of the series, or null for the color of the theme.
        /// </summary>
        public XlsxColor? Color { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the line of a line or scatter series is smoothed.
        /// </summary>
        public bool Smooth { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="values">The range of the values.</param>
        public XlsxChartSeries(string values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(values);

            Values = values;
        }
    }
}
