using System.Text.RegularExpressions;
using WebExpress.WebUI.WebEditor;
using WebExpress.WebUI.WebPdf;
using WebExpress.WebUI.WebPdf.Element;

namespace WebExpress.WebUI.Test.WebPdf
{
    /// <summary>
    /// Tests pages of their own orientation (<see cref="PdfBlockElementOrientation"/>) and the add-ons
    /// of an editor document that are rendered by a PDF plugin.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestPdfOrientation
    {
        /// <summary>
        /// Tests which pages are turned: <c>p</c> is a portrait page, <c>l</c> a landscape one.
        /// The blocks are written as a letter for a line, <c>-</c> for a page break and brackets
        /// for a landscape part, braces for a portrait one.
        /// </summary>
        /// <param name="blocks">The blocks.</param>
        /// <param name="pages">The pages.</param>
        /// <param name="texts">The lines of the pages.</param>
        [Theory]
        [InlineData("a[b]c", "plp", "a|b|c")]
        [InlineData("[a]b", "lp", "a|b")]
        [InlineData("a[b]", "pl", "a|b")]
        [InlineData("[a]", "l", "a")]
        [InlineData("[a][b]", "l", "ab")]
        [InlineData("a[b][c]d", "plp", "a|bc|d")]
        [InlineData("a[b]{c}d", "plp", "a|b|cd")]
        [InlineData("a{b}c", "p", "abc")]
        [InlineData("a[b{c}d]e", "plplp", "a|b|c|d|e")]
        [InlineData("a[]b", "p", "ab")]
        [InlineData("a[b-c]d", "pllp", "a|b|c|d")]
        [InlineData("a-[b]-c", "plp", "a|b|c")]
        [InlineData("a--b", "pp", "a|b")]
        public void Pages(string blocks, string pages, string texts)
        {
            var file = new PdfInspector(new PdfDocument().Add(Read(blocks)).ToArray());

            Assert.Equal(pages, PagesOf(file));
            Assert.Equal(texts, string.Join("|", file.PageTexts.Select(x => string.Concat(x))));
        }

        /// <summary>
        /// Tests that a landscape document turns a part upright and returns.
        /// </summary>
        [Fact]
        public void PortraitInLandscape()
        {
            var document = new PdfDocument { PageSize = PdfPageSize.A4.Landscape() }.Add(Read("a{b}c"));

            Assert.Equal("lpl", PagesOf(new PdfInspector(document.ToArray())));
        }

        /// <summary>
        /// Tests that the content uses the size of its page: a line is longer on a landscape page,
        /// a page holds fewer of them, and the first line starts at the top margin of each.
        /// </summary>
        [Fact]
        public void ContentFillsThePage()
        {
            var text = string.Join(" ", Enumerable.Repeat("word", 3000));
            var file = new PdfInspector(new PdfDocument { Footer = "{page}" }
                .Add(new PdfBlockElementParagraph(text), new PdfBlockElementOrientation(true, [new PdfBlockElementParagraph(text)]))
                .ToArray());
            var sizes = PagesOf(file);
            var turned = sizes.IndexOf('l');

            Assert.Matches("^p{2,}l{2,}$", sizes);

            int Longest(int page) => file.TextRuns(page).Max(x => x.Text.Length);
            float Top(int page) => file.TextRuns(page).Max(x => x.Y);

            // the margins stay, so the lines grow with the width between them
            Assert.InRange(Longest(turned) / (float)Longest(0), 1.4f, 1.65f);
            Assert.InRange(841.89f - Top(0) - (595.28f - Top(turned)), -0.1f, 0.1f);
            Assert.True(file.TextRuns(0).Count() > file.TextRuns(turned).Count());

            // the page number stands in the middle below the content of either page
            Assert.InRange(file.TextRuns(0).Single(x => x.Text == "1").X, 290f, 305f);
            Assert.InRange(file.TextRuns(turned).Single(x => x.Text == (turned + 1).ToString()).X, 412f, 428f);
            Assert.All(Enumerable.Range(0, file.PageCount), page => Assert.All(file.TextRuns(page), x => Assert.InRange(x.Y, 1f, 841.89f)));
        }

        /// <summary>
        /// Tests that a table on a landscape page uses its width, with frames inside the page.
        /// </summary>
        [Fact]
        public void Table()
        {
            var table = new PdfBlockElementTable().SetColumnWidths([1f, 1f]);

            table.Add(Enumerable.Range(0, 60).Select(x => new PdfBlockElementTableRow().Add(new PdfBlockElementTableCell("a"), new PdfBlockElementTableCell("b"))));

            var file = new PdfInspector(new PdfDocument().Add(new PdfBlockElementOrientation(true, [table]), new PdfBlockElementParagraph("end")).ToArray());

            Assert.Matches("^l{2,}p$", PagesOf(file));
            Assert.All(file.TextRuns(0).Where(x => x.Text == "b"), x => Assert.True(x.X > 400f));

            foreach (Match frame in Regex.Matches(file.PageContents[0], @"([\d.]+) ([\d.-]+) ([\d.]+) ([\d.]+) re S"))
            {
                Assert.InRange(float.Parse(frame.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), 0f, 595.28f);
            }
        }

        /// <summary>
        /// Tests that a part that shares its page with something beside it does not turn it.
        /// </summary>
        [Fact]
        public void NoPageOfItsOwn()
        {
            var cell = new PdfBlockElementTableCell().Add(Read("[b]"));
            var file = new PdfInspector(new PdfDocument().Add
            (
                new PdfBlockElementTable().Add(new PdfBlockElementTableRow().Add(new PdfBlockElementTableCell("a"), cell)),
                new PdfBlockElementQuote(Read("[c]"))
            ).ToArray());

            Assert.Equal("p", PagesOf(file));
            Assert.Equal(["a", "b", "c"], file.PageTexts[0]);
        }

        /// <summary>
        /// Tests that an add-on of an editor document reaches the plugin registered under its
        /// name, with its settings and its content, and shows its content where none is.
        /// </summary>
        [Fact]
        public void EditorAddOns()
        {
            var document = """{"version":1,"doc":{"type":"doc","children":[{"type":"p","children":[{"type":"text","text":"a"}]},{"type":"addon","attrs":{"name":"test-turn","container":true,"data":{"direction":"l & r","bad name":"x"}},"children":[{"type":"p","children":[{"type":"text","text":"b"}]}]},{"type":"addon","attrs":{"name":"test-break","data":{}}},{"type":"p","children":[{"type":"text","text":"c"}]}]}}""";
            var turn = new TurnPlugin();

            Assert.Equal("p", PagesOf(new PdfInspector(EditorContent.ConvertToPdf(document).ToArray())));

            try
            {
                Assert.True(PdfPluginRegistry.Register("test-turn", turn));

                var file = new PdfInspector(EditorContent.ConvertToPdf(document).ToArray());

                Assert.Equal("plp", PagesOf(file));
                Assert.Equal(["a", "b", "c"], file.PageTexts.SelectMany(x => x));
                Assert.Equal("direction=l & r", string.Join(",", turn.Parameters.Select(x => $"{x.Key}={x.Value}")));

                // the other projections know nothing of it
                Assert.DoesNotContain("wx-plugin", EditorState.ToHtml(document));
            }
            finally
            {
                PdfPluginRegistry.Remove("test-turn");
            }
        }

        /// <summary>
        /// Tests that the regions of a row stand beside each other in the share of their weight, and
        /// that a row of one region is no table around its content.
        /// </summary>
        [Fact]
        public void EditorRegions()
        {
            string Region(int weight, string text) => """{"type":"region","attrs":{"weight":WEIGHT},"children":[{"type":"p","children":[{"type":"text","text":"TEXT"}]}]}""".Replace("WEIGHT", weight.ToString()).Replace("TEXT", text);
            string Row(params string[] regions) => """{"type":"row","children":[REGIONS]}""".Replace("REGIONS", string.Join(",", regions));
            var document = """{"version":1,"doc":{"type":"doc","children":[ROWS]}}""".Replace("ROWS", Row(Region(3, "a"), Region(9, "b")) + "," + Row(Region(1, "c")));
            var pdf = EditorContent.ConvertToPdf(document);
            var runs = new PdfInspector(pdf.ToArray()).TextRuns(0).ToDictionary(x => x.Text);

            Assert.Equal(runs["a"].Y, runs["b"].Y);
            Assert.True(runs["c"].Y < runs["a"].Y);
            Assert.Equal(runs["a"].X - runs["c"].X, runs["b"].X - runs["c"].X - (595.28f - 2 * runs["c"].X) / 4, 1.5f);
            Assert.Single(pdf.Elements.OfType<PdfBlockElementTable>());
            Assert.Equal("<p>a</p><p>b</p><p>c</p>", EditorState.ToHtml(document));
        }

        /// <summary>
        /// Turns the pages of its content.
        /// </summary>
        private sealed class TurnPlugin : IPdfPlugin
        {
            /// <summary>
            /// Gets the settings it was asked with.
            /// </summary>
            public IReadOnlyDictionary<string, string> Parameters { get; private set; }

            /// <summary>
            /// Sets the content on landscape pages.
            /// </summary>
            /// <param name="element">The element.</param>
            /// <returns>The blocks.</returns>
            public IEnumerable<PdfBlockElement> ConvertBlock(PdfBlockElementPlugin element)
            {
                Parameters = element.Parameters;

                return [new PdfBlockElementOrientation(true, element.Content)];
            }
        }

        /// <summary>
        /// Reads the notation of <see cref="Pages"/>.
        /// </summary>
        private static PdfBlockElement[] Read(string blocks)
        {
            var parts = new Stack<(bool Landscape, List<PdfBlockElement> Content)>([(false, [])]);

            foreach (var sign in blocks)
            {
                switch (sign)
                {
                    case '[' or '{':
                        parts.Push((sign == '[', []));
                        break;
                    case ']' or '}':
                        var (landscape, content) = parts.Pop();
                        parts.Peek().Content.Add(new PdfBlockElementOrientation(landscape, content));
                        break;
                    case '-':
                        parts.Peek().Content.Add(new PdfBlockElementPageBreak());
                        break;
                    default:
                        parts.Peek().Content.Add(new PdfBlockElementParagraph(sign.ToString()));
                        break;
                }
            }

            return [.. parts.Single().Content];
        }

        /// <summary>
        /// Returns a letter per page: <c>p</c> for portrait, <c>l</c> for landscape.
        /// </summary>
        private static string PagesOf(PdfInspector file)
        {
            return string.Concat(file.Find("/Type /Page ").Select(x => x.Contains("/MediaBox [0 0 841.89 595.28]") ? 'l' : 'p'));
        }
    }
}
