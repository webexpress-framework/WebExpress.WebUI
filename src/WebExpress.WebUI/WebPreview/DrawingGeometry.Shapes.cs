using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// The less common predefined forms. Their outlines are close to those of Office rather
    /// than exact, so that a form is recognized; only the adjustments that change its character
    /// are followed.
    /// </summary>
    internal static partial class DrawingGeometry
    {
        /// <summary>
        /// Builds one of the less common predefined forms.
        /// </summary>
        /// <param name="name">The name of the form.</param>
        /// <param name="values">Its adjustments.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <returns>The outlines; a rectangle where the form is not known.</returns>
        private static List<Outline> Further(string name, Dictionary<string, double> values, double w, double h)
        {
            var s = Math.Min(w, h);
            double V(string key, double fallback) => values.GetValueOrDefault(key, fallback) / 100000;
            static List<Outline> Areas(params string[] data) => [.. data.Select(x => new Outline(x))];
            Outline Line(string data) => new(data, false);

            // the points are percentages of the box
            string Share(params ReadOnlySpan<double> points)
            {
                var scaled = new double[points.Length];

                for (var index = 0; index < points.Length; index++)
                {
                    scaled[index] = points[index] / 100 * (index % 2 == 0 ? w : h);
                }

                return Polygon(scaled);
            }

            string X(double share) => N(share / 100 * w);
            string Y(double share) => N(share / 100 * h);
            string Box(double x, double y, double width, double height) => Rectangle(x / 100 * w, y / 100 * h, width / 100 * w, height / 100 * h);
            string Round(double x, double y, double width, double height, bool reverse = false) => Ellipse(x / 100 * w, y / 100 * h, width / 100 * w, height / 100 * h, reverse);

            // a band along an ellipse with an arrow head at its end or at both ends
            string Band(double cx, double cy, double rx, double ry, double thickness, double start, double sweep, bool both = false)
            {
                const int Steps = 32;
                var head = Math.Sign(sweep) * Math.Min(Math.Abs(sweep) / 3, 28);
                var (from, to) = (both ? start + head : start, start + sweep - head);

                (double X, double Y) At(double degrees, double offset)
                {
                    var angle = degrees * Math.PI / 180;

                    return (cx + (rx + offset) * Math.Cos(angle), cy + (ry + offset) * Math.Sin(angle));
                }

                var points = new List<(double X, double Y)>();
                points.AddRange(Enumerable.Range(0, Steps + 1).Select(i => At(from + (to - from) * i / Steps, thickness / 2)));
                points.AddRange([At(to, thickness), At(start + sweep, 0), At(to, -thickness)]);
                points.AddRange(Enumerable.Range(0, Steps + 1).Select(i => At(to - (to - from) * i / Steps, -thickness / 2)));

                if (both)
                {
                    points.AddRange([At(from, -thickness), At(start, 0), At(from, thickness)]);
                }

                return Polygon([.. points.SelectMany(p => new[] { p.X, p.Y })]);
            }

            string Gear(int teeth)
            {
                return Polygon([.. Enumerable.Range(0, teeth * 4).SelectMany(i =>
                {
                    var angle = 2 * Math.PI * (i - 0.5) / (teeth * 4);
                    var radius = i % 4 is 0 or 3 ? 0.76 : 1;

                    return new[] { w / 2 * (1 + Math.Cos(angle) * radius), h / 2 * (1 + Math.Sin(angle) * radius) };
                })]);
            }

            // a box with a leader line: the adjustments are pairs of a height and a distance
            List<Outline> Leader(int points, bool border, bool accent)
            {
                double[] fallback = points switch
                {
                    2 => [18750, -8333, 112500, -38333],
                    3 => [18750, -8333, 18750, -16667, 112500, -46667],
                    _ => [18750, -8333, 18750, -16667, 100000, -16667, 112963, -8333]
                };
                var line = new List<string>();

                for (var index = 0; index < points; index++)
                {
                    var y = V("adj" + (index * 2 + 1).ToString(CultureInfo.InvariantCulture), fallback[index * 2]) * h;
                    var x = V("adj" + (index * 2 + 2).ToString(CultureInfo.InvariantCulture), fallback[index * 2 + 1]) * w;
                    line.Add($"{N(x)} {N(y)}");
                }

                var outlines = new List<Outline> { new(Box(0, 0, 100, 100), true, border), Line("M" + string.Join("L", line)) };

                if (accent)
                {
                    var x = N(V("adj2", fallback[1]) * w);
                    outlines.Add(Line($"M{x} 0L{x} {N(h)}"));
                }

                return outlines;
            }

            // a button with its sign
            List<Outline> Button(params Outline[] sign) => [new Outline(Box(0, 0, 100, 100)), .. sign];
            Outline Sign(params ReadOnlySpan<double> points)
            {
                var side = s * 0.7;
                var scaled = new double[points.Length];

                for (var index = 0; index < points.Length; index++)
                {
                    scaled[index] = ((index % 2 == 0 ? w : h) - side) / 2 + points[index] / 100 * side;
                }

                return new Outline(Polygon(scaled));
            }

            // a box whose side carries an arrow, pointing right and then turned
            string ArrowBox(Func<double, double, (double X, double Y)> turn)
            {
                double[] points = [0, 0, 65, 0, 65, 37.5, 82, 37.5, 82, 25, 100, 50, 82, 75, 82, 62.5, 65, 62.5, 65, 100, 0, 100];

                return Share([.. Enumerable.Range(0, points.Length / 2).SelectMany(i =>
                {
                    var (x, y) = turn(points[i * 2], points[i * 2 + 1]);

                    return new[] { x, y };
                })]);
            }

            switch (name)
            {
                case "pieWedge":
                    return Areas($"M0 {N(h)}A{N(w)} {N(h)} 0 0 1 {N(w)} 0L{N(w)} {N(h)}Z");
                case "nonIsoscelesTrapezoid":
                    {
                        var (a, b) = (V("adj1", 25000) * s, V("adj2", 25000) * s);

                        return Areas(Polygon(0, h, a, 0, w - b, 0, w, h));
                    }

                case "snipRoundRect":
                    {
                        var (a, b) = (V("adj1", 16667) * s, V("adj2", 16667) * s);

                        return Areas($"M{N(a)} 0L{N(w - b)} 0L{N(w)} {N(b)}L{N(w)} {N(h)}L0 {N(h)}L0 {N(a)}A{N(a)} {N(a)} 0 0 1 {N(a)} 0Z");
                    }

                case "diagStripe":
                    return Areas(Share(0, 50, 50, 0, 100, 0, 0, 100));
                case "lightningBolt":
                    return Areas(Share(39, 0, 57, 29, 50, 32, 76, 57, 69, 60, 100, 100, 46, 68, 55, 64, 23, 45, 34, 40, 0, 18));
                case "gear6":
                    return Areas(Gear(6));
                case "gear9":
                    return Areas(Gear(9));
                case "funnel":
                    return Areas(Share(0, 20, 38, 80, 38, 100, 62, 100, 62, 80, 100, 20), Round(0, 0, 100, 40));
                case "sun":
                    {
                        var rays = Enumerable.Range(0, 8).Select(i =>
                        {
                            (double X, double Y) At(double degrees, double radius) => (50 + radius * Math.Cos(degrees * Math.PI / 180), 50 + radius * Math.Sin(degrees * Math.PI / 180));
                            var (a, b, c) = (At(i * 45, 50), At(i * 45 + 14, 34), At(i * 45 - 14, 34));

                            return Share(a.X, a.Y, b.X, b.Y, c.X, c.Y);
                        });

                        return Areas([Round(22, 22, 56, 56), .. rays]);
                    }

                case "moon":
                    {
                        var inner = V("adj", 50000) * w;

                        return Areas($"M{N(w)} {N(h)}A{N(w)} {N(h / 2)} 0 0 1 {N(w)} 0A{N(Math.Max(1, w - inner))} {N(h / 2)} 0 0 0 {N(w)} {N(h)}Z");
                    }

                case "smileyFace":
                    {
                        var curve = V("adj", 4653) * h;

                        return
                        [
                            new Outline(Round(0, 0, 100, 100)), new Outline(Round(28, 30, 10, 10)), new Outline(Round(62, 30, 10, 10)),
                            Line($"M{X(23)} {N(h * 0.76 - curve)}Q{X(50)} {N(h * 0.76 + curve * 3)} {X(77)} {N(h * 0.76 - curve)}")
                        ];
                    }

                case "noSmoking":
                    {
                        var d = V("adj", 18750) * s;
                        var (rx, ry) = (w / 2 - d, h / 2 - d);
                        var half = Math.Asin(Math.Min(1, d / 2 / Math.Max(1, Math.Min(rx, ry)))) * 180 / Math.PI;
                        var holes = new[] { 45.0, 225 }.Select(x => Arc(w / 2, h / 2, rx, ry, x + half, 180 - half * 2) + "Z");

                        return Areas(Ellipse(0, 0, w, h) + string.Concat(holes.Reverse().Select(Reverse)));
                    }

                case "bevel":
                    {
                        var d = V("adj", 12500) * s;

                        return
                        [
                            new Outline(Box(0, 0, 100, 100)), new Outline(Rectangle(d, d, w - 2 * d, h - 2 * d)),
                            Line($"M0 0L{N(d)} {N(d)}M{N(w)} 0L{N(w - d)} {N(d)}M{N(w)} {N(h)}L{N(w - d)} {N(h - d)}M0 {N(h)}L{N(d)} {N(h - d)}")
                        ];
                    }

                case "bracketPair":
                    {
                        var d = V("adj", 16667) * s;

                        return
                        [
                            new Outline(Rounded(0, 0, w, h, d), true, false),
                            Line($"M{N(d)} {N(h)}A{N(d)} {N(d)} 0 0 1 0 {N(h - d)}L0 {N(d)}A{N(d)} {N(d)} 0 0 1 {N(d)} 0M{N(w - d)} 0A{N(d)} {N(d)} 0 0 1 {N(w)} {N(d)}L{N(w)} {N(h - d)}A{N(d)} {N(d)} 0 0 1 {N(w - d)} {N(h)}")
                        ];
                    }

                case "bracePair":
                    {
                        var d = V("adj", 8333) * s;
                        var a = $"A{N(d)} {N(d)} 0 0";

                        return
                        [
                            new Outline(Rounded(d, 0, w - 2 * d, h, d), true, false),
                            Line($"M{N(2 * d)} {N(h)}{a} 1 {N(d)} {N(h - d)}L{N(d)} {N(h / 2 + d)}{a} 0 0 {N(h / 2)}{a} 0 {N(d)} {N(h / 2 - d)}L{N(d)} {N(d)}{a} 1 {N(2 * d)} 0"
                                + $"M{N(w - 2 * d)} 0{a} 1 {N(w - d)} {N(d)}L{N(w - d)} {N(h / 2 - d)}{a} 0 {N(w)} {N(h / 2)}{a} 0 {N(w - d)} {N(h / 2 + d)}L{N(w - d)} {N(h - d)}{a} 1 {N(w - 2 * d)} {N(h)}")
                        ];
                    }

                case "mathMultiply":
                    return Areas(Share(10, 22, 22, 10, 50, 38, 78, 10, 90, 22, 62, 50, 90, 78, 78, 90, 50, 62, 22, 90, 10, 78, 38, 50));
                case "mathDivide":
                    return Areas(Box(13, 39, 74, 22), Round(39, 7, 22, 22), Round(39, 71, 22, 22));
                case "mathNotEqual":
                    return Areas(Box(13, 24, 74, 20), Box(13, 56, 74, 20), Share(58, 6, 70, 10, 42, 94, 30, 90));
                case "chartPlus":
                    return [new Outline(Box(0, 0, 100, 100), true, false), Line($"M{X(50)} 0L{X(50)} {N(h)}M0 {Y(50)}L{N(w)} {Y(50)}")];
                case "chartX":
                    return [new Outline(Box(0, 0, 100, 100), true, false), Line($"M0 0L{N(w)} {N(h)}M{N(w)} 0L0 {N(h)}")];
                case "chartStar":
                    return [new Outline(Box(0, 0, 100, 100), true, false), Line($"M0 0L{N(w)} {N(h)}M{N(w)} 0L0 {N(h)}M{X(50)} 0L{X(50)} {N(h)}")];
                case "cornerTabs":
                case "squareTabs":
                case "plaqueTabs":
                    {
                        var d = s * 0.14;
                        var tabs = new[] { (0.0, 0.0, 1, 1), (w, 0.0, -1, 1), (w, h, -1, -1), (0.0, h, 1, -1) }.Select(x =>
                        {
                            var (px, py, dx, dy) = x;

                            return name switch
                            {
                                "cornerTabs" => Polygon(px, py, px + dx * d, py, px, py + dy * d),
                                "squareTabs" => Rectangle(Math.Min(px, px + dx * d), Math.Min(py, py + dy * d), d, d),
                                _ => $"M{N(px)} {N(py)}L{N(px + dx * d)} {N(py)}A{N(d)} {N(d)} 0 0 {(dx * dy > 0 ? 1 : 0)} {N(px)} {N(py + dy * d)}Z"
                            };
                        });

                        return Areas([.. tabs]);
                    }

                case "flowChartPunchedCard":
                    return Areas(Share(0, 20, 20, 0, 100, 0, 100, 100, 0, 100));
                case "flowChartOffpageConnector":
                    return Areas(Share(0, 0, 100, 0, 100, 80, 50, 100, 0, 80));
                case "flowChartCollate":
                    return Areas(Share(0, 0, 100, 0, 50, 50, 100, 100, 0, 100, 50, 50));
                case "flowChartSort":
                    return [new Outline(Share(50, 0, 100, 50, 50, 100, 0, 50)), Line($"M0 {Y(50)}L{N(w)} {Y(50)}")];
                case "flowChartSummingJunction":
                    return [new Outline(Round(0, 0, 100, 100)), Line($"M{X(14.6)} {Y(14.6)}L{X(85.4)} {Y(85.4)}M{X(85.4)} {Y(14.6)}L{X(14.6)} {Y(85.4)}")];
                case "flowChartOr":
                    return [new Outline(Round(0, 0, 100, 100)), Line($"M{X(50)} 0L{X(50)} {N(h)}M0 {Y(50)}L{N(w)} {Y(50)}")];
                case "flowChartInternalStorage":
                    return [new Outline(Box(0, 0, 100, 100)), Line($"M{X(12.5)} 0L{X(12.5)} {N(h)}M0 {Y(12.5)}L{N(w)} {Y(12.5)}")];
                case "flowChartMultidocument":
                    {
                        string Sheet(double x, double y) => $"M{X(x)} {Y(y)}L{X(x + 82)} {Y(y)}L{X(x + 82)} {Y(y + 68)}C{X(x + 41)} {Y(y + 68)} {X(x + 41)} {Y(y + 90)} {X(x)} {Y(y + 80)}Z";

                        return Areas(Sheet(18, 0), Sheet(9, 9), Sheet(0, 18));
                    }

                case "flowChartPunchedTape":
                case "wave":
                case "doubleWave":
                    {
                        var d = (name == "flowChartPunchedTape" ? 0.1 : V("adj1", name == "wave" ? 12500 : 6250)) * h;
                        var waves = name == "doubleWave" ? 2 : 1;
                        var step = w / waves;
                        var top = string.Concat(Enumerable.Range(0, waves).Select(i => $"C{N(step * (i + 0.33))} {N(d - d * 2.3)} {N(step * (i + 0.67))} {N(d + d * 2.3)} {N(step * (i + 1))} {N(d)}"));
                        var low = string.Concat(Enumerable.Range(0, waves).Select(i => waves - i).Select(i => $"C{N(step * (i - 0.33))} {N(h - d + d * 2.3)} {N(step * (i - 0.67))} {N(h - d - d * 2.3)} {N(step * (i - 1))} {N(h - d)}"));

                        return Areas($"M0 {N(d)}{top}L{N(w)} {N(h - d)}{low}Z");
                    }

                case "flowChartOnlineStorage":
                    return Areas($"M{X(17)} 0L{N(w)} 0A{X(17)} {Y(50)} 0 0 0 {N(w)} {N(h)}L{X(17)} {N(h)}A{X(17)} {Y(50)} 0 0 1 {X(17)} 0Z");
                case "flowChartOfflineStorage":
                    return [new Outline(Share(0, 0, 100, 0, 50, 100)), Line($"M{X(37.5)} {Y(75)}L{X(62.5)} {Y(75)}")];
                case "flowChartMagneticTape":
                    return Areas(Round(0, 0, 100, 100), Box(50, 86, 50, 14));
                case "flowChartMagneticDrum":
                    return
                    [
                        new Outline($"M{X(17)} 0L{X(83)} 0A{X(17)} {Y(50)} 0 0 1 {X(83)} {N(h)}L{X(17)} {N(h)}A{X(17)} {Y(50)} 0 0 1 {X(17)} 0Z"),
                        Line($"M{X(83)} 0A{X(17)} {Y(50)} 0 0 0 {X(83)} {N(h)}")
                    ];
                case "flowChartDisplay":
                    return Areas($"M0 {Y(50)}L{X(17)} 0L{X(83)} 0A{X(17)} {Y(50)} 0 0 1 {X(83)} {N(h)}L{X(17)} {N(h)}Z");

                case "stripedRightArrow":
                    {
                        var (t, d) = (h * (1 - V("adj1", 50000)) / 2, Math.Min(w, V("adj2", 50000) * s));

                        return Areas(Rectangle(0, t, s / 32, h - 2 * t), Rectangle(s / 16, t, s / 16, h - 2 * t),
                            Polygon(s * 5 / 32, t, w - d, t, w - d, 0, w, h / 2, w - d, h, w - d, h - t, s * 5 / 32, h - t));
                    }

                case "bentArrow":
                    return Areas($"M0 {N(h)}L0 {Y(56)}Q0 {Y(12.5)} {X(44)} {Y(12.5)}L{X(70)} {Y(12.5)}L{X(70)} 0L{N(w)} {Y(25)}L{X(70)} {Y(50)}L{X(70)} {Y(37.5)}L{X(44)} {Y(37.5)}Q{X(25)} {Y(37.5)} {X(25)} {Y(56)}L{X(25)} {N(h)}Z");
                case "uturnArrow":
                    return Areas($"M0 {N(h)}L0 {Y(40)}C0 {Y(-13)} {X(81)} {Y(-13)} {X(81)} {Y(40)}L{X(81)} {Y(50)}L{N(w)} {Y(50)}L{X(68.5)} {Y(75)}L{X(37)} {Y(50)}L{X(56)} {Y(50)}L{X(56)} {Y(40)}C{X(56)} {Y(17)} {X(25)} {Y(17)} {X(25)} {Y(40)}L{X(25)} {N(h)}Z");
                case "bentUpArrow":
                    return Areas(Share(0, 75, 62.5, 75, 62.5, 25, 50, 25, 75, 0, 100, 25, 87.5, 25, 87.5, 100, 0, 100));
                case "leftUpArrow":
                    return Areas(Share(0, 75, 25, 50, 25, 62.5, 62.5, 62.5, 62.5, 25, 50, 25, 75, 0, 100, 25, 87.5, 25, 87.5, 87.5, 25, 87.5, 25, 100));
                case "leftRightUpArrow":
                    return Areas(Share(0, 75, 25, 50, 25, 62.5, 37.5, 62.5, 37.5, 25, 25, 25, 50, 0, 75, 25, 62.5, 25, 62.5, 62.5, 75, 62.5, 75, 50, 100, 75, 75, 100, 75, 87.5, 25, 87.5, 25, 100));
                case "quadArrow":
                    return Areas(Share(0, 50, 20, 30, 20, 40, 40, 40, 40, 20, 30, 20, 50, 0, 70, 20, 60, 20, 60, 40, 80, 40, 80, 30, 100, 50, 80, 70, 80, 60, 60, 60, 60, 80, 70, 80, 50, 100, 30, 80, 40, 80, 40, 60, 20, 60, 20, 70));
                case "quadArrowCallout":
                    return Areas(Share(0, 50, 13, 35, 13, 43, 25, 43, 25, 25, 43, 25, 43, 13, 35, 13, 50, 0, 65, 13, 57, 13, 57, 25, 75, 25, 75, 43, 87, 43, 87, 35, 100, 50, 87, 65, 87, 57, 75, 57, 75, 75, 57, 75, 57, 87, 65, 87, 50, 100, 35, 87, 43, 87, 43, 75, 25, 75, 25, 57, 13, 57, 13, 65));
                case "rightArrowCallout":
                    return Areas(ArrowBox((x, y) => (x, y)));
                case "leftArrowCallout":
                    return Areas(ArrowBox((x, y) => (100 - x, y)));
                case "downArrowCallout":
                    return Areas(ArrowBox((x, y) => (y, x)));
                case "upArrowCallout":
                    return Areas(ArrowBox((x, y) => (y, 100 - x)));
                case "leftRightArrowCallout":
                    return Areas(Share(0, 50, 12, 25, 12, 37.5, 25, 37.5, 25, 0, 75, 0, 75, 37.5, 88, 37.5, 88, 25, 100, 50, 88, 75, 88, 62.5, 75, 62.5, 75, 100, 25, 100, 25, 62.5, 12, 62.5, 12, 75));
                case "upDownArrowCallout":
                    return Areas(Share(50, 0, 75, 12, 62.5, 12, 62.5, 25, 100, 25, 100, 75, 62.5, 75, 62.5, 88, 75, 88, 50, 100, 25, 88, 37.5, 88, 37.5, 75, 0, 75, 0, 25, 37.5, 25, 37.5, 12, 25, 12));
                case "swooshArrow":
                    return Areas($"M0 {N(h)}Q{X(25)} {Y(30)} {X(72)} {Y(17)}L{X(70)} 0L{N(w)} {Y(24)}L{X(76)} {Y(55)}L{X(74)} {Y(37)}Q{X(35)} {Y(48)} 0 {N(h)}Z");
                case "circularArrow":
                    return Areas(Band(w / 2, h / 2, w * 0.375, h * 0.375, s * 0.125, 180, 210));
                case "leftCircularArrow":
                    return Areas(Band(w / 2, h / 2, w * 0.375, h * 0.375, s * 0.125, 0, -210));
                case "leftRightCircularArrow":
                    return Areas(Band(w / 2, h / 2, w * 0.375, h * 0.375, s * 0.125, 160, 220, true));
                case "curvedRightArrow":
                    return Areas(Band(w, h * 0.42, w * 0.82, h * 0.3, s * 0.18, 270, -180));
                case "curvedLeftArrow":
                    return Areas(Band(0, h * 0.42, w * 0.82, h * 0.3, s * 0.18, 270, 180));
                case "curvedDownArrow":
                    return Areas(Band(w * 0.42, h, w * 0.3, h * 0.82, s * 0.18, 180, 180));
                case "curvedUpArrow":
                    return Areas(Band(w * 0.42, 0, w * 0.3, h * 0.82, s * 0.18, 180, -180));

                case "ribbon":
                case "ellipseRibbon":
                    return Areas(Share(0, 0, 25, 0, 25, 83, 0, 83, 12.5, 41.5), Share(75, 0, 100, 0, 87.5, 41.5, 100, 83, 75, 83), Box(18, 17, 64, 83));
                case "ribbon2":
                case "ellipseRibbon2":
                    return Areas(Share(0, 17, 25, 17, 25, 100, 0, 100, 12.5, 58.5), Share(75, 17, 100, 17, 87.5, 58.5, 100, 100, 75, 100), Box(18, 0, 64, 83));
                case "leftRightRibbon":
                    return Areas(Share(0, 42, 18, 0, 18, 17, 55, 17, 55, 33, 82, 33, 82, 16, 100, 58, 82, 100, 82, 83, 45, 83, 45, 67, 18, 67, 18, 84));
                case "horizontalScroll":
                    {
                        var d = V("adj", 12500) * s;

                        return
                        [
                            new Outline(Rounded(0, d, w - d, h - d, d / 2)), new Outline(Rounded(d, d, w - d, h - 2 * d, d / 2)),
                            new Outline(Ellipse(w - 2 * d, 0, 2 * d, 2 * d)), new Outline(Ellipse(0, h - 2 * d, d, d))
                        ];
                    }

                case "verticalScroll":
                    {
                        var d = V("adj", 12500) * s;

                        return
                        [
                            new Outline(Rounded(d, 0, w - 2 * d, h - d, d / 2)), new Outline(Rounded(d, d, w - 2 * d, h - d, d / 2)),
                            new Outline(Ellipse(w - 2 * d, 0, 2 * d, 2 * d)), new Outline(Ellipse(0, h - 2 * d, 2 * d, 2 * d))
                        ];
                    }

                case "callout1":
                    return Leader(2, false, false);
                case "callout2":
                    return Leader(3, false, false);
                case "callout3":
                    return Leader(4, false, false);
                case "borderCallout1":
                    return Leader(2, true, false);
                case "borderCallout2":
                    return Leader(3, true, false);
                case "borderCallout3":
                    return Leader(4, true, false);
                case "accentCallout1":
                    return Leader(2, false, true);
                case "accentCallout2":
                    return Leader(3, false, true);
                case "accentCallout3":
                    return Leader(4, false, true);
                case "accentBorderCallout1":
                    return Leader(2, true, true);
                case "accentBorderCallout2":
                    return Leader(3, true, true);
                case "accentBorderCallout3":
                    return Leader(4, true, true);

                case "actionButtonBlank":
                    return Button();
                case "actionButtonBackPrevious":
                    return Button(Sign(0, 50, 100, 0, 100, 100));
                case "actionButtonForwardNext":
                    return Button(Sign(0, 0, 100, 50, 0, 100));
                case "actionButtonBeginning":
                    return Button(Sign(0, 0, 15, 0, 15, 100, 0, 100), Sign(20, 50, 100, 0, 100, 100));
                case "actionButtonEnd":
                    return Button(Sign(0, 0, 80, 50, 0, 100), Sign(85, 0, 100, 0, 100, 100, 85, 100));
                case "actionButtonHome":
                    return Button(Sign(50, 0, 100, 50, 85, 50, 85, 100, 15, 100, 15, 50, 0, 50));
                case "actionButtonDocument":
                    return Button(Sign(15, 0, 60, 0, 85, 25, 85, 100, 15, 100));
                case "actionButtonReturn":
                    return Button(Sign(50, 25, 75, 0, 100, 25, 85, 25, 85, 75, 60, 100, 30, 100, 0, 75, 0, 40, 20, 40, 20, 70, 35, 80, 55, 80, 65, 70, 65, 25));
                case "actionButtonMovie":
                    return Button(Sign(0, 25, 65, 25, 65, 42, 100, 25, 100, 75, 65, 58, 65, 75, 0, 75));
                case "actionButtonSound":
                    return Button(Sign(0, 35, 25, 35, 60, 0, 60, 100, 25, 65, 0, 65), Line($"M{X(58)} {Y(38)}L{X(72)} {Y(28)}M{X(58)} {Y(50)}L{X(74)} {Y(50)}M{X(58)} {Y(62)}L{X(72)} {Y(72)}"));
                case "actionButtonHelp":
                    return Button(Line($"M{X(38)} {Y(38)}C{X(38)} {Y(16)} {X(64)} {Y(16)} {X(62)} {Y(36)}C{X(62)} {Y(50)} {X(50)} {Y(48)} {X(50)} {Y(65)}"), new Outline(Round(46, 74, 8, 8)));
                case "actionButtonInformation":
                    return Button(Sign(38, 38, 62, 38, 62, 85, 70, 85, 70, 100, 30, 100, 30, 85, 38, 85), Sign(38, 5, 62, 5, 62, 25, 38, 25));

                default:
                    return Areas(Rectangle(0, 0, w, h));
            }
        }

        /// <summary>
        /// Turns the direction of a path of arcs around, so that it cuts a hole.
        /// </summary>
        /// <param name="arc">The path data: a move followed by arcs and a close.</param>
        /// <returns>The path data running backwards.</returns>
        private static string Reverse(string arc)
        {
            var parts = arc.TrimStart('M').TrimEnd('Z').Split('A');
            var points = new List<string> { parts[0] };
            var radii = string.Empty;

            foreach (var part in parts.Skip(1))
            {
                var fields = part.Split(' ');
                radii = fields[0] + " " + fields[1];
                points.Add(fields[5] + " " + fields[6]);
            }

            points.Reverse();

            return "M" + points[0] + string.Concat(points.Skip(1).Select(x => $"A{radii} 0 0 0 {x}")) + "Z";
        }
    }
}
