using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the form item input combobox control.
    /// </summary>
    public class UnitTestControlFormItemInputCombo
    {
        /// <summary>
        /// Tests the id property of the form item input combobox control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        [InlineData("id", @"<div id=""id"" class=""wx-webui-input-selection"" name=""id"" data-sticky-selection=""true""></div>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputCombo(id)
            {
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the auto id property of the form combo box control.
        /// </summary>
        [Theory]
        [InlineData(@"<div id=""*"" class=""wx-webui-input-selection"" name=""*"" data-sticky-selection=""true""></div>")]
        public void AutoId(string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputCombo()
            {
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the Icon property of the form item input combobox control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        [InlineData(typeof(IconStar), @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        public void Icon(Type icon, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputCombo(null)
            {
                Icon = _ => icon is not null ? Activator.CreateInstance(icon) as IIcon : null
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the Label property of the form item input combobox control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        [InlineData("label", @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        public void Label(string label, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputCombo(null)
            {
                Label = _ => label
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the help property of the form item input combobox control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        [InlineData("help", @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        public void Help(string help, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputCombo(null)
            {
                Help = _ => help
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the disabled property of the form item input combobox control.
        /// </summary>
        [Theory]
        [InlineData(false, @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        [InlineData(true, @"<div class=""wx-webui-input-selection disabled"" data-sticky-selection=""true""></div>")]
        public void Disabled(bool disabled, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputCombo(null)
            {
                Disabled = _ => disabled
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the prepend property of the form item input combobox control.
        /// </summary>
        [Fact]
        public void Prepend()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputCombo(null);
            control.AddPrepend(new ControlText { Text = _ => "prepend" });

            // act
            var html = control.Render(context, visualTree);

            var expected = @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>";
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the append property of the form item input combobox control.
        /// </summary>
        [Fact]
        public void Append()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputCombo(null);
            control.AddPrepend(new ControlText { Text = _ => "append" });

            // act
            var html = control.Render(context, visualTree);

            var expected = @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>";
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the tag property of the form item input combobox control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        [InlineData("tag", @"<div class=""wx-webui-input-selection"" data-sticky-selection=""true""></div>")]
        public void Tag(object tag, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputCombo(null)
            {
                Tag = _ => tag
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Verifies that the first item is chosen, that sub items stand under the header of
        /// their group, and that an item without a value becomes the empty state.
        /// </summary>
        [Fact]
        public void Items()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var mandatory = new ControlFormItemInputCombo(null)
                .Add(new ControlFormItemInputComboItem(new ControlFormItemInputComboItem { Value = _ => "a", Text = _ => "A" }) { Text = _ => "Group" });
            var optional = new ControlFormItemInputCombo(null)
                .Add(new ControlFormItemInputComboItem { Value = _ => "", Text = _ => "Nobody" }, new ControlFormItemInputComboItem { Value = _ => "b", Text = _ => "B" });

            // act
            var first = mandatory.Render(context, visualTree).ToString();
            var second = optional.Render(context, visualTree).ToString();

            // validation
            Assert.Contains("data-value=\"a\"", first);
            Assert.Contains("wx-selection-header", first);
            Assert.Contains("data-sticky-selection", first);
            Assert.Contains("placeholder=\"Nobody\"", second);
            Assert.DoesNotContain("data-sticky-selection", second);
            Assert.DoesNotContain("data-value", second);
        }
    }
}
