using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// The colours, fonts and formats of the design of an office file, and the reading of the
    /// colours that refer to them.
    /// </summary>
    internal sealed class OfficeTheme
    {
        /// <summary>
        /// The theme elements, or null for a file without a theme.
        /// </summary>
        private readonly XElement _elements;

        /// <summary>
        /// The assignment of the colour roles of a slide to the colours of the theme.
        /// </summary>
        private readonly Dictionary<string, string> _map;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="theme">The theme part, or null.</param>
        /// <param name="map">The element whose attributes assign the colour roles, or null.</param>
        public OfficeTheme(XElement theme, XElement map = null)
            : this(OfficePackage.Child(theme, "themeElements"), Roles(map))
        {
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="elements">The theme elements, or null.</param>
        /// <param name="map">The assignment of the colour roles.</param>
        private OfficeTheme(XElement elements, Dictionary<string, string> map)
        {
            _elements = elements;
            _map = map;
        }

        /// <summary>
        /// Returns the same design with other colour roles, as a slide may override them.
        /// </summary>
        /// <param name="map">The element whose attributes assign the colour roles, or null.</param>
        /// <returns>The design; the same one without an override.</returns>
        public OfficeTheme With(XElement map) => map is null ? this : new OfficeTheme(_elements, Roles(map));

        /// <summary>
        /// Resolves a font name that refers to the theme, such as "+mj-lt" or "minorHAnsi".
        /// </summary>
        /// <param name="name">The name, or null.</param>
        /// <returns>The font, or <see langword="null"/>.</returns>
        public string Font(string name)
        {
            var kind = name switch
            {
                null or "" => null,
                _ when name.StartsWith("+mj", StringComparison.Ordinal) || name.StartsWith("major", StringComparison.Ordinal) => "majorFont",
                _ when name.StartsWith("+mn", StringComparison.Ordinal) || name.StartsWith("minor", StringComparison.Ordinal) => "minorFont",
                _ => string.Empty
            };

            return kind switch
            {
                null => null,
                "" => name,
                _ => OfficePackage.Attribute(OfficePackage.Child(_elements, "fontScheme", kind, "latin"), "typeface")
            };
        }

        /// <summary>
        /// Returns a fill of the theme.
        /// </summary>
        /// <param name="index">The one-based index; from 1001 on a background.</param>
        /// <returns>The fill, or <see langword="null"/> for none.</returns>
        public XElement Fill(int index)
        {
            var background = index > 1000;

            return Entry(background ? "bgFillStyleLst" : "fillStyleLst", background ? index - 1000 : index);
        }

        /// <summary>
        /// Returns a line of the theme.
        /// </summary>
        /// <param name="index">The one-based index.</param>
        /// <returns>The line, or <see langword="null"/> for none.</returns>
        public XElement Line(int index) => Entry("lnStyleLst", index);

        /// <summary>
        /// Reads the colour an element holds as its child.
        /// </summary>
        /// <param name="node">The element around the colour, or null.</param>
        /// <param name="placeholder">The colour a format of the theme leaves open.</param>
        /// <returns>The colour, or <see langword="null"/>.</returns>
        public OfficeColor? Color(XElement node, OfficeColor? placeholder = null)
        {
            foreach (var child in node?.Elements() ?? [])
            {
                var color = Base(child, placeholder);

                if (color is not null)
                {
                    return Modify(color.Value, child);
                }
            }

            return null;
        }

        /// <summary>
        /// Returns a colour of the theme by its role or name.
        /// </summary>
        /// <param name="name">The name, such as "accent1" or "tx1".</param>
        /// <returns>The colour, or <see langword="null"/>.</returns>
        public OfficeColor? Color(string name)
        {
            name = _map.GetValueOrDefault(name ?? string.Empty, name);
            name = name switch
            {
                "tx1" or "text1" => "dk1",
                "bg1" or "background1" => "lt1",
                "tx2" or "text2" => "dk2",
                "bg2" or "background2" => "lt2",
                "hyperlink" => "hlink",
                "followedHyperlink" => "folHlink",
                _ => name
            };

            var entry = OfficePackage.Child(_elements, "clrScheme", name);

            if (entry is not null)
            {
                return Color(entry);
            }

            return name switch
            {
                "dk1" => OfficeColor.Black,
                "lt1" => OfficeColor.White,
                _ => null
            };
        }

        /// <summary>
        /// Returns the colour of a series of a chart, going round the accents of the theme.
        /// </summary>
        /// <param name="index">The zero-based index.</param>
        /// <returns>The colour.</returns>
        public OfficeColor Accent(int index)
        {
            var color = Color("accent" + (index % 6 + 1).ToString(CultureInfo.InvariantCulture)) ?? new OfficeColor(68, 114, 196);

            return index / 6 % 2 == 0 ? color : color.Luminance(0.6, 0);
        }

        /// <summary>
        /// Reads the assignment of the colour roles.
        /// </summary>
        /// <param name="map">The element, or null.</param>
        /// <returns>The theme colours by role.</returns>
        private static Dictionary<string, string> Roles(XElement map)
        {
            return map?.Attributes().Where(x => !x.IsNamespaceDeclaration)
                .GroupBy(x => x.Name.LocalName)
                .ToDictionary(x => x.Key, x => x.First().Value) ?? [];
        }

        /// <summary>
        /// Returns an entry of a list of formats.
        /// </summary>
        /// <param name="list">The name of the list.</param>
        /// <param name="index">The one-based index.</param>
        /// <returns>The entry, or <see langword="null"/>.</returns>
        private XElement Entry(string list, int index)
        {
            return index < 1 ? null : OfficePackage.Child(_elements, "fmtScheme", list)?.Elements().ElementAtOrDefault(index - 1);
        }

        /// <summary>
        /// Reads a colour before its modifications.
        /// </summary>
        /// <param name="node">The colour element.</param>
        /// <param name="placeholder">The colour a format of the theme leaves open.</param>
        /// <returns>The colour, or <see langword="null"/> for any other element.</returns>
        private OfficeColor? Base(XElement node, OfficeColor? placeholder)
        {
            var value = OfficePackage.Value(node);

            switch (node.Name.LocalName)
            {
                case "srgbClr":
                    return OfficeColor.Parse(value);
                case "sysClr":
                    return OfficeColor.Parse(OfficePackage.Attribute(node, "lastClr")) ?? (value == "window" ? OfficeColor.White : OfficeColor.Black);
                case "schemeClr":
                    return value == "phClr" ? placeholder : Color(value);
                case "prstClr":
                    var name = (value ?? string.Empty).Replace("dk", "dark", StringComparison.Ordinal).Replace("lt", "light", StringComparison.Ordinal).Replace("med", "medium", StringComparison.Ordinal);
                    var known = System.Drawing.Color.FromName(name.Replace("mediumium", "medium", StringComparison.Ordinal));

                    return known.IsKnownColor ? new OfficeColor(known.R, known.G, known.B) : null;
                case "scrgbClr":
                    return new OfficeColor(
                        OfficeColor.Gamma(Percent(OfficePackage.Attribute(node, "r")) ?? 0) * 255,
                        OfficeColor.Gamma(Percent(OfficePackage.Attribute(node, "g")) ?? 0) * 255,
                        OfficeColor.Gamma(Percent(OfficePackage.Attribute(node, "b")) ?? 0) * 255);
                case "hslClr":
                    return OfficeColor.FromHsl((OfficePackage.Number(node, "hue") ?? 0) / 21600000,
                        Percent(OfficePackage.Attribute(node, "sat")) ?? 0, Percent(OfficePackage.Attribute(node, "lum")) ?? 0);
                default:
                    return null;
            }
        }

        /// <summary>
        /// Applies the modifications of a colour in their order.
        /// </summary>
        /// <param name="color">The colour.</param>
        /// <param name="node">The colour element that holds them.</param>
        /// <returns>The modified colour.</returns>
        private static OfficeColor Modify(OfficeColor color, XElement node)
        {
            foreach (var step in node.Elements())
            {
                var amount = Percent(OfficePackage.Value(step)) ?? 1;

                color = step.Name.LocalName switch
                {
                    "lumMod" => color.Luminance(amount, 0),
                    "lumOff" => color.Luminance(1, amount),
                    "satMod" => color.Saturation(amount, 0),
                    "satOff" => color.Saturation(1, amount),
                    "tint" => color.Blend(amount, 1),
                    "shade" => color.Blend(amount, 0),
                    "alpha" => color with { Alpha = Math.Clamp(amount, 0, 1) },
                    "alphaMod" => color with { Alpha = Math.Clamp(color.Alpha * amount, 0, 1) },
                    "alphaOff" => color with { Alpha = Math.Clamp(color.Alpha + amount, 0, 1) },
                    "gray" => color.Saturation(0, 0),
                    _ => color
                };
            }

            return color;
        }

        /// <summary>
        /// Reads a share, written in thousandths of a percent or, in the strict format, with a
        /// percent sign.
        /// </summary>
        /// <param name="text">The text, or null.</param>
        /// <returns>The share, or <see langword="null"/>.</returns>
        public static double? Percent(string text)
        {
            return text?.EndsWith('%') == true
                ? OfficePackage.Number(text[..^1]) / 100
                : OfficePackage.Number(text) / 100000;
        }
    }

    /// <summary>
    /// A colour of an office file.
    /// </summary>
    /// <param name="Red">The red share from 0 to 255.</param>
    /// <param name="Green">The green share from 0 to 255.</param>
    /// <param name="Blue">The blue share from 0 to 255.</param>
    /// <param name="Alpha">The opacity from 0 to 1.</param>
    internal readonly record struct OfficeColor(double Red, double Green, double Blue, double Alpha = 1)
    {
        /// <summary>
        /// Gets black.
        /// </summary>
        public static OfficeColor Black => new(0, 0, 0);

        /// <summary>
        /// Gets white.
        /// </summary>
        public static OfficeColor White => new(255, 255, 255);

        /// <summary>
        /// Reads six hexadecimal digits.
        /// </summary>
        /// <param name="text">The digits, or null.</param>
        /// <returns>The colour, or <see langword="null"/>.</returns>
        public static OfficeColor? Parse(string text)
        {
            return text?.Length == 6 && int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
                ? new OfficeColor(value >> 16, value >> 8 & 255, value & 255)
                : null;
        }

        /// <summary>
        /// Creates a colour of hue, saturation and luminance.
        /// </summary>
        /// <param name="hue">The hue from 0 to 1.</param>
        /// <param name="saturation">The saturation from 0 to 1.</param>
        /// <param name="luminance">The luminance from 0 to 1.</param>
        /// <returns>The colour.</returns>
        public static OfficeColor FromHsl(double hue, double saturation, double luminance)
        {
            var s = Math.Clamp(saturation, 0, 1);
            var l = Math.Clamp(luminance, 0, 1);
            var upper = l < 0.5 ? l * (1 + s) : l + s - l * s;
            var lower = 2 * l - upper;

            double Channel(double t)
            {
                t -= Math.Floor(t);

                return 255 * (t < 1 / 6.0 ? lower + (upper - lower) * 6 * t
                    : t < 0.5 ? upper
                    : t < 2 / 3.0 ? lower + (upper - lower) * (2 / 3.0 - t) * 6
                    : lower);
            }

            return new OfficeColor(Channel(hue + 1 / 3.0), Channel(hue), Channel(hue - 1 / 3.0));
        }

        /// <summary>
        /// Changes the luminance.
        /// </summary>
        /// <param name="factor">The factor.</param>
        /// <param name="offset">What is added afterwards.</param>
        /// <returns>The changed colour.</returns>
        public OfficeColor Luminance(double factor, double offset)
        {
            var (h, s, l) = Hsl();

            return FromHsl(h, s, l * factor + offset) with { Alpha = Alpha };
        }

        /// <summary>
        /// Changes the saturation.
        /// </summary>
        /// <param name="factor">The factor.</param>
        /// <param name="offset">What is added afterwards.</param>
        /// <returns>The changed colour.</returns>
        public OfficeColor Saturation(double factor, double offset)
        {
            var (h, s, l) = Hsl();

            return FromHsl(h, s * factor + offset, l) with { Alpha = Alpha };
        }

        /// <summary>
        /// Blends the colour towards black or white, in linear light as the office programs do.
        /// </summary>
        /// <param name="share">The share of the colour that stays.</param>
        /// <param name="target">0 for black, 1 for white.</param>
        /// <returns>The blended colour.</returns>
        public OfficeColor Blend(double share, double target)
        {
            double Channel(double value)
            {
                var linear = value / 255 <= 0.04045 ? value / 255 / 12.92 : Math.Pow((value / 255 + 0.055) / 1.055, 2.4);

                return 255 * Gamma(Math.Clamp(linear * share + target * (1 - share), 0, 1));
            }

            return new OfficeColor(Channel(Red), Channel(Green), Channel(Blue), Alpha);
        }

        /// <summary>
        /// Converts linear light to the value a screen shows.
        /// </summary>
        /// <param name="linear">The linear share.</param>
        /// <returns>The share on the screen.</returns>
        public static double Gamma(double linear)
        {
            return linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        }

        /// <summary>
        /// Writes the colour as CSS.
        /// </summary>
        /// <returns>The text.</returns>
        public string ToCss()
        {
            static int Byte(double value) => (int)Math.Round(Math.Clamp(value, 0, 255));

            return Alpha >= 1
                ? string.Create(CultureInfo.InvariantCulture, $"#{Byte(Red):x2}{Byte(Green):x2}{Byte(Blue):x2}")
                : string.Create(CultureInfo.InvariantCulture, $"rgba({Byte(Red)},{Byte(Green)},{Byte(Blue)},{Alpha:0.###})");
        }

        /// <summary>
        /// Splits the colour into hue, saturation and luminance.
        /// </summary>
        /// <returns>The three shares from 0 to 1.</returns>
        private (double Hue, double Saturation, double Luminance) Hsl()
        {
            double r = Red / 255, g = Green / 255, b = Blue / 255;
            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            var l = (max + min) / 2;
            var range = max - min;

            if (range <= 0)
            {
                return (0, 0, l);
            }

            var s = l > 0.5 ? range / (2 - max - min) : range / (max + min);
            var h = max == r ? (g - b) / range + (g < b ? 6 : 0) : max == g ? (b - r) / range + 2 : (r - g) / range + 4;

            return (h / 6, s, l);
        }
    }
}
