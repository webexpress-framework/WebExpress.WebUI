using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebDocx
{
    /// <summary>
    /// The styles of a Word document and the reading of its lengths, colours and borders.
    /// </summary>
    internal sealed class DocxStyles
    {
        /// <summary>
        /// The colours text can be marked with.
        /// </summary>
        private static readonly Dictionary<string, string> _highlights = new()
        {
            ["yellow"] = "#ffff00", ["green"] = "#00ff00", ["cyan"] = "#00ffff", ["magenta"] = "#ff00ff", ["blue"] = "#0000ff", ["red"] = "#ff0000",
            ["darkBlue"] = "#000080", ["darkCyan"] = "#008080", ["darkGreen"] = "#008000", ["darkMagenta"] = "#800080", ["darkRed"] = "#800000",
            ["darkYellow"] = "#808000", ["darkGray"] = "#808080", ["lightGray"] = "#c0c0c0", ["black"] = "#000000", ["white"] = "#ffffff"
        };

        /// <summary>
        /// The styles by their id.
        /// </summary>
        private readonly Dictionary<string, XElement> _styles;

        /// <summary>
        /// Gets the design.
        /// </summary>
        public OfficeTheme Theme { get; }

        /// <summary>
        /// Gets the run properties every text starts from, or null.
        /// </summary>
        public XElement RunDefaults { get; }

        /// <summary>
        /// Gets the paragraph properties every paragraph starts from, or null.
        /// </summary>
        public XElement ParagraphDefaults { get; }

        /// <summary>
        /// Gets the id of the style of a paragraph that names none, or null.
        /// </summary>
        public string DefaultParagraph { get; }

        /// <summary>
        /// Gets the id of the style of a table that names none, or null.
        /// </summary>
        public string DefaultTable { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="styles">The styles part, or null.</param>
        /// <param name="theme">The design.</param>
        public DocxStyles(XElement styles, OfficeTheme theme)
        {
            Theme = theme;
            _styles = OfficePackage.Children(styles, "style").GroupBy(x => OfficePackage.Attribute(x, "styleId") ?? string.Empty).ToDictionary(x => x.Key, x => x.First());
            RunDefaults = OfficePackage.Child(styles, "docDefaults", "rPrDefault", "rPr");
            ParagraphDefaults = OfficePackage.Child(styles, "docDefaults", "pPrDefault", "pPr");

            string Default(string type) => _styles.FirstOrDefault(x => OfficePackage.Attribute(x.Value, "type") == type && OfficePackage.Attribute(x.Value, "default") is "1" or "true").Key;
            DefaultParagraph = Default("paragraph");
            DefaultTable = Default("table");
        }

        /// <summary>
        /// Lists a style and those it is based on.
        /// </summary>
        /// <param name="id">The id of the style, or null.</param>
        /// <returns>The styles, the nearest first.</returns>
        public List<XElement> Chain(string id)
        {
            var chain = new List<XElement>();

            // a style based on itself ends the walk
            while (id is not null && _styles.TryGetValue(id, out var style) && !chain.Contains(style))
            {
                chain.Add(style);
                id = OfficePackage.Value(OfficePackage.Child(style, "basedOn"));
            }

            return chain;
        }

        /// <summary>
        /// Returns the first element of a name in a list of property elements.
        /// </summary>
        /// <param name="sources">The property elements, the nearest first.</param>
        /// <param name="name">The local name.</param>
        /// <returns>The element, or <see langword="null"/>.</returns>
        public static XElement First(IEnumerable<XElement> sources, string name)
        {
            return sources.Select(x => OfficePackage.Child(x, name)).FirstOrDefault(x => x is not null);
        }

        /// <summary>
        /// Returns the first of several attributes among the elements of a name, as each source
        /// may set only some of them.
        /// </summary>
        /// <param name="sources">The property elements, the nearest first.</param>
        /// <param name="name">The local name of the element.</param>
        /// <param name="attributes">The attributes, of which one source sets one.</param>
        /// <returns>The name and value, or the default.</returns>
        public static (string Name, string Value) Find(IEnumerable<XElement> sources, string name, params string[] attributes)
        {
            return sources.Select(x => OfficePackage.Child(x, name))
                .SelectMany(x => attributes.Select(y => (y, Value: OfficePackage.Attribute(x, y))))
                .FirstOrDefault(x => x.Value is not null);
        }

        /// <summary>
        /// Converts a length in twentieths of a point to pixels.
        /// </summary>
        /// <param name="text">The length, or null.</param>
        /// <returns>The pixels, or <see langword="null"/>.</returns>
        public static double? Twips(string text) => OfficePackage.Number(text) / 15 ?? Points(text) * 96 / 72;

        /// <summary>
        /// Reads a length with a unit, as the strict format and older drawings write it.
        /// </summary>
        /// <param name="text">The length, or null.</param>
        /// <returns>The points, or <see langword="null"/>.</returns>
        public static double? Points(string text)
        {
            text = text?.Trim();

            if (text is null || text.Length < 3)
            {
                return OfficePackage.Number(text);
            }

            var factor = text[^2..] switch { "pt" => 1, "in" => 72, "cm" => 72 / 2.54, "mm" => 72 / 25.4, "pc" or "pi" => 12, "px" => 0.75, _ => 0.0 };

            return factor == 0 ? OfficePackage.Number(text) : OfficePackage.Number(text[..^2]) * factor;
        }

        /// <summary>
        /// Reads a colour given by its digits or by a colour of the theme.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <param name="plain">The attribute with the digits.</param>
        /// <param name="theme">The attribute with the name; those of its changes begin alike.</param>
        /// <returns>The colour, or <see langword="null"/> for none and for the automatic one.</returns>
        public OfficeColor? Color(XElement node, string plain = "val", string theme = "themeColor")
        {
            if (OfficePackage.Attribute(node, theme) is { } name and not "none")
            {
                name = name switch { "dark1" => "dk1", "dark2" => "dk2", "light1" => "lt1", "light2" => "lt2", _ => name };

                if (Theme.Color(name) is { } color)
                {
                    var prefix = theme == "themeColor" ? "theme" : theme;

                    if (Share(node, prefix + "Tint") is { } tint)
                    {
                        color = color.Luminance(tint, 1 - tint);
                    }

                    return Share(node, prefix + "Shade") is { } shade ? color.Luminance(shade, 0) : color;
                }
            }

            return OfficeColor.Parse(OfficePackage.Attribute(node, plain));
        }

        /// <summary>
        /// Returns the colour an area is shaded with.
        /// </summary>
        /// <param name="shading">The shading, or null.</param>
        /// <returns>The colour, or <see langword="null"/> for none.</returns>
        public OfficeColor? Shading(XElement shading)
        {
            var fill = Color(shading, "fill", "themeFill");
            var pattern = OfficePackage.Value(shading);

            // a pattern of a few percent looks like a mixture of both colours
            if (pattern == "solid" || pattern?.StartsWith("pct", StringComparison.Ordinal) == true)
            {
                var share = pattern == "solid" ? 1 : (OfficePackage.Number(pattern[3..]) ?? 0) / 100;
                var (front, back) = (Color(shading, "color") ?? OfficeColor.Black, fill ?? OfficeColor.White);

                return new OfficeColor(front.Red * share + back.Red * (1 - share), front.Green * share + back.Green * (1 - share), front.Blue * share + back.Blue * (1 - share));
            }

            return fill;
        }

        /// <summary>
        /// Returns the colour text is marked with.
        /// </summary>
        /// <param name="node">The mark, or null.</param>
        /// <returns>The colour, or <see langword="null"/>.</returns>
        public static string Highlight(XElement node) => _highlights.GetValueOrDefault(OfficePackage.Value(node) ?? string.Empty);

        /// <summary>
        /// Writes a border.
        /// </summary>
        /// <param name="node">The border, or null.</param>
        /// <returns>The value of a border property, or <see langword="null"/> where none is named.</returns>
        public string Border(XElement node)
        {
            var kind = OfficePackage.Value(node);

            if (kind is null or "nil" or "none")
            {
                return kind is null ? null : "none";
            }

            var style = kind switch
            {
                "dotted" => "dotted",
                "dashed" or "dashSmallGap" or "dotDash" or "dotDotDash" => "dashed",
                "double" or "triple" or "thinThickSmallGap" or "thickThinSmallGap" => "double",
                "inset" or "outset" => kind,
                _ => "solid"
            };

            // the size counts eighths of a point; a line thinner than a pixel would vanish
            var width = Math.Max((OfficePackage.Number(node, "sz") ?? 4) / 6, style == "double" ? 3 : 1);

            return $"{OfficeMarkup.Pixels(width)} {style} {(Color(node, "color") ?? OfficeColor.Black).ToCss()}";
        }

        /// <summary>
        /// Reads a share written as two hexadecimal digits.
        /// </summary>
        /// <param name="node">The element.</param>
        /// <param name="name">The attribute.</param>
        /// <returns>The share, or <see langword="null"/>.</returns>
        private static double? Share(XElement node, string name)
        {
            return int.TryParse(OfficePackage.Attribute(node, name), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value) ? value / 255.0 : null;
        }
    }
}
