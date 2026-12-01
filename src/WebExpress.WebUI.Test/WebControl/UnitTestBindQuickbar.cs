using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the <see cref="BindQuickbar"/> binding class, which marks a data control as driven by
    /// the quickbar of its scope.
    /// </summary>
    public class UnitTestBindQuickbar
    {
        /// <summary>
        /// Verifies that the bind names no source. The quickbar registries own the view and
        /// announce it themselves, so the declaration exists only to mark the control as one
        /// that follows them.
        /// </summary>
        [Fact]
        public void DeclaresTheBindWithoutASource()
        {
            // arrange
            var input = new HtmlElementTextContentDiv();
            var bind = new BindQuickbar();

            // act
            bind.ApplyUserAttributes(input);

            // validation
            var html = input.ToString();
            Assert.Contains(@"data-wx-bind=""quickbar""", html);
            Assert.DoesNotContain("data-wx-source-quickbar", html);
            Assert.DoesNotContain("data-wx-quickbar-scope", html);
        }

        /// <summary>
        /// Verifies that a scoped bind carries its scope, which is how a reader keeps to the one
        /// bar it shares the scope with.
        /// </summary>
        [Fact]
        public void CarriesTheScope()
        {
            // arrange
            var input = new HtmlElementTextContentDiv();

            // act
            new BindQuickbar { Scope = "left" }.ApplyUserAttributes(input);

            // validation
            Assert.Contains(@"data-wx-quickbar-scope=""left""", input.ToString());
        }

        /// <summary>
        /// Verifies that the bind name is 'quickbar', which is the name the client registry
        /// resolves the bind implementation by.
        /// </summary>
        [Fact]
        public void NameIsQuickbar()
        {
            Assert.Equal("quickbar", new BindQuickbar().Name);
        }

        /// <summary>
        /// Verifies that the JSON representation names the bind and, when set, the scope.
        /// </summary>
        [Fact]
        public void ToJsonNamesTheBindAndScope()
        {
            // act
            var plain = new BindQuickbar().ToJson();
            var scoped = new BindQuickbar { Scope = "left" }.ToJson();

            // validation
            Assert.Equal("quickbar", plain["bind"]);
            Assert.Single(plain);
            Assert.Equal("left", scoped["scope"]);
        }
    }
}
