namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names the kind of a chart.
    /// </summary>
    public enum XlsxChartType
    {
        /// <summary>
        /// Vertical bars side by side.
        /// </summary>
        ColumnClustered,

        /// <summary>
        /// Vertical bars stacked on each other.
        /// </summary>
        ColumnStacked,

        /// <summary>
        /// Vertical bars stacked to 100%.
        /// </summary>
        ColumnPercentStacked,

        /// <summary>
        /// Horizontal bars side by side.
        /// </summary>
        BarClustered,

        /// <summary>
        /// Horizontal bars stacked on each other.
        /// </summary>
        BarStacked,

        /// <summary>
        /// Horizontal bars stacked to 100%.
        /// </summary>
        BarPercentStacked,

        /// <summary>
        /// Lines without markers.
        /// </summary>
        Line,

        /// <summary>
        /// Lines with markers.
        /// </summary>
        LineMarkers,

        /// <summary>
        /// Lines stacked on each other.
        /// </summary>
        LineStacked,

        /// <summary>
        /// Lines stacked to 100%.
        /// </summary>
        LinePercentStacked,

        /// <summary>
        /// Filled areas in front of each other.
        /// </summary>
        Area,

        /// <summary>
        /// Filled areas stacked on each other.
        /// </summary>
        AreaStacked,

        /// <summary>
        /// Filled areas stacked to 100%.
        /// </summary>
        AreaPercentStacked,

        /// <summary>
        /// A pie of the first series.
        /// </summary>
        Pie,

        /// <summary>
        /// A ring per series.
        /// </summary>
        Doughnut,

        /// <summary>
        /// Markers at x/y positions.
        /// </summary>
        Scatter,

        /// <summary>
        /// Markers at x/y positions joined by straight lines.
        /// </summary>
        ScatterLines,

        /// <summary>
        /// Markers at x/y positions joined by smooth lines.
        /// </summary>
        ScatterSmooth,

        /// <summary>
        /// Lines on radial axes.
        /// </summary>
        Radar,

        /// <summary>
        /// Filled areas on radial axes.
        /// </summary>
        RadarFilled
    }
}
