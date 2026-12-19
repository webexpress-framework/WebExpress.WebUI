using System;
using System.Globalization;
using System.Text;
using System.Xml;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// The namespaces and value notations shared by the parts of a workbook.
    /// </summary>
    internal static class XlsxXml
    {
        /// <summary>
        /// The namespace of SpreadsheetML.
        /// </summary>
        public const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        /// <summary>
        /// The namespace of relationship ids within a part.
        /// </summary>
        public const string Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        /// <summary>
        /// The namespace of relationship parts.
        /// </summary>
        public const string PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

        /// <summary>
        /// The namespace of the content type part.
        /// </summary>
        public const string ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";

        /// <summary>
        /// The namespace of DrawingML.
        /// </summary>
        public const string Drawing = "http://schemas.openxmlformats.org/drawingml/2006/main";

        /// <summary>
        /// The namespace of drawings anchored to a sheet.
        /// </summary>
        public const string SpreadsheetDrawing = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";

        /// <summary>
        /// The namespace of charts.
        /// </summary>
        public const string Chart = "http://schemas.openxmlformats.org/drawingml/2006/chart";

        /// <summary>
        /// The prefix of the relationship types of the office document.
        /// </summary>
        public const string RelationshipType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";

        /// <summary>
        /// The number of EMU (the unit of DrawingML) per pixel at 96 dpi.
        /// </summary>
        public const long EmuPerPixel = 9525;

        /// <summary>
        /// Returns the settings every part is written with.
        /// </summary>
        public static XmlWriterSettings Settings { get; } = new()
        {
            Encoding = new UTF8Encoding(false),
            Indent = false,
            NewLineHandling = NewLineHandling.Entitize,
            CheckCharacters = true,
            CloseOutput = false
        };

        /// <summary>
        /// Encodes a text the way SpreadsheetML strings carry it: characters XML cannot hold are
        /// written as <c>_xHHHH_</c>, and a literal sequence of that form is protected so that
        /// Excel does not decode it.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The encoded text.</returns>
        public static string Encode(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text ?? "";
            }

            StringBuilder builder = null;

            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                string replacement = null;

                if (ch == '_' && IsEscapeSequence(text, i))
                {
                    replacement = "_x005F_";
                }
                else if (char.IsHighSurrogate(ch) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    builder?.Append(ch).Append(text[i + 1]);
                    i++;

                    continue;
                }
                else if (!XmlConvert.IsXmlChar(ch))
                {
                    replacement = $"_x{(int)ch:X4}_";
                }

                if (replacement is not null)
                {
                    builder ??= new StringBuilder(text, 0, i, text.Length + 16);
                    builder.Append(replacement);
                }
                else
                {
                    builder?.Append(ch);
                }
            }

            return builder?.ToString() ?? text;
        }

        /// <summary>
        /// Decodes a SpreadsheetML string, the reverse of <see cref="Encode"/>: every
        /// <c>_xHHHH_</c> becomes the character it stands for, so <c>_x005F_</c> gives back
        /// the underscore that protected a literal sequence.
        /// </summary>
        /// <param name="text">The text as stored.</param>
        /// <returns>The decoded text.</returns>
        public static string Decode(string text)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("_x", StringComparison.Ordinal))
            {
                return text ?? "";
            }

            var builder = new StringBuilder(text.Length);

            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '_' && IsEscapeSequence(text, i))
                {
                    builder.Append((char)int.Parse(text.AsSpan(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    i += 6;
                }
                else
                {
                    builder.Append(text[i]);
                }
            }

            return builder.ToString();
        }

        /// <summary>
        /// Removes the characters XML cannot hold from a text that is not decoded by Excel, such
        /// as a property or a chart title.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The cleaned text.</returns>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text ?? "";
            }

            var builder = new StringBuilder(text.Length);

            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];

                if (char.IsHighSurrogate(ch) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    builder.Append(ch).Append(text[++i]);
                }
                else if (XmlConvert.IsXmlChar(ch))
                {
                    builder.Append(ch);
                }
            }

            return builder.ToString();
        }

        /// <summary>
        /// Determines whether white space at either end of a text must be declared as significant.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>True when the text starts or ends with white space.</returns>
        public static bool NeedsPreserve(string text)
        {
            return !string.IsNullOrEmpty(text) && (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1]));
        }

        /// <summary>
        /// Writes a text element whose surrounding white space is kept.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="prefix">The namespace prefix, or null.</param>
        /// <param name="name">The element name.</param>
        /// <param name="ns">The namespace.</param>
        /// <param name="text">The text, already encoded where the part decodes it.</param>
        public static void WriteText(XmlWriter writer, string prefix, string name, string ns, string text)
        {
            writer.WriteStartElement(prefix, name, ns);

            if (NeedsPreserve(text))
            {
                writer.WriteAttributeString("xml", "space", null, "preserve");
            }

            writer.WriteString(text);
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a number in the notation of XML schema.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The text.</returns>
        public static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>
        /// Writes a whole number.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The text.</returns>
        public static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Writes a flag as SpreadsheetML stores it.
        /// </summary>
        /// <param name="value">The flag.</param>
        /// <returns>"1" or "0".</returns>
        public static string Bool(bool value) => value ? "1" : "0";

        /// <summary>
        /// Writes an enumeration value in the lower camel case most SpreadsheetML types use.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The text.</returns>
        public static string Camel(Enum value)
        {
            var name = value.ToString();

            return char.ToLowerInvariant(name[0]) + name[1..];
        }

        /// <summary>
        /// Returns the text of an error value.
        /// </summary>
        /// <param name="error">The error.</param>
        /// <returns>The text, such as "#N/A".</returns>
        public static string ErrorText(XlsxError error)
        {
            return error switch
            {
                XlsxError.Null => "#NULL!",
                XlsxError.DivisionByZero => "#DIV/0!",
                XlsxError.Value => "#VALUE!",
                XlsxError.Reference => "#REF!",
                XlsxError.Name => "#NAME?",
                XlsxError.Number => "#NUM!",
                XlsxError.GettingData => "#GETTING_DATA",
                _ => "#N/A"
            };
        }

        /// <summary>
        /// Writes a color element.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="name">The element name, such as "color" or "fgColor".</param>
        /// <param name="color">The color.</param>
        public static void WriteColor(XmlWriter writer, string name, XlsxColor color)
        {
            writer.WriteStartElement(name, Main);

            if (color.IsAutomatic)
            {
                writer.WriteAttributeString("auto", "1");
            }
            else if (color.Theme is { } theme)
            {
                writer.WriteAttributeString("theme", Number((int)theme));

                if (color.Tint != 0)
                {
                    writer.WriteAttributeString("tint", Number(color.Tint));
                }
            }
            else
            {
                writer.WriteAttributeString("rgb", "FF" + (color.Rgb ?? "000000"));
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Determines whether an underscore starts a sequence Excel would decode.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="index">The position of the underscore.</param>
        /// <returns>True for <c>_xHHHH_</c>.</returns>
        private static bool IsEscapeSequence(string text, int index)
        {
            return index + 6 < text.Length
                && text[index + 1] == 'x'
                && char.IsAsciiHexDigit(text[index + 2])
                && char.IsAsciiHexDigit(text[index + 3])
                && char.IsAsciiHexDigit(text[index + 4])
                && char.IsAsciiHexDigit(text[index + 5])
                && text[index + 6] == '_';
        }
    }
}
