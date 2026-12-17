using System;
using System.Collections.Generic;
using System.Xml;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Collects the styles the cells of a workbook use into the indexed tables of the style
    /// part, folding equal fonts, fills, borders, number formats and formats into one entry.
    /// </summary>
    internal sealed class XlsxStyleTable
    {
        private readonly XlsxWorkbook _workbook;
        private readonly List<XlsxFont> _fonts = [];
        private readonly Dictionary<XlsxFont, int> _fontIndex = [];
        private readonly List<XlsxFill> _fills = [];
        private readonly Dictionary<XlsxFill, int> _fillIndex = [];
        private readonly List<XlsxBorder> _borders = [];
        private readonly Dictionary<XlsxBorder, int> _borderIndex = [];
        private readonly List<(int Id, string Code)> _numberFormats = [];
        private readonly Dictionary<string, int> _numberFormatIndex = [];
        private readonly List<FormatKey> _formats = [];
        private readonly Dictionary<FormatKey, int> _formatIndex = [];
        private readonly List<XlsxDifferentialStyle> _differentials = [];
        private readonly Dictionary<XlsxDifferentialStyle, int> _differentialIndex = [];

        /// <summary>
        /// One entry of the cell format table: indices into the other tables plus the parts of
        /// a style that are stored inline.
        /// </summary>
        private readonly record struct FormatKey(int NumberFormatId, int FontId, int FillId, int BorderId, XlsxAlignment Alignment, XlsxProtection Protection);

        /// <summary>
        /// Initializes a new instance of the class with the entries every style part starts
        /// with: the default font, the two fills Excel reserves, no border and the default format.
        /// </summary>
        /// <param name="workbook">The workbook.</param>
        public XlsxStyleTable(XlsxWorkbook workbook)
        {
            _workbook = workbook;

            FontId(XlsxFont.Default);

            // Excel reserves the first two fills and ignores what they say
            _fills.Add(XlsxFill.None);
            _fills.Add(new XlsxFill { Pattern = XlsxFillPattern.Gray125 });
            _fillIndex[XlsxFill.None] = 0;

            BorderId(XlsxBorder.None);
            StyleId(XlsxStyle.Default, null);
        }

        /// <summary>
        /// Returns the index of a cell format.
        /// </summary>
        /// <param name="style">The style, or null for the default.</param>
        /// <param name="defaultNumberFormat">The number format used when the style has none, chosen by the type of the value, or null.</param>
        /// <returns>The index into the cell format table.</returns>
        public int StyleId(XlsxStyle style, string defaultNumberFormat)
        {
            style ??= XlsxStyle.Default;

            var key = new FormatKey(
                NumberFormatId(style.NumberFormat ?? defaultNumberFormat),
                FontId(style.Font ?? XlsxFont.Default),
                FillId(style.Fill ?? XlsxFill.None),
                BorderId(style.Border ?? XlsxBorder.None),
                style.Alignment ?? XlsxAlignment.Default,
                style.Protection ?? XlsxProtection.Default);

            if (!_formatIndex.TryGetValue(key, out var index))
            {
                index = _formats.Count;
                _formats.Add(key);
                _formatIndex.Add(key, index);
            }

            return index;
        }

        /// <summary>
        /// Returns the index of a differential format.
        /// </summary>
        /// <param name="style">The style.</param>
        /// <returns>The index into the differential format table.</returns>
        public int DifferentialId(XlsxDifferentialStyle style)
        {
            if (!_differentialIndex.TryGetValue(style, out var index))
            {
                index = _differentials.Count;
                _differentials.Add(style);
                _differentialIndex.Add(style, index);

                if (style.NumberFormat is not null)
                {
                    NumberFormatId(style.NumberFormat);
                }
            }

            return index;
        }

        /// <summary>
        /// Writes the style part.
        /// </summary>
        /// <param name="writer">The writer.</param>
        public void Write(XmlWriter writer)
        {
            var ns = XlsxXml.Main;

            writer.WriteStartElement("styleSheet", ns);

            if (_numberFormats.Count > 0)
            {
                writer.WriteStartElement("numFmts", ns);
                writer.WriteAttributeString("count", XlsxXml.Number(_numberFormats.Count));

                foreach (var (id, code) in _numberFormats)
                {
                    WriteNumberFormat(writer, id, code);
                }

                writer.WriteEndElement();
            }

            writer.WriteStartElement("fonts", ns);
            writer.WriteAttributeString("count", XlsxXml.Number(_fonts.Count));

            for (var i = 0; i < _fonts.Count; i++)
            {
                WriteFont(writer, "font", _fonts[i], false, i == 0);
            }

            writer.WriteEndElement();

            writer.WriteStartElement("fills", ns);
            writer.WriteAttributeString("count", XlsxXml.Number(_fills.Count));

            foreach (var fill in _fills)
            {
                WriteFill(writer, fill);
            }

            writer.WriteEndElement();

            writer.WriteStartElement("borders", ns);
            writer.WriteAttributeString("count", XlsxXml.Number(_borders.Count));

            foreach (var border in _borders)
            {
                WriteBorder(writer, border);
            }

            writer.WriteEndElement();

            writer.WriteStartElement("cellStyleXfs", ns);
            writer.WriteAttributeString("count", "1");
            writer.WriteStartElement("xf", ns);
            writer.WriteAttributeString("numFmtId", "0");
            writer.WriteAttributeString("fontId", "0");
            writer.WriteAttributeString("fillId", "0");
            writer.WriteAttributeString("borderId", "0");
            writer.WriteEndElement();
            writer.WriteEndElement();

            writer.WriteStartElement("cellXfs", ns);
            writer.WriteAttributeString("count", XlsxXml.Number(_formats.Count));

            foreach (var format in _formats)
            {
                WriteFormat(writer, format);
            }

            writer.WriteEndElement();

            writer.WriteStartElement("cellStyles", ns);
            writer.WriteAttributeString("count", "1");
            writer.WriteStartElement("cellStyle", ns);
            writer.WriteAttributeString("name", "Normal");
            writer.WriteAttributeString("xfId", "0");
            writer.WriteAttributeString("builtinId", "0");
            writer.WriteEndElement();
            writer.WriteEndElement();

            writer.WriteStartElement("dxfs", ns);
            writer.WriteAttributeString("count", XlsxXml.Number(_differentials.Count));

            foreach (var differential in _differentials)
            {
                WriteDifferential(writer, differential);
            }

            writer.WriteEndElement();

            writer.WriteStartElement("tableStyles", ns);
            writer.WriteAttributeString("count", "0");
            writer.WriteAttributeString("defaultTableStyle", "TableStyleMedium2");
            writer.WriteAttributeString("defaultPivotStyle", "PivotStyleLight16");
            writer.WriteEndElement();

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the runs of a rich text, whose fonts are stored inline.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="text">The rich text.</param>
        public static void WriteRichText(XmlWriter writer, XlsxRichText text)
        {
            foreach (var run in text.Runs)
            {
                writer.WriteStartElement("r", XlsxXml.Main);

                if (run.Font is not null)
                {
                    WriteFont(writer, "rPr", run.Font, true, false);
                }

                XlsxXml.WriteText(writer, null, "t", XlsxXml.Main, XlsxXml.Encode(run.Text));
                writer.WriteEndElement();
            }
        }

        /// <summary>
        /// Returns the index of a font, completing it with the defaults of the workbook.
        /// </summary>
        /// <param name="font">The font.</param>
        /// <returns>The index.</returns>
        private int FontId(XlsxFont font)
        {
            var resolved = font with
            {
                Name = font.Name ?? _workbook.DefaultFontName,
                Size = font.Size ?? _workbook.DefaultFontSize
            };

            if (!_fontIndex.TryGetValue(resolved, out var index))
            {
                index = _fonts.Count;
                _fonts.Add(resolved);
                _fontIndex.Add(resolved, index);
            }

            return index;
        }

        /// <summary>
        /// Returns the index of a fill.
        /// </summary>
        /// <param name="fill">The fill.</param>
        /// <returns>The index.</returns>
        private int FillId(XlsxFill fill)
        {
            if (!fill.IsGradient && fill.Pattern == XlsxFillPattern.None)
            {
                return 0;
            }

            if (!_fillIndex.TryGetValue(fill, out var index))
            {
                index = _fills.Count;
                _fills.Add(fill);
                _fillIndex.Add(fill, index);
            }

            return index;
        }

        /// <summary>
        /// Returns the index of a border.
        /// </summary>
        /// <param name="border">The border.</param>
        /// <returns>The index.</returns>
        private int BorderId(XlsxBorder border)
        {
            if (!_borderIndex.TryGetValue(border, out var index))
            {
                index = _borders.Count;
                _borders.Add(border);
                _borderIndex.Add(border, index);
            }

            return index;
        }

        /// <summary>
        /// Returns the id of a number format, registering a format of the workbook's own.
        /// </summary>
        /// <param name="code">The format code, or null for General.</param>
        /// <returns>The id.</returns>
        private int NumberFormatId(string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return 0;
            }

            if (XlsxNumberFormat.TryGetBuiltInId(code, out var id))
            {
                return id;
            }

            if (!_numberFormatIndex.TryGetValue(code, out id))
            {
                id = XlsxNumberFormat.FirstCustomId + _numberFormats.Count;
                _numberFormats.Add((id, code));
                _numberFormatIndex.Add(code, id);
            }

            return id;
        }

        /// <summary>
        /// Writes a number format.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="id">The id.</param>
        /// <param name="code">The format code.</param>
        private static void WriteNumberFormat(XmlWriter writer, int id, string code)
        {
            writer.WriteStartElement("numFmt", XlsxXml.Main);
            writer.WriteAttributeString("numFmtId", XlsxXml.Number(id));
            writer.WriteAttributeString("formatCode", XlsxXml.Clean(code));
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a font, as an entry of the font table, as the font of a rich text run or as
        /// the font change of a differential format.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="element">The element name: "font" or "rPr".</param>
        /// <param name="font">The font.</param>
        /// <param name="run">Whether the font belongs to a rich text run, which names the face differently.</param>
        /// <param name="isDefault">Whether it is the default font of the workbook, which follows the theme.</param>
        private static void WriteFont(XmlWriter writer, string element, XlsxFont font, bool run, bool isDefault)
        {
            var ns = XlsxXml.Main;

            writer.WriteStartElement(element, ns);

            if (font.Bold)
            {
                writer.WriteElementString("b", ns, null);
            }

            if (font.Italic)
            {
                writer.WriteElementString("i", ns, null);
            }

            if (font.Strike)
            {
                writer.WriteElementString("strike", ns, null);
            }

            if (font.Outline)
            {
                writer.WriteElementString("outline", ns, null);
            }

            if (font.Shadow)
            {
                writer.WriteElementString("shadow", ns, null);
            }

            if (font.Underline != XlsxUnderline.None)
            {
                writer.WriteStartElement("u", ns);

                if (font.Underline != XlsxUnderline.Single)
                {
                    writer.WriteAttributeString("val", XlsxXml.Camel(font.Underline));
                }

                writer.WriteEndElement();
            }

            if (font.VerticalAlign != XlsxFontVerticalAlign.Baseline)
            {
                writer.WriteStartElement("vertAlign", ns);
                writer.WriteAttributeString("val", XlsxXml.Camel(font.VerticalAlign));
                writer.WriteEndElement();
            }

            if (font.Size is { } size)
            {
                writer.WriteStartElement("sz", ns);
                writer.WriteAttributeString("val", XlsxXml.Number(size));
                writer.WriteEndElement();
            }

            if (font.Color is { } color && color != default)
            {
                XlsxXml.WriteColor(writer, "color", color);
            }
            else if (element == "font" && !run)
            {
                XlsxXml.WriteColor(writer, "color", XlsxColor.FromTheme(XlsxThemeColor.Text1));
            }

            if (font.Name is not null)
            {
                writer.WriteStartElement(run ? "rFont" : "name", ns);
                writer.WriteAttributeString("val", XlsxXml.Clean(font.Name));
                writer.WriteEndElement();

                writer.WriteStartElement("family", ns);
                writer.WriteAttributeString("val", "2");
                writer.WriteEndElement();
            }

            if (isDefault)
            {
                writer.WriteStartElement("scheme", ns);
                writer.WriteAttributeString("val", "minor");
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a fill.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="fill">The fill.</param>
        private static void WriteFill(XmlWriter writer, XlsxFill fill)
        {
            var ns = XlsxXml.Main;

            writer.WriteStartElement("fill", ns);

            if (fill.IsGradient)
            {
                writer.WriteStartElement("gradientFill", ns);

                if (fill.GradientType == XlsxGradientType.Path)
                {
                    writer.WriteAttributeString("type", "path");

                    foreach (var side in new[] { "left", "right", "top", "bottom" })
                    {
                        writer.WriteAttributeString(side, "0.5");
                    }
                }
                else if (fill.GradientDegree != 0)
                {
                    writer.WriteAttributeString("degree", XlsxXml.Number(fill.GradientDegree));
                }

                WriteStop(writer, 0, fill.GradientStart.Value);
                WriteStop(writer, 1, fill.GradientEnd.Value);
                writer.WriteEndElement();
            }
            else
            {
                writer.WriteStartElement("patternFill", ns);
                writer.WriteAttributeString("patternType", XlsxXml.Camel(fill.Pattern));

                if (fill.Pattern != XlsxFillPattern.None)
                {
                    if (fill.Foreground is { } foreground)
                    {
                        XlsxXml.WriteColor(writer, "fgColor", foreground);
                    }

                    if (fill.Background is { } background)
                    {
                        XlsxXml.WriteColor(writer, "bgColor", background);
                    }
                    else if (fill.Pattern == XlsxFillPattern.Solid)
                    {
                        // Excel writes indexed 64 (the system background) for a solid fill
                        writer.WriteStartElement("bgColor", ns);
                        writer.WriteAttributeString("indexed", "64");
                        writer.WriteEndElement();
                    }
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes one stop of a gradient.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="position">The position, 0 or 1.</param>
        /// <param name="color">The color.</param>
        private static void WriteStop(XmlWriter writer, int position, XlsxColor color)
        {
            writer.WriteStartElement("stop", XlsxXml.Main);
            writer.WriteAttributeString("position", XlsxXml.Number(position));
            XlsxXml.WriteColor(writer, "color", color);
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a border.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="border">The border.</param>
        private static void WriteBorder(XmlWriter writer, XlsxBorder border)
        {
            writer.WriteStartElement("border", XlsxXml.Main);

            if (border.DiagonalUp)
            {
                writer.WriteAttributeString("diagonalUp", "1");
            }

            if (border.DiagonalDown)
            {
                writer.WriteAttributeString("diagonalDown", "1");
            }

            WriteEdge(writer, "left", border.Left);
            WriteEdge(writer, "right", border.Right);
            WriteEdge(writer, "top", border.Top);
            WriteEdge(writer, "bottom", border.Bottom);
            WriteEdge(writer, "diagonal", border.Diagonal);
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes one edge of a border; an absent edge is written empty, as Excel expects.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="name">The element name.</param>
        /// <param name="edge">The edge, or null.</param>
        private static void WriteEdge(XmlWriter writer, string name, XlsxBorderEdge edge)
        {
            writer.WriteStartElement(name, XlsxXml.Main);

            if (edge is not null && edge.Style != XlsxBorderStyle.None)
            {
                writer.WriteAttributeString("style", XlsxXml.Camel(edge.Style));
                XlsxXml.WriteColor(writer, "color", edge.Color ?? XlsxColor.Automatic);
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes an entry of the cell format table.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="format">The entry.</param>
        private static void WriteFormat(XmlWriter writer, FormatKey format)
        {
            var hasAlignment = format.Alignment != XlsxAlignment.Default;
            var hasProtection = format.Protection != XlsxProtection.Default;

            writer.WriteStartElement("xf", XlsxXml.Main);
            writer.WriteAttributeString("numFmtId", XlsxXml.Number(format.NumberFormatId));
            writer.WriteAttributeString("fontId", XlsxXml.Number(format.FontId));
            writer.WriteAttributeString("fillId", XlsxXml.Number(format.FillId));
            writer.WriteAttributeString("borderId", XlsxXml.Number(format.BorderId));
            writer.WriteAttributeString("xfId", "0");

            if (format.NumberFormatId != 0)
            {
                writer.WriteAttributeString("applyNumberFormat", "1");
            }

            if (format.FontId != 0)
            {
                writer.WriteAttributeString("applyFont", "1");
            }

            if (format.FillId != 0)
            {
                writer.WriteAttributeString("applyFill", "1");
            }

            if (format.BorderId != 0)
            {
                writer.WriteAttributeString("applyBorder", "1");
            }

            if (hasAlignment)
            {
                writer.WriteAttributeString("applyAlignment", "1");
            }

            if (hasProtection)
            {
                writer.WriteAttributeString("applyProtection", "1");
            }

            if (hasAlignment)
            {
                WriteAlignment(writer, format.Alignment);
            }

            if (hasProtection)
            {
                writer.WriteStartElement("protection", XlsxXml.Main);

                if (!format.Protection.Locked)
                {
                    writer.WriteAttributeString("locked", "0");
                }

                if (format.Protection.Hidden)
                {
                    writer.WriteAttributeString("hidden", "1");
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes an alignment.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="alignment">The alignment.</param>
        private static void WriteAlignment(XmlWriter writer, XlsxAlignment alignment)
        {
            writer.WriteStartElement("alignment", XlsxXml.Main);

            if (alignment.Horizontal != XlsxHorizontalAlignment.General)
            {
                writer.WriteAttributeString("horizontal", XlsxXml.Camel(alignment.Horizontal));
            }

            if (alignment.Vertical != XlsxVerticalAlignment.Bottom)
            {
                writer.WriteAttributeString("vertical", XlsxXml.Camel(alignment.Vertical));
            }

            if (alignment.TextRotation != 0)
            {
                // the file stores clockwise rotation as 91 to 180
                var rotation = alignment.TextRotation is < 0 and >= -90 ? 90 - alignment.TextRotation : alignment.TextRotation;
                writer.WriteAttributeString("textRotation", XlsxXml.Number(rotation is >= 0 and <= 180 or 255 ? rotation : 0));
            }

            if (alignment.WrapText)
            {
                writer.WriteAttributeString("wrapText", "1");
            }

            if (alignment.Indent > 0)
            {
                writer.WriteAttributeString("indent", XlsxXml.Number(Math.Min(alignment.Indent, 250)));
            }

            if (alignment.JustifyLastLine)
            {
                writer.WriteAttributeString("justifyLastLine", "1");
            }

            if (alignment.ShrinkToFit)
            {
                writer.WriteAttributeString("shrinkToFit", "1");
            }

            if (alignment.ReadingOrder != XlsxReadingOrder.Context)
            {
                writer.WriteAttributeString("readingOrder", XlsxXml.Number((int)alignment.ReadingOrder));
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a differential format.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="style">The style.</param>
        private void WriteDifferential(XmlWriter writer, XlsxDifferentialStyle style)
        {
            var ns = XlsxXml.Main;

            writer.WriteStartElement("dxf", ns);

            if (style.Font is not null)
            {
                // a rule cannot change face or size, so they are left out
                WriteFont(writer, "font", style.Font with { Name = null, Size = null }, true, false);
            }

            if (style.NumberFormat is not null)
            {
                WriteNumberFormat(writer, NumberFormatId(style.NumberFormat), style.NumberFormat);
            }

            if (style.FillColor is { } fill)
            {
                // a differential solid fill takes its color from the background, unlike a cell fill
                writer.WriteStartElement("fill", ns);
                writer.WriteStartElement("patternFill", ns);
                XlsxXml.WriteColor(writer, "bgColor", fill);
                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            if (style.Border is not null)
            {
                WriteBorder(writer, style.Border);
            }

            writer.WriteEndElement();
        }
    }
}
