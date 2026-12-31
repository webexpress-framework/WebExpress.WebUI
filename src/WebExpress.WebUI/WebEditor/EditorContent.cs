using System.Collections.Generic;
using System.Linq;
using System.Text;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebHtml.Parser;
using WebExpress.WebUI.WebMarkdown;
using WebExpress.WebUI.WebPdf;

namespace WebExpress.WebUI.WebEditor
{
    /// <summary>
    /// Reads the value the WYSIWYG editor stores and hands back the document inside it.
    /// <para>
    /// The editor does not store a document, it stores its working surface: an add-on sits in
    /// a frame that names it, offers its settings and can be dragged; instruction texts
    /// address whoever edits the document; and blocks that must not be typed into are fenced
    /// by empty paragraphs the caret needs. On a page that scaffolding is removed on the
    /// client by <c>ContentFormat</c>, the reading view. Away from a browser - converting a
    /// stored value to Markdown or PDF, indexing it, mailing it - there is no client, and this
    /// class applies the same rules on the server.
    /// </para>
    /// <para>
    /// It works on the stored value alone and knows no control, page or render context, so
    /// exports and background jobs can read a document without pulling in the web layer. The
    /// output formats depend on nothing editor specific either: this class removes the
    /// scaffolding and hands the plain document to <see cref="MarkdownRendererHtmlToMarkdown"/>
    /// or <see cref="PdfRendererHtml"/>.
    /// </para>
    /// <para>
    /// The two implementations are held together by a shared fixture rather than by shared
    /// code, because they work on different trees and produce different output: see
    /// <c>Data/editor-content.fixture.json</c>, which both the C# and the JavaScript tests
    /// read. A rule added on one side and forgotten on the other fails there.
    /// </para>
    /// </summary>
    public static class EditorContent
    {
        /// <summary>
        /// The classes of elements that exist only so the document can be edited, and that
        /// therefore carry nothing a reader should see.
        /// </summary>
        private static readonly string[] Chrome =
        [
            "wx-editor-instruction",
            "wx-editor-placeholder",
            "wx-drop-marker",
            "wx-col-resizer",
            "wx-addon-drag-handle",
            "wx-addon-settings-btn",
            "wx-editor-toolbar",
            "wx-editor-status"
        ];

        /// <summary>
        /// The classes the editor puts on the body of every add-on frame to lay it out inside
        /// the card. Whatever else the body carries is the presentation of the add-on.
        /// </summary>
        private static readonly string[] BodyFrame =
        [
            "card-body",
            "p-2",
            "wx-addon-body-container",
            "wx-addon-body-widget"
        ];

        /// <summary>
        /// Converts a stored editor value into Markdown.
        /// </summary>
        /// <param name="html">The value as the editor stores it.</param>
        /// <returns>The Markdown representation, or an empty string for no input.</returns>
        public static string ConvertToMarkdown(string html)
        {
            return ReadDocument(html).ConvertToMarkdown();
        }

        /// <summary>
        /// Converts a stored editor value into a PDF document. Markup that did not come from
        /// the editor carries no scaffolding and is better served by
        /// <see cref="PdfRendererHtml.ConvertHtmlToPdf"/>; Markdown by
        /// <see cref="PdfRendererMarkdown.ConvertMarkdownToPdf"/>.
        /// </summary>
        /// <remarks>
        /// A block add-on an <see cref="IPdfPlugin"/> is registered for under its name is handed to
        /// that plugin with its settings and its content; any other one shows its content, as in
        /// every format without a browser.
        /// </remarks>
        /// <param name="html">The value as the editor stores it.</param>
        /// <returns>The PDF document, ready to be configured and saved; empty for no input.</returns>
        public static PdfDocument ConvertToPdf(string html)
        {
            return ReadDocument(html, x => PdfPluginRegistry.Get(x) is not null).ConvertToPdf();
        }

        /// <summary>
        /// Reads a stored editor value and returns the nodes of the document, with the
        /// editing scaffolding removed.
        /// <para>
        /// The nodes are returned rather than markup, so that callers can walk the document;
        /// written back, parsed nodes reproduce the markup they were read from. Callers that
        /// want another format go through <see cref="ConvertToMarkdown"/> or
        /// <see cref="ConvertToPdf"/>.
        /// </para>
        /// </summary>
        /// <param name="html">The value as the editor stores it.</param>
        /// <returns>The document nodes.</returns>
        public static IReadOnlyList<IHtmlNode> ReadDocument(string html)
        {
            return ReadDocument(html, null);
        }

        /// <summary>
        /// Reads a stored editor value and keeps the add-ons somebody else renders.
        /// </summary>
        /// <param name="html">The value as the editor stores it.</param>
        /// <param name="isPlugin">Tells by its name whether a block add-on is rendered by somebody
        /// else, or null when none is.</param>
        /// <returns>The nodes of the document.</returns>
        private static IReadOnlyList<IHtmlNode> ReadDocument(string html, System.Func<string, bool> isPlugin)
        {
            if (string.IsNullOrEmpty(html))
            {
                return [];
            }

            if (EditorState.IsState(html))
            {
                html = EditorState.ToHtml(html, isPlugin);
            }

            var reading = new Reading();
            var nodes = Strip(new HtmlParser().Parse(html), reading);

            return DropTypingSpace(nodes, reading);
        }

        /// <summary>
        /// What stripping learns about the add-ons of a document. The frames are gone
        /// afterwards, but the client keeps a marker element in their place, so deciding
        /// like the client needs to know where they were.
        /// </summary>
        private sealed class Reading
        {
            /// <summary>
            /// Gets the nodes that replaced a block add-on frame.
            /// </summary>
            public HashSet<IHtmlNode> Unwrapped { get; } = [];

            /// <summary>
            /// Gets the elements that held an add-on frame, block or inline, at any depth.
            /// </summary>
            public HashSet<IHtmlNode> Carriers { get; } = [];

            /// <summary>
            /// Gets or sets the number of add-on frames read so far.
            /// </summary>
            public int Frames { get; set; }
        }

        /// <summary>
        /// Removes the scaffolding from a sequence of nodes, recursively.
        /// </summary>
        /// <param name="nodes">The nodes to read.</param>
        /// <param name="reading">Collects where the add-ons were.</param>
        /// <returns>The remaining nodes.</returns>
        private static List<IHtmlNode> Strip(IEnumerable<IHtmlNode> nodes, Reading reading)
        {
            var result = new List<IHtmlNode>();

            foreach (var node in nodes)
            {
                if (node is not HtmlElement element)
                {
                    result.Add(node);
                    continue;
                }

                if (IsChrome(element))
                {
                    continue;
                }

                if (HasClass(element, "wx-addon-frame"))
                {
                    reading.Frames++;

                    // the card header names the add-on for the author and opens its settings,
                    // which says nothing about the document; what the add-on renders is in
                    // its body
                    var body = Find(element, "wx-addon-body-container", "wx-addon-body-widget");
                    var content = body is not null
                        ? Strip(body.Elements, reading)
                        : Strip(element.Elements.Where(x => !(x is HtmlElement h && HasClass(h, "card-header"))), reading);
                    var presentation = body is not null ? PresentationClasses(body) : null;

                    if (presentation is not null)
                    {
                        // the body carries the presentation the add-on declares (bodyClass), which
                        // the reading view moves onto its block; a bare unwrap would lose the
                        // alert of a warning box
                        content = [new HtmlElementTextContentDiv(content) { Class = presentation }];
                    }

                    foreach (var child in content)
                    {
                        reading.Unwrapped.Add(child);
                        result.Add(child);
                    }

                    continue;
                }

                if (HasClass(element, "wx-addon-inline-frame"))
                {
                    reading.Frames++;
                    result.AddRange(Strip(element.Elements, reading));
                    continue;
                }

                var frames = reading.Frames;
                var children = Strip(element.Elements, reading);

                if (reading.Frames != frames)
                {
                    reading.Carriers.Add(element);
                }

                element.Clear();
                element.Add(children.ToArray());
                result.Add(element);
            }

            return result;
        }

        /// <summary>
        /// Drops the empty paragraphs the editor keeps around block level non-editables so
        /// the caret can reach past them. An empty paragraph between two paragraphs of text
        /// was typed by the author and stays - the same rule the client applies.
        /// </summary>
        /// <param name="nodes">The stripped nodes.</param>
        /// <param name="reading">Where the add-ons were.</param>
        /// <returns>The document nodes.</returns>
        private static IReadOnlyList<IHtmlNode> DropTypingSpace(List<IHtmlNode> nodes, Reading reading)
        {
            var keep = new List<IHtmlNode>();

            // the following element of every position, gathered in one backward pass; looking
            // it up per empty paragraph made long documents quadratic
            var next = new IHtmlNode[nodes.Count];
            IHtmlNode following = null;

            for (var i = nodes.Count - 1; i >= 0; i--)
            {
                next[i] = following;
                following = nodes[i] is HtmlElement ? nodes[i] : following;
            }

            // the client removes the paragraphs in place and then asks for the previous sibling, so
            // a dropped paragraph is never the neighbour of the next one. The following neighbour
            // needs no such care: removal runs forward and has not reached it yet
            IHtmlNode previous = null;

            for (var i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] is HtmlElementTextContentP paragraph && IsEmpty(paragraph, reading))
                {
                    if (previous is null || next[i] is null || reading.Unwrapped.Contains(previous) || reading.Unwrapped.Contains(next[i]))
                    {
                        continue;
                    }
                }

                previous = nodes[i] is HtmlElement ? nodes[i] : previous;
                keep.Add(nodes[i]);
            }

            return keep;
        }

        /// <summary>
        /// Returns whether an element exists only for the sake of editing.
        /// </summary>
        /// <param name="element">The element to test.</param>
        /// <returns>True when the element is scaffolding.</returns>
        private static bool IsChrome(HtmlElement element)
        {
            // caret markers are transient in the editor and are not part of a stored value;
            // both sides remove them defensively
            return Chrome.Any(x => HasClass(element, x))
                || element.HasUserAttribute("data-wx-caret");
        }

        /// <summary>
        /// Returns whether an element carries a css class.
        /// </summary>
        /// <param name="element">The element to test.</param>
        /// <param name="name">The class name.</param>
        /// <returns>True when the class is present.</returns>
        private static bool HasClass(HtmlElement element, string name)
        {
            return (element.Class ?? "").Split(' ').Contains(name);
        }

        /// <summary>
        /// Returns the classes of an add-on body that are not part of the editing frame.
        /// </summary>
        /// <param name="body">The body of the add-on frame.</param>
        /// <returns>The classes, or null when the body carries none of its own.</returns>
        private static string PresentationClasses(HtmlElement body)
        {
            var classes = (body.Class ?? "")
                .Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
                .Where(x => !BodyFrame.Contains(x))
                .ToArray();

            return classes.Length > 0 ? string.Join(" ", classes) : null;
        }

        /// <summary>
        /// Returns the first descendant carrying one of the given css classes.
        /// </summary>
        /// <param name="element">The element to search.</param>
        /// <param name="names">The class names.</param>
        /// <returns>The element, or null.</returns>
        private static HtmlElement Find(HtmlElement element, params string[] names)
        {
            foreach (var child in element.Elements.OfType<HtmlElement>())
            {
                if (names.Any(x => HasClass(child, x)))
                {
                    return child;
                }

                var nested = Find(child, names);
                if (nested is not null)
                {
                    return nested;
                }
            }

            return null;
        }

        /// <summary>
        /// Returns whether a paragraph carries nothing a reader would see.
        /// </summary>
        /// <param name="paragraph">The paragraph to test.</param>
        /// <param name="reading">Where the add-ons were.</param>
        /// <returns>True when it is empty.</returns>
        private static bool IsEmpty(HtmlElement paragraph, Reading reading)
        {
            // an add-on is content even when it renders no text, as on the client
            if (reading.Carriers.Contains(paragraph))
            {
                return false;
            }

            var builder = new StringBuilder();
            paragraph.ToString(builder, 0);
            var markup = builder.ToString();

            return !markup.Contains("<img")
                && !markup.Contains("<table")
                && !markup.Contains("<hr")
                && string.IsNullOrWhiteSpace(Text(paragraph));
        }

        /// <summary>
        /// Returns the concatenated text of a node and its descendants.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <returns>The text.</returns>
        private static string Text(IHtmlNode node)
        {
            switch (node)
            {
                case HtmlText text:
                    return text.Value ?? "";
                case HtmlElement element:
                    return string.Concat(element.Elements.Select(Text));
                default:
                    return "";
            }
        }
    }
}
