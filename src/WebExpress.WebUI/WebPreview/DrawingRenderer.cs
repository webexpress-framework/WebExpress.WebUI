using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// What a drawing refers to: the part it stands in, the design, and what its text and its
    /// placeholders mean in the kind of document.
    /// </summary>
    internal sealed class DrawingScene
    {
        /// <summary>
        /// Gets the part whose references the drawing uses.
        /// </summary>
        public string Part { get; init; }

        /// <summary>
        /// Gets the design.
        /// </summary>
        public OfficeTheme Theme { get; init; }

        /// <summary>
        /// Gets the shapes a shape inherits from, the nearest first.
        /// </summary>
        public Func<XElement, IReadOnlyList<XElement>> Ancestors { get; init; } = _ => [];

        /// <summary>
        /// Gets the rendering of the text of a shape for a width and height, given the colour
        /// the style of the shape asks for; null for no text.
        /// </summary>
        public Func<XElement, double, double, OfficeColor?, XElement> Text { get; init; } = (_, _, _, _) => null;

        /// <summary>
        /// Gets the rendering of a table of a drawing.
        /// </summary>
        public Func<XElement, double, double, XElement> Table { get; init; } = (_, _, _) => null;

        /// <summary>
        /// Gets the fill of the background, for shapes that show it.
        /// </summary>
        public string Background { get; init; }
    }

    /// <summary>
    /// Renders the drawings office documents share - shapes, groups, connectors, pictures,
    /// diagrams and charts - as SVG.
    /// </summary>
    /// <param name="package">The archive of the document.</param>
    internal sealed class DrawingRenderer(OfficePackage package)
    {
        /// <summary>
        /// The deepest nesting of groups.
        /// </summary>
        private const int MaxDepth = 32;

        /// <summary>
        /// Whether a diagram is being drawn. Its drawing is a part of its own, so a part that names
        /// itself would be followed without end; no office program nests diagrams.
        /// </summary>
        private bool _diagram;

        /// <summary>
        /// The most all pictures may take, as each goes into the page.
        /// </summary>
        private const int MaxPictureBytes = 40 * 1024 * 1024;

        /// <summary>
        /// How the coordinates of a group lie on the page.
        /// </summary>
        /// <param name="ScaleX">The horizontal scale.</param>
        /// <param name="ScaleY">The vertical scale.</param>
        /// <param name="X">The horizontal offset in pixels.</param>
        /// <param name="Y">The vertical offset in pixels.</param>
        private readonly record struct Placement(double ScaleX, double ScaleY, double X, double Y);

        /// <summary>
        /// The gradients, pictures and markers the drawings refer to.
        /// </summary>
        private readonly List<XElement> _definitions = [];

        /// <summary>
        /// The id of each picture by its part; null for one that cannot be shown.
        /// </summary>
        private readonly Dictionary<string, string> _pictures = [];

        /// <summary>
        /// The bytes of the pictures taken so far.
        /// </summary>
        private long _pictureBytes;

        /// <summary>
        /// The number of the ids given so far.
        /// </summary>
        private int _ids;

        /// <summary>
        /// Returns the element that holds everything the drawings refer to. It takes no room, but
        /// is not hidden, as a hidden gradient paints nothing.
        /// </summary>
        /// <returns>The element.</returns>
        public XElement Definitions()
        {
            var host = OfficeMarkup.Draw("svg", ("width", "0"), ("height", "0"), ("style", "position:absolute"), ("aria-hidden", "true"));
            host.Add(new XElement(OfficeMarkup.Svg + "defs", _definitions));

            return host;
        }

        /// <summary>
        /// Renders the shapes of a tree in the pixels of the page.
        /// </summary>
        /// <param name="tree">The shape tree.</param>
        /// <param name="scene">What the shapes refer to.</param>
        /// <param name="show">Whether a shape is drawn, or null for all.</param>
        /// <returns>The elements in the order they lie on each other.</returns>
        public IEnumerable<XElement> Tree(XElement tree, DrawingScene scene, Func<XElement, bool> show = null)
        {
            var place = new Placement(1, 1, 0, 0);

            return (tree?.Elements() ?? []).Where(x => show is null || show(x)).SelectMany(x => Node(x, scene, place, null, 0)).ToList();
        }

        /// <summary>
        /// Renders the content of a graphic frame of a given size: a picture, shape, group,
        /// chart, diagram or table.
        /// </summary>
        /// <param name="data">The graphicData element, or null.</param>
        /// <param name="scene">What the content refers to.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <returns>The elements.</returns>
        public IEnumerable<XElement> Graphic(XElement data, DrawingScene scene, double width, double height)
        {
            foreach (var node in data?.Elements() ?? [])
            {
                switch (node.Name.LocalName)
                {
                    case "chart":
                        if (package.Target(scene.Part, OfficePackage.Reference(node, "id")) is { } chart)
                        {
                            yield return ChartRenderer.Render(package.Xml(chart), scene.Theme, width, height);
                        }

                        break;
                    case "relIds":
                        foreach (var element in Diagram(node, scene))
                        {
                            yield return element;
                        }

                        break;
                    case "tbl":
                        if (scene.Table(node, width, height) is { } table)
                        {
                            yield return table;
                        }

                        break;
                    case "oleObj":
                    case "AlternateContent":
                        // an embedded object shows the picture its program left
                        var picture = OfficePackage.Named(OfficePackage.Alternative(node) ?? node, "pic").FirstOrDefault();

                        if (picture is not null)
                        {
                            yield return Picture(picture, scene, width, height);
                        }

                        break;
                    case "pic":
                        yield return Picture(node, scene, width, height);
                        break;
                    case "wsp" or "wgp" or "wpc" or "sp" or "grpSp":
                        foreach (var element in Sized(node, scene, width, height))
                        {
                            yield return element;
                        }

                        break;
                }
            }
        }

        /// <summary>
        /// Shows a picture part stretched over an area.
        /// </summary>
        /// <param name="part">The part, or null.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <param name="crop">The element that names the cropped edges, or null.</param>
        /// <param name="label">The alternative text, or null.</param>
        /// <returns>The element; a dashed box in place of a picture no browser shows.</returns>
        public XElement Image(string part, double width, double height, XElement crop = null, string label = null)
        {
            if (Define(part) is not { } id)
            {
                return Missing(part, width, height);
            }

            double Edge(string name) => OfficeTheme.Percent(OfficePackage.Attribute(crop, name)) ?? 0;
            var (left, top) = (Edge("l"), Edge("t"));
            var (across, down) = (1 - left - Edge("r"), 1 - top - Edge("b"));

            if (across <= 0.001 || down <= 0.001)
            {
                (left, top, across, down) = (0, 0, 1, 1);
            }

            var (w, h) = (width / across, height / down);
            var use = OfficeMarkup.Draw("use", ("href", "#" + id), ("x", N(-left * w)), ("y", N(-top * h)), ("width", N(w)), ("height", N(h)));

            // the frame cuts what lies outside of it
            var frame = OfficeMarkup.Draw("svg", ("width", N(width)), ("height", N(height)), ("overflow", "hidden"), ("role", string.IsNullOrWhiteSpace(label) ? null : "img"), ("aria-label", label));
            frame.Add(use);

            return frame;
        }

        /// <summary>
        /// Builds the paint of a fill.
        /// </summary>
        /// <param name="holder">The element that holds the fill, or null.</param>
        /// <param name="scene">What the fill refers to.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <param name="placeholder">The colour a format of the theme leaves open.</param>
        /// <param name="group">The paint of the group, for a shape that takes it over.</param>
        /// <returns>The paint, or <see langword="null"/> where the holder names no fill.</returns>
        public string Paint(XElement holder, DrawingScene scene, double width, double height, OfficeColor? placeholder = null, string group = null)
        {
            foreach (var fill in holder?.Elements() ?? [])
            {
                switch (fill.Name.LocalName)
                {
                    case "noFill":
                        return "none";
                    case "solidFill":
                        return scene.Theme.Color(fill, placeholder)?.ToCss() ?? "none";
                    case "grpFill":
                        return group ?? "none";
                    case "gradFill":
                        return Gradient(fill, scene.Theme, placeholder);
                    case "pattFill":
                        return Pattern(fill, scene.Theme);
                    case "blipFill":
                        {
                            var id = "d" + (++_ids).ToString(CultureInfo.InvariantCulture);
                            var pattern = OfficeMarkup.Draw("pattern", ("id", id), ("patternUnits", "userSpaceOnUse"), ("width", N(Math.Max(width, 1))), ("height", N(Math.Max(height, 1))));
                            pattern.Add(Fill(fill, scene, width, height, null));
                            _definitions.Add(pattern);

                            return $"url(#{id})";
                        }
                }
            }

            return null;
        }

        /// <summary>
        /// Writes a number of a drawing.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The text.</returns>
        private static string N(double value) => OfficeMarkup.Number(value);

        /// <summary>
        /// Renders a node of a shape tree.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="scene">What it refers to.</param>
        /// <param name="place">Where its group lies.</param>
        /// <param name="group">The paint of its group, or null.</param>
        /// <param name="depth">The nesting.</param>
        /// <returns>The elements.</returns>
        private IEnumerable<XElement> Node(XElement node, DrawingScene scene, Placement place, string group, int depth)
        {
            if (depth > MaxDepth || OfficePackage.Attribute(OfficePackage.Named(node, "cNvPr").FirstOrDefault(), "hidden") is "1" or "true" && node.Name.LocalName != "AlternateContent")
            {
                return [];
            }

            switch (node.Name.LocalName)
            {
                case "sp" or "wsp" or "cxnSp" or "pic" or "graphicFrame":
                    return Placed(node, scene, place, group) is { } element ? [element] : [];
                case "grpSp" or "wgp":
                    return Group(node, scene, place, group, depth);
                case "AlternateContent":
                    return (OfficePackage.Alternative(node)?.Elements() ?? []).SelectMany(x => Node(x, scene, place, group, depth + 1)).ToList();
                default:
                    return [];
            }
        }

        /// <summary>
        /// Renders the shapes of a group. The children are placed one by one instead of scaling
        /// the group, as their texts and lines keep their size.
        /// </summary>
        /// <param name="node">The group.</param>
        /// <param name="scene">What it refers to.</param>
        /// <param name="place">Where the outer group lies.</param>
        /// <param name="paint">The paint of the outer group, or null.</param>
        /// <param name="depth">The nesting.</param>
        /// <returns>The elements.</returns>
        private List<XElement> Group(XElement node, DrawingScene scene, Placement place, string paint, int depth)
        {
            var properties = OfficePackage.Child(node, "grpSpPr");
            var frame = OfficePackage.Child(properties, "xfrm");
            var (x, y, w, h) = Box(frame, place);
            var (cx, cy, cw, ch) = (Emu(frame, "chOff", "x"), Emu(frame, "chOff", "y"), Emu(frame, "chExt", "cx"), Emu(frame, "chExt", "cy"));
            var inner = cw > 0 && ch > 0 && w > 0 && h > 0
                ? new Placement(w / cw, h / ch, x - cx * w / cw, y - cy * h / ch)
                : place;
            var content = node.Elements().SelectMany(child => Node(child, scene, inner, Paint(properties, scene, w, h, null, paint) ?? paint, depth + 1)).ToList();
            var transform = Turn(frame, x, y, w, h);

            if (transform is null || content.Count == 0)
            {
                return content;
            }

            var element = OfficeMarkup.Draw("g", ("transform", transform));
            element.Add(content);

            return [element];
        }

        /// <summary>
        /// Renders a shape, picture or frame at its place.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="scene">What it refers to.</param>
        /// <param name="place">Where its group lies.</param>
        /// <param name="group">The paint of its group, or null.</param>
        /// <returns>The element, or <see langword="null"/> for a node without a place.</returns>
        private XElement Placed(XElement node, DrawingScene scene, Placement place, string group)
        {
            var frame = OfficePackage.Child(node, "xfrm") ?? OfficePackage.Child(node, "spPr", "xfrm")
                ?? scene.Ancestors(node).Select(x => OfficePackage.Child(x, "spPr", "xfrm") ?? OfficePackage.Child(x, "xfrm")).FirstOrDefault(x => x is not null);

            if (frame is null)
            {
                return null;
            }

            var (x, y, w, h) = Box(frame, place);
            var angle = (OfficePackage.Number(frame, "rot") ?? 0) / 60000;
            var element = OfficeMarkup.Draw("g", ("transform", $"translate({N(x)} {N(y)})" + (angle == 0 ? null : $" rotate({N(angle)} {N(w / 2)} {N(h / 2)})")));

            switch (node.Name.LocalName)
            {
                case "pic":
                    element.Add(Flipped(frame, w, h, Picture(node, scene, w, h)));
                    break;
                case "graphicFrame":
                    element.Add(Graphic(OfficePackage.Child(node, "graphic", "graphicData"), scene, w, h));
                    break;
                default:
                    element.Add(Shape(node, scene, frame, w, h, group));
                    break;
            }

            return element;
        }

        /// <summary>
        /// Renders a shape or group that takes the size of the frame around it.
        /// </summary>
        /// <param name="node">The shape, group or canvas.</param>
        /// <param name="scene">What it refers to.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <returns>The elements.</returns>
        private IEnumerable<XElement> Sized(XElement node, DrawingScene scene, double width, double height)
        {
            if (node.Name.LocalName == "wpc")
            {
                return Tree(node, scene);
            }

            if (node.Name.LocalName is "wgp" or "grpSp")
            {
                var frame = OfficePackage.Child(node, "grpSpPr", "xfrm");
                var (x, y) = (Emu(frame, "off", "x"), Emu(frame, "off", "y"));
                var (w, h) = (Emu(frame, "ext", "cx"), Emu(frame, "ext", "cy"));

                return Node(node, scene, new Placement(w > 0 ? width / w : 1, h > 0 ? height / h : 1, w > 0 ? -x * width / w : 0, h > 0 ? -y * height / h : 0), null, 0);
            }

            var own = OfficePackage.Child(node, "spPr", "xfrm");
            var angle = (OfficePackage.Number(own, "rot") ?? 0) / 60000;
            var (cx, cy) = (own is null ? width : Emu(own, "ext", "cx"), own is null ? height : Emu(own, "ext", "cy"));
            var element = OfficeMarkup.Draw("g", ("transform", angle == 0 ? null : $"translate({N((width - cx) / 2)} {N((height - cy) / 2)}) rotate({N(angle)} {N(cx / 2)} {N(cy / 2)})"));
            element.Add(Shape(node, scene, own, angle == 0 ? width : cx, angle == 0 ? height : cy, null));

            return [element];
        }

        /// <summary>
        /// Renders the outline, fill, line and text of a shape.
        /// </summary>
        /// <param name="node">The shape.</param>
        /// <param name="scene">What it refers to.</param>
        /// <param name="frame">Its frame, which may mirror it, or null.</param>
        /// <param name="w">The width in pixels.</param>
        /// <param name="h">The height in pixels.</param>
        /// <param name="group">The paint of its group, or null.</param>
        /// <returns>The elements.</returns>
        private List<XElement> Shape(XElement node, DrawingScene scene, XElement frame, double w, double h, string group)
        {
            var sources = new[] { node }.Concat(scene.Ancestors(node)).Select(x => OfficePackage.Child(x, "spPr")).Where(x => x is not null).ToList();
            var style = OfficePackage.Child(node, "style");
            var geometry = sources.FirstOrDefault(x => OfficePackage.Child(x, "prstGeom") is not null || OfficePackage.Child(x, "custGeom") is not null);
            var reference = OfficePackage.Child(style, "fillRef");
            var paint = OfficePackage.Attribute(node, "useBgFill") is "1" or "true" && scene.Background is not null
                ? scene.Background
                : sources.Select(x => Paint(x, scene, w, h, null, group)).FirstOrDefault(x => x is not null)
                    ?? (scene.Theme.Fill((int)(OfficePackage.Number(reference, "idx") ?? 0)) is { } themed ? Paint(new XElement("fill", themed), scene, w, h, scene.Theme.Color(reference)) : null)
                    ?? "none";
            var line = Stroke(sources.Select(x => OfficePackage.Child(x, "ln")).FirstOrDefault(x => x is not null), OfficePackage.Child(style, "lnRef"), scene.Theme);
            var outline = OfficeMarkup.Draw("g", ("style", Shadow(sources, scene.Theme)));

            foreach (var (data, filled, stroked) in DrawingGeometry.Outlines(geometry, w, h))
            {
                var path = OfficeMarkup.Draw("path", ("d", data), ("fill", filled && node.Name.LocalName != "cxnSp" ? paint : "none"));

                if (stroked)
                {
                    // only a line with two ends has arrows
                    path.Add(data.EndsWith('Z') ? line.Where(x => !x.Name.LocalName.StartsWith("marker", StringComparison.Ordinal)) : line);
                }

                if (OfficePackage.Attribute(path, "fill") != "none" || OfficePackage.Attribute(path, "stroke") is not null)
                {
                    outline.Add(path);
                }
            }

            var elements = new List<XElement>();

            if (outline.HasElements)
            {
                elements.Add(Flipped(frame, w, h, outline));
            }

            var box = OfficePackage.Child(node, "txXfrm");
            var (tx, ty, tw, th) = box is null || frame is null ? TextBox(geometry, w, h)
                : (Emu(box, "off", "x") - Emu(frame, "off", "x"), Emu(box, "off", "y") - Emu(frame, "off", "y"), Emu(box, "ext", "cx"), Emu(box, "ext", "cy"));

            if (scene.Text(node, tw, th, scene.Theme.Color(OfficePackage.Child(style, "fontRef"))) is { } text)
            {
                var host = OfficeMarkup.Draw("g", ("transform", tx == 0 && ty == 0 ? null : $"translate({N(tx)} {N(ty)})"));
                host.Add(text);
                elements.Add(host);
            }

            return elements;
        }

        /// <summary>
        /// Returns the area of a shape its text keeps to.
        /// </summary>
        /// <param name="geometry">The shape properties that name the form, or null.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <returns>The area.</returns>
        private static (double X, double Y, double Width, double Height) TextBox(XElement geometry, double w, double h)
        {
            return OfficePackage.Attribute(OfficePackage.Child(geometry, "prstGeom"), "prst") switch
            {
                "ellipse" or "flowChartConnector" or "wedgeEllipseCallout" => (w * 0.146, h * 0.146, w * 0.708, h * 0.708),
                "diamond" or "flowChartDecision" => (w / 4, h / 4, w / 2, h / 2),
                "triangle" => (w / 4, h / 2, w / 2, h / 2),
                "roundRect" => (Math.Min(w, h) * 0.049, Math.Min(w, h) * 0.049, w - Math.Min(w, h) * 0.098, h - Math.Min(w, h) * 0.098),
                "hexagon" or "octagon" => (w * 0.1, h * 0.1, w * 0.8, h * 0.8),
                "chevron" => (Math.Min(w / 4, h / 2), 0, w - Math.Min(w / 2, h), h),
                "can" => (0, h * 0.2, w, h * 0.8),
                _ => (0, 0, w, h)
            };
        }

        /// <summary>
        /// Renders a picture with its crop, form, line and opacity.
        /// </summary>
        /// <param name="node">The picture.</param>
        /// <param name="scene">What it refers to.</param>
        /// <param name="w">The width in pixels.</param>
        /// <param name="h">The height in pixels.</param>
        /// <returns>The element.</returns>
        private XElement Picture(XElement node, DrawingScene scene, double w, double h)
        {
            var properties = OfficePackage.Child(node, "spPr");
            var element = OfficeMarkup.Draw("g", ("style", Shadow([properties], scene.Theme)));
            var content = OfficeMarkup.Draw("g");
            var outlines = DrawingGeometry.Outlines(properties, w, h);

            if (!DrawingGeometry.IsRectangle(properties))
            {
                var id = "d" + (++_ids).ToString(CultureInfo.InvariantCulture);
                var clip = OfficeMarkup.Draw("clipPath", ("id", id));
                clip.Add(outlines.Where(x => x.Filled).Select(x => OfficeMarkup.Draw("path", ("d", x.Data))));
                _definitions.Add(clip);
                content.SetAttributeValue("clip-path", $"url(#{id})");
            }

            if (Paint(properties, scene, w, h) is { } behind and not "none")
            {
                content.Add(OfficeMarkup.Draw("rect", ("width", N(w)), ("height", N(h)), ("fill", behind)));
            }

            var name = OfficePackage.Named(node, "cNvPr").FirstOrDefault();
            content.Add(Fill(OfficePackage.Child(node, "blipFill"), scene, w, h, OfficePackage.Attribute(name, "descr")));
            element.Add(content);

            var line = Stroke(OfficePackage.Child(properties, "ln"), null, scene.Theme);

            if (line.Count > 0)
            {
                element.Add(outlines.Where(x => x.Stroked).Select(x => new XElement(OfficeMarkup.Svg + "path", new XAttribute("d", x.Data), new XAttribute("fill", "none"), line)));
            }

            return element;
        }

        /// <summary>
        /// Shows the picture of a fill with its corrections.
        /// </summary>
        /// <param name="fill">The picture fill, or null.</param>
        /// <param name="scene">What it refers to.</param>
        /// <param name="w">The width in pixels.</param>
        /// <param name="h">The height in pixels.</param>
        /// <param name="label">The alternative text, or null.</param>
        /// <returns>The element.</returns>
        private XElement Fill(XElement fill, DrawingScene scene, double w, double h, string label)
        {
            var blip = OfficePackage.Child(fill, "blip");

            // newer files keep a drawing beside the bitmap that stands in for it
            var part = package.Target(scene.Part, OfficePackage.Reference(OfficePackage.Named(blip, "svgBlip").FirstOrDefault(), "embed"))
                ?? package.Target(scene.Part, OfficePackage.Reference(blip, "embed"));
            var image = Image(part, w, h, OfficePackage.Child(fill, "srcRect"), label);
            var light = OfficePackage.Child(blip, "lum");
            var opacity = OfficeTheme.Percent(OfficePackage.Attribute(OfficePackage.Child(blip, "alphaModFix"), "amt"));
            var filter = string.Join(' ', new[]
            {
                OfficePackage.Child(blip, "grayscl") is null ? null : "grayscale(1)",
                OfficeTheme.Percent(OfficePackage.Attribute(light, "bright")) is { } bright ? $"brightness({N(1 + bright)})" : null,
                OfficeTheme.Percent(OfficePackage.Attribute(light, "contrast")) is { } contrast ? $"contrast({N(1 + contrast)})" : null
            }.Where(x => x is not null));

            if (opacity is < 1)
            {
                image.SetAttributeValue("opacity", N(opacity.Value));
            }

            if (filter.Length > 0)
            {
                image.SetAttributeValue("style", "filter:" + filter);
            }

            return image;
        }

        /// <summary>
        /// Renders the drawing a diagram (SmartArt) was saved with.
        /// </summary>
        /// <param name="node">The references of the diagram.</param>
        /// <param name="scene">What they refer to.</param>
        /// <returns>The elements.</returns>
        private IEnumerable<XElement> Diagram(XElement node, DrawingScene scene)
        {
            var data = package.Target(scene.Part, OfficePackage.Reference(node, "dm"));
            var id = data is null ? null : OfficePackage.Attribute(OfficePackage.Named(package.Xml(data), "dataModelExt").FirstOrDefault(), "relId");
            var part = package.Target(scene.Part, id) ?? package.Related(scene.Part, "diagramDrawing");

            if (part is null || _diagram)
            {
                return [];
            }

            _diagram = true;

            try
            {
                return Tree(OfficePackage.Child(package.Xml(part), "spTree"), new DrawingScene
                {
                    Part = part,
                    Theme = scene.Theme,
                    Text = scene.Text,
                    Background = scene.Background
                });
            }
            finally
            {
                _diagram = false;
            }
        }

        /// <summary>
        /// Adds a picture to the page once.
        /// </summary>
        /// <param name="part">The part, or null.</param>
        /// <returns>Its id, or <see langword="null"/> for one that cannot be shown.</returns>
        private string Define(string part)
        {
            if (part is null || _pictures.TryGetValue(part, out var id))
            {
                return part is null ? null : _pictures[part];
            }

            var bytes = package.Bytes(part);
            var type = Path.GetExtension(part).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" or ".jfif" or ".jpe" => "image/jpeg",
                ".gif" => "image/gif",
                ".bmp" or ".dib" => "image/bmp",
                ".webp" => "image/webp",
                ".svg" => "image/svg+xml",
                ".wmf" or ".emf" => "metafile",
                _ => null
            };

            if (type == "metafile")
            {
                type = "image/svg+xml";
                bytes = Metafile.ToSvg(bytes) is { } drawing ? System.Text.Encoding.UTF8.GetBytes(drawing) : null;
            }

            if (type is null || bytes is null || (_pictureBytes += bytes.Length) > MaxPictureBytes)
            {
                return _pictures[part] = null;
            }

            id = "p" + (++_ids).ToString(CultureInfo.InvariantCulture);
            var symbol = OfficeMarkup.Draw("symbol", ("id", id), ("viewBox", "0 0 100 100"), ("preserveAspectRatio", "none"));
            symbol.Add(OfficeMarkup.Draw("image", ("width", "100"), ("height", "100"), ("preserveAspectRatio", "none"), ("href", $"data:{type};base64,{Convert.ToBase64String(bytes)}")));
            _definitions.Add(symbol);

            return _pictures[part] = id;
        }

        /// <summary>
        /// Stands in for a picture that cannot be shown, so its absence is seen.
        /// </summary>
        /// <param name="part">The part, or null.</param>
        /// <param name="w">The width in pixels.</param>
        /// <param name="h">The height in pixels.</param>
        /// <returns>The element.</returns>
        private static XElement Missing(string part, double w, double h)
        {
            var element = OfficeMarkup.Draw("svg", ("width", N(w)), ("height", N(h)));
            element.Add(OfficeMarkup.Draw("rect", ("x", "0.5"), ("y", "0.5"), ("width", N(Math.Max(0, w - 1))), ("height", N(Math.Max(0, h - 1))), ("fill", "none"), ("stroke", "#999999"), ("stroke-dasharray", "4 3")));
            var label = OfficeMarkup.Draw("text", ("x", N(w / 2)), ("y", N(h / 2)), ("text-anchor", "middle"), ("dominant-baseline", "middle"), ("font-family", "sans-serif"), ("font-size", "12"), ("fill", "#777777"));
            label.Add(Path.GetExtension(part ?? string.Empty).TrimStart('.').ToUpperInvariant());
            element.Add(label);

            return element;
        }

        /// <summary>
        /// Builds the attributes of a line.
        /// </summary>
        /// <param name="line">The line, or null.</param>
        /// <param name="reference">The line of the theme the style of the shape names, or null.</param>
        /// <param name="theme">The design.</param>
        /// <returns>The attributes; none for no line.</returns>
        private List<XAttribute> Stroke(XElement line, XElement reference, OfficeTheme theme)
        {
            var placeholder = theme.Color(reference);
            var themed = theme.Line((int)(OfficePackage.Number(reference, "idx") ?? 0));
            var source = new[] { line, themed }.FirstOrDefault(x => x is not null && x.Elements().Any(y => y.Name.LocalName is "noFill" or "solidFill" or "gradFill" or "pattFill"));
            var fill = source?.Elements().First(x => x.Name.LocalName is "noFill" or "solidFill" or "gradFill" or "pattFill");

            if (fill is null || fill.Name.LocalName == "noFill")
            {
                return [];
            }

            var color = theme.Color(fill, placeholder) ?? theme.Color(OfficePackage.Named(fill, "gs").FirstOrDefault() ?? OfficePackage.Child(fill, "fgClr"), placeholder);

            if (color is null)
            {
                return [];
            }

            var width = (OfficePackage.Number(line, "w") ?? OfficePackage.Number(themed, "w") ?? 9525) / OfficeMarkup.EmuPerPixel;
            var dash = OfficePackage.Value(OfficePackage.Child(line, "prstDash") ?? OfficePackage.Child(themed, "prstDash"));
            var css = color.Value.ToCss();
            var attributes = new List<XAttribute> { new("stroke", css), new("stroke-width", N(width)), new("stroke-linejoin", OfficePackage.Child(line, "round") is null ? "miter" : "round") };
            var unit = Math.Max(width, 1);
            double[] pattern = dash switch
            {
                "sysDot" => [1, 1],
                "dot" => [1, 3],
                "sysDash" => [3, 1],
                "dash" => [4, 3],
                "lgDash" => [8, 3],
                "dashDot" => [4, 3, 1, 3],
                "sysDashDot" => [3, 1, 1, 1],
                "lgDashDot" => [8, 3, 1, 3],
                "lgDashDotDot" or "sysDashDotDot" => [8, 3, 1, 3, 1, 3],
                _ => []
            };

            if (pattern.Length > 0)
            {
                attributes.Add(new XAttribute("stroke-dasharray", string.Join(' ', pattern.Select(x => N(x * unit)))));
            }

            if (Marker(OfficePackage.Child(line, "headEnd"), css, true) is { } head)
            {
                attributes.Add(new XAttribute("marker-start", $"url(#{head})"));
            }

            if (Marker(OfficePackage.Child(line, "tailEnd"), css, false) is { } tail)
            {
                attributes.Add(new XAttribute("marker-end", $"url(#{tail})"));
            }

            return attributes;
        }

        /// <summary>
        /// Defines the end of a line.
        /// </summary>
        /// <param name="end">The description, or null.</param>
        /// <param name="color">The colour of the line.</param>
        /// <param name="start">Whether it is the start of the line.</param>
        /// <returns>The id, or <see langword="null"/> for a plain end.</returns>
        private string Marker(XElement end, string color, bool start)
        {
            var type = OfficePackage.Attribute(end, "type") ?? "none";

            if (type == "none")
            {
                return null;
            }

            static double Size(string name) => name switch { "sm" => 2, "lg" => 5, _ => 3 };
            var (length, width) = (Size(OfficePackage.Attribute(end, "len")), Size(OfficePackage.Attribute(end, "w")));
            var id = "d" + (++_ids).ToString(CultureInfo.InvariantCulture);
            var marker = OfficeMarkup.Draw("marker", ("id", id), ("viewBox", "0 0 10 10"), ("refX", type is "oval" or "diamond" ? "5" : "9"), ("refY", "5"),
                ("markerWidth", N(length)), ("markerHeight", N(width)), ("preserveAspectRatio", "none"), ("orient", start ? "auto-start-reverse" : "auto"));
            marker.Add(type switch
            {
                "oval" => OfficeMarkup.Draw("circle", ("cx", "5"), ("cy", "5"), ("r", "5"), ("fill", color)),
                "diamond" => OfficeMarkup.Draw("path", ("d", "M0 5L5 0L10 5L5 10Z"), ("fill", color)),
                "stealth" => OfficeMarkup.Draw("path", ("d", "M0 0L10 5L0 10L3 5Z"), ("fill", color)),
                "arrow" => OfficeMarkup.Draw("path", ("d", "M1 1L9 5L1 9"), ("fill", "none"), ("stroke", color), ("stroke-width", "2")),
                _ => OfficeMarkup.Draw("path", ("d", "M0 0L10 5L0 10Z"), ("fill", color))
            });
            _definitions.Add(marker);

            return id;
        }

        /// <summary>
        /// Defines a gradient.
        /// </summary>
        /// <param name="fill">The gradient fill.</param>
        /// <param name="theme">The design.</param>
        /// <param name="placeholder">The colour a format of the theme leaves open.</param>
        /// <returns>The paint.</returns>
        private string Gradient(XElement fill, OfficeTheme theme, OfficeColor? placeholder)
        {
            var stops = OfficePackage.Children(OfficePackage.Child(fill, "gsLst"), "gs")
                .Select(x => (Position: OfficeTheme.Percent(OfficePackage.Attribute(x, "pos")) ?? 0, Color: theme.Color(x, placeholder)))
                .Where(x => x.Color is not null)
                .OrderBy(x => x.Position)
                .ToList();

            if (stops.Count == 0)
            {
                return "none";
            }

            var id = "d" + (++_ids).ToString(CultureInfo.InvariantCulture);
            var path = OfficePackage.Child(fill, "path");
            XElement gradient;

            if (path is null)
            {
                var angle = (OfficePackage.Number(OfficePackage.Child(fill, "lin"), "ang") ?? 0) / 60000 * Math.PI / 180;
                var (dx, dy) = (Math.Cos(angle), Math.Sin(angle));

                // the first and last colour lie on the corners the direction points to
                var reach = (Math.Abs(dx) + Math.Abs(dy)) / 2;
                gradient = OfficeMarkup.Draw("linearGradient", ("id", id), ("x1", N(0.5 - dx * reach)), ("y1", N(0.5 - dy * reach)), ("x2", N(0.5 + dx * reach)), ("y2", N(0.5 + dy * reach)));
            }
            else
            {
                var center = OfficePackage.Child(path, "fillToRect");
                double Edge(string name) => OfficeTheme.Percent(OfficePackage.Attribute(center, name)) ?? 0;
                var (cx, cy) = ((Edge("l") + 1 - Edge("r")) / 2, (Edge("t") + 1 - Edge("b")) / 2);
                var radius = Math.Sqrt(Math.Pow(Math.Max(cx, 1 - cx), 2) + Math.Pow(Math.Max(cy, 1 - cy), 2));
                gradient = OfficeMarkup.Draw("radialGradient", ("id", id), ("cx", N(cx)), ("cy", N(cy)), ("r", N(radius)));
            }

            gradient.Add(stops.Select(x => OfficeMarkup.Draw("stop", ("offset", N(x.Position)), ("stop-color", (x.Color.Value with { Alpha = 1 }).ToCss()), ("stop-opacity", x.Color.Value.Alpha < 1 ? N(x.Color.Value.Alpha) : null))));
            _definitions.Add(gradient);

            return $"url(#{id})";
        }

        /// <summary>
        /// Defines a pattern as stripes, dots or a grid, whatever comes next to it.
        /// </summary>
        /// <param name="fill">The pattern fill.</param>
        /// <param name="theme">The design.</param>
        /// <returns>The paint.</returns>
        private string Pattern(XElement fill, OfficeTheme theme)
        {
            var front = (theme.Color(OfficePackage.Child(fill, "fgClr")) ?? OfficeColor.Black).ToCss();
            var back = (theme.Color(OfficePackage.Child(fill, "bgClr")) ?? OfficeColor.White).ToCss();
            var name = OfficePackage.Attribute(fill, "prst") ?? string.Empty;
            var id = "d" + (++_ids).ToString(CultureInfo.InvariantCulture);
            var pattern = OfficeMarkup.Draw("pattern", ("id", id), ("patternUnits", "userSpaceOnUse"), ("width", "8"), ("height", "8"));
            pattern.Add(OfficeMarkup.Draw("rect", ("width", "8"), ("height", "8"), ("fill", back)));

            if (name.StartsWith("pct", StringComparison.Ordinal) && OfficePackage.Number(name[3..]) is { } share)
            {
                pattern.Add(OfficeMarkup.Draw("rect", ("width", "8"), ("height", "8"), ("fill", front), ("fill-opacity", N(share / 100))));
            }
            else
            {
                var data = name switch
                {
                    _ when name.Contains("UpDiag", StringComparison.Ordinal) => "M-2 2L2 -2M0 8L8 0M6 10L10 6",
                    _ when name.Contains("DnDiag", StringComparison.Ordinal) => "M-2 6L2 10M0 0L8 8M6 -2L10 2",
                    _ when name.Contains("Horz", StringComparison.Ordinal) => "M0 4L8 4",
                    _ when name.Contains("Vert", StringComparison.Ordinal) => "M4 0L4 8",
                    _ when name.Contains("Grid", StringComparison.Ordinal) || name == "cross" => "M0 4L8 4M4 0L4 8",
                    _ => "M0 0L8 8M8 0L0 8"
                };
                pattern.Add(OfficeMarkup.Draw("path", ("d", data), ("stroke", front), ("fill", "none"), ("stroke-width", name.StartsWith("dk", StringComparison.Ordinal) || name.StartsWith("wd", StringComparison.Ordinal) ? "2.5" : "1")));
            }

            _definitions.Add(pattern);

            return $"url(#{id})";
        }

        /// <summary>
        /// Builds the style of an outer shadow.
        /// </summary>
        /// <param name="sources">The shape properties, the nearest first.</param>
        /// <param name="theme">The design.</param>
        /// <returns>The style, or <see langword="null"/> for none.</returns>
        private static string Shadow(IEnumerable<XElement> sources, OfficeTheme theme)
        {
            var effects = sources.Select(x => OfficePackage.Child(x, "effectLst")).FirstOrDefault(x => x is not null);
            var shadow = OfficePackage.Child(effects, "outerShdw");

            if (shadow is null || theme.Color(shadow) is not { } color)
            {
                return null;
            }

            var distance = (OfficePackage.Number(shadow, "dist") ?? 0) / OfficeMarkup.EmuPerPixel;
            var angle = (OfficePackage.Number(shadow, "dir") ?? 0) / 60000 * Math.PI / 180;
            var blur = (OfficePackage.Number(shadow, "blurRad") ?? 0) / OfficeMarkup.EmuPerPixel / 2;

            return $"filter:drop-shadow({N(Math.Cos(angle) * distance)}px {N(Math.Sin(angle) * distance)}px {N(blur)}px {color.ToCss()})";
        }

        /// <summary>
        /// Mirrors an element as its frame asks for.
        /// </summary>
        /// <param name="frame">The frame, or null.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <param name="element">The element.</param>
        /// <returns>The element, wrapped where it is mirrored.</returns>
        private static XElement Flipped(XElement frame, double w, double h, XElement element)
        {
            var horizontal = OfficePackage.Attribute(frame, "flipH") is "1" or "true";
            var vertical = OfficePackage.Attribute(frame, "flipV") is "1" or "true";

            if (!horizontal && !vertical)
            {
                return element;
            }

            var wrapper = OfficeMarkup.Draw("g", ("transform", $"translate({N(horizontal ? w : 0)} {N(vertical ? h : 0)}) scale({(horizontal ? -1 : 1)} {(vertical ? -1 : 1)})"));
            wrapper.Add(element);

            return wrapper;
        }

        /// <summary>
        /// Builds the rotation and mirroring of a group.
        /// </summary>
        /// <param name="frame">The frame, or null.</param>
        /// <param name="x">The left edge.</param>
        /// <param name="y">The upper edge.</param>
        /// <param name="w">The width.</param>
        /// <param name="h">The height.</param>
        /// <returns>The transformation, or <see langword="null"/> for none.</returns>
        private static string Turn(XElement frame, double x, double y, double w, double h)
        {
            var angle = (OfficePackage.Number(frame, "rot") ?? 0) / 60000;
            var horizontal = OfficePackage.Attribute(frame, "flipH") is "1" or "true";
            var vertical = OfficePackage.Attribute(frame, "flipV") is "1" or "true";
            var (cx, cy) = (x + w / 2, y + h / 2);

            return angle == 0 && !horizontal && !vertical ? null
                : $"translate({N(cx)} {N(cy)}) rotate({N(angle)}) scale({(horizontal ? -1 : 1)} {(vertical ? -1 : 1)}) translate({N(-cx)} {N(-cy)})";
        }

        /// <summary>
        /// Returns the box of a frame on the page.
        /// </summary>
        /// <param name="frame">The frame, or null.</param>
        /// <param name="place">Where its group lies.</param>
        /// <returns>The box in pixels.</returns>
        private static (double X, double Y, double Width, double Height) Box(XElement frame, Placement place)
        {
            return (Emu(frame, "off", "x") * place.ScaleX + place.X, Emu(frame, "off", "y") * place.ScaleY + place.Y,
                Math.Abs(Emu(frame, "ext", "cx") * place.ScaleX), Math.Abs(Emu(frame, "ext", "cy") * place.ScaleY));
        }

        /// <summary>
        /// Reads a length of a frame.
        /// </summary>
        /// <param name="frame">The frame, or null.</param>
        /// <param name="element">The child element.</param>
        /// <param name="name">The attribute.</param>
        /// <returns>The length in pixels, 0 where it is missing.</returns>
        private static double Emu(XElement frame, string element, string name)
        {
            return (OfficePackage.Number(OfficePackage.Child(frame, element), name) ?? 0) / OfficeMarkup.EmuPerPixel;
        }
    }
}
