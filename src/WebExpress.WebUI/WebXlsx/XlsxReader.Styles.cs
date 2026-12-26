using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebUI.WebSpreadsheet;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Reads the formats of a workbook: number formats, fonts, fills, borders and alignment,
    /// resolved into one style of the spreadsheet per cell format.
    /// </summary>
    internal sealed partial class XlsxReader
    {
        // the legacy palette of 64 colors indexed colors refer to unless the workbook brings its own
        private static readonly string[] _defaultPalette =
        [
            "000000", "FFFFFF", "FF0000", "00FF00", "0000FF", "FFFF00", "FF00FF", "00FFFF",
            "000000", "FFFFFF", "FF0000", "00FF00", "0000FF", "FFFF00", "FF00FF", "00FFFF",
            "800000", "008000", "000080", "808000", "800080", "008080", "C0C0C0", "808080",
            "9999FF", "993366", "FFFFCC", "CCFFFF", "660066", "FF8080", "0066CC", "CCCCFF",
            "000080", "FF00FF", "FFFF00", "00FFFF", "800080", "800000", "008080", "0000FF",
            "00CCFF", "CCFFFF", "CCFFCC", "FFFF99", "99CCFF", "FF99CC", "CC99FF", "FFCC99",
            "3366FF", "33CCCC", "99CC00", "FFCC00", "FF9900", "FF6600", "666699", "969696",
            "003366", "339966", "003300", "333300", "993300", "993366", "333399", "333333"
        ];

        // theme colors in the order cells refer to them: Excel swaps the first two pairs of the
        // theme's own order, so index 0 is the light background and 1 the dark text
        private static readonly string[] _themeSlots = ["lt1", "dk1", "lt2", "dk2", "accent1", "accent2", "accent3", "accent4", "accent5", "accent6", "hlink", "folHlink"];

        private readonly string[] _theme = ["FFFFFF", "000000", "E7E6E6", "44546A", "4472C4", "ED7D31", "A5A5A5", "FFC000", "5B9BD5", "70AD47", "0563C1", "954F72"];
        private string[] _palette = _defaultPalette;
        private readonly List<SpreadsheetStyle> _styles = [];
        private readonly List<bool> _calendarStyles = [];

        /// <summary>
        /// Reads the colors of the theme.
        /// </summary>
        /// <param name="path">The theme part, or null.</param>
        private void ReadTheme(string path)
        {
            var scheme = LoadXml(path)?.Root?.Descendants().FirstOrDefault(e => e.Name.LocalName == "clrScheme");

            foreach (var slot in scheme?.Elements() ?? [])
            {
                var index = Array.IndexOf(_themeSlots, slot.Name.LocalName);
                var color = slot.Elements().FirstOrDefault();
                var rgb = color?.Name.LocalName switch
                {
                    "srgbClr" => Attribute(color, "val"),
                    "sysClr" => Attribute(color, "lastClr"),
                    _ => null
                };

                if (index >= 0 && IsHex(rgb))
                {
                    _theme[index] = rgb;
                }
            }
        }

        /// <summary>
        /// Reads the formats and resolves every cell format into a style.
        /// </summary>
        /// <param name="path">The styles part, or null.</param>
        private void ReadStyles(string path)
        {
            var root = LoadXml(path)?.Root;

            if (root is null)
            {
                return;
            }

            var custom = Children(Child(root, "colors"), "indexedColors").SelectMany(c => Children(c, "rgbColor")).Select(c => Attribute(c, "rgb")).ToList();

            if (custom.Count > 0)
            {
                _palette = [.. _defaultPalette.Select((color, i) => i < custom.Count && Argb(custom[i]) is { } rgb ? rgb : color)];
            }

            var formats = new Dictionary<int, string>();

            foreach (var format in Children(Child(root, "numFmts"), "numFmt"))
            {
                if (Integer(format, "numFmtId") is { } id && Attribute(format, "formatCode") is { Length: > 0 and <= 200 } code)
                {
                    formats[id] = code;
                }
            }

            var fonts = Children(Child(root, "fonts"), "font").Select(ReadFont).ToList();
            var fills = Children(Child(root, "fills"), "fill").Select(ReadFill).ToList();
            var borders = Children(Child(root, "borders"), "border").Select(ReadBorder).ToList();
            var cellFormats = Children(Child(root, "cellXfs"), "xf").ToList();

            // the font of the first format is the workbook's default, which the control replaces
            // with its own, so only fonts that differ from it are carried over
            var defaultFont = cellFormats.Count > 0 && Integer(cellFormats[0], "fontId") is { } first && first >= 0 && first < fonts.Count
                ? fonts[first]
                : fonts.FirstOrDefault() ?? new SpreadsheetStyle();

            foreach (var format in cellFormats)
            {
                var numberFormat = Integer(format, "numFmtId") is { } id
                    ? formats.TryGetValue(id, out var code) ? code : XlsxNumberFormat.TryGetBuiltInCode(id, out var builtIn) ? builtIn.Replace(XlsxNumberFormat.IsoDate, _dateFormat, StringComparison.Ordinal) : null
                    : null;

                var style = new SpreadsheetStyle
                {
                    NumberFormat = numberFormat is null or "General" ? null : numberFormat
                };

                if (Integer(format, "fontId") is { } fontId && fontId >= 0 && fontId < fonts.Count)
                {
                    var font = fonts[fontId];
                    style.Font = font.Font != defaultFont.Font ? font.Font : null;
                    style.Size = font.Size != defaultFont.Size ? font.Size : null;
                    style.Color = font.Color != defaultFont.Color ? font.Color : null;
                    style.Bold = font.Bold;
                    style.Italic = font.Italic;
                    style.Underline = font.Underline;
                    style.Strike = font.Strike;
                }

                if (Integer(format, "fillId") is { } fillId && fillId >= 0 && fillId < fills.Count)
                {
                    style.Fill = fills[fillId];
                }

                if (Integer(format, "borderId") is { } borderId && borderId >= 0 && borderId < borders.Count)
                {
                    var border = borders[borderId];
                    style.BorderTop = border.BorderTop;
                    style.BorderRight = border.BorderRight;
                    style.BorderBottom = border.BorderBottom;
                    style.BorderLeft = border.BorderLeft;
                }

                ReadAlignment(Child(format, "alignment"), style);

                // reading through the validation of the control drops what it would refuse
                _styles.Add(SpreadsheetStyle.FromJson(style.ToJson()));
                _calendarStyles.Add(XlsxNumberFormat.IsCalendarFormat(style.NumberFormat));
            }
        }

        /// <summary>
        /// Returns a copy of the style of a cell format, so that no two cells share one style
        /// object and changing one cell later never changes another.
        /// </summary>
        /// <param name="index">The index of the cell format.</param>
        /// <returns>The style, or null for an unformatted cell.</returns>
        private SpreadsheetStyle StyleAt(int index)
        {
            return index >= 0 && index < _styles.Count && _styles[index] is { } style ? Copy(style) : null;
        }

        /// <summary>
        /// Determines whether a cell format shows numbers as days of the calendar.
        /// </summary>
        /// <param name="index">The index of the cell format.</param>
        /// <returns>True for a date format, with or without a time; false for a time or a duration alone.</returns>
        private bool IsCalendarStyle(int index) => index >= 0 && index < _calendarStyles.Count && _calendarStyles[index];

        /// <summary>
        /// Reads a font into the font properties of a style.
        /// </summary>
        /// <param name="element">The font element.</param>
        /// <returns>The style holding the font.</returns>
        private SpreadsheetStyle ReadFont(XElement element)
        {
            return new SpreadsheetStyle
            {
                Font = Attribute(Child(element, "name"), "val"),
                Size = Number(Child(element, "sz"), "val"),
                Bold = FlagElement(element, "b"),
                Italic = FlagElement(element, "i"),
                Underline = Child(element, "u") is { } underline && Attribute(underline, "val") is not "none",
                Strike = FlagElement(element, "strike"),
                Color = Color(Child(element, "color"))
            };
        }

        /// <summary>
        /// Reads the background of a fill. Only solid fills and gradients carry a color the
        /// control can show; hatch patterns are left out.
        /// </summary>
        /// <param name="element">The fill element.</param>
        /// <returns>The color, or null.</returns>
        private string ReadFill(XElement element)
        {
            if (Child(element, "patternFill") is { } pattern)
            {
                return Attribute(pattern, "patternType") == "solid" ? Color(Child(pattern, "fgColor")) ?? Color(Child(pattern, "bgColor")) : null;
            }

            return Child(element, "gradientFill") is { } gradient ? Color(Child(Child(gradient, "stop"), "color")) : null;
        }

        /// <summary>
        /// Reads the four edges of a border.
        /// </summary>
        /// <param name="element">The border element.</param>
        /// <returns>The style holding the edges.</returns>
        private SpreadsheetStyle ReadBorder(XElement element)
        {
            return new SpreadsheetStyle
            {
                BorderTop = ReadEdge(Child(element, "top")),
                BorderRight = ReadEdge(Child(element, "right") ?? Child(element, "end")),
                BorderBottom = ReadEdge(Child(element, "bottom")),
                BorderLeft = ReadEdge(Child(element, "left") ?? Child(element, "start"))
            };
        }

        /// <summary>
        /// Reads one edge of a border. Excel knows more line styles than the control; each is
        /// mapped to the nearest one the control draws.
        /// </summary>
        /// <param name="element">The edge element, or null.</param>
        /// <returns>The edge, such as "thin #ff0000", or null for none.</returns>
        private string ReadEdge(XElement element)
        {
            var line = Attribute(element, "style") switch
            {
                "thin" or "hair" => "thin",
                "medium" => "medium",
                "thick" => "thick",
                "double" => "double",
                "dotted" or "dashDotDot" or "mediumDashDotDot" => "dotted",
                "dashed" or "mediumDashed" or "dashDot" or "mediumDashDot" or "slantDashDot" => "dashed",
                _ => null
            };

            if (line is null)
            {
                return null;
            }

            return Color(Child(element, "color")) is { } color ? line + " " + color : line;
        }

        /// <summary>
        /// Reads the alignment of a cell format into a style.
        /// </summary>
        /// <param name="element">The alignment element, or null.</param>
        /// <param name="style">The style to fill.</param>
        private static void ReadAlignment(XElement element, SpreadsheetStyle style)
        {
            if (element is null)
            {
                return;
            }

            style.Align = Attribute(element, "horizontal") switch
            {
                "left" or "fill" => "left",
                "center" or "centerContinuous" => "center",
                "right" => "right",
                "justify" or "distributed" => "justify",
                _ => null
            };

            style.VerticalAlign = Attribute(element, "vertical") switch
            {
                "top" or "justify" => "top",
                "center" or "distributed" => "middle",
                _ => null
            };

            style.Wrap = Flag(element, "wrapText");
            style.Indent = Integer(element, "indent") is int indent and > 0 ? Math.Min(indent, 15) : null;
        }

        /// <summary>
        /// Resolves a color element into the notation of the control.
        /// </summary>
        /// <param name="element">The color element, or null.</param>
        /// <returns>The color, such as "#4472c4", or null for the automatic color.</returns>
        private string Color(XElement element)
        {
            if (element is null || Flag(element, "auto"))
            {
                return null;
            }

            var rgb = Attribute(element, "rgb") is { } argb ? Argb(argb)
                : Integer(element, "theme") is { } theme ? (theme >= 0 && theme < _theme.Length ? _theme[theme] : null)
                // 64 and 65 stand for the system's text and window colors, which is no color of its own
                : Integer(element, "indexed") is { } indexed ? (indexed >= 0 && indexed < _palette.Length ? _palette[indexed] : null)
                : null;

            if (rgb is null)
            {
                return null;
            }

            if (Number(element, "tint") is { } tint && tint != 0)
            {
                rgb = Tint(rgb, Math.Clamp(tint, -1, 1));
            }

            return "#" + rgb.ToLowerInvariant();
        }

        /// <summary>
        /// Reads an ARGB or RGB value; the alpha channel is dropped, as Excel draws it opaque.
        /// </summary>
        /// <param name="value">The value, such as "FF4472C4".</param>
        /// <returns>The six hex digits, or null.</returns>
        private static string Argb(string value)
        {
            var rgb = value?.Length == 8 ? value[2..] : value;

            return IsHex(rgb) ? rgb : null;
        }

        /// <summary>
        /// Lightens or darkens a color the way Excel applies a tint: in the HSL space, moving
        /// the luminance towards white for a positive tint and towards black for a negative one.
        /// </summary>
        /// <param name="rgb">The six hex digits.</param>
        /// <param name="tint">The tint, from -1 to 1.</param>
        /// <returns>The tinted color as six hex digits.</returns>
        private static string Tint(string rgb, double tint)
        {
            var r = int.Parse(rgb.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            var g = int.Parse(rgb.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            var b = int.Parse(rgb.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;

            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            var l = (max + min) / 2;
            var d = max - min;
            var s = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1));
            var h = d == 0 ? 0
                : max == r ? 60 * (((g - b) / d % 6 + 6) % 6)
                : max == g ? 60 * ((b - r) / d + 2)
                : 60 * ((r - g) / d + 4);

            l = tint < 0 ? l * (1 + tint) : l * (1 - tint) + tint;

            var c = (1 - Math.Abs(2 * l - 1)) * s;
            var x = c * (1 - Math.Abs(h / 60 % 2 - 1));
            var m = l - c / 2;
            var (r1, g1, b1) = h switch
            {
                < 60 => (c, x, 0d),
                < 120 => (x, c, 0d),
                < 180 => (0d, c, x),
                < 240 => (0d, x, c),
                < 300 => (x, 0d, c),
                _ => (c, 0d, x)
            };

            static string Hex(double value) => ((int)Math.Round(Math.Clamp(value, 0, 1) * 255)).ToString("X2", CultureInfo.InvariantCulture);

            return Hex(r1 + m) + Hex(g1 + m) + Hex(b1 + m);
        }

        /// <summary>
        /// Determines whether a value consists of six hex digits.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>True for a color such as "4472C4".</returns>
        private static bool IsHex(string value) => value is { Length: 6 } && value.All(char.IsAsciiHexDigit);

        /// <summary>
        /// Copies a style.
        /// </summary>
        /// <param name="style">The style.</param>
        /// <returns>An equal style of its own.</returns>
        private static SpreadsheetStyle Copy(SpreadsheetStyle style)
        {
            return new SpreadsheetStyle
            {
                Font = style.Font,
                Size = style.Size,
                Bold = style.Bold,
                Italic = style.Italic,
                Underline = style.Underline,
                Strike = style.Strike,
                Wrap = style.Wrap,
                Color = style.Color,
                Fill = style.Fill,
                Align = style.Align,
                VerticalAlign = style.VerticalAlign,
                NumberFormat = style.NumberFormat,
                Indent = style.Indent,
                BorderTop = style.BorderTop,
                BorderRight = style.BorderRight,
                BorderBottom = style.BorderBottom,
                BorderLeft = style.BorderLeft
            };
        }
    }
}
