using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// The outlines of the shapes of a drawing: the free forms a file describes and the
    /// predefined ones it only names.
    /// </summary>
    internal static partial class DrawingGeometry
    {
        /// <summary>
        /// An outline in the pixels of its shape.
        /// </summary>
        /// <param name="Data">The path data.</param>
        /// <param name="Filled">Whether the area is filled.</param>
        /// <param name="Stroked">Whether the line is drawn.</param>
        public readonly record struct Outline(string Data, bool Filled = true, bool Stroked = true);

        /// <summary>
        /// Returns the outlines of a shape.
        /// </summary>
        /// <param name="properties">The shape properties, or null.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <returns>The outlines; a rectangle where the form is not known.</returns>
        public static IReadOnlyList<Outline> Outlines(XElement properties, double width, double height)
        {
            if (OfficePackage.Child(properties, "custGeom") is { } custom)
            {
                return Custom(custom, width, height);
            }

            var preset = OfficePackage.Child(properties, "prstGeom");

            return Preset(OfficePackage.Attribute(preset, "prst") ?? "rect", Adjustments(preset), width, height);
        }

        /// <summary>
        /// Determines whether a shape is a plain rectangle.
        /// </summary>
        /// <param name="properties">The shape properties, or null.</param>
        /// <returns><see langword="true"/> for a rectangle.</returns>
        public static bool IsRectangle(XElement properties)
        {
            return OfficePackage.Child(properties, "custGeom") is null
                && OfficePackage.Attribute(OfficePackage.Child(properties, "prstGeom"), "prst") is null or "rect";
        }

        /// <summary>
        /// Reads the adjustments of a predefined form.
        /// </summary>
        /// <param name="preset">The form, or null.</param>
        /// <returns>The values by name.</returns>
        private static Dictionary<string, double> Adjustments(XElement preset)
        {
            var values = new Dictionary<string, double>();

            foreach (var guide in OfficePackage.Children(OfficePackage.Child(preset, "avLst"), "gd"))
            {
                var formula = (OfficePackage.Attribute(guide, "fmla") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);

                if (formula.Length == 2 && OfficePackage.Number(formula[1]) is { } value)
                {
                    values[OfficePackage.Attribute(guide, "name") ?? string.Empty] = value;
                }
            }

            return values;
        }

        /// <summary>
        /// Builds a predefined form.
        /// </summary>
        /// <param name="name">The name of the form.</param>
        /// <param name="values">Its adjustments.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <returns>The outlines.</returns>
        private static IReadOnlyList<Outline> Preset(string name, Dictionary<string, double> values, double w, double h)
        {
            var s = Math.Min(w, h);

            // an adjustment is a share of 100000; the first one is called adj or adj1
            double A(int index, double fallback, double limit = 1)
            {
                var value = values.TryGetValue("adj" + index.ToString(CultureInfo.InvariantCulture), out var numbered) ? numbered
                    : index == 1 && values.TryGetValue("adj", out var single) ? single
                    : fallback;

                return Math.Clamp(value / 100000, 0, limit);
            }

            // callouts point out of their box, so theirs may be negative
            double Free(int index, double fallback) => values.GetValueOrDefault("adj" + index.ToString(CultureInfo.InvariantCulture), fallback) / 100000;

            static IReadOnlyList<Outline> One(string data) => [new Outline(data)];
            static IReadOnlyList<Outline> Open(string data) => [new Outline(data, false)];

            switch (name)
            {
                case "roundRect":
                case "flowChartAlternateProcess":
                    return One(Rounded(0, 0, w, h, A(1, 16667, 0.5) * s));
                case "round1Rect":
                    return One(Corners(w, h, 0, A(1, 16667, 0.5) * s, 0, 0, true));
                case "round2SameRect":
                    return One(Corners(w, h, A(1, 16667, 0.5) * s, A(1, 16667, 0.5) * s, A(2, 0, 0.5) * s, A(2, 0, 0.5) * s, true));
                case "round2DiagRect":
                    return One(Corners(w, h, A(1, 16667, 0.5) * s, A(2, 0, 0.5) * s, A(1, 16667, 0.5) * s, A(2, 0, 0.5) * s, true));
                case "snip1Rect":
                    return One(Corners(w, h, 0, A(1, 16667, 0.5) * s, 0, 0, false));
                case "snip2SameRect":
                    return One(Corners(w, h, A(1, 16667, 0.5) * s, A(1, 16667, 0.5) * s, A(2, 0, 0.5) * s, A(2, 0, 0.5) * s, false));
                case "snip2DiagRect":
                    return One(Corners(w, h, A(1, 0, 0.5) * s, A(2, 16667, 0.5) * s, A(1, 0, 0.5) * s, A(2, 16667, 0.5) * s, false));
                case "plaque":
                    return One(Corners(w, h, A(1, 16667, 0.5) * s, A(1, 16667, 0.5) * s, A(1, 16667, 0.5) * s, A(1, 16667, 0.5) * s, true, true));
                case "flowChartTerminator":
                    return One(Rounded(0, 0, w, h, s / 2));
                case "ellipse":
                case "flowChartConnector":
                    return One(Ellipse(0, 0, w, h));
                case "triangle":
                case "flowChartExtract":
                    return One(Polygon(w * A(1, 50000), 0, w, h, 0, h));
                case "flowChartMerge":
                    return One(Polygon(0, 0, w, 0, w / 2, h));
                case "rtTriangle":
                    return One(Polygon(0, 0, w, h, 0, h));
                case "diamond":
                case "flowChartDecision":
                    return One(Polygon(w / 2, 0, w, h / 2, w / 2, h, 0, h / 2));
                case "parallelogram":
                    {
                        var d = Math.Min(w, A(1, 25000, 100) * s);

                        return One(Polygon(d, 0, w, 0, w - d, h, 0, h));
                    }

                case "flowChartInputOutput":
                    return One(Polygon(w / 5, 0, w, 0, w * 4 / 5, h, 0, h));
                case "trapezoid":
                    {
                        var d = Math.Min(w / 2, A(1, 25000, 100) * s);

                        return One(Polygon(d, 0, w - d, 0, w, h, 0, h));
                    }

                case "flowChartManualOperation":
                    return One(Polygon(0, 0, w, 0, w * 4 / 5, h, w / 5, h));
                case "pentagon":
                    return One(Regular(5, w, h));
                case "hexagon":
                    {
                        var d = Math.Min(w / 2, A(1, 25000, 100) * s);

                        return One(Polygon(d, 0, w - d, 0, w, h / 2, w - d, h, d, h, 0, h / 2));
                    }

                case "flowChartPreparation":
                    return One(Polygon(w / 5, 0, w * 4 / 5, 0, w, h / 2, w * 4 / 5, h, w / 5, h, 0, h / 2));
                case "heptagon":
                    return One(Regular(7, w, h));
                case "octagon":
                    {
                        var d = A(1, 29289, 0.5) * s;

                        return One(Polygon(d, 0, w - d, 0, w, d, w, h - d, w - d, h, d, h, 0, h - d, 0, d));
                    }

                case "decagon":
                    return One(Regular(10, w, h));
                case "dodecagon":
                    return One(Regular(12, w, h));
                case "homePlate":
                    {
                        var d = Math.Min(w, A(1, 50000, 100) * s);

                        return One(Polygon(0, 0, w - d, 0, w, h / 2, w - d, h, 0, h));
                    }

                case "chevron":
                    {
                        var d = Math.Min(w, A(1, 50000, 100) * s);

                        return One(Polygon(0, 0, w - d, 0, w, h / 2, w - d, h, 0, h, d, h / 2));
                    }

                case "rightArrow":
                case "notchedRightArrow":
                    {
                        var (t, d) = (h * (1 - A(1, 50000)) / 2, Math.Min(w, A(2, 50000, 100) * s));
                        var n = name[0] == 'n' ? d * A(1, 50000) / 2 : 0;

                        return One(Polygon(0, t, w - d, t, w - d, 0, w, h / 2, w - d, h, w - d, h - t, 0, h - t, n, h / 2));
                    }

                case "leftArrow":
                    {
                        var (t, d) = (h * (1 - A(1, 50000)) / 2, Math.Min(w, A(2, 50000, 100) * s));

                        return One(Polygon(w, t, d, t, d, 0, 0, h / 2, d, h, d, h - t, w, h - t));
                    }

                case "leftRightArrow":
                    {
                        var (t, d) = (h * (1 - A(1, 50000)) / 2, Math.Min(w / 2, A(2, 50000, 100) * s));

                        return One(Polygon(0, h / 2, d, 0, d, t, w - d, t, w - d, 0, w, h / 2, w - d, h, w - d, h - t, d, h - t, d, h));
                    }

                case "upArrow":
                    {
                        var (t, d) = (w * (1 - A(1, 50000)) / 2, Math.Min(h, A(2, 50000, 100) * s));

                        return One(Polygon(t, h, t, d, 0, d, w / 2, 0, w, d, w - t, d, w - t, h));
                    }

                case "downArrow":
                    {
                        var (t, d) = (w * (1 - A(1, 50000)) / 2, Math.Min(h, A(2, 50000, 100) * s));

                        return One(Polygon(t, 0, t, h - d, 0, h - d, w / 2, h, w, h - d, w - t, h - d, w - t, 0));
                    }

                case "upDownArrow":
                    {
                        var (t, d) = (w * (1 - A(1, 50000)) / 2, Math.Min(h / 2, A(2, 50000, 100) * s));

                        return One(Polygon(w / 2, 0, w, d, w - t, d, w - t, h - d, w, h - d, w / 2, h, 0, h - d, t, h - d, t, d, 0, d));
                    }

                case "star4":
                    return One(Star(4, w, h, A(1, 12500, 0.5) * 2));
                case "star5":
                    return One(Star(5, w, h, A(1, 19098, 0.5) * 2));
                case "star6":
                    return One(Star(6, w, h, A(1, 28868, 0.5) * 2));
                case "star7":
                    return One(Star(7, w, h, A(1, 34601, 0.5) * 2));
                case "star8":
                case "star10":
                case "star12":
                case "star16":
                case "star24":
                case "star32":
                    return One(Star(int.Parse(name[4..], CultureInfo.InvariantCulture), w, h, A(1, name == "star10" ? 42533 : 37500, 0.5) * 2));
                case "irregularSeal1":
                case "irregularSeal2":
                    return One(Star(12, w, h, 0.65));
                case "plus":
                case "mathPlus":
                    {
                        var math = name[0] == 'm';
                        var x = math ? w * (1 - A(1, 23520)) / 2 : A(1, 25000, 0.5) * s;
                        var y = math ? h * (1 - A(1, 23520)) / 2 : x;
                        var (l, t) = math ? (w * 0.13, h * 0.13) : (0, 0);

                        return One(Polygon(x, t, w - x, t, w - x, y, w - l, y, w - l, h - y, w - x, h - y, w - x, h - t, x, h - t, x, h - y, l, h - y, l, y, x, y));
                    }

                case "mathMinus":
                    return One(Rectangle(w * 0.13, h * (1 - A(1, 23520)) / 2, w * 0.74, h * A(1, 23520)));
                case "mathEqual":
                    return One(Rectangle(w * 0.13, h * 0.21, w * 0.74, h * 0.23) + Rectangle(w * 0.13, h * 0.56, w * 0.74, h * 0.23));
                case "frame":
                    {
                        var d = A(1, 12500, 0.5) * s;

                        return One(Rectangle(0, 0, w, h) + Polygon(d, d, d, h - d, w - d, h - d, w - d, d));
                    }

                case "halfFrame":
                    {
                        var (x, y) = (A(2, 33333) * s, A(1, 33333) * s);

                        return One(Polygon(0, 0, w, 0, w - (w > 0 ? y * w / h : 0), y, x, y, x, h - (h > 0 ? x * h / w : 0), 0, h));
                    }

                case "corner":
                    {
                        var (y, x) = (A(1, 50000) * s, A(2, 50000) * s);

                        return One(Polygon(0, 0, x, 0, x, h - y, w, h - y, w, h, 0, h));
                    }

                case "donut":
                    {
                        var d = A(1, 25000, 0.5) * s;

                        return One(Ellipse(0, 0, w, h) + Ellipse(d, d, w - 2 * d, h - 2 * d, true));
                    }

                case "pie":
                case "arc":
                case "chord":
                    {
                        var (from, to) = name == "arc" ? (270.0, 0.0) : name == "pie" ? (0, 270) : (45, 270);
                        from = values.GetValueOrDefault("adj1", from * 60000) / 60000;
                        to = values.GetValueOrDefault("adj2", to * 60000) / 60000;
                        var data = Arc(w / 2, h / 2, w / 2, h / 2, from, Sweep(from, to));

                        return name switch
                        {
                            "arc" => [new Outline(data + $"L{N(w / 2)} {N(h / 2)}Z", true, false), new Outline(data, false)],
                            "pie" => One(data + $"L{N(w / 2)} {N(h / 2)}Z"),
                            _ => One(data + "Z")
                        };
                    }

                case "blockArc":
                    {
                        var from = values.GetValueOrDefault("adj1", 10800000) / 60000;
                        var sweep = Sweep(from, values.GetValueOrDefault("adj2", 0) / 60000);
                        var d = A(3, 25000, 0.5) * s;
                        var inner = Arc(w / 2, h / 2, w / 2 - d, h / 2 - d, from + sweep, -sweep);

                        return One(Arc(w / 2, h / 2, w / 2, h / 2, from, sweep) + "L" + inner[1..] + "Z");
                    }

                case "teardrop":
                    return One($"M0 {N(h / 2)}A{N(w / 2)} {N(h / 2)} 0 0 1 {N(w / 2)} 0L{N(w)} 0L{N(w)} {N(h / 2)}A{N(w / 2)} {N(h / 2)} 0 0 1 {N(w / 2)} {N(h)}A{N(w / 2)} {N(h / 2)} 0 0 1 0 {N(h / 2)}Z");
                case "heart":
                    return One(string.Create(CultureInfo.InvariantCulture, $"M{N(w / 2)} {N(h / 4)}C{N(w * 0.71)} {N(-h / 3)} {N(w * 1.52)} {N(h / 4)} {N(w / 2)} {N(h)}C{N(-w * 0.52)} {N(h / 4)} {N(w * 0.29)} {N(-h / 3)} {N(w / 2)} {N(h / 4)}Z"));
                case "cloud":
                case "cloudCallout":
                    return One(Cloud(w, h));
                case "can":
                case "flowChartMagneticDisk":
                    {
                        var d = name == "can" ? Math.Min(h / 2, A(1, 25000, 100) * s / 2) : h / 6;
                        var lid = Ellipse(0, 0, w, 2 * d);

                        return [new Outline($"M0 {N(d)}A{N(w / 2)} {N(d)} 0 0 1 {N(w)} {N(d)}L{N(w)} {N(h - d)}A{N(w / 2)} {N(d)} 0 0 1 0 {N(h - d)}Z"), new Outline(lid, false)];
                    }

                case "cube":
                    {
                        var d = A(1, 25000) * s;

                        return [new Outline(Polygon(0, d, d, 0, w, 0, w, h - d, w - d, h, 0, h)), new Outline($"M0 {N(d)}L{N(w - d)} {N(d)}L{N(w)} 0M{N(w - d)} {N(d)}L{N(w - d)} {N(h)}", false)];
                    }

                case "foldedCorner":
                    {
                        var d = A(1, 16667, 0.5) * s;

                        return [new Outline(Polygon(0, 0, w, 0, w, h - d, w - d, h, 0, h)), new Outline($"M{N(w - d)} {N(h)}L{N(w - d * 0.8)} {N(h - d * 0.8)}L{N(w)} {N(h - d)}", false)];
                    }

                case "flowChartDocument":
                    return One($"M0 0L{N(w)} 0L{N(w)} {N(h * 0.8)}C{N(w / 2)} {N(h * 0.8)} {N(w / 2)} {N(h * 1.1)} 0 {N(h * 0.93)}Z");
                case "flowChartPredefinedProcess":
                    return [new Outline(Rectangle(0, 0, w, h)), new Outline($"M{N(w / 8)} 0L{N(w / 8)} {N(h)}M{N(w * 7 / 8)} 0L{N(w * 7 / 8)} {N(h)}", false)];
                case "flowChartDelay":
                    return One($"M0 0L{N(w / 2)} 0A{N(w / 2)} {N(h / 2)} 0 0 1 {N(w / 2)} {N(h)}L0 {N(h)}Z");
                case "flowChartManualInput":
                    return One(Polygon(0, h / 5, w, 0, w, h, 0, h));
                case "wedgeRectCallout":
                    return One(Callout(Free(1, -20833), Free(2, 62500), w, h));
                case "wedgeRoundRectCallout":
                    return Bubble(Rounded(0, 0, w, h, A(3, 16667, 0.5) * s), Free(1, -20833), Free(2, 62500), w, h);
                case "wedgeEllipseCallout":
                    return Bubble(Ellipse(0, 0, w, h), Free(1, -20833), Free(2, 62500), w, h);
                case "leftBracket":
                    {
                        var d = Math.Min(h / 2, A(1, 8333, 0.5) * s);

                        return Open($"M{N(w)} {N(h)}A{N(w)} {N(d)} 0 0 1 0 {N(h - d)}L0 {N(d)}A{N(w)} {N(d)} 0 0 1 {N(w)} 0");
                    }

                case "rightBracket":
                    {
                        var d = Math.Min(h / 2, A(1, 8333, 0.5) * s);

                        return Open($"M0 0A{N(w)} {N(d)} 0 0 1 {N(w)} {N(d)}L{N(w)} {N(h - d)}A{N(w)} {N(d)} 0 0 1 0 {N(h)}");
                    }

                case "leftBrace":
                    {
                        var (d, m) = (Math.Min(h / 4, A(1, 8333, 0.5) * s), h * A(2, 50000));

                        return Open($"M{N(w)} {N(h)}Q{N(w / 2)} {N(h)} {N(w / 2)} {N(h - d)}L{N(w / 2)} {N(m + d)}Q{N(w / 2)} {N(m)} 0 {N(m)}Q{N(w / 2)} {N(m)} {N(w / 2)} {N(m - d)}L{N(w / 2)} {N(d)}Q{N(w / 2)} 0 {N(w)} 0");
                    }

                case "rightBrace":
                    {
                        var (d, m) = (Math.Min(h / 4, A(1, 8333, 0.5) * s), h * A(2, 50000));

                        return Open($"M0 0Q{N(w / 2)} 0 {N(w / 2)} {N(d)}L{N(w / 2)} {N(m - d)}Q{N(w / 2)} {N(m)} {N(w)} {N(m)}Q{N(w / 2)} {N(m)} {N(w / 2)} {N(m + d)}L{N(w / 2)} {N(h - d)}Q{N(w / 2)} {N(h)} 0 {N(h)}");
                    }

                case "line":
                case "straightConnector1":
                    return Open($"M0 0L{N(w)} {N(h)}");
                case "lineInv":
                    return Open($"M0 {N(h)}L{N(w)} 0");
                case "bentConnector2":
                    return Open($"M0 0L{N(w)} 0L{N(w)} {N(h)}");
                case "bentConnector3":
                case "bentConnector4":
                case "bentConnector5":
                    {
                        var x = w * Free(1, 50000);

                        return Open($"M0 0L{N(x)} 0L{N(x)} {N(h)}L{N(w)} {N(h)}");
                    }

                case "curvedConnector2":
                    return Open($"M0 0C{N(w / 2)} 0 {N(w)} {N(h / 2)} {N(w)} {N(h)}");
                case "curvedConnector3":
                case "curvedConnector4":
                case "curvedConnector5":
                    {
                        var x = w * Free(1, 50000);

                        return Open($"M0 0C{N(x)} 0 {N(x)} {N(h)} {N(w)} {N(h)}");
                    }

                default:
                    return Further(name, values, w, h);
            }
        }

        /// <summary>
        /// Builds a free form.
        /// </summary>
        /// <param name="custom">The description of the form.</param>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <returns>The outlines.</returns>
        private static List<Outline> Custom(XElement custom, double width, double height)
        {
            var outlines = new List<Outline>();

            foreach (var path in OfficePackage.Children(OfficePackage.Child(custom, "pathLst"), "path"))
            {
                var w = OfficePackage.Number(path, "w") is > 0 and var pathWidth ? pathWidth : width * OfficeMarkup.EmuPerPixel;
                var h = OfficePackage.Number(path, "h") is > 0 and var pathHeight ? pathHeight : height * OfficeMarkup.EmuPerPixel;
                var guides = Guides(custom, width * OfficeMarkup.EmuPerPixel, height * OfficeMarkup.EmuPerPixel);
                var (sx, sy) = (width / w, height / h);
                var data = new StringBuilder();
                double x = 0, y = 0;

                double Read(XElement node, string name)
                {
                    var text = OfficePackage.Attribute(node, name);

                    return OfficePackage.Number(text) ?? guides.GetValueOrDefault(text ?? string.Empty);
                }

                foreach (var step in path.Elements())
                {
                    var command = step.Name.LocalName switch { "moveTo" => 'M', "lnTo" => 'L', "cubicBezTo" => 'C', "quadBezTo" => 'Q', _ => ' ' };

                    if (command != ' ')
                    {
                        data.Append(command);

                        foreach (var point in OfficePackage.Children(step, "pt"))
                        {
                            (x, y) = (Read(point, "x"), Read(point, "y"));
                            data.Append(N(x * sx)).Append(' ').Append(N(y * sy)).Append(' ');
                        }
                    }
                    else if (step.Name.LocalName == "close")
                    {
                        data.Append('Z');
                    }
                    else if (step.Name.LocalName == "arcTo")
                    {
                        var (rx, ry) = (Read(step, "wR"), Read(step, "hR"));
                        var (start, sweep) = (Read(step, "stAng") / 60000, Read(step, "swAng") / 60000);
                        var angle = Parameter(start, rx, ry);
                        var (cx, cy) = (x - rx * Math.Cos(angle), y - ry * Math.Sin(angle));
                        data.Append('L').Append(Arc(cx * sx, cy * sy, rx * sx, ry * sy, start, sweep, rx / Math.Max(ry, 1e-9))[1..]);
                        angle = Parameter(start + sweep, rx, ry);
                        (x, y) = (cx + rx * Math.Cos(angle), cy + ry * Math.Sin(angle));
                    }
                }

                outlines.Add(new Outline(data.ToString(), OfficePackage.Attribute(path, "fill") != "none", OfficePackage.Attribute(path, "stroke") is not ("0" or "false")));
            }

            return outlines;
        }

        /// <summary>
        /// Calculates the guides of a free form.
        /// </summary>
        /// <param name="custom">The description of the form.</param>
        /// <param name="w">The width in drawing units.</param>
        /// <param name="h">The height in drawing units.</param>
        /// <returns>The values by name.</returns>
        private static Dictionary<string, double> Guides(XElement custom, double w, double h)
        {
            var s = Math.Min(w, h);
            var values = new Dictionary<string, double>
            {
                ["w"] = w, ["h"] = h, ["l"] = 0, ["t"] = 0, ["r"] = w, ["b"] = h, ["ss"] = s, ["ls"] = Math.Max(w, h),
                ["hc"] = w / 2, ["vc"] = h / 2, ["cd2"] = 10800000, ["cd4"] = 5400000, ["cd8"] = 2700000, ["3cd4"] = 16200000, ["3cd8"] = 8100000, ["5cd8"] = 13500000, ["7cd8"] = 18900000
            };

            foreach (var part in new[] { 2, 3, 4, 5, 6, 8, 10, 12, 16, 32 })
            {
                var suffix = part.ToString(CultureInfo.InvariantCulture);
                (values["wd" + suffix], values["hd" + suffix], values["ssd" + suffix]) = (w / part, h / part, s / part);
            }

            foreach (var guide in OfficePackage.Children(OfficePackage.Child(custom, "avLst"), "gd").Concat(OfficePackage.Children(OfficePackage.Child(custom, "gdLst"), "gd")))
            {
                var formula = (OfficePackage.Attribute(guide, "fmla") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                double V(int index) => index < formula.Length ? OfficePackage.Number(formula[index]) ?? values.GetValueOrDefault(formula[index]) : 0;
                static double Radians(double angle) => angle / 60000 * Math.PI / 180;
                var (a, b, c) = (V(1), V(2), V(3));

                values[OfficePackage.Attribute(guide, "name") ?? string.Empty] = formula.FirstOrDefault() switch
                {
                    "*/" => c == 0 ? 0 : a * b / c,
                    "+-" => a + b - c,
                    "+/" => c == 0 ? 0 : (a + b) / c,
                    "?:" => a > 0 ? b : c,
                    "abs" => Math.Abs(a),
                    "at2" => Math.Atan2(b, a) * 180 / Math.PI * 60000,
                    "cat2" => a * Math.Cos(Math.Atan2(c, b)),
                    "sat2" => a * Math.Sin(Math.Atan2(c, b)),
                    "cos" => a * Math.Cos(Radians(b)),
                    "sin" => a * Math.Sin(Radians(b)),
                    "tan" => a * Math.Tan(Radians(b)),
                    "max" => Math.Max(a, b),
                    "min" => Math.Min(a, b),
                    "mod" => Math.Sqrt(a * a + b * b + c * c),
                    "pin" => b < a ? a : b > c ? c : b,
                    "sqrt" => Math.Sqrt(Math.Max(0, a)),
                    "val" => a,
                    _ => 0
                };
            }

            return values;
        }

        /// <summary>
        /// Writes a number of a path.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The text.</returns>
        private static string N(double value) => OfficeMarkup.Number(value);

        /// <summary>
        /// Builds a closed polygon.
        /// </summary>
        /// <param name="points">The coordinates, x and y in turn.</param>
        /// <returns>The path data.</returns>
        private static string Polygon(params ReadOnlySpan<double> points)
        {
            var data = new StringBuilder();

            for (var index = 0; index + 1 < points.Length; index += 2)
            {
                data.Append(index == 0 ? 'M' : 'L').Append(N(points[index])).Append(' ').Append(N(points[index + 1]));
            }

            return data.Append('Z').ToString();
        }

        /// <summary>
        /// Builds a rectangle.
        /// </summary>
        /// <param name="x">The left edge.</param>
        /// <param name="y">The upper edge.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <returns>The path data.</returns>
        private static string Rectangle(double x, double y, double w, double h) => Polygon(x, y, x + w, y, x + w, y + h, x, y + h);

        /// <summary>
        /// Builds a rectangle with round corners.
        /// </summary>
        /// <param name="x">The left edge.</param>
        /// <param name="y">The upper edge.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <param name="r">The radius.</param>
        /// <returns>The path data.</returns>
        private static string Rounded(double x, double y, double w, double h, double r)
        {
            var a = $"A{N(r)} {N(r)} 0 0 1 ";

            return $"M{N(x + r)} {N(y)}L{N(x + w - r)} {N(y)}{a}{N(x + w)} {N(y + r)}L{N(x + w)} {N(y + h - r)}{a}{N(x + w - r)} {N(y + h)}L{N(x + r)} {N(y + h)}{a}{N(x)} {N(y + h - r)}L{N(x)} {N(y + r)}{a}{N(x + r)} {N(y)}Z";
        }

        /// <summary>
        /// Builds a rectangle whose corners are treated one by one.
        /// </summary>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <param name="a">The size of the upper left corner.</param>
        /// <param name="b">The size of the upper right corner.</param>
        /// <param name="c">The size of the lower right corner.</param>
        /// <param name="d">The size of the lower left corner.</param>
        /// <param name="round">Whether the corners are round instead of cut.</param>
        /// <param name="inward">Whether round corners curve inwards.</param>
        /// <returns>The path data.</returns>
        private static string Corners(double w, double h, double a, double b, double c, double d, bool round, bool inward = false)
        {
            string To(double r, double x, double y) => round && r > 0 ? $"A{N(r)} {N(r)} 0 0 {(inward ? 0 : 1)} {N(x)} {N(y)}" : $"L{N(x)} {N(y)}";

            return $"M{N(a)} 0L{N(w - b)} 0{To(b, w, b)}L{N(w)} {N(h - c)}{To(c, w - c, h)}L{N(d)} {N(h)}{To(d, 0, h - d)}L0 {N(a)}{To(a, a, 0)}Z";
        }

        /// <summary>
        /// Builds an ellipse.
        /// </summary>
        /// <param name="x">The left edge.</param>
        /// <param name="y">The upper edge.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <param name="reverse">Whether it runs backwards and so cuts a hole.</param>
        /// <returns>The path data.</returns>
        private static string Ellipse(double x, double y, double w, double h, bool reverse = false)
        {
            var arc = $"A{N(w / 2)} {N(h / 2)} 0 1 {(reverse ? 0 : 1)} ";

            return $"M{N(x)} {N(y + h / 2)}{arc}{N(x + w)} {N(y + h / 2)}{arc}{N(x)} {N(y + h / 2)}Z";
        }

        /// <summary>
        /// Builds a regular polygon that stands on its base.
        /// </summary>
        /// <param name="count">The number of corners.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <returns>The path data.</returns>
        private static string Regular(int count, double w, double h)
        {
            var angles = Enumerable.Range(0, count).Select(x => 2 * Math.PI * (x + (count % 2 == 0 ? 0.5 : 0)) / count).ToList();
            var (wide, top, low) = (angles.Max(Math.Sin), angles.Max(Math.Cos), angles.Min(Math.Cos));

            // the corners touch all four sides of the box
            return Polygon([.. angles.SelectMany(x => new[] { w / 2 * (1 + Math.Sin(x) / wide), h * (top - Math.Cos(x)) / (top - low) })]);
        }

        /// <summary>
        /// Builds a star.
        /// </summary>
        /// <param name="count">The number of points.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <param name="inner">The inner radius as a share of the outer one.</param>
        /// <returns>The path data.</returns>
        private static string Star(int count, double w, double h, double inner)
        {
            return Polygon([.. Enumerable.Range(0, count * 2).SelectMany(x =>
            {
                var (angle, radius) = (Math.PI * x / count, x % 2 == 0 ? 1 : inner);

                return new[] { w / 2 * (1 + Math.Sin(angle) * radius), h / 2 * (1 - Math.Cos(angle) * radius) };
            })]);
        }

        /// <summary>
        /// Builds a cloud of round bumps.
        /// </summary>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <returns>The path data.</returns>
        private static string Cloud(double w, double h)
        {
            var data = new StringBuilder();
            const int Bumps = 11;

            for (var index = 0; index <= Bumps; index++)
            {
                var angle = 2 * Math.PI * index / Bumps;
                var (x, y) = (w / 2 * (1 + 0.86 * Math.Cos(angle)), h / 2 * (1 + 0.8 * Math.Sin(angle)));
                data.Append(index == 0 ? "M" : $"A{N(w * 0.14)} {N(h * 0.16)} 0 0 1 ").Append(N(x)).Append(' ').Append(N(y));
            }

            return data.Append('Z').ToString();
        }

        /// <summary>
        /// Builds a rectangle with a pointer.
        /// </summary>
        /// <param name="dx">The tip as a share of the width, from the centre.</param>
        /// <param name="dy">The tip as a share of the height, from the centre.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <returns>The path data.</returns>
        private static string Callout(double dx, double dy, double w, double h)
        {
            var (x, y) = (w * (0.5 + dx), h * (0.5 + dy));

            if (Math.Abs(dy) >= Math.Abs(dx))
            {
                var (from, to) = dx < 0 ? (w / 6, w * 5 / 12) : (w * 7 / 12, w * 5 / 6);

                return dy >= 0
                    ? Polygon(0, 0, w, 0, w, h, to, h, x, y, from, h, 0, h)
                    : Polygon(0, 0, from, 0, x, y, to, 0, w, 0, w, h, 0, h);
            }

            var (upper, lower) = dy < 0 ? (h / 6, h * 5 / 12) : (h * 7 / 12, h * 5 / 6);

            return dx >= 0
                ? Polygon(0, 0, w, 0, w, upper, x, y, w, lower, w, h, 0, h)
                : Polygon(0, 0, w, 0, w, h, 0, h, 0, lower, x, y, 0, upper);
        }

        /// <summary>
        /// Joins a round box and its pointer: the pointer is filled once more over the line of
        /// the box, so the line stays open where the pointer starts.
        /// </summary>
        /// <param name="box">The path data of the box.</param>
        /// <param name="dx">The tip as a share of the width, from the centre.</param>
        /// <param name="dy">The tip as a share of the height, from the centre.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <returns>The outlines.</returns>
        private static List<Outline> Bubble(string box, double dx, double dy, double w, double h)
        {
            return [new Outline(Pointer(dx, dy, w, h)), new Outline(box), new Outline(Pointer(dx * 0.97, dy * 0.97, w, h, 0.93), true, false)];
        }

        /// <summary>
        /// Builds the pointer of a round callout.
        /// </summary>
        /// <param name="dx">The tip as a share of the width, from the centre.</param>
        /// <param name="dy">The tip as a share of the height, from the centre.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <param name="scale">How wide its base is compared to the usual one.</param>
        /// <returns>The path data.</returns>
        private static string Pointer(double dx, double dy, double w, double h, double scale = 1)
        {
            var angle = Math.Atan2(dy * h, dx * w);
            var (ox, oy) = (Math.Cos(angle + Math.PI / 2) * w / 10 * scale, Math.Sin(angle + Math.PI / 2) * h / 10 * scale);
            var (cx, cy) = (w / 2 + Math.Cos(angle) * w * 0.4, h / 2 + Math.Sin(angle) * h * 0.4);

            return Polygon(cx - ox, cy - oy, w * (0.5 + dx), h * (0.5 + dy), cx + ox, cy + oy);
        }

        /// <summary>
        /// Returns the angle an arc covers clockwise.
        /// </summary>
        /// <param name="from">The start in degrees.</param>
        /// <param name="to">The end in degrees.</param>
        /// <returns>The sweep, more than 0 and at most 360 degrees.</returns>
        private static double Sweep(double from, double to)
        {
            var sweep = (to - from) % 360;

            return sweep <= 0 ? sweep + 360 : sweep;
        }

        /// <summary>
        /// Converts the angle a point of an ellipse is seen under to the parameter of the ellipse.
        /// </summary>
        /// <param name="degrees">The angle in degrees.</param>
        /// <param name="rx">The horizontal radius.</param>
        /// <param name="ry">The vertical radius.</param>
        /// <returns>The parameter in radians.</returns>
        private static double Parameter(double degrees, double rx, double ry)
        {
            var angle = degrees * Math.PI / 180;

            return Math.Atan2(rx * Math.Sin(angle), ry * Math.Cos(angle));
        }

        /// <summary>
        /// Builds an arc, split so that a full circle is drawn as well.
        /// </summary>
        /// <param name="cx">The centre.</param>
        /// <param name="cy">The centre.</param>
        /// <param name="rx">The horizontal radius.</param>
        /// <param name="ry">The vertical radius.</param>
        /// <param name="start">The start in degrees.</param>
        /// <param name="sweep">The covered angle in degrees, negative for counterclockwise.</param>
        /// <param name="ratio">The ratio of the radii before scaling, where it differs.</param>
        /// <returns>The path data, starting with a move.</returns>
        private static string Arc(double cx, double cy, double rx, double ry, double start, double sweep, double? ratio = null)
        {
            (rx, ry) = (Math.Max(0, rx), Math.Max(0, ry));
            var data = new StringBuilder();
            var parts = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / 90));

            for (var index = 0; index <= parts; index++)
            {
                var angle = Parameter(start + sweep * index / parts, ratio ?? rx, ratio is null ? ry : 1);
                data.Append(index == 0 ? "M" : $"A{N(rx)} {N(ry)} 0 0 {(sweep < 0 ? 0 : 1)} ")
                    .Append(N(cx + rx * Math.Cos(angle))).Append(' ').Append(N(cy + ry * Math.Sin(angle)));
            }

            return data.ToString();
        }
    }
}
