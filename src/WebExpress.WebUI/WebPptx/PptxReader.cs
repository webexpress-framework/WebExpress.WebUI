using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebPptx
{
    /// <summary>
    /// Renders the slides of a PowerPoint archive: the background and drawings of the master
    /// and the layout below those of the slide, whose placeholders take over place and format.
    /// </summary>
    /// <param name="package">The archive.</param>
    internal sealed class PptxReader(OfficePackage package)
    {
        /// <summary>
        /// The slide size of a file that names none, in drawing units.
        /// </summary>
        private const double DefaultWidth = 9144000, DefaultHeight = 6858000;

        /// <summary>
        /// The renderer of the drawings, which keeps each picture once.
        /// </summary>
        private readonly DrawingRenderer _renderer = new(package);

        /// <summary>
        /// The presentation part.
        /// </summary>
        private XElement _presentation;

        /// <summary>
        /// The styles of the tables, or null.
        /// </summary>
        private XElement _tables;

        /// <summary>
        /// The slide size in pixels.
        /// </summary>
        private double _width, _height;

        /// <summary>
        /// Renders the slides in the order of the presentation. Hidden ones are left out, as
        /// they are when it is shown, unless nothing else is there: an empty preview would look
        /// like a file that cannot be read.
        /// </summary>
        /// <returns>The size of a slide, the slides, and what their drawings refer to.</returns>
        /// <exception cref="InvalidDataException">The archive holds no presentation.</exception>
        public (double Width, double Height, IReadOnlyList<XElement> Slides, XElement Definitions) Read()
        {
            var main = package.Related(string.Empty, "officeDocument") ?? "ppt/presentation.xml";
            _presentation = package.Xml(main);
            _tables = package.TryXml(package.Related(main, "tableStyles"));

            var size = OfficePackage.Child(_presentation, "sldSz");
            _width = (OfficePackage.Number(size, "cx") is > 0 and var cx ? cx : DefaultWidth) / OfficeMarkup.EmuPerPixel;
            _height = (OfficePackage.Number(size, "cy") is > 0 and var cy ? cy : DefaultHeight) / OfficeMarkup.EmuPerPixel;

            var parts = OfficePackage.Children(OfficePackage.Child(_presentation, "sldIdLst"), "sldId")
                .Select(x => package.Target(main, OfficePackage.Reference(x, "id")))
                .Where(x => x is not null)
                .ToList();
            var visible = parts.Where(x => OfficePackage.Attribute(package.Xml(x), "show") is not ("0" or "false")).ToList();
            var slides = (visible.Count > 0 ? visible : parts).Select(Slide).ToList();

            return (_width, _height, slides, _renderer.Definitions());
        }

        /// <summary>
        /// Renders a slide.
        /// </summary>
        /// <param name="part">The slide part.</param>
        /// <returns>The drawing.</returns>
        private XElement Slide(string part)
        {
            var slide = package.Xml(part);
            var layoutPart = package.Related(part, "slideLayout");
            var layout = package.TryXml(layoutPart);
            var masterPart = layoutPart is null ? null : package.Related(layoutPart, "slideMaster");
            var master = package.TryXml(masterPart);
            var themePart = masterPart is null ? null : package.Related(masterPart, "theme");
            var design = new OfficeTheme(package.TryXml(themePart), OfficePackage.Child(master, "clrMap"));
            var layoutTheme = design.With(OfficePackage.Child(layout, "clrMapOvr", "overrideClrMapping"));
            var theme = layoutTheme.With(OfficePackage.Child(slide, "clrMapOvr", "overrideClrMapping"));

            var background = Background([(part, slide), (layoutPart, layout), (masterPart, master)], theme, themePart);
            var drawing = OfficeMarkup.Draw("svg", ("viewBox", $"0 0 {OfficeMarkup.Number(_width)} {OfficeMarkup.Number(_height)}"), ("class", "slide"));
            drawing.Add(OfficeMarkup.Draw("rect", ("width", "100%"), ("height", "100%"), ("fill", background)));

            static bool Shown(XElement node) => OfficePackage.Attribute(node, "showMasterSp") is not ("0" or "false");

            // the placeholders of master and layout only lend their format, their drawings stay
            if (Shown(slide))
            {
                if (Shown(layout))
                {
                    drawing.Add(_renderer.Tree(OfficePackage.Child(master, "cSld", "spTree"), Scene(masterPart, theme, null, master, background), x => Placeholder(x) is null));
                }

                drawing.Add(_renderer.Tree(OfficePackage.Child(layout, "cSld", "spTree"), Scene(layoutPart, theme, null, master, background), x => Placeholder(x) is null));
            }

            drawing.Add(_renderer.Tree(OfficePackage.Child(slide, "cSld", "spTree"), Scene(part, theme, layout, master, background), x => !IsEmptyPlaceholder(x)));

            return drawing;
        }

        /// <summary>
        /// Finds the background of a slide: its own, that of the layout or that of the master.
        /// </summary>
        /// <param name="sources">The parts, the nearest first.</param>
        /// <param name="theme">The design.</param>
        /// <param name="themePart">The part of the design, or null.</param>
        /// <returns>The paint.</returns>
        private string Background(IEnumerable<(string Part, XElement Root)> sources, OfficeTheme theme, string themePart)
        {
            foreach (var (part, root) in sources)
            {
                var background = OfficePackage.Child(root, "cSld", "bg");

                if (OfficePackage.Child(background, "bgPr") is { } own)
                {
                    return _renderer.Paint(own, new DrawingScene { Part = part, Theme = theme }, _width, _height) ?? "#ffffff";
                }

                if (OfficePackage.Child(background, "bgRef") is { } reference)
                {
                    var color = theme.Color(reference);
                    var fill = theme.Fill((int)(OfficePackage.Number(reference, "idx") ?? 0));

                    // a picture of the design belongs to the part of the design
                    return (fill is null ? null : _renderer.Paint(new XElement("fill", fill), new DrawingScene { Part = themePart, Theme = theme }, _width, _height, color))
                        ?? color?.ToCss() ?? "#ffffff";
                }
            }

            return (theme.Color("bg1") ?? OfficeColor.White).ToCss();
        }

        /// <summary>
        /// Describes what the shapes of a part refer to.
        /// </summary>
        /// <param name="part">The part, or null.</param>
        /// <param name="theme">The design.</param>
        /// <param name="layout">The layout its placeholders inherit from, or null.</param>
        /// <param name="master">The master, or null.</param>
        /// <param name="background">The paint of the background.</param>
        /// <returns>The scene.</returns>
        private DrawingScene Scene(string part, OfficeTheme theme, XElement layout, XElement master, string background)
        {
            var texts = OfficePackage.Child(master, "txStyles");
            var defaults = OfficePackage.Child(_presentation, "defaultTextStyle");
            var writer = new DrawingText(new DrawingScene { Part = part, Theme = theme });
            IReadOnlyList<XElement> Ancestors(XElement shape) => Inherited(shape, layout, master);

            return new DrawingScene
            {
                Part = part,
                Theme = theme,
                Background = background,
                Ancestors = Ancestors,
                Text = (shape, width, height, color) =>
                {
                    var ancestors = Ancestors(shape);
                    var general = Placeholder(shape) is null ? null : OfficePackage.Child(texts, Kind(shape, ancestors) switch
                    {
                        "title" => "titleStyle",
                        "body" => "bodyStyle",
                        _ => "otherStyle"
                    });
                    var lists = ancestors.Select(x => OfficePackage.Child(x, "txBody", "lstStyle")).Append(general).Append(defaults).Where(x => x is not null).ToList();
                    var bodies = ancestors.Select(x => OfficePackage.Child(x, "txBody", "bodyPr")).Where(x => x is not null).ToList();

                    return writer.Box(OfficePackage.Child(shape, "txBody"), new DrawingTextStyle(lists, bodies, color), width, height);
                },
                Table = (table, width, height) => writer.Table(table, defaults is null ? [] : [defaults], _tables, width, height,
                    x => theme.Color(OfficePackage.Child(x, "solidFill")) ?? theme.Color(OfficePackage.Child(x, "gradFill", "gsLst", "gs")))
            };
        }

        /// <summary>
        /// Finds the placeholders of the layout and the master a shape stands in for.
        /// </summary>
        /// <param name="shape">The shape.</param>
        /// <param name="layout">The layout, or null.</param>
        /// <param name="master">The master, or null.</param>
        /// <returns>The shapes, the nearest first.</returns>
        private static List<XElement> Inherited(XElement shape, XElement layout, XElement master)
        {
            var place = Placeholder(shape);

            if (place is null || layout is null)
            {
                return [];
            }

            static List<XElement> Places(XElement root) => [.. OfficePackage.Named(OfficePackage.Child(root, "cSld", "spTree"), "ph")
                .Select(x => x.Ancestors().FirstOrDefault(y => y.Name.LocalName is "sp" or "pic" or "graphicFrame"))
                .Where(x => x is not null)];

            var (type, index) = (OfficePackage.Attribute(place, "type"), OfficePackage.Attribute(place, "idx"));
            var candidates = Places(layout);
            var near = (index is null ? null : candidates.FirstOrDefault(x => OfficePackage.Attribute(Placeholder(x), "idx") == index))
                ?? candidates.FirstOrDefault(x => Role(OfficePackage.Attribute(Placeholder(x), "type")) == Role(type));
            var role = Role(near is null ? type : OfficePackage.Attribute(Placeholder(near), "type") ?? type);
            var far = Places(master).FirstOrDefault(x => Role(OfficePackage.Attribute(Placeholder(x), "type")) == role);

            return [.. new[] { near, far }.Where(x => x is not null)];
        }

        /// <summary>
        /// Returns the kind of text a placeholder holds.
        /// </summary>
        /// <param name="shape">The shape.</param>
        /// <param name="ancestors">The placeholders it inherits from.</param>
        /// <returns>The role.</returns>
        private static string Kind(XElement shape, IReadOnlyList<XElement> ancestors)
        {
            return Role(OfficePackage.Attribute(Placeholder(shape), "type")
                ?? ancestors.Select(x => OfficePackage.Attribute(Placeholder(x), "type")).FirstOrDefault(x => x is not null));
        }

        /// <summary>
        /// Maps the type of a placeholder to the one of the master that lends its format.
        /// </summary>
        /// <param name="type">The type, or null for content of any kind.</param>
        /// <returns>The role.</returns>
        private static string Role(string type)
        {
            return type switch { "title" or "ctrTitle" => "title", "dt" or "ftr" or "sldNum" or "hdr" => type, _ => "body" };
        }

        /// <summary>
        /// Returns the placeholder mark of a shape.
        /// </summary>
        /// <param name="shape">The shape.</param>
        /// <returns>The mark, or <see langword="null"/> for a shape of its own.</returns>
        private static XElement Placeholder(XElement shape)
        {
            return shape.Elements().Where(x => x.Name.LocalName.StartsWith("nv", StringComparison.Ordinal))
                .Select(x => OfficePackage.Child(x, "nvPr", "ph")).FirstOrDefault();
        }

        /// <summary>
        /// Determines whether a shape is a placeholder nothing was put into; it is not shown.
        /// </summary>
        /// <param name="shape">The shape.</param>
        /// <returns><see langword="true"/> for an empty placeholder.</returns>
        private static bool IsEmptyPlaceholder(XElement shape)
        {
            return shape.Name.LocalName == "sp" && Placeholder(shape) is not null
                && !OfficePackage.Named(OfficePackage.Child(shape, "txBody"), "t").Any(x => x.Value.Length > 0)
                && !(OfficePackage.Child(shape, "spPr")?.Elements().Any(x => x.Name.LocalName is "solidFill" or "gradFill" or "blipFill" or "pattFill" or "ln") ?? false);
        }
    }
}
