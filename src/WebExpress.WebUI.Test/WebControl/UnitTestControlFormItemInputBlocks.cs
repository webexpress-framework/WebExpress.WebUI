using System.Text.Json;
using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the block editor form input, whose host carries everything the client script builds
    /// the editor from.
    /// </summary>
    public class UnitTestControlFormItemInputBlocks
    {
        /// <summary>
        /// Tests the id and the name of the block editor.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-blocks""></div>")]
        [InlineData("flow", @"<div id=""flow"" class=""wx-webui-input-blocks"" name=""flow""></div>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputBlocks(id);

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that the types travel with their fields, branches and icon, leaving out what a
        /// type does not set, so the client reads one compact definition per type.
        /// </summary>
        [Fact]
        public void Types()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var type = new ControlFormItemInputBlockType("if", "If") { Icon = new IconBolt(), Summary = "{condition}" };
            var branch = new ControlFormItemInputBlockBranch("else", "Else") { Optional = true };
            type.Fields.Add(new ControlFormItemInputBlockField("note", "Note", TypeBlockField.Multiline) { Required = true });
            type.Branches.Add(branch);
            var control = new ControlFormItemInputBlocks("flow", type);
            control.Operators.Add(new ControlFormItemInputBlockOption("empty", "is empty") { Unary = true });

            // act
            var html = control.Render(context, visualTree).ToString();
            var types = Attribute(html, "data-types");
            var operators = Attribute(html, "data-operators");

            // validation
            using var parsed = JsonDocument.Parse(types);
            var first = parsed.RootElement[0];
            Assert.Equal("if", first.GetProperty("key").GetString());
            Assert.Equal("wx-icon-light wx-icon-light-bolt", first.GetProperty("icon").GetString());
            Assert.Equal("multiline", first.GetProperty("fields")[0].GetProperty("kind").GetString());
            Assert.True(first.GetProperty("fields")[0].GetProperty("required").GetBoolean());
            Assert.True(first.GetProperty("branches")[0].GetProperty("optional").GetBoolean());
            Assert.False(first.GetProperty("branches")[0].TryGetProperty("repeatable", out _));
            Assert.Contains("\"unary\":true", operators);
            Assert.DoesNotContain("data-operands", html);
        }

        /// <summary>
        /// Tests that the value travels as the host's data value.
        /// </summary>
        [Fact]
        public void Value()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputBlocks("flow");
            context.SetValue(control, new ControlFormInputValueString("[{\"type\":\"if\"}]"));

            // act
            var html = control.Render(context, visualTree).ToString();

            // validation
            Assert.Equal("[{\"type\":\"if\"}]", Attribute(html, "data-value"));
        }

        /// <summary>
        /// Reads an attribute of the rendered host, undoing the HTML encoding of its value.
        /// </summary>
        /// <param name="html">The rendered host.</param>
        /// <param name="name">The attribute.</param>
        /// <returns>The value.</returns>
        private static string Attribute(string html, string name)
        {
            var start = html.IndexOf($"{name}=\"") + name.Length + 2;
            var end = html.IndexOf('"', start);

            return System.Net.WebUtility.HtmlDecode(html[start..end]);
        }
    }
}
