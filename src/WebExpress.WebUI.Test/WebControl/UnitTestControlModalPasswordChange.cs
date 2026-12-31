using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the password change dialog. The control emits the dialog sections around a real
    /// password change control; the dialog itself is assembled by the JS controller
    /// <c>webexpress.webui.ModalPasswordChangeCtrl</c>.
    /// </summary>
    public class UnitTestControlModalPasswordChange
    {
        /// <summary>
        /// Tests the id property. The framed control derives its id from the dialog, so a page
        /// addressing the dialog can address its control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<dialog class=""wx-webui-modal-password-change"" data-close-label=""Close""><div class=""wx-modal-header""><span class=""wx-modal-icon"" aria-hidden=""true""><i class=""wx-icon-light wx-icon-light-key""></i></span>Change password</div><div class=""wx-modal-content""><div class=""wx-webui-password-change""></div></div><div class=""wx-modal-footer""></div></dialog>")]
        [InlineData("id", @"<dialog id=""id"" class=""wx-webui-modal-password-change"" data-close-label=""Close""><div class=""wx-modal-header""><span class=""wx-modal-icon"" aria-hidden=""true""><i class=""wx-icon-light wx-icon-light-key""></i></span>Change password</div><div class=""wx-modal-content""><div id=""id_change"" class=""wx-webui-password-change""></div></div><div class=""wx-modal-footer""></div></dialog>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModalPasswordChange(id);

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests the header, which defaults to the title of the change and takes an i18n key.
        /// </summary>
        [Theory]
        [InlineData(null, @"<dialog class=""wx-webui-modal-password-change"" *><div class=""wx-modal-header""><span class=""wx-modal-icon"" aria-hidden=""true""><i class=""wx-icon-light wx-icon-light-key""></i></span>Change password</div>*</dialog>")]
        [InlineData("abc", @"<dialog class=""wx-webui-modal-password-change"" *><div class=""wx-modal-header""><span class=""wx-modal-icon"" aria-hidden=""true""><i class=""wx-icon-light wx-icon-light-key""></i></span>abc</div>*</dialog>")]
        [InlineData("webexpress.webui:plugin.name", @"<dialog class=""wx-webui-modal-password-change"" *><div class=""wx-modal-header""><span class=""wx-modal-icon"" aria-hidden=""true""><i class=""wx-icon-light wx-icon-light-key""></i></span>WebExpress.WebUI</div>*</dialog>")]
        public void Header(string header, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModalPasswordChange(null);

            if (header is not null)
            {
                control.Header = _ => header;
            }

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests that the settings of the dialog reach the framed control.
        /// </summary>
        [Fact]
        public void SettingsReachTheFramedControl()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModalPasswordChange(null)
            {
                Uri = _ => new UriEndpoint("/api/password"),
                Username = _ => "alice",
                Description = _ => "abc",
                RequireCurrentPassword = _ => false,
                MinimumLength = _ => 10,
                RedirectUri = _ => new UriEndpoint("/home")
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(
                @"<dialog *><div class=""wx-modal-content""><div class=""wx-webui-password-change"" data-uri=""/api/password"" data-username=""alice"" data-description=""abc"" data-require-current=""false"" data-minimum-length=""10"" data-redirect=""/home""></div></div>*</dialog>",
                html.Trim());
        }

        /// <summary>
        /// Tests that the dialog opens on its own only when asked to, and that scrolling is
        /// opted out of rather than into, matching the base dialog.
        /// </summary>
        [Theory]
        [InlineData(false, true, @"<dialog class=""wx-webui-modal-password-change"" data-close-label=""Close"">*</dialog>")]
        [InlineData(true, true, @"<dialog class=""wx-webui-modal-password-change"" data-close-label=""Close"" data-auto-show=""true"">*</dialog>")]
        [InlineData(false, false, @"<dialog class=""wx-webui-modal-password-change"" data-close-label=""Close"" data-scrollable=""false"">*</dialog>")]
        public void AutoShowAndScrollable(bool autoShow, bool scrollable, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModalPasswordChange(null)
            {
                AutoShow = _ => autoShow,
                Scrollable = _ => scrollable
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests that content a page adds reads below the fields.
        /// </summary>
        [Fact]
        public void Content_FollowsTheFields()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModalPasswordChange("o1", new ControlText() { Text = _ => "Use a passphrase." });

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(
                @"<dialog id=""o1"" class=""wx-webui-modal-password-change"" data-close-label=""Close""><div class=""wx-modal-header""><span class=""wx-modal-icon"" aria-hidden=""true""><i class=""wx-icon-light wx-icon-light-key""></i></span>Change password</div><div class=""wx-modal-content""><div id=""o1_change"" class=""wx-webui-password-change""></div><div>Use a passphrase.</div></div><div class=""wx-modal-footer""></div></dialog>",
                html.Trim());
        }
    }
}
