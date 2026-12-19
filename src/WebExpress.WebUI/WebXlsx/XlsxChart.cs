using System;
using System.Collections.Generic;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A chart placed on a worksheet, drawing series from ranges of the workbook.
    /// <para>
    /// The writer stores the current values of the ranges with the chart as well, so viewers
    /// that do not calculate - previews, mail clients, mobile apps - show the chart as Excel
    /// does.
    /// </para>
    /// </summary>
    public sealed class XlsxChart
    {
        private int _width = 480;
        private int _height = 288;

        /// <summary>
        /// Returns the kind of chart.
        /// </summary>
        public XlsxChartType Type { get; }

        /// <summary>
        /// Gets or sets the title, or null for none.
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Returns the series.
        /// </summary>
        public IList<XlsxChartSeries> Series { get; } = [];

        /// <summary>
        /// Gets or sets the position of the legend.
        /// </summary>
        public XlsxLegendPosition Legend { get; set; } = XlsxLegendPosition.Right;

        /// <summary>
        /// Gets or sets what the labels of the data points show.
        /// </summary>
        public XlsxChartDataLabels DataLabels { get; set; }

        /// <summary>
        /// Gets or sets the title of the category axis - the x axis of a scatter chart - or null.
        /// </summary>
        public string CategoryAxisTitle { get; set; }

        /// <summary>
        /// Gets or sets the title of the value axis, or null.
        /// </summary>
        public string ValueAxisTitle { get; set; }

        /// <summary>
        /// Gets or sets the lowest value of the value axis, or null to let Excel choose.
        /// </summary>
        public double? ValueAxisMin { get; set; }

        /// <summary>
        /// Gets or sets the highest value of the value axis, or null to let Excel choose.
        /// </summary>
        public double? ValueAxisMax { get; set; }

        /// <summary>
        /// Gets or sets the number format of the value axis, or null for the format of the cells.
        /// </summary>
        public string ValueAxisNumberFormat { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the value axis draws grid lines.
        /// </summary>
        public bool MajorGridlines { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether each data point of a single series takes a
        /// color of its own. Pie and doughnut charts always vary their colors.
        /// </summary>
        public bool VaryColors { get; set; }

        /// <summary>
        /// Gets or sets the size of the hole of a doughnut chart in percent (10 to 90).
        /// </summary>
        public int HoleSize { get; set; } = 50;

        /// <summary>
        /// Returns the zero-based row of the anchor cell.
        /// </summary>
        public int Row { get; private set; }

        /// <summary>
        /// Returns the zero-based column of the anchor cell.
        /// </summary>
        public int Column { get; private set; }

        /// <summary>
        /// Gets or sets the distance from the left edge of the anchor cell in pixels.
        /// </summary>
        public int OffsetX { get; set; }

        /// <summary>
        /// Gets or sets the distance from the top edge of the anchor cell in pixels.
        /// </summary>
        public int OffsetY { get; set; }

        /// <summary>
        /// Gets or sets the width in pixels.
        /// </summary>
        public int Width
        {
            get => _width;
            set => _width = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Gets or sets the height in pixels.
        /// </summary>
        public int Height
        {
            get => _height;
            set => _height = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Gets or sets the name shown in Excel's selection pane, or null.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Returns a value indicating whether the chart has axes.
        /// </summary>
        internal bool HasAxes => Type is not (XlsxChartType.Pie or XlsxChartType.Doughnut);

        /// <summary>
        /// Returns a value indicating whether the chart plots x/y pairs.
        /// </summary>
        internal bool IsScatter => Type is XlsxChartType.Scatter or XlsxChartType.ScatterLines or XlsxChartType.ScatterSmooth;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="type">The kind of chart.</param>
        /// <param name="cell">The cell the top-left corner is anchored to, such as "E2".</param>
        public XlsxChart(XlsxChartType type, string cell)
        {
            Type = type;
            MoveTo(cell);
        }

        /// <summary>
        /// Anchors the top-left corner to another cell.
        /// </summary>
        /// <param name="cell">The cell.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxChart MoveTo(string cell)
        {
            var area = XlsxReference.ParseArea(cell, nameof(cell));
            Row = area.FirstRow;
            Column = area.FirstColumn;

            return this;
        }

        /// <summary>
        /// Adds a series.
        /// </summary>
        /// <param name="name">The name shown in the legend, or null.</param>
        /// <param name="categories">The range of the categories or x values, or null.</param>
        /// <param name="values">The range of the values.</param>
        /// <param name="color">The color, or null for the color of the theme.</param>
        /// <returns>The series.</returns>
        public XlsxChartSeries AddSeries(string name, string categories, string values, XlsxColor? color = null)
        {
            var series = new XlsxChartSeries(values) { Name = name, Categories = categories, Color = color };
            Series.Add(series);

            return series;
        }
    }
}
