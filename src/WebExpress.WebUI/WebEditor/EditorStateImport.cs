using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebHtml.Parser;

namespace WebExpress.WebUI.WebEditor
{
    /// <summary>
    /// Builds the nodes of an editor document from text and from parsed markup
    /// (<see cref="EditorState.FromText"/>, <see cref="EditorState.FromHtml"/>).
    /// </summary>
    internal static class EditorStateImport
    {
        private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private static readonly HashSet<string> TextBlocks = new(StringComparer.OrdinalIgnoreCase) { "p", "h1", "h2", "h3", "h4", "h5", "h6", "pre" };

        private static readonly HashSet<string> Containers = new(StringComparer.OrdinalIgnoreCase) { "blockquote", "ul", "ol", "li", "table", "thead", "tbody", "tfoot", "tr", "td", "th" };

        private static readonly HashSet<string> Transparent = new(StringComparer.OrdinalIgnoreCase)
        {
            "div", "section", "article", "aside", "header", "footer", "main", "nav", "figure", "figcaption", "address", "details", "summary", "dl", "dt", "dd", "center"
        };

        private static readonly HashSet<string> Dropped = new(StringComparer.OrdinalIgnoreCase)
        {
            "script", "style", "template", "iframe", "object", "embed", "noscript", "head", "title", "meta", "link", "colgroup", "col", "svg", "math", "input", "select", "textarea"
        };

        private static readonly Dictionary<string, string> Marks = new(StringComparer.OrdinalIgnoreCase)
        {
            ["b"] = "bold", ["strong"] = "bold", ["i"] = "italic", ["em"] = "italic", ["u"] = "underline", ["s"] = "strikethrough",
            ["del"] = "strikethrough", ["strike"] = "strikethrough", ["code"] = "code", ["sup"] = "superscript", ["sub"] = "subscript"
        };

        /// <summary>
        /// The tag of every element the import tells apart, by the class the parser reads it as.
        /// </summary>
        private static readonly Dictionary<Type, string> Names = TextBlocks.Concat(Containers).Concat(Transparent).Concat(Dropped).Concat(Marks.Keys)
            .Concat(["hr", "br", "img", "a"])
            .Where(HtmlElementFactory.IsKnown)
            .ToDictionary(x => HtmlElementFactory.Create(x).GetType(), x => x);

        /// <summary>
        /// Returns the tag of a parsed element.
        /// </summary>
        /// <param name="element">The element, or null for a text.</param>
        /// <returns>The tag in lower case; empty for an element the import does not know.</returns>
        private static string Name(HtmlElement element)
        {
            return element is not null && Names.TryGetValue(element.GetType(), out var name) ? name : string.Empty;
        }

        /// <summary>
        /// Serializes blocks as a document.
        /// </summary>
        /// <param name="blocks">The blocks.</param>
        /// <returns>The serialized editor document.</returns>
        public static string Serialize(IEnumerable<JsonObject> blocks)
        {
            var children = new JsonArray([.. blocks]);

            if (children.Count == 0)
            {
                children.Add(Paragraph(string.Empty));
            }

            return new JsonObject
            {
                ["version"] = 1,
                ["doc"] = new JsonObject { ["type"] = "doc", ["children"] = children }
            }.ToJsonString(Options);
        }

        /// <summary>
        /// Returns a paragraph of plain text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The paragraph.</returns>
        public static JsonObject Paragraph(string text)
        {
            return Node("p", text.Length == 0 ? [] : [Run(text, new Dictionary<string, string>())]);
        }

        /// <summary>
        /// Converts parsed markup into blocks. Text and inline elements that stand between blocks
        /// are gathered in a paragraph.
        /// </summary>
        /// <param name="nodes">The parsed nodes.</param>
        /// <returns>The blocks.</returns>
        public static List<JsonObject> Blocks(IEnumerable<IHtmlNode> nodes)
        {
            var blocks = new List<JsonObject>();
            var line = new List<JsonObject>();

            void Flush()
            {
                if (line.Any(x => x["type"].ToString() != "text" || !string.IsNullOrWhiteSpace(x["text"].ToString())))
                {
                    blocks.Add(Node("p", line));
                }

                line = [];
            }

            foreach (var node in nodes)
            {
                var element = node as HtmlElement;
                var name = Name(element);

                if (element is null || !(TextBlocks.Contains(name) || Containers.Contains(name) || Transparent.Contains(name) || name == "hr"))
                {
                    line.AddRange(Inline(node, [], false));

                    continue;
                }

                Flush();

                if (Transparent.Contains(name))
                {
                    blocks.AddRange(Blocks(element.Elements));
                }
                else if (TextBlocks.Contains(name))
                {
                    blocks.Add(Node(name, element.Elements.SelectMany(x => Inline(x, [], name == "pre"))));
                }
                else
                {
                    blocks.Add(Node(name, Structure(name, element)));
                }
            }

            Flush();

            return blocks;
        }

        /// <summary>
        /// Returns the children of a container: the rows and entries of a table or a list, the
        /// blocks of everything else.
        /// </summary>
        /// <param name="name">The name of the container.</param>
        /// <param name="element">The container.</param>
        /// <returns>The children.</returns>
        private static IEnumerable<JsonObject> Structure(string name, HtmlElement element)
        {
            if (name is not ("ul" or "ol" or "table" or "thead" or "tbody" or "tfoot" or "tr"))
            {
                return Blocks(element.Elements);
            }

            // the white space between the entries is no entry
            return Blocks(element.Elements).Where(x => Containers.Contains(x["type"].ToString()));
        }

        /// <summary>
        /// Converts a node inside a line of text.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="marks">The marks around it.</param>
        /// <param name="verbatim">Whether white space is kept.</param>
        /// <returns>The inline nodes.</returns>
        private static IEnumerable<JsonObject> Inline(IHtmlNode node, Dictionary<string, string> marks, bool verbatim)
        {
            if (node is HtmlText text)
            {
                var value = verbatim ? text.Value ?? string.Empty : Regex.Replace(text.Value ?? string.Empty, @"[ \t\r\n]+", " ");

                return value.Length == 0 ? [] : [Run(value, marks)];
            }

            var element = node as HtmlElement;
            var name = Name(element);

            if (element is null || Dropped.Contains(name))
            {
                return [];
            }

            switch (name)
            {
                case "br":
                    return [Node("br", [])];
                case "img":
                    return Attribute(element, "src") is { Length: > 0 } source ? [Image(element, source, marks)] : [];
            }

            var inner = new Dictionary<string, string>(marks);

            if (Marks.TryGetValue(name, out var mark))
            {
                inner[mark] = null;
            }
            else if (name == "a" && Attribute(element, "href") is { Length: > 0 } href)
            {
                inner["link"] = href;
            }

            return element.Elements.SelectMany(x => Inline(x, inner, verbatim));
        }

        /// <summary>
        /// Returns a picture.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="source">The address.</param>
        /// <param name="marks">The marks around it, of which a link is kept.</param>
        /// <returns>The node.</returns>
        private static JsonObject Image(HtmlElement element, string source, Dictionary<string, string> marks)
        {
            var attributes = new JsonObject { ["src"] = source, ["alt"] = Attribute(element, "alt") ?? string.Empty, ["align"] = "inline" };

            foreach (var name in new[] { "width", "height" })
            {
                if (Attribute(element, name) is { Length: > 0 } size)
                {
                    attributes[name] = size;
                }
            }

            if (marks.TryGetValue("link", out var href))
            {
                attributes["link"] = new JsonObject { ["href"] = href };
            }

            return new JsonObject { ["type"] = "image", ["attrs"] = attributes };
        }

        /// <summary>
        /// Returns an attribute of a parsed element.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="name">The name of the attribute.</param>
        /// <returns>The value, or null.</returns>
        private static string Attribute(HtmlElement element, string name)
        {
            return element.Attributes.OfType<HtmlAttribute>().FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;
        }

        /// <summary>
        /// Returns a run of text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="marks">The marks; a mark with a value is a link.</param>
        /// <returns>The node.</returns>
        private static JsonObject Run(string text, Dictionary<string, string> marks)
        {
            return new JsonObject
            {
                ["type"] = "text",
                ["text"] = text,
                ["marks"] = new JsonObject(marks.Select(x => KeyValuePair.Create<string, JsonNode>(x.Key, x.Value is null ? true : new JsonObject { ["href"] = x.Value })))
            };
        }

        /// <summary>
        /// Returns a node with children.
        /// </summary>
        /// <param name="type">The type of the node.</param>
        /// <param name="children">The children.</param>
        /// <returns>The node.</returns>
        private static JsonObject Node(string type, IEnumerable<JsonObject> children)
        {
            return new JsonObject { ["type"] = type, ["attrs"] = new JsonObject(), ["children"] = new JsonArray([.. children]) };
        }
    }
}
