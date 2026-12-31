using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the hold to confirm button control.
    /// </summary>
    public class UnitTestControlButtonHold
    {
        /// <summary>
        /// Tests the duration property of the control.
        /// </summary>
        [Theory]
        [InlineData(0, @"<button type=""button"" class=""wx-webui-button-hold wx-button btn""></button>")]
        [InlineData(3000, @"<button type=""button"" class=""wx-webui-button-hold wx-button btn"" data-duration=""3000""></button>")]
        public void Duration(int duration, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlButtonHold()
            {
                Duration = _ => duration
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the repeatable property of the control.
        /// </summary>
        [Theory]
        [InlineData(false, @"<button type=""button"" class=""wx-webui-button-hold wx-button btn""></button>")]
        [InlineData(true, @"<button type=""button"" class=""wx-webui-button-hold wx-button btn"" data-repeatable=""true""></button>")]
        public void Repeatable(bool repeatable, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlButtonHold()
            {
                Repeatable = _ => repeatable
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the confirm text property of the control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<button type=""button"" class=""wx-webui-button-hold wx-button btn""></button>")]
        [InlineData("Deleted", @"<button type=""button"" class=""wx-webui-button-hold wx-button btn"" data-confirm-text=""Deleted""></button>")]
        public void ConfirmText(string confirmText, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlButtonHold()
            {
                ConfirmText = _ => confirmText
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }
    }
}
