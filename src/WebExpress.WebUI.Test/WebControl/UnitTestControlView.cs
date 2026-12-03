using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the view control.
    /// </summary>
    public class UnitTestControlView
    {
        /// <summary>
        /// Tests the id property of the view control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-view""></div>")]
        [InlineData("id", @"<div id=""id"" class=""wx-webui-view""></div>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlView(id)
            {
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the layout property of the view control.
        /// </summary>
        [Theory]
        [InlineData(TypeLayoutView.Default, @"<div class=""wx-webui-view""></div>")]
        [InlineData(TypeLayoutView.ToggleGroup, @"<div class=""wx-webui-view"" data-layout=""togglegroup""></div>")]
        public void Layout(TypeLayoutView layout, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlView()
            {
                Layout = _ => layout
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the switch target property of the view control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-view""></div>")]
        [InlineData("", @"<div class=""wx-webui-view""></div>")]
        [InlineData(SlotTarget.TabToolbar, @"<div class=""wx-webui-view"" data-switch-target=""slot:tab-toolbar""></div>")]
        [InlineData("#tools", @"<div class=""wx-webui-view"" data-switch-target=""#tools""></div>")]
        public void SwitchTarget(string target, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlView()
            {
                SwitchTarget = _ => target
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the targets the slot target helper builds.
        /// </summary>
        [Fact]
        public void SlotTargets()
        {
            Assert.Equal("slot:tab-toolbar", SlotTarget.TabToolbar);
            Assert.Equal("slot:page-tools", SlotTarget.Named("page-tools"));
            Assert.Equal("#tools", SlotTarget.Element("tools"));
        }

        /// <summary>
        /// Tests adding a item to the view control.
        /// </summary>
        [Fact]
        public void Add()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlView(null);

            // act
            control.Add(new ControlViewItem());

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"<div class=""wx-webui-view""><div class=""wx-view""></div></div>";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }
    }
}
