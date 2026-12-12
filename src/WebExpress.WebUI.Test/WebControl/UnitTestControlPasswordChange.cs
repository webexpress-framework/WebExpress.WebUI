using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the password change control. The control renders the host element with its
    /// configuration; the fields are built by the JS controller
    /// <c>webexpress.webui.PasswordChangeCtrl</c>.
    /// </summary>
    public class UnitTestControlPasswordChange
    {
        /// <summary>
        /// Tests the id property: the host carries it, so the controller derives the ids of
        /// the form and its fields from it.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-password-change""></div>")]
        [InlineData("id", @"<div id=""id"" class=""wx-webui-password-change""></div>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlPasswordChange(id);

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that the address of the endpoint and the redirect reach the controller.
        /// </summary>
        [Theory]
        [InlineData(null, null, @"<div class=""wx-webui-password-change""></div>")]
        [InlineData("/api/password", null, @"<div class=""wx-webui-password-change"" data-uri=""/api/password""></div>")]
        [InlineData("/api/password", "/home", @"<div class=""wx-webui-password-change"" data-uri=""/api/password"" data-redirect=""/home""></div>")]
        public void UriAndRedirect(string uri, string redirect, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlPasswordChange()
            {
                Uri = _ => uri is null ? null : new UriEndpoint(uri),
                RedirectUri = _ => redirect is null ? null : new UriEndpoint(redirect)
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that title and description are translated, and that an empty one is left out.
        /// </summary>
        [Theory]
        [InlineData(null, null, @"<div class=""wx-webui-password-change""></div>")]
        [InlineData("", "", @"<div class=""wx-webui-password-change""></div>")]
        [InlineData("webexpress.webui:password.change.title", "abc", @"<div class=""wx-webui-password-change"" data-title=""Change password"" data-description=""abc""></div>")]
        public void TitleAndDescription(string title, string description, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlPasswordChange()
            {
                Title = _ => title,
                Description = _ => description
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that the current password is asked for unless switched off, and that only a
        /// positive minimum length is passed on.
        /// </summary>
        [Theory]
        [InlineData(true, null, @"<div class=""wx-webui-password-change""></div>")]
        [InlineData(false, null, @"<div class=""wx-webui-password-change"" data-require-current=""false""></div>")]
        [InlineData(true, 0, @"<div class=""wx-webui-password-change""></div>")]
        [InlineData(true, 12, @"<div class=""wx-webui-password-change"" data-minimum-length=""12""></div>")]
        public void RulesOfTheChange(bool requireCurrent, int? minimumLength, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlPasswordChange()
            {
                RequireCurrentPassword = _ => requireCurrent,
                MinimumLength = _ => minimumLength
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that the login name and the heading level reach the controller.
        /// </summary>
        [Fact]
        public void UsernameAndHeadingLevel()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlPasswordChange()
            {
                Username = _ => "alice",
                HeadingLevel = _ => 3
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(@"<div class=""wx-webui-password-change"" data-username=""alice"" data-heading-level=""3""></div>", html);
        }
    }
}
