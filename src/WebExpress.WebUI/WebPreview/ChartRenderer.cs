using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// Draws the charts of office files from the values stored with them: columns, bars, lines,
    /// areas, points, pies and rings. A chart of any other kind is drawn as lines; depth is
    /// left out.
    /// </summary>
    internal sealed class ChartRenderer
    {
        /// <summary>
        /// The most points of a series that are drawn.
        /// </summary>
        private const int MaxPoints = 5000;

        /// <summary>
        /// The size of the labels in pixels.
        /// </summary>
        private const double Label = 12;

        /// <summary>
        /// A series.
        /// </summary>
        /// <param name="Name">The name.</param>
        /// <param name="Color">The colour.</param>
        /// <param name="Values">The values; null for a gap.</param>
        /// <param name="Positions">The horizontal values of a point chart, or null.</param>
        /// <param name="Points">The colours of single points.</param>
        /// <param name="Labels">Whether the values are written beside the points.</param>
        /// <param name="Percent">Whether a pie writes shares.</param>
        /// <param name="Line">Whether the points are joined.</param>
        /// <param name="Marker">Whether the points are marked.</param>
        /// <param name="Format">The number format of the values.</param>
        /// <param name="Sizes">The sizes of the bubbles, or null.</param>
        /// <param name="Explosion">How far single pie slices are pulled out, as a share of the radius.</param>
        private sealed record Series(string Name, string Color, IReadOnlyList<double?> Values, IReadOnlyList<double?> Positions, Dictionary<int, string> Points, bool Labels, bool Percent, bool Line, bool Marker, string Format, IReadOnlyList<double?> Sizes, Func<int, double> Explosion);

        /// <summary>
        /// The series of one kind that share their axes.
        /// </summary>
        /// <param name="Kind">The kind: bar, line, area, scatter, pie or doughnut.</param>
        /// <param name="Horizontal">Whether bars lie.</param>
        /// <param name="Grouping">How series are combined: clustered, stacked or percentStacked.</param>
        /// <param name="Gap">The gap between groups of bars as a share of a bar.</param>
        /// <param name="Hole">The hole of a ring as a share of its size.</param>
        /// <param name="Axis">The value axis, or null.</param>
        /// <param name="Items">The series.</param>
        private sealed record Plot(string Kind, bool Horizontal, string Grouping, double Gap, double Hole, XElement Axis, List<Series> Items);

        /// <summary>
        /// The scale of a value axis.
        /// </summary>
        /// <param name="Min">The lowest value.</param>
        /// <param name="Max">The highest value.</param>
        /// <param name="Step">The distance of the marks.</param>
        private readonly record struct Range(double Min, double Max, double Step)
        {
            /// <summary>
            /// Returns where a value lies between the ends.
            /// </summary>
            /// <param name="value">The value.</param>
            /// <returns>The share, kept within the axis.</returns>
            public double Share(double value) => Math.Clamp((value - Min) / (Max - Min), 0, 1);
        }

        /// <summary>
        /// The drawing.
        /// </summary>
        private readonly XElement _host = OfficeMarkup.Draw("g", ("font-family", "sans-serif"), ("font-size", N(Label)));

        /// <summary>
        /// The colour of texts.
        /// </summary>
        private readonly string _text;

        /// <summary>
        /// The colour of the lines of the grid.
        /// </summary>
        private readonly string _grid;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="theme">The design.</param>
        private ChartRenderer(OfficeTheme theme)
        {
            var color = theme.Color("tx1") ?? OfficeColor.Black;
            (_text, _grid) = ((color with { Alpha = 0.75 }).ToCss(), (color with { Alpha = 0.15 }).ToCss());

            if (OfficeMarkup.FontFamily(theme.Font("+mn-lt")) is { } family)
            {
                _host.SetAttributeValue("font-family", family);
            }
        }

        /// <summary>
        /// Draws a chart.
        /// </summary>
        /// <param name="space">The chart part.</param>
        /// <param name="theme">The design.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <returns>The element.</returns>
        public static XElement Render(XElement space, OfficeTheme theme, double width, double height)
        {
            var renderer = new ChartRenderer(theme);
            renderer.Draw(space, theme, width, height);

            return renderer._host;
        }

        /// <summary>
        /// Writes a number of the drawing.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The text.</returns>
        private static string N(double value) => OfficeMarkup.Number(value);

        /// <summary>
        /// Draws the chart.
        /// </summary>
        /// <param name="space">The chart part.</param>
        /// <param name="theme">The design.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        private void Draw(XElement space, OfficeTheme theme, double width, double height)
        {
            var chart = OfficePackage.Child(space, "chart");
            var area = OfficePackage.Child(chart, "plotArea");
            var plots = Plots(area, theme);
            var categories = Categories(area);
            var fill = theme.Color(OfficePackage.Child(space, "spPr", "solidFill"));

            if (fill is not null)
            {
                _host.Add(OfficeMarkup.Draw("rect", ("width", N(width)), ("height", N(height)), ("fill", fill.Value.ToCss())));
            }

            var series = plots.SelectMany(x => x.Items).ToList();
            var (left, top, right, bottom) = (10.0, 10.0, width - 10, height - 10);
            var title = OfficePackage.Child(chart, "title");
            var heading = title is null ? null : string.Concat(OfficePackage.Named(title, "t").Select(x => x.Value));

            if (title is not null && string.IsNullOrWhiteSpace(heading) && series.Count == 1)
            {
                heading = series[0].Name;
            }

            if (!string.IsNullOrWhiteSpace(heading) && !OfficePackage.IsOn(OfficePackage.Child(chart, "autoTitleDeleted")))
            {
                Text(heading, width / 2, top + 18, "middle", 18);
                top += 32;
            }

            if (series.Count == 0)
            {
                return;
            }

            var pie = plots[0].Kind is "pie" or "doughnut";
            var legend = OfficePackage.Child(chart, "legend");

            if (legend is not null)
            {
                var entries = pie
                    ? Enumerable.Range(0, Math.Min(series[0].Values.Count, 40)).Select(x => (categories.ElementAtOrDefault(x) ?? (x + 1).ToString(CultureInfo.InvariantCulture), Shade(series[0], x, true, theme))).ToList()
                    : series.Select(x => (x.Name, x.Color)).ToList();
                (left, top, right, bottom) = Legend(entries, OfficePackage.Value(OfficePackage.Child(legend, "legendPos")) ?? "r", (left, top, right, bottom));
            }

            if (right - left < 20 || bottom - top < 20)
            {
                return;
            }

            if (pie)
            {
                Pie(plots[0], theme, left, top, right, bottom);
            }
            else
            {
                Axes(plots, categories, area, left, top, right, bottom);
            }
        }

        /// <summary>
        /// Reads the series.
        /// </summary>
        /// <param name="area">The plot area, or null.</param>
        /// <param name="theme">The design.</param>
        /// <returns>The series by kind.</returns>
        private static List<Plot> Plots(XElement area, OfficeTheme theme)
        {
            var axes = OfficePackage.Children(area, "valAx").ToList();
            var plots = new List<Plot>();
            var count = 0;

            foreach (var node in (area?.Elements() ?? []).Where(x => x.Name.LocalName.EndsWith("Chart", StringComparison.Ordinal)))
            {
                var kind = node.Name.LocalName switch
                {
                    "barChart" or "bar3DChart" => "bar",
                    "areaChart" or "area3DChart" => "area",
                    "pieChart" or "pie3DChart" or "ofPieChart" => "pie",
                    "doughnutChart" => "doughnut",
                    "scatterChart" or "bubbleChart" => "scatter",
                    _ => "line"
                };
                var items = new List<Series>();

                foreach (var item in OfficePackage.Children(node, "ser"))
                {
                    var properties = OfficePackage.Child(item, "spPr");
                    var stroke = OfficePackage.Child(properties, "ln");
                    var own = kind is "line" or "scatter"
                        ? theme.Color(OfficePackage.Child(stroke, "solidFill")) ?? theme.Color(OfficePackage.Child(item, "marker", "spPr", "solidFill"))
                        : theme.Color(OfficePackage.Child(properties, "solidFill")) ?? theme.Color(OfficePackage.Named(OfficePackage.Child(properties, "gradFill"), "gs").FirstOrDefault());
                    var color = own ?? theme.Accent(count);
                    var points = OfficePackage.Children(item, "dPt")
                        .Select(x => (Index: (int)(OfficePackage.Number(OfficePackage.Child(x, "idx"), "val") ?? -1), Color: theme.Color(OfficePackage.Child(x, "spPr", "solidFill"))))
                        .Where(x => x.Color is not null)
                        .GroupBy(x => x.Index)
                        .ToDictionary(x => x.Key, x => x.First().Color.Value.ToCss());
                    var labels = OfficePackage.Child(item, "dLbls") ?? OfficePackage.Child(node, "dLbls");
                    var percent = OfficePackage.IsOn(OfficePackage.Child(labels, "showPercent"));
                    var values = OfficePackage.Child(item, kind == "scatter" ? "yVal" : "val");
                    var sizes = node.Name.LocalName == "bubbleChart" ? Numbers(OfficePackage.Child(item, "bubbleSize")) : null;
                    var pulled = OfficePackage.Children(item, "dPt")
                        .Where(x => OfficePackage.Child(x, "explosion") is not null)
                        .GroupBy(x => (int)(OfficePackage.Number(OfficePackage.Child(x, "idx"), "val") ?? -1))
                        .ToDictionary(x => x.Key, x => OfficePackage.Number(OfficePackage.Child(x.First(), "explosion"), "val") ?? 0);
                    var all = OfficePackage.Number(OfficePackage.Child(item, "explosion"), "val") ?? 0;
                    var name = string.Concat(OfficePackage.Named(OfficePackage.Child(item, "tx"), "v").Select(x => x.Value));
                    items.Add(new Series(string.IsNullOrEmpty(name) ? (count + 1).ToString(CultureInfo.InvariantCulture) : name, color.ToCss(), Numbers(values),
                        kind == "scatter" ? Numbers(OfficePackage.Child(item, "xVal")) : null, points,
                        percent || OfficePackage.IsOn(OfficePackage.Child(labels, "showVal")), percent,
                        sizes is null && OfficePackage.Child(stroke, "noFill") is null, kind == "scatter" || OfficePackage.Value(OfficePackage.Child(item, "marker", "symbol")) is not (null or "none"),
                        OfficePackage.Attribute(OfficePackage.Child(labels, "numFmt"), "formatCode") ?? OfficePackage.Named(values, "formatCode").FirstOrDefault()?.Value,
                        sizes, index => Math.Clamp(pulled.GetValueOrDefault(index, all) / 100, 0, 1)));
                    count++;
                }

                if (items.Count > 0)
                {
                    var ids = OfficePackage.Children(node, "axId").Select(OfficePackage.Value).ToList();
                    var own = axes.Where(x => ids.Contains(OfficePackage.Value(OfficePackage.Child(x, "axId")))).ToList();
                    plots.Add(new Plot(kind, OfficePackage.Value(OfficePackage.Child(node, "barDir")) == "bar",
                        OfficePackage.Value(OfficePackage.Child(node, "grouping")) ?? "clustered",
                        (OfficePackage.Number(OfficePackage.Child(node, "gapWidth"), "val") ?? 150) / 100,
                        (OfficePackage.Number(OfficePackage.Child(node, "holeSize"), "val") ?? 50) / 100, own.LastOrDefault(), items));
                }
            }

            return plots;
        }

        /// <summary>
        /// Reads the stored numbers of a reference.
        /// </summary>
        /// <param name="node">The reference, or null.</param>
        /// <returns>The numbers; null for a gap.</returns>
        private static double?[] Numbers(XElement node)
        {
            var points = OfficePackage.Named(node, "pt").ToList();
            var count = (int)Math.Clamp(Math.Max(OfficePackage.Number(OfficePackage.Named(node, "ptCount").FirstOrDefault(), "val") ?? 0, points.Count), 0, MaxPoints);
            var values = new double?[count];

            foreach (var point in points)
            {
                if (OfficePackage.Number(point, "idx") is { } index && index >= 0 && index < count)
                {
                    values[(int)index] = OfficePackage.Number(OfficePackage.Child(point, "v")?.Value);
                }
            }

            return values;
        }

        /// <summary>
        /// Reads the names of the categories.
        /// </summary>
        /// <param name="area">The plot area, or null.</param>
        /// <returns>The names.</returns>
        private static List<string> Categories(XElement area)
        {
            var node = OfficePackage.Named(area, "cat").FirstOrDefault();
            var format = OfficePackage.Named(node, "formatCode").FirstOrDefault()?.Value;

            // of several levels the innermost stands at the axis
            var source = OfficePackage.Named(node, "lvl").FirstOrDefault() ?? node;
            var names = new List<string>();

            foreach (var point in OfficePackage.Named(source, "pt"))
            {
                var index = (int)Math.Clamp(OfficePackage.Number(point, "idx") ?? names.Count, 0, MaxPoints);
                var text = OfficePackage.Child(point, "v")?.Value;

                while (names.Count <= index)
                {
                    names.Add(string.Empty);
                }

                names[index] = WebXlsx.XlsxNumberFormat.IsDateFormat(format) && OfficePackage.Number(text) is >= 0 and < 2958466 and var serial
                    ? WebSpreadsheet.SpreadsheetDate.FromSerial(serial).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : text ?? string.Empty;
            }

            return names;
        }

        /// <summary>
        /// Draws the legend.
        /// </summary>
        /// <param name="entries">The names and colours.</param>
        /// <param name="position">The side: r, l, t, b or tr.</param>
        /// <param name="box">The free area.</param>
        /// <returns>The area that stays free.</returns>
        private (double Left, double Top, double Right, double Bottom) Legend(List<(string Name, string Color)> entries, string position, (double Left, double Top, double Right, double Bottom) box)
        {
            var (left, top, right, bottom) = box;
            static double Wide(string text) => Math.Min(text.Length, 30) * Label * 0.55 + 26;

            void Entry((string Name, string Color) entry, double x, double y)
            {
                _host.Add(OfficeMarkup.Draw("rect", ("x", N(x)), ("y", N(y - 9)), ("width", "10"), ("height", "10"), ("fill", entry.Color)));
                Text(Short(entry.Name), x + 15, y, "start", Label);
            }

            if (position is "t" or "b")
            {
                var rows = new List<List<(string Name, string Color)>> { new() };

                foreach (var entry in entries)
                {
                    if (rows[^1].Count > 0 && rows[^1].Sum(x => Wide(x.Name)) + Wide(entry.Name) > right - left)
                    {
                        rows.Add([]);
                    }

                    rows[^1].Add(entry);
                }

                var height = rows.Count * 18 + 6;
                var y = position == "t" ? top + 12 : bottom - height + 18;

                foreach (var row in rows)
                {
                    var x = (left + right - row.Sum(e => Wide(e.Name))) / 2;

                    foreach (var entry in row)
                    {
                        Entry(entry, x, y);
                        x += Wide(entry.Name);
                    }

                    y += 18;
                }

                return position == "t" ? (left, top + height, right, bottom) : (left, top, right, bottom - height);
            }

            var width = Math.Min(entries.Max(x => Wide(x.Name)), (right - left) * 0.4);
            var start = (top + bottom) / 2 - entries.Count * 9 + 12;

            foreach (var (entry, index) in entries.Select((x, i) => (x, i)))
            {
                Entry(entry, position == "l" ? left : right - width + 6, start + index * 18);
            }

            return position == "l" ? (left + width, top, right, bottom) : (left, top, right - width, bottom);
        }

        /// <summary>
        /// Draws a pie or ring.
        /// </summary>
        /// <param name="plot">The series.</param>
        /// <param name="theme">The design.</param>
        /// <param name="left">The left edge.</param>
        /// <param name="top">The upper edge.</param>
        /// <param name="right">The right edge.</param>
        /// <param name="bottom">The lower edge.</param>
        private void Pie(Plot plot, OfficeTheme theme, double left, double top, double right, double bottom)
        {
            var (cx, cy, outer) = ((left + right) / 2, (top + bottom) / 2, Math.Min(right - left, bottom - top) / 2);
            var rings = plot.Kind == "pie" ? plot.Items.Take(1).ToList() : plot.Items;
            var hole = plot.Kind == "pie" ? 0 : outer * plot.Hole;
            // pulled slices need room, so the whole pie shrinks
            var reach = 1 + rings.Max(x => Enumerable.Range(0, x.Values.Count).Select(x.Explosion).DefaultIfEmpty(0).Max());
            (outer, hole) = (outer / reach, hole / reach);
            var thick = (outer - hole) / rings.Count;

            foreach (var (series, ring) in rings.Select((x, i) => (x, i)))
            {
                var (inside, outside) = (hole + ring * thick, hole + (ring + 1) * thick);
                var total = series.Values.Sum(x => Math.Abs(x ?? 0));
                var angle = -Math.PI / 2;

                if (total <= 0)
                {
                    continue;
                }

                for (var index = 0; index < series.Values.Count; index++)
                {
                    var value = Math.Abs(series.Values[index] ?? 0);
                    var sweep = value / total * 2 * Math.PI;

                    if (sweep <= 0)
                    {
                        continue;
                    }

                    // a full circle has no start and end an arc could be drawn between
                    var end = angle + Math.Min(sweep, 2 * Math.PI - 0.0001);
                    var large = sweep > Math.PI ? 1 : 0;
                    var pull = series.Explosion(index) * outer;
                    var (ox, oy) = (cx + pull * Math.Cos(angle + sweep / 2), cy + pull * Math.Sin(angle + sweep / 2));
                    string At(double radius, double at) => $"{N(ox + radius * Math.Cos(at))} {N(oy + radius * Math.Sin(at))}";
                    var data = $"M{At(outside, angle)}A{N(outside)} {N(outside)} 0 {large} 1 {At(outside, end)}"
                        + (inside > 0 ? $"L{At(inside, end)}A{N(inside)} {N(inside)} 0 {large} 0 {At(inside, angle)}Z" : $"L{N(ox)} {N(oy)}Z");
                    _host.Add(OfficeMarkup.Draw("path", ("d", data), ("fill", Shade(series, index, true, theme)), ("stroke", "#ffffff"), ("stroke-width", "1")));

                    if (series.Labels && sweep > 0.12)
                    {
                        var middle = angle + sweep / 2;
                        var radius = inside > 0 ? (inside + outside) / 2 : outside * 0.65;
                        Text(series.Percent ? (value / total).ToString("P0", CultureInfo.InvariantCulture) : Number(value, series.Format), ox + radius * Math.Cos(middle), oy + radius * Math.Sin(middle) + 4, "middle", Label);
                    }

                    angle += sweep;
                }
            }
        }

        /// <summary>
        /// Draws the axes and everything between them.
        /// </summary>
        /// <param name="plots">The series by kind.</param>
        /// <param name="categories">The names of the categories.</param>
        /// <param name="area">The plot area.</param>
        /// <param name="left">The left edge.</param>
        /// <param name="top">The upper edge.</param>
        /// <param name="right">The right edge.</param>
        /// <param name="bottom">The lower edge.</param>
        private void Axes(List<Plot> plots, List<string> categories, XElement area, double left, double top, double right, double bottom)
        {
            var horizontal = plots.All(x => x.Horizontal);
            var scatter = plots.All(x => x.Kind == "scatter");
            var axes = plots.Select(x => x.Axis).Distinct().Take(2).ToList();
            var ranges = axes.Select(x => Scale(plots.Where(y => y.Axis == x).ToList(), x)).ToList();
            var count = Math.Max(categories.Count, plots.SelectMany(x => x.Items).Max(x => x.Values.Count));
            var across = scatter
                ? Fit(plots.SelectMany(x => x.Items).SelectMany(x => x.Positions).Where(x => x is not null).Select(x => x.Value).DefaultIfEmpty(0).ToList(), OfficePackage.Children(area, "valAx").FirstOrDefault(), false)
                : default;
            var formats = axes.Select(x => plots.First(y => y.Axis == x).Grouping == "percentStacked" ? "0%" : OfficePackage.Attribute(OfficePackage.Child(x, "numFmt"), "formatCode") is { } code and not "General" ? code : plots.First(y => y.Axis == x).Items[0].Format).ToList();
            static bool Shown(XElement axis) => !OfficePackage.IsOn(OfficePackage.Child(axis, "delete"));
            var bottomAxis = scatter ? OfficePackage.Children(area, "valAx").FirstOrDefault() : OfficePackage.Children(area, "catAx").Concat(OfficePackage.Children(area, "dateAx")).FirstOrDefault();

            // room for the labels
            double Wide(int index) => !Shown(axes[index]) ? 6 : Marks(ranges[index]).Max(x => Number(x, formats[index]).Length) * Label * 0.55 + 10;
            var names = Shown(bottomAxis);

            if (horizontal)
            {
                left += names ? Math.Min((right - left) * 0.35, categories.Select(x => Short(x).Length).DefaultIfEmpty(1).Max() * Label * 0.55 + 10) : 6;
                bottom -= Shown(axes[0]) ? 20 : 4;
                right -= 14;
            }
            else
            {
                left += Wide(0);
                right -= axes.Count > 1 ? Wide(1) : 8;
                bottom -= names ? 20 : 4;
            }

            foreach (var caption in new[] { axes[0], bottomAxis }.Where(x => x is not null).Distinct())
            {
                var text = string.Concat(OfficePackage.Named(OfficePackage.Child(caption, "title"), "t").Select(x => x.Value));

                if (text.Length == 0)
                {
                    continue;
                }

                if (caption == axes[0] != horizontal)
                {
                    Text(text, left - (horizontal ? 0 : Wide(0)) + 6, (top + bottom) / 2, "middle", Label, -90);
                    left += 16;
                }
                else
                {
                    Text(text, (left + right) / 2, bottom + 32, "middle", Label);
                }
            }

            var (w, h) = (right - left, bottom - top);

            if (w < 10 || h < 10)
            {
                return;
            }

            for (var index = 0; index < axes.Count; index++)
            {
                foreach (var mark in Marks(ranges[index]))
                {
                    var share = ranges[index].Share(mark);
                    var (x, y) = horizontal ? (left + share * w, bottom) : (index == 0 ? left : right, bottom - share * h);

                    if (index == 0)
                    {
                        _host.Add(horizontal ? Line(x, top, x, bottom, _grid, 1) : Line(left, y, right, y, _grid, 1));
                    }

                    if (Shown(axes[index]))
                    {
                        Text(Number(mark, formats[index]), horizontal ? x : index == 0 ? x - 6 : x + 6, horizontal ? y + 15 : y + 4, horizontal ? "middle" : index == 0 ? "end" : "start", Label);
                    }
                }
            }

            if (scatter)
            {
                foreach (var mark in Marks(across))
                {
                    Text(Number(mark, null), left + across.Share(mark) * w, bottom + 15, "middle", Label);
                }
            }
            else if (names && count > 0)
            {
                var room = (horizontal ? h : w) / count;
                var longest = categories.Select(x => Short(x).Length).DefaultIfEmpty(1).Max();
                var every = Math.Max(1, (int)Math.Ceiling((horizontal ? 16 : longest * Label * 0.55 + 6) / room));

                for (var index = 0; index < categories.Count; index += every)
                {
                    var middle = (index + 0.5) * room;
                    Text(Short(categories[index]), horizontal ? left - 6 : left + middle, horizontal ? bottom - middle + 4 : bottom + 15, horizontal ? "end" : "middle", Label);
                }
            }

            foreach (var plot in plots.OrderBy(x => x.Kind switch { "area" => 0, "bar" => 1, _ => 2 }))
            {
                var range = ranges[Math.Max(0, axes.IndexOf(plot.Axis))];

                if (plot.Kind == "bar")
                {
                    Bars(plot, range, count, left, top, w, h);
                }
                else
                {
                    Lines(plot, range, across, count, left, top, w, h);
                }
            }

            var zero = ranges[0].Share(0);
            _host.Add(horizontal ? Line(left + zero * w, top, left + zero * w, bottom, _text, 1) : Line(left, bottom - zero * h, right, bottom - zero * h, _text, 1));
        }

        /// <summary>
        /// Draws columns or bars.
        /// </summary>
        /// <param name="plot">The series.</param>
        /// <param name="range">The value axis.</param>
        /// <param name="count">The number of categories.</param>
        /// <param name="left">The left edge.</param>
        /// <param name="top">The upper edge.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        private void Bars(Plot plot, Range range, int count, double left, double top, double w, double h)
        {
            var stacked = plot.Grouping is "stacked" or "percentStacked";
            var room = (plot.Horizontal ? h : w) / Math.Max(1, count);
            var lanes = stacked ? 1 : plot.Items.Count;
            var thick = room / (lanes + plot.Gap);

            for (var index = 0; index < count; index++)
            {
                double above = 0, below = 0;

                foreach (var (series, lane) in plot.Items.Select((x, i) => (x, i)))
                {
                    if (series.Values.ElementAtOrDefault(index) is not { } value)
                    {
                        continue;
                    }

                    var shown = plot.Grouping == "percentStacked" ? value / Total(plot, index) : value;
                    var from = !stacked ? 0 : shown >= 0 ? above : below;

                    if (stacked)
                    {
                        (above, below) = shown >= 0 ? (above + shown, below) : (above, below + shown);
                    }

                    var (low, high) = (range.Share(Math.Min(from, from + shown)), range.Share(Math.Max(from, from + shown)));
                    var at = index * room + thick * plot.Gap / 2 + (stacked ? 0 : lane * thick);
                    var (x, y, bw, bh) = plot.Horizontal
                        ? (left + low * w, top + h - at - thick, (high - low) * w, thick)
                        : (left + at, top + h - high * h, thick, (high - low) * h);
                    _host.Add(OfficeMarkup.Draw("rect", ("x", N(x)), ("y", N(y)), ("width", N(bw)), ("height", N(bh)), ("fill", Shade(series, index, false, null))));

                    if (series.Labels)
                    {
                        var (lx, ly, anchor) = plot.Horizontal ? stacked ? (x + bw / 2, y + bh / 2 + 4, "middle") : (x + bw + 4, y + bh / 2 + 4, "start")
                            : stacked ? (x + bw / 2, y + bh / 2 + 4, "middle") : (x + bw / 2, y - 4, "middle");
                        Text(Number(value, series.Format), lx, ly, anchor, Label);
                    }
                }
            }
        }

        /// <summary>
        /// Draws lines, areas or points.
        /// </summary>
        /// <param name="plot">The series.</param>
        /// <param name="range">The value axis.</param>
        /// <param name="across">The horizontal axis of a point chart.</param>
        /// <param name="count">The number of categories.</param>
        /// <param name="left">The left edge.</param>
        /// <param name="top">The upper edge.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        private void Lines(Plot plot, Range range, Range across, int count, double left, double top, double w, double h)
        {
            var stacked = plot.Grouping is "stacked" or "percentStacked";
            var sums = new double[Math.Max(count, 1)];

            foreach (var series in plot.Items)
            {
                var parts = new List<List<(double X, double Y, double Base, double Value)>> { new() };

                for (var index = 0; index < series.Values.Count; index++)
                {
                    if (series.Values[index] is not { } value || series.Positions is not null && series.Positions.ElementAtOrDefault(index) is null && series.Positions.Count > 0)
                    {
                        parts.Add([]);
                        continue;
                    }

                    var shown = plot.Grouping == "percentStacked" ? value / Total(plot, index) : value;
                    var ground = stacked && index < sums.Length ? sums[index] : 0;

                    if (stacked && index < sums.Length)
                    {
                        sums[index] = shown += ground;
                    }

                    var x = plot.Kind == "scatter"
                        ? left + across.Share(series.Positions.ElementAtOrDefault(index) ?? index + 1) * w
                        : left + (index + 0.5) * w / Math.Max(1, count);
                    parts[^1].Add((x, top + h - range.Share(shown) * h, top + h - range.Share(ground) * h, value));
                }

                foreach (var part in parts.Where(x => x.Count > 0))
                {
                    var data = "M" + string.Join('L', part.Select(x => $"{N(x.X)} {N(x.Y)}"));

                    if (plot.Kind == "area")
                    {
                        data += "L" + string.Join('L', Enumerable.Reverse(part).Select(x => $"{N(x.X)} {N(x.Base)}")) + "Z";
                        _host.Add(OfficeMarkup.Draw("path", ("d", data), ("fill", series.Color)));
                        continue;
                    }

                    if (series.Line)
                    {
                        _host.Add(OfficeMarkup.Draw("path", ("d", data), ("fill", "none"), ("stroke", series.Color), ("stroke-width", "2.5"), ("stroke-linejoin", "round")));
                    }

                    if (series.Sizes is not null)
                    {
                        // the area of a bubble, not its width, stands for the size
                        var largest = Math.Max(1e-9, plot.Items.SelectMany(x => x.Sizes ?? []).Max(x => x ?? 0));
                        var places = Enumerable.Range(0, series.Values.Count).Where(x => series.Values[x] is not null).ToList();
                        _host.Add(part.Zip(places).Select(x => OfficeMarkup.Draw("circle", ("cx", N(x.First.X)), ("cy", N(x.First.Y)),
                            ("r", N(Math.Sqrt(Math.Max(0, series.Sizes.ElementAtOrDefault(x.Second) ?? 0) / largest) * Math.Min(w, h) / 8)), ("fill", series.Color), ("fill-opacity", "0.75"))));
                    }
                    else if (series.Marker || part.Count == 1)
                    {
                        _host.Add(part.Select(x => OfficeMarkup.Draw("circle", ("cx", N(x.X)), ("cy", N(x.Y)), ("r", "3.5"), ("fill", series.Color))));
                    }

                    if (series.Labels)
                    {
                        part.ForEach(x => Text(Number(x.Value, series.Format), x.X, x.Y - 8, "middle", Label));
                    }
                }
            }
        }

        /// <summary>
        /// Returns the sum a share of a category refers to.
        /// </summary>
        /// <param name="plot">The series.</param>
        /// <param name="index">The category.</param>
        /// <returns>The sum, never 0.</returns>
        private static double Total(Plot plot, int index)
        {
            var total = plot.Items.Sum(x => Math.Abs(x.Values.ElementAtOrDefault(index) ?? 0));

            return total == 0 ? 1 : total;
        }

        /// <summary>
        /// Finds the scale of the series that share an axis.
        /// </summary>
        /// <param name="plots">The series.</param>
        /// <param name="axis">The axis, or null.</param>
        /// <returns>The scale.</returns>
        private static Range Scale(List<Plot> plots, XElement axis)
        {
            var values = new List<double>();

            foreach (var plot in plots)
            {
                if (plot.Grouping == "percentStacked")
                {
                    values.AddRange([0, 1]);
                }
                else if (plot.Grouping == "stacked")
                {
                    for (var index = 0; index < plot.Items.Max(x => x.Values.Count); index++)
                    {
                        var column = plot.Items.Select(x => x.Values.ElementAtOrDefault(index) ?? 0).ToList();
                        values.AddRange([column.Where(x => x > 0).Sum(), column.Where(x => x < 0).Sum()]);
                    }
                }
                else
                {
                    values.AddRange(plot.Items.SelectMany(x => x.Values).Where(x => x is not null).Select(x => x.Value));
                }
            }

            return Fit(values, axis, plots.All(x => x.Grouping == "percentStacked"));
        }

        /// <summary>
        /// Finds round ends and steps for a list of values.
        /// </summary>
        /// <param name="values">The values.</param>
        /// <param name="axis">The axis, which may fix the ends, or null.</param>
        /// <param name="percent">Whether the axis ends at the whole.</param>
        /// <returns>The scale.</returns>
        private static Range Fit(List<double> values, XElement axis, bool percent)
        {
            var scaling = OfficePackage.Child(axis, "scaling");
            var (low, high) = (values.DefaultIfEmpty(0).Min(), values.DefaultIfEmpty(1).Max());

            // an axis starts at zero unless the values lie far from it and close together; then it
            // keeps half their distance from them, so the smallest bar is still seen
            var spread = high - low;
            var far = spread > 0 && spread <= Math.Max(Math.Abs(low), Math.Abs(high)) / 6;
            (low, high) = (low > 0 ? far ? low - spread / 2 : 0 : low, high < 0 ? far ? high + spread / 2 : 0 : high);

            var min = OfficePackage.Number(OfficePackage.Child(scaling, "min"), "val") ?? low;
            var max = OfficePackage.Number(OfficePackage.Child(scaling, "max"), "val") ?? high;

            if (max <= min)
            {
                max = min + 1;
            }

            var rough = (max - min) / 6;
            var power = Math.Pow(10, Math.Floor(Math.Log10(rough)));
            var step = new[] { 1, 2, 5, 10 }.Select(x => x * power).First(x => x >= rough * 0.999);

            if (OfficePackage.Number(OfficePackage.Child(axis, "majorUnit"), "val") is > 0 and var unit && (max - min) / unit <= 50)
            {
                step = unit;
            }

            if (OfficePackage.Child(scaling, "min") is null)
            {
                min = Math.Floor(min / step + 1e-9) * step;
            }

            if (OfficePackage.Child(scaling, "max") is null)
            {
                var end = Math.Ceiling(max / step - 1e-9) * step;
                max = !percent && end - high < step * 0.1 && high > 0 ? end + step : end;
            }

            return new Range(min, max, step);
        }

        /// <summary>
        /// Returns the marks of an axis.
        /// </summary>
        /// <param name="range">The scale.</param>
        /// <returns>The values.</returns>
        private static List<double> Marks(Range range)
        {
            return [.. Enumerable.Range(0, (int)Math.Clamp(Math.Floor((range.Max - range.Min) / range.Step + 1e-6), 0, 60) + 1).Select(x => range.Min + x * range.Step)];
        }

        /// <summary>
        /// Returns the colour of a point.
        /// </summary>
        /// <param name="series">The series.</param>
        /// <param name="index">The point.</param>
        /// <param name="varied">Whether each point has a colour of its own.</param>
        /// <param name="theme">The design, needed for varied colours.</param>
        /// <returns>The colour.</returns>
        private static string Shade(Series series, int index, bool varied, OfficeTheme theme)
        {
            return series.Points.GetValueOrDefault(index) ?? (varied ? theme.Accent(index).ToCss() : series.Color);
        }

        /// <summary>
        /// Shortens a name to what fits beside an axis.
        /// </summary>
        /// <param name="text">The name.</param>
        /// <returns>The name.</returns>
        private static string Short(string text) => text.Length > 30 ? text[..29] + "…" : text;

        /// <summary>
        /// Writes a value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <param name="format">The number format, or null.</param>
        /// <returns>The text.</returns>
        private static string Number(double value, string format)
        {
            var code = (format ?? string.Empty).Split(';')[0];
            var percent = code.Contains('%');
            var dot = code.IndexOf('.');
            var decimals = dot < 0 ? 0 : code[(dot + 1)..].TakeWhile(x => x is '0' or '#').Count();
            var shown = percent ? value * 100 : value;
            var text = dot < 0 && !percent && !code.Contains('0')
                ? Math.Round(shown, 6).ToString("0.######", CultureInfo.InvariantCulture)
                : shown.ToString((code.Contains(',') ? "N" : "F") + Math.Min(decimals, 6).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

            return percent ? text + "%" : code.Contains('€') ? text + " €" : code.Contains('$') && !code.Contains("[$", StringComparison.Ordinal) ? "$" + text : text;
        }

        /// <summary>
        /// Creates a line.
        /// </summary>
        /// <param name="x1">The start.</param>
        /// <param name="y1">The start.</param>
        /// <param name="x2">The end.</param>
        /// <param name="y2">The end.</param>
        /// <param name="color">The colour.</param>
        /// <param name="width">The width.</param>
        /// <returns>The element.</returns>
        private static XElement Line(double x1, double y1, double x2, double y2, string color, double width)
        {
            return OfficeMarkup.Draw("line", ("x1", N(x1)), ("y1", N(y1)), ("x2", N(x2)), ("y2", N(y2)), ("stroke", color), ("stroke-width", N(width)));
        }

        /// <summary>
        /// Draws a text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="x">The position.</param>
        /// <param name="y">The baseline.</param>
        /// <param name="anchor">The alignment: start, middle or end.</param>
        /// <param name="size">The size in pixels.</param>
        /// <param name="angle">The rotation in degrees.</param>
        private void Text(string text, double x, double y, string anchor, double size, double angle = 0)
        {
            var element = OfficeMarkup.Draw("text", ("x", N(x)), ("y", N(y)), ("text-anchor", anchor), ("font-size", N(size)), ("fill", _text), ("transform", angle == 0 ? null : $"rotate({N(angle)} {N(x)} {N(y)})"));
            element.Add(text);
            _host.Add(element);
        }
    }
}
