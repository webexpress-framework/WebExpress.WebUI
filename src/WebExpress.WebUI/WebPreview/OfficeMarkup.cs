using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// Builds the page a document is shown on. The page is XHTML composed of elements, so a text
    /// of a file stays a text, and drawings and formulas stand among the text without a second
    /// notation.
    /// </summary>
    internal static class OfficeMarkup
    {
        /// <summary>
        /// The namespace of HTML elements.
        /// </summary>
        public static readonly XNamespace Html = "http://www.w3.org/1999/xhtml";

        /// <summary>
        /// The namespace of drawings.
        /// </summary>
        public static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

        /// <summary>
        /// The namespace of formulas.
        /// </summary>
        public static readonly XNamespace Math = "http://www.w3.org/1998/Math/MathML";

        /// <summary>
        /// The drawing units of the office formats (EMU) in a CSS pixel.
        /// </summary>
        public const double EmuPerPixel = 9525;

        /// <summary>
        /// Fonts with serifs, by the beginning of their names.
        /// </summary>
        private static readonly string[] _serif = ["Times", "Cambria", "Georgia", "Garamond", "Palatino", "Book Antiqua", "Bookman", "Century", "Constantia", "Baskerville", "Didot", "Bodoni", "Rockwell", "Sitka", "Liberation Serif", "Noto Serif", "Minion"];

        /// <summary>
        /// Fonts of one width, by the beginning of their names.
        /// </summary>
        private static readonly string[] _fixed = ["Courier", "Consolas", "Lucida Console", "Cascadia", "Liberation Mono", "Menlo", "Monaco"];

        /// <summary>
        /// Font families whose cuts carry names of their own that few computers have; the family
        /// stands in for the cut.
        /// </summary>
        private static readonly string[] _families = ["Verdana", "Arial", "Calibri", "Cambria", "Georgia", "Segoe UI", "Franklin Gothic", "Gill Sans", "Century Gothic", "Rockwell", "Tahoma", "Trebuchet MS", "Aptos", "Avenir", "Neue Haas Grotesk", "Helvetica"];

        /// <summary>
        /// Creates an HTML element.
        /// </summary>
        /// <param name="name">The tag.</param>
        /// <param name="style">The inline style, or null.</param>
        /// <param name="content">The attributes and content.</param>
        /// <returns>The element.</returns>
        public static XElement Element(string name, string style, params object[] content)
        {
            return new XElement(Html + name, string.IsNullOrEmpty(style) ? null : new XAttribute("style", style), content);
        }

        /// <summary>
        /// Creates an element of a drawing.
        /// </summary>
        /// <param name="name">The tag.</param>
        /// <param name="attributes">The attributes; one without a value is left out.</param>
        /// <returns>The element.</returns>
        public static XElement Draw(string name, params ReadOnlySpan<(string Name, string Value)> attributes)
        {
            var element = new XElement(Svg + name);

            foreach (var (key, value) in attributes)
            {
                if (!string.IsNullOrEmpty(value))
                {
                    element.SetAttributeValue(key, value);
                }
            }

            return element;
        }

        /// <summary>
        /// Joins declarations to an inline style.
        /// </summary>
        /// <param name="declarations">The declarations; empty ones are left out.</param>
        /// <returns>The style.</returns>
        public static string Style(params IEnumerable<string> declarations)
        {
            return string.Join(";", declarations.Where(x => !string.IsNullOrEmpty(x)));
        }

        /// <summary>
        /// Writes a number as CSS and SVG expect it.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The text.</returns>
        public static string Number(double value)
        {
            return (double.IsFinite(value) ? System.Math.Round(value, 3) : 0).ToString("0.###", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Writes a length in CSS pixels.
        /// </summary>
        /// <param name="value">The length.</param>
        /// <returns>The text.</returns>
        public static string Pixels(double value) => Number(value) + "px";

        /// <summary>
        /// Returns the font list of a font: the font itself, its family where the name is that of
        /// a rare cut, metric replacements and the general kind.
        /// </summary>
        /// <param name="font">The name in the file, or null.</param>
        /// <returns>The value of font-family, or <see langword="null"/>.</returns>
        public static string FontFamily(string font)
        {
            // the name goes into a style, so nothing but the characters of a name passes
            var name = new string([.. (font ?? string.Empty).Where(x => char.IsLetterOrDigit(x) || x is ' ' or '-' or '_')]).Trim();

            if (name.Length is 0 or > 100)
            {
                return null;
            }

            var names = new List<string> { name };

            if (_families.FirstOrDefault(x => name.StartsWith(x + " ", StringComparison.OrdinalIgnoreCase)) is { } family)
            {
                if (name.Contains(" Cond", StringComparison.OrdinalIgnoreCase))
                {
                    // a narrow cut gives way to a narrow font, so the lines keep their length
                    names.Add(family == "Verdana" ? "Tahoma" : "Arial Narrow");
                }

                names.Add(family);
            }

            names.AddRange(names[^1].ToUpperInvariant() switch
            {
                "CALIBRI" or "CALIBRI LIGHT" => ["Carlito"],
                "CAMBRIA" or "CAMBRIA MATH" => ["Caladea"],
                "APTOS" or "APTOS DISPLAY" => ["Segoe UI"],
                "ARIAL" => ["Liberation Sans"],
                "TIMES NEW ROMAN" => ["Liberation Serif"],
                "COURIER NEW" => ["Liberation Mono"],
                _ => (string[])[]
            });

            return string.Join(",", names.Select(x => $"'{x}'")) + "," + (Starts(_serif, name) ? "serif" : Starts(_fixed, name) ? "monospace" : "sans-serif");
        }

        /// <summary>
        /// Returns the weight a font carries in its name, which the font standing in for it
        /// would lose.
        /// </summary>
        /// <param name="font">The font, or null.</param>
        /// <returns>The declaration, or <see langword="null"/> for a regular font.</returns>
        public static string FontWeight(string font)
        {
            return new[] { "bold", "black", "heavy" }.Any(x => font?.Contains(x, StringComparison.OrdinalIgnoreCase) == true) ? "font-weight:600" : null;
        }

        /// <summary>
        /// Returns the height of a single line as a multiple of the font size. A multiple of the
        /// line spacing is one of this height, which CSS cannot express.
        /// </summary>
        /// <param name="font">The font, or null.</param>
        /// <returns>The factor.</returns>
        public static double LineHeight(string font)
        {
            return (font ?? string.Empty).ToUpperInvariant() switch
            {
                "CALIBRI" or "CALIBRI LIGHT" or "CARLITO" => 1.22,
                "CAMBRIA" => 1.17,
                "ARIAL" or "TIMES NEW ROMAN" or "HELVETICA" => 1.15,
                "APTOS" or "APTOS DISPLAY" => 1.28,
                "SEGOE UI" => 1.33,
                "COURIER NEW" => 1.13,
                _ => 1.2
            };
        }

        /// <summary>
        /// Translates a text set in a symbol font into characters every font set covers.
        /// </summary>
        /// <param name="font">The font, or null.</param>
        /// <param name="text">The text.</param>
        /// <returns>The text; unchanged for any other font.</returns>
        public static string Symbols(string font, string text)
        {
            if (font is null || text is null)
            {
                return text;
            }

            // office writes symbols as the byte itself or in the private range from F000
            static char Plain(char symbol) => symbol is >= '\uF000' and <= '\uF0FF' ? (char)(symbol - 0xF000) : symbol;

            if (font.Equals("Symbol", StringComparison.OrdinalIgnoreCase))
            {
                return string.Concat(text.Select(x => SymbolEncoding.Symbol(Plain(x))));
            }

            if (font.StartsWith("Wingdings", StringComparison.OrdinalIgnoreCase) || font.Equals("Webdings", StringComparison.OrdinalIgnoreCase))
            {
                return string.Concat(text.Select(x => SymbolEncoding.Wingdings(Plain(x))));
            }

            if (font.Equals("MT Extra", StringComparison.OrdinalIgnoreCase))
            {
                return string.Concat(text.Select(x => SymbolEncoding.MathExtra(Plain(x))));
            }

            return text;
        }

        /// <summary>
        /// Writes the page so that an XML and an HTML parser read the same tree.
        /// </summary>
        /// <param name="title">The title.</param>
        /// <param name="css">The style sheet, without the characters a text escapes.</param>
        /// <param name="body">The content.</param>
        /// <returns>The document.</returns>
        public static string Page(string title, string css, params object[] body)
        {
            var root = new XElement(Html + "html",
                new XElement(Html + "head",
                    new XElement(Html + "meta", new XAttribute("charset", "utf-8")),
                    new XElement(Html + "title", title ?? string.Empty),
                    new XElement(Html + "style", css)),
                new XElement(Html + "body", body));

            foreach (var element in root.Descendants().Where(x => x.IsEmpty && x.Name.Namespace == Html && x.Name.LocalName is not ("meta" or "br" or "col" or "hr")).ToList())
            {
                // only an element without an end tag of its own may close itself in HTML
                element.SetValue(string.Empty);
            }

            return "<!DOCTYPE html>\n" + root.ToString(SaveOptions.DisableFormatting);
        }

        /// <summary>
        /// Determines whether a name starts with one of several beginnings.
        /// </summary>
        /// <param name="beginnings">The beginnings.</param>
        /// <param name="name">The name.</param>
        /// <returns><see langword="true"/> when it does.</returns>
        private static bool Starts(string[] beginnings, string name)
        {
            return beginnings.Any(x => name.StartsWith(x, StringComparison.OrdinalIgnoreCase));
        }
    }
}
