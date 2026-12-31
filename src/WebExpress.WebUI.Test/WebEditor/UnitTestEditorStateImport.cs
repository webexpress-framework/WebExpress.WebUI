using System.Text;
using WebExpress.WebUI.WebEditor;

namespace WebExpress.WebUI.Test.WebEditor
{
    /// <summary>
    /// Tests writing text and stored markup as editor documents.
    /// </summary>
    public class UnitTestEditorStateImport
    {
        /// <summary>
        /// Verifies that markup in a plain text stays text.
        /// </summary>
        [Fact]
        public void TextIsNeverMarkup()
        {
            var document = EditorState.FromText("a <b>b</b>\r\n<script>alert(1)</script>");

            Assert.True(EditorState.IsState(document));
            Assert.Equal("a <b>b</b> <script>alert(1)</script>", EditorState.ToPlainText(document));
            Assert.DoesNotContain("<script", EditorState.ToHtml(document));
            Assert.True(EditorState.IsEmpty(EditorState.FromText(null)));
        }

        /// <summary>
        /// Verifies the conversion of stored markup.
        /// </summary>
        /// <param name="html">The stored markup.</param>
        /// <param name="expected">The markup the document reads as.</param>
        [Theory]
        [InlineData("<p>a <strong>b</strong> <em>c</em></p>", "<p>a <strong>b</strong> <em>c</em></p>")]
        [InlineData("a &lt;b&gt; <code>x</code>", "<p>a &lt;b&gt; <code>x</code></p>")]
        [InlineData("<h2>T</h2><ul>\n<li>1</li>\n<li>2</li></ul>", "<h2>T</h2><ul><li><p>1</p></li><li><p>2</p></li></ul>")]
        [InlineData("<div>x<p>y</p></div><blockquote>q</blockquote>", "<p>x</p><p>y</p><blockquote><p>q</p></blockquote>")]
        [InlineData("<figure><img src=\"/a.png\" alt=\"A\"></figure>", "<p> <img src=\"/a.png\" alt=\"A\"></p>")]
        [InlineData("<p><a href=\"/a\">l</a><a href=\"javascript:alert(1)\">m</a></p>", "<p><a href=\"/a\">l</a>m</p>")]
        [InlineData("<p onclick=\"x()\">a<script>alert(1)</script></p>", "<p>a</p>")]
        [InlineData("<table><tbody><tr><td>1</td></tr></tbody></table>", "<table><tbody><tr><td><p>1</p></td></tr></tbody></table>")]
        public void Markup(string html, string expected)
        {
            var document = EditorState.FromHtml(html);

            Assert.True(EditorState.IsState(document));
            Assert.Equal(expected, EditorState.ToHtml(document).ReplaceLineEndings(string.Empty));
        }

        /// <summary>
        /// Verifies that a document is read as elements and answers its pictures.
        /// </summary>
        [Fact]
        public void NodesAndImages()
        {
            var document = EditorState.FromHtml("<p>1 &lt; 2<img src=\"/a.png\"><img src=\"javascript:x\"></p>");
            var builder = new StringBuilder();

            foreach (var node in EditorState.ToNodes(document))
            {
                node.ToString(builder, 0);
            }

            Assert.Equal(EditorState.ToHtml(document), builder.ToString());
            Assert.Equal(["/a.png"], EditorState.Images(document));
        }
    }
}
