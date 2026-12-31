using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// The formats the text of a shape starts from.
    /// </summary>
    /// <param name="Lists">The elements that hold the formats of the list levels, the nearest first.</param>
    /// <param name="Bodies">The properties of the text box, the nearest first.</param>
    /// <param name="Color">The colour the shape asks for, or null.</param>
    /// <param name="Bold">Whether the text is bold unless it says otherwise.</param>
    internal sealed record DrawingTextStyle(IReadOnlyList<XElement> Lists, IReadOnlyList<XElement> Bodies, OfficeColor? Color = null, bool Bold = false);

    /// <summary>
    /// Renders the texts and tables of drawings: paragraphs with their levels, bullets and
    /// numbers, and runs with their fonts and colours.
    /// </summary>
    /// <param name="scene">What the text refers to.</param>
    internal sealed class DrawingText(DrawingScene scene)
    {
        /// <summary>
        /// The pixels of a point.
        /// </summary>
        private const double PointsToPixels = 96.0 / 72;

        /// <summary>
        /// Renders the text of a shape.
        /// </summary>
        /// <param name="body">The text body, or null.</param>
        /// <param name="style">The formats it starts from.</param>
        /// <param name="width">The width of the box in pixels.</param>
        /// <param name="height">The height of the box in pixels.</param>
        /// <returns>The element, or <see langword="null"/> for an empty text.</returns>
        public XElement Box(XElement body, DrawingTextStyle style, double width, double height)
        {
            if (body is null || !HasContent(body))
            {
                return null;
            }

            var bodies = new[] { OfficePackage.Child(body, "bodyPr") }.Concat(style.Bodies).Where(x => x is not null).ToList();
            string Find(string name) => bodies.Select(x => OfficePackage.Attribute(x, name)).FirstOrDefault(x => x is not null);
            double Inset(string name, double fallback) => (OfficePackage.Number(Find(name)) ?? fallback) / OfficeMarkup.EmuPerPixel;

            var direction = Find("vert");
            var turned = direction is "vert" or "vert270" or "eaVert" or "wordArtVert";
            var (w, h) = turned ? (height, width) : (width, height);
            var padding = $"{OfficeMarkup.Pixels(Inset("tIns", 45720))} {OfficeMarkup.Pixels(Inset("rIns", 91440))} {OfficeMarkup.Pixels(Inset("bIns", 45720))} {OfficeMarkup.Pixels(Inset("lIns", 91440))}";

            if (turned)
            {
                padding = $"{OfficeMarkup.Pixels(Inset("rIns", 91440))} {OfficeMarkup.Pixels(Inset("bIns", 45720))} {OfficeMarkup.Pixels(Inset("lIns", 91440))} {OfficeMarkup.Pixels(Inset("tIns", 45720))}";
            }

            var columns = OfficePackage.Number(Find("numCol")) ?? 1;
            var fit = bodies.Select(x => OfficePackage.Child(x, "normAutofit")).FirstOrDefault(x => x is not null);
            var content = OfficeMarkup.Element("div", OfficeMarkup.Style("width:100%",
                columns > 1 ? $"column-count:{OfficeMarkup.Number(columns)};column-gap:{OfficeMarkup.Pixels(Inset("spcCol", 0))};height:100%;column-fill:auto" : null,
                Find("wrap") == "none" ? "white-space:pre" : null));
            content.Add(Paragraphs(body, style, OfficeTheme.Percent(OfficePackage.Attribute(fit, "fontScale")) ?? 1, OfficeTheme.Percent(OfficePackage.Attribute(fit, "lnSpcReduction")) ?? 0));

            var box = OfficeMarkup.Element("div", OfficeMarkup.Style("display:flex;flex-direction:column;box-sizing:border-box;overflow:visible",
                "width:" + OfficeMarkup.Pixels(w), "height:" + OfficeMarkup.Pixels(h), "padding:" + padding,
                "justify-content:" + (Find("anchor") switch { "ctr" => "center", "b" => "flex-end", _ => "flex-start" }),
                Find("wrap") == "none" ? "align-items:center" : null), content);
            var host = OfficeMarkup.Draw("foreignObject", ("width", OfficeMarkup.Number(w)), ("height", OfficeMarkup.Number(h)), ("overflow", "visible"),
                ("transform", !turned ? null : direction == "vert270" ? $"translate(0 {OfficeMarkup.Number(height)}) rotate(-90)" : $"translate({OfficeMarkup.Number(width)} 0) rotate(90)"));
            host.Add(box);

            return host;
        }

        /// <summary>
        /// Renders a table.
        /// </summary>
        /// <param name="table">The table.</param>
        /// <param name="lists">The formats of the list levels, the nearest first.</param>
        /// <param name="styles">The part with the table styles, or null.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <param name="paint">Returns the paint of a fill as CSS, or null.</param>
        /// <returns>The element.</returns>
        public XElement Table(XElement table, IReadOnlyList<XElement> lists, XElement styles, double width, double height, Func<XElement, OfficeColor?> paint)
        {
            var properties = OfficePackage.Child(table, "tblPr");
            var id = OfficePackage.Child(properties, "tableStyleId")?.Value;
            var style = OfficePackage.Children(styles, "tblStyle").FirstOrDefault(x => OfficePackage.Attribute(x, "styleId") == id);
            bool Set(string name) => OfficePackage.Attribute(properties, name) is "1" or "true";
            var rows = OfficePackage.Children(table, "tr").ToList();
            var columns = OfficePackage.Children(OfficePackage.Child(table, "tblGrid"), "gridCol").Select(x => (OfficePackage.Number(x, "w") ?? 0) / OfficeMarkup.EmuPerPixel).ToList();
            var body = OfficeMarkup.Element("tbody", null);

            for (var row = 0; row < rows.Count; row++)
            {
                var line = OfficeMarkup.Element("tr", "height:" + OfficeMarkup.Pixels((OfficePackage.Number(rows[row], "h") ?? 0) / OfficeMarkup.EmuPerPixel));
                var cells = OfficePackage.Children(rows[row], "tc").ToList();

                for (var column = 0; column < cells.Count; column++)
                {
                    var cell = cells[column];

                    if (OfficePackage.Attribute(cell, "hMerge") is "1" or "true" || OfficePackage.Attribute(cell, "vMerge") is "1" or "true")
                    {
                        continue;
                    }

                    // the parts of the style that reach the cell, the strongest first
                    var band = row - (Set("firstRow") ? 1 : 0);
                    var parts = new[]
                    {
                        Set("firstRow") && row == 0 ? "firstRow" : null,
                        Set("lastRow") && row == rows.Count - 1 ? "lastRow" : null,
                        Set("firstCol") && column == 0 ? "firstCol" : null,
                        Set("lastCol") && column == cells.Count - 1 ? "lastCol" : null,
                        Set("bandRow") && band >= 0 ? band % 2 == 0 ? "band1H" : "band2H" : null,
                        Set("bandCol") ? column % 2 == 0 ? "band1V" : "band2V" : null,
                        "wholeTbl"
                    }.Where(x => x is not null).Select(x => (Name: x, Node: OfficePackage.Child(style, x))).ToList();
                    line.Add(Cell(cell, parts, style is null && id is not null, lists, paint, (row, column, rows.Count, cells.Count)));
                }

                body.Add(line);
            }

            var element = OfficeMarkup.Element("table", $"border-collapse:collapse;table-layout:fixed;width:{OfficeMarkup.Pixels(columns.Sum() is > 0 and var sum ? sum : width)}",
                new XElement(OfficeMarkup.Html + "colgroup", columns.Select(x => OfficeMarkup.Element("col", "width:" + OfficeMarkup.Pixels(x)))), body);
            var host = OfficeMarkup.Draw("foreignObject", ("width", OfficeMarkup.Number(width)), ("height", OfficeMarkup.Number(height)), ("overflow", "visible"));
            host.Add(element);

            return host;
        }

        /// <summary>
        /// Renders a cell of a table.
        /// </summary>
        /// <param name="cell">The cell.</param>
        /// <param name="parts">The parts of the table style that reach it, the strongest first.</param>
        /// <param name="builtIn">Whether the file names a style without describing it.</param>
        /// <param name="lists">The formats of the list levels, the nearest first.</param>
        /// <param name="paint">Returns the colour of a fill, or null.</param>
        /// <param name="at">The position of the cell and the size of the table.</param>
        /// <returns>The element.</returns>
        private XElement Cell(XElement cell, List<(string Name, XElement Node)> parts, bool builtIn, IReadOnlyList<XElement> lists, Func<XElement, OfficeColor?> paint, (int Row, int Column, int Rows, int Columns) at)
        {
            var properties = OfficePackage.Child(cell, "tcPr");
            double Margin(string name, double fallback) => (OfficePackage.Number(properties, name) ?? fallback) / OfficeMarkup.EmuPerPixel;
            var none = OfficePackage.Child(properties, "noFill") is not null;
            var fill = none ? null : paint(properties) ?? parts.Select(x => paint(OfficePackage.Child(x.Node, "tcStyle", "fill"))).FirstOrDefault(x => x is not null);
            var color = parts.Select(x => scene.Theme.Color(OfficePackage.Child(x.Node, "tcTxStyle"))).FirstOrDefault(x => x is not null);
            var bold = parts.Any(x => OfficePackage.Attribute(OfficePackage.Child(x.Node, "tcTxStyle"), "b") == "on");

            if (builtIn)
            {
                // PowerPoint's own default style is only named: accent head, light bands
                var accent = scene.Theme.Accent(0);
                var head = parts[0].Name is "firstRow" or "lastRow" or "firstCol" or "lastCol";
                fill ??= none ? null : head ? accent : accent.Blend(parts[0].Name == "band1H" ? 0.4 : 0.2, 1);
                color ??= head ? scene.Theme.Color("bg1") : null;
                bold |= head;
            }

            string Border(string side, string outer, string inner, bool edge)
            {
                var line = OfficePackage.Child(properties, side)
                    ?? parts.Select(x => OfficePackage.Child(x.Node, "tcStyle", "tcBdr", edge ? outer : inner, "ln")).FirstOrDefault(x => x is not null);

                if (line is null)
                {
                    return builtIn ? "1px solid " + (scene.Theme.Color("bg1") ?? OfficeColor.White).ToCss() : null;
                }

                var stroke = scene.Theme.Color(OfficePackage.Child(line, "solidFill"));

                return stroke is null ? "none" : $"{OfficeMarkup.Pixels(Math.Max(1, (OfficePackage.Number(line, "w") ?? 12700) / OfficeMarkup.EmuPerPixel))} {(OfficePackage.Value(OfficePackage.Child(line, "prstDash")) is null or "solid" ? "solid" : "dashed")} {stroke.Value.ToCss()}";
            }

            static string Side(string name, string value) => value is null ? null : $"border-{name}:{value}";
            var element = OfficeMarkup.Element("td", OfficeMarkup.Style(
                $"padding:{OfficeMarkup.Pixels(Margin("marT", 45720))} {OfficeMarkup.Pixels(Margin("marR", 91440))} {OfficeMarkup.Pixels(Margin("marB", 45720))} {OfficeMarkup.Pixels(Margin("marL", 91440))}",
                fill is null ? null : "background:" + fill.Value.ToCss(),
                "vertical-align:" + (OfficePackage.Attribute(properties, "anchor") switch { "ctr" => "middle", "b" => "bottom", _ => "top" }),
                Side("top", Border("lnT", "top", "insideH", at.Row == 0)),
                Side("bottom", Border("lnB", "bottom", "insideH", at.Row == at.Rows - 1)),
                Side("left", Border("lnL", "left", "insideV", at.Column == 0)),
                Side("right", Border("lnR", "right", "insideV", at.Column == at.Columns - 1))));

            foreach (var (name, target) in new[] { ("gridSpan", "colspan"), ("rowSpan", "rowspan") })
            {
                if (OfficePackage.Number(cell, name) is > 1 and < 1000 and var span)
                {
                    element.SetAttributeValue(target, OfficeMarkup.Number(span));
                }
            }

            element.Add(Paragraphs(OfficePackage.Child(cell, "txBody"), new DrawingTextStyle(lists, [], color, bold), 1, 0));

            return element;
        }

        /// <summary>
        /// Renders the paragraphs of a text body.
        /// </summary>
        /// <param name="body">The text body, or null.</param>
        /// <param name="style">The formats it starts from.</param>
        /// <param name="scale">The share the fonts are shrunk to.</param>
        /// <param name="reduction">The share the line spacing is reduced by.</param>
        /// <returns>The paragraphs.</returns>
        private List<XElement> Paragraphs(XElement body, DrawingTextStyle style, double scale, double reduction)
        {
            var lists = new[] { OfficePackage.Child(body, "lstStyle") }.Concat(style.Lists).Where(x => x is not null).ToList();
            var counters = new Dictionary<int, (string Type, int Number)>();
            var paragraphs = new List<XElement>();

            foreach (var paragraph in OfficePackage.Children(body, "p"))
            {
                var own = OfficePackage.Child(paragraph, "pPr");
                var level = (int)Math.Clamp(OfficePackage.Number(own, "lvl") ?? 0, 0, 8);
                var name = $"lvl{(level + 1).ToString(CultureInfo.InvariantCulture)}pPr";
                var formats = new[] { own }.Concat(lists.Select(x => OfficePackage.Child(x, name))).Where(x => x is not null).ToList();
                var defaults = formats.Select(x => OfficePackage.Child(x, "defRPr")).Where(x => x is not null).ToList();
                string Find(string attribute) => formats.Select(x => OfficePackage.Attribute(x, attribute)).FirstOrDefault(x => x is not null);
                XElement First(params string[] names) => formats.SelectMany(x => x.Elements()).FirstOrDefault(x => names.Contains(x.Name.LocalName));

                var runs = Content(paragraph).ToList();
                var lead = OfficePackage.Child(runs.FirstOrDefault(x => x.Name.LocalName is "r" or "fld") ?? paragraph, "rPr") ?? OfficePackage.Child(paragraph, "endParaRPr");
                var size = Size(lead, defaults) * scale;
                var font = Font(lead, defaults);
                var (left, indent) = ((OfficePackage.Number(Find("marL")) ?? 0) / OfficeMarkup.EmuPerPixel, (OfficePackage.Number(Find("indent")) ?? 0) / OfficeMarkup.EmuPerPixel);
                var spacing = First("lnSpc");
                var line = OfficePackage.Child(spacing, "spcPts") is { } points
                    ? OfficeMarkup.Pixels((OfficePackage.Number(points, "val") ?? 0) / 100 * PointsToPixels)
                    : OfficeMarkup.Number(Math.Max(0.5, (OfficeTheme.Percent(OfficePackage.Value(OfficePackage.Child(spacing, "spcPct"))) ?? 1) - reduction) * OfficeMarkup.LineHeight(font));

                double Gap(XElement gap) => OfficePackage.Child(gap, "spcPts") is { } exact
                    ? (OfficePackage.Number(exact, "val") ?? 0) / 100 * PointsToPixels * scale
                    : (OfficeTheme.Percent(OfficePackage.Value(OfficePackage.Child(gap, "spcPct"))) ?? 0) * size * 1.2;

                var element = OfficeMarkup.Element("div", OfficeMarkup.Style(
                    "text-align:" + (Find("algn") switch { "ctr" => "center", "r" => "right", "just" or "dist" => "justify", _ => Find("rtl") == "1" ? "right" : "left" }),
                    Find("rtl") == "1" ? "direction:rtl" : null,
                    left > 0 ? "padding-left:" + OfficeMarkup.Pixels(left) : null,
                    indent != 0 ? "text-indent:" + OfficeMarkup.Pixels(Math.Max(indent, -left)) : null,
                    paragraphs.Count > 0 && Gap(First("spcBef")) is > 0 and var before ? "padding-top:" + OfficeMarkup.Pixels(before) : null,
                    Gap(First("spcAft")) is > 0 and var after ? "padding-bottom:" + OfficeMarkup.Pixels(after) : null,
                    "line-height:" + line,
                    "font-size:" + OfficeMarkup.Pixels(size),
                    OfficeMarkup.FontFamily(font) is { } family ? "font-family:" + family : null));
                var visible = runs.Any(x => x.Name.LocalName is "m" or "oMath" or "oMathPara" || !string.IsNullOrEmpty(OfficePackage.Child(x, "t")?.Value));
                (string Text, bool Symbol) bullet = visible ? Bullet(First("buNone", "buChar", "buAutoNum", "buBlip"), level, counters) : (null, false);

                if (bullet.Text is not null)
                {
                    var face = OfficePackage.Attribute(First("buFont", "buFontTx"), "typeface");
                    var color = scene.Theme.Color(First("buClr", "buClrTx")) ?? Color(lead, defaults, style.Color);
                    var ratio = OfficeTheme.Percent(OfficePackage.Value(First("buSzPct", "buSzTx", "buSzPts"))) is { } share and > 0.2 and < 5 ? share : 1;
                    element.Add(OfficeMarkup.Element("span", OfficeMarkup.Style("display:inline-block;text-indent:0;white-space:pre",
                        "min-width:" + OfficeMarkup.Pixels(Math.Max(0, Math.Min(-indent, left))),
                        "color:" + color.ToCss(), ratio == 1 ? null : "font-size:" + OfficeMarkup.Number(ratio) + "em"),
                        bullet.Symbol ? OfficeMarkup.Symbols(face, bullet.Text) : bullet.Text));
                }

                foreach (var run in runs)
                {
                    element.Add(Run(run, defaults, style, scale));
                }

                if (!visible)
                {
                    element.Add(OfficeMarkup.Element("br", null));
                }

                paragraphs.Add(element);
            }

            return paragraphs;
        }

        /// <summary>
        /// Lists the runs of a paragraph, resolving content written for several versions.
        /// </summary>
        /// <param name="node">The paragraph or a branch of it.</param>
        /// <returns>The runs, breaks, fields and formulas.</returns>
        private static IEnumerable<XElement> Content(XElement node)
        {
            foreach (var child in node?.Elements() ?? [])
            {
                if (child.Name.LocalName == "AlternateContent")
                {
                    foreach (var inner in Content(OfficePackage.Alternative(child)))
                    {
                        yield return inner;
                    }
                }
                else if (child.Name.LocalName is "r" or "br" or "fld" or "m" or "oMath" or "oMathPara")
                {
                    yield return child;
                }
            }
        }

        /// <summary>
        /// Renders a run.
        /// </summary>
        /// <param name="run">The run, break, field or formula.</param>
        /// <param name="defaults">The formats of its paragraph, the nearest first.</param>
        /// <param name="style">The formats of the text.</param>
        /// <param name="scale">The share the fonts are shrunk to.</param>
        /// <returns>The element.</returns>
        private XElement Run(XElement run, List<XElement> defaults, DrawingTextStyle style, double scale)
        {
            if (run.Name.LocalName == "br")
            {
                return OfficeMarkup.Element("br", null);
            }

            if (run.Name.LocalName is "m" or "oMath" or "oMathPara")
            {
                return OfficeMath.Render(run);
            }

            var own = OfficePackage.Child(run, "rPr");
            var formats = new[] { own }.Concat(defaults).Where(x => x is not null).ToList();
            string Find(string attribute) => formats.Select(x => OfficePackage.Attribute(x, attribute)).FirstOrDefault(x => x is not null);
            var link = OfficePackage.Child(own, "hlinkClick") is not null;
            var font = Font(own, defaults);
            var color = link && OfficePackage.Child(own, "solidFill") is null ? scene.Theme.Color("hlink") ?? OfficeColor.Black : Color(own, defaults, style.Color);
            var shift = OfficeTheme.Percent(Find("baseline")) ?? 0;
            var size = Size(own, defaults) * scale * (shift == 0 ? 1 : 0.66);
            var decoration = string.Join(' ', new[] { link || Find("u") is not (null or "none") ? "underline" : null, Find("strike") is not (null or "noStrike") ? "line-through" : null }.Where(x => x is not null));
            var bold = Find("b") is { } weight ? weight is "1" or "true" : style.Bold;
            var text = OfficePackage.Child(run, "t")?.Value ?? string.Empty;
            var symbol = OfficePackage.Attribute(formats.Select(x => OfficePackage.Child(x, "sym")).FirstOrDefault(x => x is not null), "typeface");
            text = OfficeMarkup.Symbols(font, text.Any(x => x is >= '\uF000' and <= '\uF0FF') ? OfficeMarkup.Symbols(symbol, text) : text);

            return OfficeMarkup.Element("span", OfficeMarkup.Style(
                "font-size:" + OfficeMarkup.Pixels(size),
                OfficeMarkup.FontFamily(font) is { } family ? "font-family:" + family : null,
                "color:" + color.ToCss(),
                bold ? "font-weight:bold" : OfficeMarkup.FontWeight(font),
                Find("i") is "1" or "true" ? "font-style:italic" : null,
                decoration.Length > 0 ? "text-decoration:" + decoration : null,
                shift == 0 ? null : $"vertical-align:{OfficeMarkup.Number(shift * 100)}%;line-height:0",
                Find("cap") switch { "all" => "text-transform:uppercase", "small" => "font-variant:small-caps", _ => null },
                OfficePackage.Number(Find("spc")) is { } spacing and not 0 ? "letter-spacing:" + OfficeMarkup.Pixels(spacing / 100 * PointsToPixels) : null,
                scene.Theme.Color(OfficePackage.Child(own, "highlight")) is { } marked ? "background:" + marked.ToCss() : null), text);
        }

        /// <summary>
        /// Returns the bullet or number of a paragraph.
        /// </summary>
        /// <param name="format">The bullet format, or null.</param>
        /// <param name="level">The list level.</param>
        /// <param name="counters">The numbers reached so far.</param>
        /// <returns>The text, or null, and whether it is a character of the bullet font.</returns>
        private static (string Text, bool Symbol) Bullet(XElement format, int level, Dictionary<int, (string Type, int Number)> counters)
        {
            foreach (var deeper in counters.Keys.Where(x => x > level).ToList())
            {
                counters.Remove(deeper);
            }

            if (format?.Name.LocalName != "buAutoNum")
            {
                counters.Remove(level);

                return format?.Name.LocalName switch { "buChar" => (OfficePackage.Attribute(format, "char"), true), "buBlip" => ("•", false), _ => (null, false) };
            }

            var type = OfficePackage.Attribute(format, "type") ?? "arabicPeriod";
            var number = counters.TryGetValue(level, out var last) && last.Type == type ? last.Number + 1 : (int)(OfficePackage.Number(format, "startAt") ?? 1);
            counters[level] = (type, number);
            var text = OfficeNumber.Format(number, type switch
            {
                _ when type.StartsWith("alphaLc", StringComparison.Ordinal) => "lowerLetter",
                _ when type.StartsWith("alphaUc", StringComparison.Ordinal) => "upperLetter",
                _ when type.StartsWith("romanLc", StringComparison.Ordinal) => "lowerRoman",
                _ when type.StartsWith("romanUc", StringComparison.Ordinal) => "upperRoman",
                _ => "decimal"
            });

            return (type switch
            {
                _ when type.EndsWith("ParenBoth", StringComparison.Ordinal) => $"({text})",
                _ when type.EndsWith("ParenR", StringComparison.Ordinal) => $"{text})",
                _ when type.EndsWith("Period", StringComparison.Ordinal) => $"{text}.",
                _ => text
            } + " ", false);
        }

        /// <summary>
        /// Determines whether a text body holds anything to show.
        /// </summary>
        /// <param name="body">The text body.</param>
        /// <returns><see langword="true"/> when it does.</returns>
        private static bool HasContent(XElement body)
        {
            return OfficePackage.Named(body, "t").Any(x => x.Value.Length > 0);
        }

        /// <summary>
        /// Returns the font size of a run.
        /// </summary>
        /// <param name="own">Its properties, or null.</param>
        /// <param name="defaults">The formats of its paragraph, the nearest first.</param>
        /// <returns>The size in pixels.</returns>
        private static double Size(XElement own, List<XElement> defaults)
        {
            return (OfficePackage.Number(own, "sz") ?? defaults.Select(x => OfficePackage.Number(x, "sz")).FirstOrDefault(x => x is not null) ?? 1800) / 100 * PointsToPixels;
        }

        /// <summary>
        /// Returns the font of a run.
        /// </summary>
        /// <param name="own">Its properties, or null.</param>
        /// <param name="defaults">The formats of its paragraph, the nearest first.</param>
        /// <returns>The font, or <see langword="null"/>.</returns>
        private string Font(XElement own, List<XElement> defaults)
        {
            return scene.Theme.Font(new[] { own }.Concat(defaults).Select(x => OfficePackage.Attribute(OfficePackage.Child(x, "latin"), "typeface")).FirstOrDefault(x => x is not null) ?? "+mn-lt");
        }

        /// <summary>
        /// Returns the colour of a run.
        /// </summary>
        /// <param name="own">Its properties, or null.</param>
        /// <param name="defaults">The formats of its paragraph, the nearest first.</param>
        /// <param name="shape">The colour the shape asks for, or null.</param>
        /// <returns>The colour.</returns>
        private OfficeColor Color(XElement own, List<XElement> defaults, OfficeColor? shape)
        {
            OfficeColor? Read(XElement node) => scene.Theme.Color(OfficePackage.Child(node, "solidFill"))
                ?? scene.Theme.Color(OfficePackage.Child(node, "gradFill", "gsLst", "gs"));

            return Read(own) ?? shape ?? defaults.Select(Read).FirstOrDefault(x => x is not null) ?? scene.Theme.Color("tx1") ?? OfficeColor.Black;
        }
    }
}
