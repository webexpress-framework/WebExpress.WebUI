using System;
using System.Text.Json;
using WebExpress.WebUI.WebEditor;

namespace WebExpress.WebUI.Test.WebEditor
{
    /// <summary>
    /// Protects annotation metadata when a stored document crosses the server-side HTML boundary.
    /// </summary>
    public class UnitTestEditorState
    {
        /// <summary>
        /// Ensures that comments survive export without changing document text or introducing attributes.
        /// </summary>
        [Fact]
        public void ToHtmlPreservesCommentsAsEncodedMetadata()
        {
            // arrange
            var value = Document("comment-1", "\" onmouseover=\"alert(1) <script> & note");

            // act
            var html = EditorState.ToHtml(value);
            var text = EditorState.ValidationText(value);

            // validation
            Assert.Contains("class=\"wx-editor-comment\"", html);
            Assert.Contains("data-comment-id=\"comment-1\"", html);
            Assert.Contains("&quot; onmouseover=&quot;", html);
            Assert.DoesNotContain(" onmouseover=\"", html);
            Assert.Contains("<strong>Existing text</strong>", html);
            Assert.Equal("Existing text", text.Trim());
        }

        /// <summary>
        /// Rejects malformed comment marks while retaining the text they attempted to annotate.
        /// </summary>
        /// <param name="id">The untrusted annotation identifier.</param>
        /// <param name="text">The untrusted annotation text.</param>
        [Theory]
        [InlineData("<invalid>", "Note")]
        [InlineData("", "Note")]
        [InlineData("valid", "   ")]
        public void ToHtmlIgnoresInvalidComments(string id, string text)
        {
            // arrange
            var value = Document(id, text);

            // act
            var html = EditorState.ToHtml(value);

            // validation
            Assert.DoesNotContain("data-comment", html);
            Assert.Contains("<strong>Existing text</strong>", html);
        }

        /// <summary>
        /// Away from a browser the sections of a tabs block stand below each other, each under
        /// its title, in the text as well as in the markup a PDF or a mail is made of.
        /// </summary>
        [Fact]
        public void TabsKeepEverySectionWithItsTitle()
        {
            // arrange
            static object Section(string title, string text) => new
            {
                type = "addon",
                attrs = new { name = "tab", container = true, inline = false, data = new { title } },
                children = new[] { new { type = "p", children = new[] { new { type = "text", text } } } }
            };

            var value = JsonSerializer.Serialize(new
            {
                version = 1,
                doc = new
                {
                    type = "doc",
                    children = new[]
                    {
                        new
                        {
                            type = "addon",
                            attrs = new { name = "tabs", container = true, inline = false, data = new { } },
                            children = new[] { Section("Costs <b>", "all of them"), Section("Dates", "none yet") }
                        }
                    }
                }
            });

            // act
            var text = EditorState.ToPlainText(value);
            var html = EditorState.ToHtml(value);

            // validation
            Assert.Equal("Costs <b> all of them Dates none yet", text);
            Assert.Contains("<h3>Costs &lt;b&gt;</h3>", html);
            Assert.True(html.IndexOf("all of them", StringComparison.Ordinal) < html.IndexOf("Dates", StringComparison.Ordinal));
        }

        /// <summary>
        /// A table keeps what the reader may do with it when it is exchanged as HTML, and only an
        /// explicit true counts.
        /// </summary>
        [Fact]
        public void TableKeepsWhatTheReaderMayDo()
        {
            // arrange
            static string Table(object attrs) => JsonSerializer.Serialize(new
            {
                version = 1,
                doc = new { type = "doc", children = new[] { new { type = "table", attrs, children = Array.Empty<object>() } } }
            });

            // act
            var on = EditorState.ToHtml(Table(new { sortable = true, filterable = true }));
            var off = EditorState.ToHtml(Table(new { sortable = "true", filterable = false }));

            // validation
            Assert.Contains("data-sortable=\"true\"", on);
            Assert.Contains("data-filterable=\"true\"", on);
            Assert.DoesNotContain("data-", off);
        }

        /// <summary>
        /// The reading view links a mention to its profile, but never to a scripted address or
        /// from an atom that is no mention.
        /// </summary>
        [Theory]
        [InlineData("mention", "/profile/1", true)]
        [InlineData("mention", "javascript:alert(1)", false)]
        [InlineData("mention", "", false)]
        [InlineData("date", "/profile/1", false)]
        public void ToHtmlLinksOnlySafeMentions(string kind, string href, bool linked)
        {
            // arrange
            var value = JsonSerializer.Serialize(new
            {
                version = 1,
                doc = new
                {
                    type = "doc",
                    children = new[]
                    {
                        new { type = "p", children = new[] { new { type = "atom", attrs = new { kind, text = "@Ada", value = "1", href } } } }
                    }
                }
            });

            // act
            var html = EditorState.ToHtml(value);

            // validation
            Assert.Contains("@Ada", html);
            Assert.Equal(linked, html.Contains("href=\"/profile/1\""));
            Assert.DoesNotContain("javascript", html);
        }

        /// <summary>
        /// Creates a stored document with annotation data independent of HTML escaping.
        /// </summary>
        /// <param name="id">The annotation identity to persist.</param>
        /// <param name="text">The annotation text to persist.</param>
        /// <returns>The JSON document consumed by the server-side reader.</returns>
        private static string Document(string id, string text)
        {
            return JsonSerializer.Serialize(new
            {
                version = 1,
                doc = new
                {
                    type = "doc",
                    children = new[]
                    {
                        new
                        {
                            type = "p",
                            children = new[]
                            {
                                new { type = "text", text = "Existing text", marks = new { bold = true, comment = new { id, text } } }
                            }
                        }
                    }
                }
            });
        }
    }
}
