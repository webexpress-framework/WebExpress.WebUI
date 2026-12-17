using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;

namespace WebExpress.WebUI.WebXlsx
{
    internal sealed partial class XlsxWriter
    {
        private const string CategoryAxisId = "500000001";
        private const string ValueAxisId = "500000002";

        /// <summary>
        /// Writes a chart part.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The sheet the chart is placed on, which references without a sheet point to.</param>
        /// <param name="chart">The chart.</param>
        private void WriteChart(XmlWriter writer, XlsxWorksheet sheet, XlsxChart chart)
        {
            var c = XlsxXml.Chart;

            writer.WriteStartElement("c", "chartSpace", c);
            writer.WriteAttributeString("xmlns", "a", null, XlsxXml.Drawing);
            writer.WriteAttributeString("xmlns", "r", null, XlsxXml.Relationships);

            Value(writer, "date1904", _workbook.Date1904 ? "1" : "0");
            Value(writer, "roundedCorners", "0");

            writer.WriteStartElement("c", "chart", c);

            if (!string.IsNullOrEmpty(chart.Title))
            {
                WriteChartTitle(writer, chart.Title, false);
                Value(writer, "autoTitleDeleted", "0");
            }
            else
            {
                Value(writer, "autoTitleDeleted", "1");
            }

            writer.WriteStartElement("c", "plotArea", c);
            writer.WriteElementString("c", "layout", c, null);
            WriteChartGroup(writer, sheet, chart);

            if (chart.HasAxes)
            {
                WriteAxes(writer, chart);
            }

            writer.WriteEndElement();

            if (chart.Legend != XlsxLegendPosition.None)
            {
                writer.WriteStartElement("c", "legend", c);
                Value(writer, "legendPos", chart.Legend switch
                {
                    XlsxLegendPosition.Left => "l",
                    XlsxLegendPosition.Top => "t",
                    XlsxLegendPosition.Bottom => "b",
                    XlsxLegendPosition.TopRight => "tr",
                    _ => "r"
                });
                Value(writer, "overlay", "0");
                writer.WriteEndElement();
            }

            Value(writer, "plotVisOnly", "1");
            Value(writer, "dispBlanksAs", "gap");
            writer.WriteEndElement();

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the chart group: the element naming the kind of chart, with its series.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The sheet of the chart.</param>
        /// <param name="chart">The chart.</param>
        private void WriteChartGroup(XmlWriter writer, XlsxWorksheet sheet, XlsxChart chart)
        {
            var c = XlsxXml.Chart;
            var type = chart.Type;
            var grouping = type switch
            {
                XlsxChartType.ColumnStacked or XlsxChartType.BarStacked or XlsxChartType.LineStacked or XlsxChartType.AreaStacked => "stacked",
                XlsxChartType.ColumnPercentStacked or XlsxChartType.BarPercentStacked or XlsxChartType.LinePercentStacked or XlsxChartType.AreaPercentStacked => "percentStacked",
                XlsxChartType.ColumnClustered or XlsxChartType.BarClustered => "clustered",
                _ => "standard"
            };
            var pie = type is XlsxChartType.Pie or XlsxChartType.Doughnut;

            switch (type)
            {
                case XlsxChartType.ColumnClustered or XlsxChartType.ColumnStacked or XlsxChartType.ColumnPercentStacked
                    or XlsxChartType.BarClustered or XlsxChartType.BarStacked or XlsxChartType.BarPercentStacked:
                    writer.WriteStartElement("c", "barChart", c);
                    Value(writer, "barDir", type.ToString().StartsWith("Bar", StringComparison.Ordinal) ? "bar" : "col");
                    Value(writer, "grouping", grouping);
                    break;
                case XlsxChartType.Line or XlsxChartType.LineMarkers or XlsxChartType.LineStacked or XlsxChartType.LinePercentStacked:
                    writer.WriteStartElement("c", "lineChart", c);
                    Value(writer, "grouping", grouping);
                    break;
                case XlsxChartType.Area or XlsxChartType.AreaStacked or XlsxChartType.AreaPercentStacked:
                    writer.WriteStartElement("c", "areaChart", c);
                    Value(writer, "grouping", grouping);
                    break;
                case XlsxChartType.Pie:
                    writer.WriteStartElement("c", "pieChart", c);
                    break;
                case XlsxChartType.Doughnut:
                    writer.WriteStartElement("c", "doughnutChart", c);
                    break;
                case XlsxChartType.Scatter or XlsxChartType.ScatterLines or XlsxChartType.ScatterSmooth:
                    writer.WriteStartElement("c", "scatterChart", c);
                    Value(writer, "scatterStyle", type == XlsxChartType.ScatterSmooth ? "smoothMarker" : "lineMarker");
                    break;
                default:
                    writer.WriteStartElement("c", "radarChart", c);
                    Value(writer, "radarStyle", type == XlsxChartType.RadarFilled ? "filled" : "marker");
                    break;
            }

            Value(writer, "varyColors", pie || chart.VaryColors ? "1" : "0");

            for (var i = 0; i < chart.Series.Count; i++)
            {
                WriteSeries(writer, sheet, chart, chart.Series[i], i);
            }

            if (chart.DataLabels != XlsxChartDataLabels.None)
            {
                writer.WriteStartElement("c", "dLbls", c);
                Value(writer, "showLegendKey", "0");
                Value(writer, "showVal", XlsxXml.Bool(chart.DataLabels.HasFlag(XlsxChartDataLabels.Value)));
                Value(writer, "showCatName", XlsxXml.Bool(chart.DataLabels.HasFlag(XlsxChartDataLabels.Category)));
                Value(writer, "showSerName", XlsxXml.Bool(chart.DataLabels.HasFlag(XlsxChartDataLabels.SeriesName)));
                Value(writer, "showPercent", XlsxXml.Bool(pie && chart.DataLabels.HasFlag(XlsxChartDataLabels.Percent)));
                Value(writer, "showBubbleSize", "0");
                writer.WriteEndElement();
            }

            switch (type)
            {
                case XlsxChartType.ColumnClustered or XlsxChartType.ColumnStacked or XlsxChartType.ColumnPercentStacked
                    or XlsxChartType.BarClustered or XlsxChartType.BarStacked or XlsxChartType.BarPercentStacked:
                    Value(writer, "gapWidth", "150");

                    if (grouping != "clustered")
                    {
                        Value(writer, "overlap", "100");
                    }

                    break;
                case XlsxChartType.Line or XlsxChartType.LineMarkers or XlsxChartType.LineStacked or XlsxChartType.LinePercentStacked:
                    Value(writer, "marker", "1");
                    break;
                case XlsxChartType.Pie:
                    Value(writer, "firstSliceAng", "0");
                    break;
                case XlsxChartType.Doughnut:
                    Value(writer, "firstSliceAng", "0");
                    Value(writer, "holeSize", XlsxXml.Number(Math.Clamp(chart.HoleSize, 10, 90)));
                    break;
            }

            if (chart.HasAxes)
            {
                Value(writer, "axId", CategoryAxisId);
                Value(writer, "axId", ValueAxisId);
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes one series.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The sheet of the chart.</param>
        /// <param name="chart">The chart.</param>
        /// <param name="series">The series.</param>
        /// <param name="index">The zero-based position of the series.</param>
        private void WriteSeries(XmlWriter writer, XlsxWorksheet sheet, XlsxChart chart, XlsxChartSeries series, int index)
        {
            var c = XlsxXml.Chart;
            var a = XlsxXml.Drawing;
            var type = chart.Type;
            var line = type is XlsxChartType.Line or XlsxChartType.LineMarkers or XlsxChartType.LineStacked or XlsxChartType.LinePercentStacked;
            var bar = type.ToString().StartsWith("Column", StringComparison.Ordinal) || type.ToString().StartsWith("Bar", StringComparison.Ordinal);
            var stroked = line || chart.IsScatter || type == XlsxChartType.Radar;

            writer.WriteStartElement("c", "ser", c);
            Value(writer, "idx", XlsxXml.Number(index));
            Value(writer, "order", XlsxXml.Number(index));

            if (series.NameReference is not null)
            {
                writer.WriteStartElement("c", "tx", c);
                WriteReference(writer, sheet, series.NameReference, false);
                writer.WriteEndElement();
            }
            else if (!string.IsNullOrEmpty(series.Name))
            {
                writer.WriteStartElement("c", "tx", c);
                writer.WriteElementString("c", "v", c, XlsxXml.Clean(series.Name));
                writer.WriteEndElement();
            }

            if (series.Color is not null || type == XlsxChartType.Scatter)
            {
                writer.WriteStartElement("c", "spPr", c);

                if (!stroked && series.Color is { } fill)
                {
                    WriteSolidFill(writer, fill);
                }

                if (stroked)
                {
                    writer.WriteStartElement("a", "ln", a);
                    writer.WriteAttributeString("w", "28575");
                    writer.WriteAttributeString("cap", "rnd");

                    // a scatter chart of markers only draws no line between them
                    if (type == XlsxChartType.Scatter)
                    {
                        writer.WriteElementString("a", "noFill", a, null);
                    }
                    else
                    {
                        WriteSolidFill(writer, series.Color.Value);
                    }

                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }

            if (bar)
            {
                Value(writer, "invertIfNegative", "0");
            }

            if (type is XlsxChartType.Line or XlsxChartType.LineStacked or XlsxChartType.LinePercentStacked)
            {
                writer.WriteStartElement("c", "marker", c);
                Value(writer, "symbol", "none");
                writer.WriteEndElement();
            }
            else if (type == XlsxChartType.Scatter && series.Color is { } markerColor)
            {
                // without a line the series shows its color through the markers only
                writer.WriteStartElement("c", "marker", c);
                Value(writer, "symbol", "circle");
                Value(writer, "size", "6");
                writer.WriteStartElement("c", "spPr", c);
                WriteSolidFill(writer, markerColor);
                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            if (chart.IsScatter)
            {
                if (series.Categories is not null)
                {
                    writer.WriteStartElement("c", "xVal", c);
                    WriteReference(writer, sheet, series.Categories, true);
                    writer.WriteEndElement();
                }

                writer.WriteStartElement("c", "yVal", c);
                WriteReference(writer, sheet, series.Values, true, numbersOnly: true);
                writer.WriteEndElement();
                Value(writer, "smooth", XlsxXml.Bool(type == XlsxChartType.ScatterSmooth || series.Smooth));
            }
            else
            {
                if (series.Categories is not null)
                {
                    writer.WriteStartElement("c", "cat", c);
                    WriteReference(writer, sheet, series.Categories, true);
                    writer.WriteEndElement();
                }

                writer.WriteStartElement("c", "val", c);
                WriteReference(writer, sheet, series.Values, true, numbersOnly: true);
                writer.WriteEndElement();

                if (line)
                {
                    Value(writer, "smooth", XlsxXml.Bool(series.Smooth));
                }
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a reference into the workbook together with the current values of its cells.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The sheet a reference without a sheet points to.</param>
        /// <param name="reference">The reference.</param>
        /// <param name="mayBeNumeric">Whether the values may be stored as numbers.</param>
        /// <param name="numbersOnly">Whether the values must be stored as numbers.</param>
        private void WriteReference(XmlWriter writer, XlsxWorksheet sheet, string reference, bool mayBeNumeric, bool numbersOnly = false)
        {
            var c = XlsxXml.Chart;
            var (formula, values) = ResolveReference(sheet, reference);
            var numeric = numbersOnly || (mayBeNumeric && values.Count > 0 && values.All(x => x is null or double));

            writer.WriteStartElement("c", numeric ? "numRef" : "strRef", c);
            writer.WriteElementString("c", "f", c, XlsxXml.Clean(formula));

            if (values.Count > 0)
            {
                writer.WriteStartElement("c", numeric ? "numCache" : "strCache", c);

                if (numeric)
                {
                    writer.WriteElementString("c", "formatCode", c, "General");
                }

                Value(writer, "ptCount", XlsxXml.Number(values.Count));

                for (var i = 0; i < values.Count; i++)
                {
                    var value = values[i];

                    if (value is null || (numeric && value is not double))
                    {
                        continue;
                    }

                    writer.WriteStartElement("c", "pt", c);
                    writer.WriteAttributeString("idx", XlsxXml.Number(i));
                    writer.WriteElementString("c", "v", c, numeric
                        ? XlsxXml.Number((double)value)
                        : XlsxXml.Clean(XlsxAutoFilter.DisplayText(value)));
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Qualifies a reference with its sheet and reads the values of its cells.
        /// </summary>
        /// <param name="sheet">The sheet a reference without a sheet points to.</param>
        /// <param name="reference">The reference.</param>
        /// <returns>The qualified reference and the values, row by row; no values when the reference does not name a range of the workbook.</returns>
        private (string Formula, IReadOnlyList<object> Values) ResolveReference(XlsxWorksheet sheet, string reference)
        {
            XlsxReference.SplitSheet(reference.Trim().TrimStart('='), out var sheetName, out var range);

            var target = sheetName is null ? sheet : _workbook.GetWorksheet(sheetName);

            if (target is null || !XlsxReference.TryParseRange(range, out var r1, out var c1, out var r2, out var c2))
            {
                return (reference.Trim().TrimStart('='), []);
            }

            var area = new XlsxArea(r1, c1, r2, c2);
            var values = new List<object>();

            for (var row = area.FirstRow; row <= area.LastRow; row++)
            {
                for (var column = area.FirstColumn; column <= area.LastColumn; column++)
                {
                    values.Add(target.GetCell(row, column)?.Value switch
                    {
                        DateTime date => XlsxDate.ToSerial(date, _workbook.Date1904),
                        TimeOnly time => time.ToTimeSpan().TotalDays,
                        TimeSpan span => span.TotalDays,
                        var value => value
                    });
                }
            }

            return (XlsxReference.Qualify(target.Name, area.AbsoluteReference), values);
        }

        /// <summary>
        /// Writes the axes of the chart.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="chart">The chart.</param>
        private static void WriteAxes(XmlWriter writer, XlsxChart chart)
        {
            var horizontal = chart.Type is XlsxChartType.BarClustered or XlsxChartType.BarStacked or XlsxChartType.BarPercentStacked;
            var between = chart.Type is XlsxChartType.Area or XlsxChartType.AreaStacked or XlsxChartType.AreaPercentStacked || chart.IsScatter
                ? "midCat"
                : "between";

            if (chart.IsScatter)
            {
                WriteValueAxis(writer, CategoryAxisId, ValueAxisId, "b", chart.CategoryAxisTitle, false, null, null, null, between);
            }
            else
            {
                WriteCategoryAxis(writer, chart, horizontal ? "l" : "b");
            }

            WriteValueAxis(writer, ValueAxisId, CategoryAxisId, horizontal ? "b" : "l", chart.ValueAxisTitle,
                chart.MajorGridlines, chart.ValueAxisMin, chart.ValueAxisMax, chart.ValueAxisNumberFormat, between);
        }

        /// <summary>
        /// Writes the category axis.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="chart">The chart.</param>
        /// <param name="position">The side the axis is drawn on.</param>
        private static void WriteCategoryAxis(XmlWriter writer, XlsxChart chart, string position)
        {
            var c = XlsxXml.Chart;

            writer.WriteStartElement("c", "catAx", c);
            Value(writer, "axId", CategoryAxisId);
            writer.WriteStartElement("c", "scaling", c);
            Value(writer, "orientation", "minMax");
            writer.WriteEndElement();
            Value(writer, "delete", "0");
            Value(writer, "axPos", position);

            if (!string.IsNullOrEmpty(chart.CategoryAxisTitle))
            {
                WriteChartTitle(writer, chart.CategoryAxisTitle, position == "l");
            }

            writer.WriteStartElement("c", "numFmt", c);
            writer.WriteAttributeString("formatCode", "General");
            writer.WriteAttributeString("sourceLinked", "1");
            writer.WriteEndElement();
            Value(writer, "majorTickMark", "out");
            Value(writer, "minorTickMark", "none");
            Value(writer, "tickLblPos", "nextTo");
            Value(writer, "crossAx", ValueAxisId);
            Value(writer, "crosses", "autoZero");
            Value(writer, "auto", "1");
            Value(writer, "lblAlgn", "ctr");
            Value(writer, "lblOffset", "100");
            Value(writer, "noMultiLvlLbl", "0");
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a value axis.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="id">The id of the axis.</param>
        /// <param name="crossId">The id of the axis it crosses.</param>
        /// <param name="position">The side the axis is drawn on.</param>
        /// <param name="title">The title, or null.</param>
        /// <param name="gridlines">Whether grid lines are drawn.</param>
        /// <param name="min">The lowest value, or null.</param>
        /// <param name="max">The highest value, or null.</param>
        /// <param name="numberFormat">The number format, or null for the format of the cells.</param>
        /// <param name="between">Where the axis crosses between categories.</param>
        private static void WriteValueAxis(XmlWriter writer, string id, string crossId, string position, string title,
            bool gridlines, double? min, double? max, string numberFormat, string between)
        {
            var c = XlsxXml.Chart;

            writer.WriteStartElement("c", "valAx", c);
            Value(writer, "axId", id);
            writer.WriteStartElement("c", "scaling", c);
            Value(writer, "orientation", "minMax");

            if (max is { } maximum && double.IsFinite(maximum))
            {
                Value(writer, "max", XlsxXml.Number(maximum));
            }

            if (min is { } minimum && double.IsFinite(minimum))
            {
                Value(writer, "min", XlsxXml.Number(minimum));
            }

            writer.WriteEndElement();
            Value(writer, "delete", "0");
            Value(writer, "axPos", position);

            if (gridlines)
            {
                writer.WriteElementString("c", "majorGridlines", c, null);
            }

            if (!string.IsNullOrEmpty(title))
            {
                WriteChartTitle(writer, title, position == "l");
            }

            writer.WriteStartElement("c", "numFmt", c);
            writer.WriteAttributeString("formatCode", XlsxXml.Clean(numberFormat ?? "General"));
            writer.WriteAttributeString("sourceLinked", numberFormat is null ? "1" : "0");
            writer.WriteEndElement();
            Value(writer, "majorTickMark", "out");
            Value(writer, "minorTickMark", "none");
            Value(writer, "tickLblPos", "nextTo");
            Value(writer, "crossAx", crossId);
            Value(writer, "crosses", "autoZero");
            Value(writer, "crossBetween", between);
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the title of a chart or an axis.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="text">The text.</param>
        /// <param name="vertical">Whether the text runs upwards, as beside a vertical axis.</param>
        private static void WriteChartTitle(XmlWriter writer, string text, bool vertical)
        {
            var c = XlsxXml.Chart;
            var a = XlsxXml.Drawing;

            writer.WriteStartElement("c", "title", c);
            writer.WriteStartElement("c", "tx", c);
            writer.WriteStartElement("c", "rich", c);
            writer.WriteStartElement("a", "bodyPr", a);

            if (vertical)
            {
                writer.WriteAttributeString("rot", "-5400000");
                writer.WriteAttributeString("vert", "horz");
            }

            writer.WriteEndElement();
            writer.WriteElementString("a", "lstStyle", a, null);
            writer.WriteStartElement("a", "p", a);
            writer.WriteStartElement("a", "r", a);
            XlsxXml.WriteText(writer, "a", "t", a, XlsxXml.Clean(text));
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndElement();
            Value(writer, "overlay", "0");
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a solid DrawingML fill.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="color">The color.</param>
        private static void WriteSolidFill(XmlWriter writer, XlsxColor color)
        {
            var a = XlsxXml.Drawing;

            writer.WriteStartElement("a", "solidFill", a);

            if (color.Theme is { } theme)
            {
                writer.WriteStartElement("a", "schemeClr", a);
                writer.WriteAttributeString("val", theme switch
                {
                    XlsxThemeColor.Background1 => "bg1",
                    XlsxThemeColor.Text1 => "tx1",
                    XlsxThemeColor.Background2 => "bg2",
                    XlsxThemeColor.Text2 => "tx2",
                    XlsxThemeColor.Hyperlink => "hlink",
                    XlsxThemeColor.FollowedHyperlink => "folHlink",
                    _ => "accent" + ((int)theme - 3).ToString(CultureInfo.InvariantCulture)
                });
                writer.WriteEndElement();
            }
            else
            {
                writer.WriteStartElement("a", "srgbClr", a);
                writer.WriteAttributeString("val", color.Rgb ?? "000000");
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes an element of the chart namespace that carries its value in a val attribute.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="name">The element name.</param>
        /// <param name="value">The value.</param>
        private static void Value(XmlWriter writer, string name, string value)
        {
            writer.WriteStartElement("c", name, XlsxXml.Chart);
            writer.WriteAttributeString("val", value);
            writer.WriteEndElement();
        }
    }
}
