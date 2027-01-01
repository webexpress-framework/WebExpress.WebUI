using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the attention control.
    /// </summary>
    public class UnitTestControlAttention
    {
        /// <summary>
        /// Tests the id property of the control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-attention""></div>")]
        [InlineData("id", @"<div id=""id"" class=""wx-webui-attention""></div>")]
        public void Id(string id, string expected)
        {
            AssertRender(new ControlAttention(id), expected);
        }

        /// <summary>
        /// Tests the target property of the control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(" ", @"<div class=""wx-webui-attention""></div>")]
        [InlineData("save", @"<div class=""wx-webui-attention"" data-target=""#save""></div>")]
        [InlineData("#save", @"<div class=""wx-webui-attention"" data-target=""#save""></div>")]
        public void Target(string target, string expected)
        {
            AssertRender(new ControlAttention() { Target = _ => target }, expected);
        }

        /// <summary>
        /// Tests the size property of the control.
        /// </summary>
        [Theory]
        [InlineData(TypeSizeAttention.Default, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(TypeSizeAttention.Small, @"<div class=""wx-webui-attention wx-attention-sm""></div>")]
        [InlineData(TypeSizeAttention.Large, @"<div class=""wx-webui-attention wx-attention-lg""></div>")]
        public void Size(TypeSizeAttention size, string expected)
        {
            AssertRender(new ControlAttention() { Size = _ => size }, expected);
        }

        /// <summary>
        /// Tests that the color of the rings is the text color of the control.
        /// </summary>
        [Theory]
        [InlineData(TypeColorText.Default, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(TypeColorText.Danger, @"<div class=""wx-webui-attention text-danger""></div>")]
        public void TextColor(TypeColorText color, string expected)
        {
            AssertRender(new ControlAttention() { TextColor = _ => new PropertyColorText(color) }, expected);
        }

        /// <summary>
        /// Tests the rings property of the control.
        /// </summary>
        [Theory]
        [InlineData(-1, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(0, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(5, @"<div class=""wx-webui-attention"" data-rings=""5""></div>")]
        public void Rings(int rings, string expected)
        {
            AssertRender(new ControlAttention() { Rings = _ => rings }, expected);
        }

        /// <summary>
        /// Tests the duration property of the control.
        /// </summary>
        [Theory]
        [InlineData(0, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(2000, @"<div class=""wx-webui-attention"" data-duration=""2000""></div>")]
        public void Duration(int duration, string expected)
        {
            AssertRender(new ControlAttention() { Duration = _ => duration }, expected);
        }

        /// <summary>
        /// Tests that zero, which lets the rings run without a limit, is told apart from no value.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(-1, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(0, @"<div class=""wx-webui-attention"" data-repeat=""0""></div>")]
        [InlineData(1, @"<div class=""wx-webui-attention"" data-repeat=""1""></div>")]
        public void Repeat(int? repeat, string expected)
        {
            AssertRender(new ControlAttention() { Repeat = _ => repeat }, expected);
        }

        /// <summary>
        /// Tests the always animate property of the control.
        /// </summary>
        [Theory]
        [InlineData(false, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(true, @"<div class=""wx-webui-attention"" data-wx-motion=""always""></div>")]
        public void AlwaysAnimate(bool alwaysAnimate, string expected)
        {
            AssertRender(new ControlAttention() { AlwaysAnimate = _ => alwaysAnimate }, expected);
        }

        /// <summary>
        /// Tests the initial hidden property of the control.
        /// </summary>
        [Theory]
        [InlineData(false, @"<div class=""wx-webui-attention""></div>")]
        [InlineData(true, @"<div class=""wx-webui-attention"" data-initial-hidden=""true""></div>")]
        public void InitialHidden(bool initialHidden, string expected)
        {
            AssertRender(new ControlAttention() { InitialHidden = _ => initialHidden }, expected);
        }

        /// <summary>
        /// Tests that a binding can start the rings.
        /// </summary>
        [Fact]
        public void Bind()
        {
            var control = new ControlAttention()
            {
                Bind = _ => new Binding().Add(new BindShow { Source = "trigger", Event = "click" })
            };

            AssertRender(control, @"<div class=""wx-webui-attention"" data-wx-source-show=""#trigger"" data-wx-bind-event-show=""click"" data-wx-bind=""show""></div>");
        }

        /// <summary>
        /// Renders the control and compares the markup.
        /// </summary>
        /// <param name="control">The control to render.</param>
        /// <param name="expected">The expected markup.</param>
        private static void AssertRender(ControlAttention control, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }
    }
}
