using System.Globalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the modal control.
    /// </summary>
    public class UnitTestControlModal
    {
        /// <summary>
        /// Tests the id property of the modal control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<dialog class=""wx-webui-modal"" data-close-label=""Close"">*</dialog>")]
        [InlineData("id", @"<dialog id=""id"" class=""wx-webui-modal"" data-close-label=""Close"">*</dialog>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModal(id)
            {
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the header property of the modal control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<dialog class=""wx-webui-modal"" *>*</dialog>")]
        [InlineData("abc", @"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header"">abc</div>*</dialog>")]
        [InlineData("webexpress.webui:plugin.name", @"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header"">WebExpress.WebUI</div>*</dialog>")]
        public void Header(string header, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModal(null)
            {
                Header = _ => header
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests the icon property of the modal control. The icon leads the header section in an
        /// element of its own, hidden from assistive technology, so the client can place it in
        /// front of the heading; without one the header carries the text alone.
        /// </summary>
        [Theory]
        [InlineData(null, @"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header"">abc</div>*</dialog>")]
        [InlineData(typeof(IconStar), @"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header""><span class=""wx-modal-icon"" aria-hidden=""true""><i class=""wx-icon-light wx-icon-light-star""></i></span>abc</div>*</dialog>")]
        public void Icon(Type icon, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModal(null)
            {
                Header = _ => "abc",
                Icon = _ => icon is not null ? Activator.CreateInstance(icon) as IIcon : null
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests the badge property of the modal control. The badge follows the title, takes the
        /// neutral secondary fill unless a color is given and is left out when blank.
        /// </summary>
        [Theory]
        [InlineData(null, null, @"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header"">abc</div>*</dialog>")]
        [InlineData(" ", null, @"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header"">abc</div>*</dialog>")]
        [InlineData("Draft", null, @"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header"">abc<span class=""badge wx-modal-badge text-bg-secondary"">Draft</span></div>*</dialog>")]
        [InlineData("Draft", TypeColorBackgroundBadge.Danger, @"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header"">abc<span class=""badge wx-modal-badge text-bg-danger"">Draft</span></div>*</dialog>")]
        [InlineData("webexpress.webui:plugin.name", null, @"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header"">abc<span class=""badge wx-modal-badge text-bg-secondary"">WebExpress.WebUI</span></div>*</dialog>")]
        public void Badge(string badge, TypeColorBackgroundBadge? color, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModal(null)
            {
                Header = _ => "abc",
                Badge = _ => badge,
                BadgeColor = color is null ? null : _ => new PropertyColorBackgroundBadge(color.Value)
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests that a user-defined badge color is written as a style rather than a class.
        /// </summary>
        [Fact]
        public void BadgeUserColor()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModal(null)
            {
                Header = _ => "abc",
                Badge = _ => "Draft",
                BadgeColor = _ => new PropertyColorBackgroundBadge("gold")
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(@"<dialog class=""wx-webui-modal"" *><div class=""wx-modal-header"">abc<span class=""badge wx-modal-badge"" style=""background:gold;*"">Draft</span></div>*</dialog>", html.Trim());
        }

        /// <summary>
        /// Tests that a modal implementing the interface written before the icon and the badge
        /// existed still compiles and reads as having neither.
        /// </summary>
        [Fact]
        public void EarlierImplementationHasNoIconAndNoBadge()
        {
            // arrange
            IControlModal modal = new EarlierModal();

            // validation
            Assert.Null(modal.Icon);
            Assert.Null(modal.Badge);
            Assert.Null(modal.BadgeColor);
        }

        /// <summary>
        /// Tests that both texts of the modal control resolve against the culture the page is
        /// requested in. The close label matters most: it defaults to a resource key, so every
        /// modal in the framework carries it and a modal resolved against the server default
        /// offers to close in a language the reader did not ask for.
        /// </summary>
        [Fact]
        public void HeaderAndCloseLabelFollowTheRequestCulture()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock(CultureInfo.GetCultureInfo("de"));
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModal(null)
            {
                Header = _ => "webexpress.webui:form.submit.label"
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders
            (
                @"<dialog class=""wx-webui-modal"" data-close-label=""Schließen""><div class=""wx-modal-header"">Speichern</div>*</dialog>",
                html
            );
        }

        /// <summary>
        /// Tests the size property of the modal control.
        /// </summary>
        [Theory]
        [InlineData(TypeModalSize.Default, @"<dialog class=""wx-webui-modal"" data-close-label=""Close"">*</dialog>")]
        [InlineData(TypeModalSize.Small, @"<dialog class=""wx-webui-modal"" data-size=""modal-sm"" *>*</dialog>")]
        [InlineData(TypeModalSize.Large, @"<dialog class=""wx-webui-modal"" data-size=""modal-lg"" *>*</dialog>")]
        [InlineData(TypeModalSize.ExtraLarge, @"<dialog class=""wx-webui-modal"" data-size=""modal-xl"" *>*</dialog>")]
        [InlineData(TypeModalSize.Fullscreen, @"<dialog class=""wx-webui-modal"" data-size=""modal-fullscreen"" *>*</dialog>")]
        public void Size(TypeModalSize size, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModal(null)
            {
                Size = _ => size
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests the scrollable property of the modal control. The data-scrollable
        /// attribute is only emitted when scrolling is disabled; absent (the default)
        /// means scrollable.
        /// </summary>
        [Theory]
        [InlineData(null, @"<dialog class=""wx-webui-modal"" data-close-label=""Close"">*</dialog>")]
        [InlineData(true, @"<dialog class=""wx-webui-modal"" data-close-label=""Close"">*</dialog>")]
        [InlineData(false, @"<dialog class=""wx-webui-modal"" data-close-label=""Close"" data-scrollable=""false"">*</dialog>")]
        public void Scrollable(bool? scrollable, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlModal(null)
            {
            };

            if (scrollable.HasValue)
            {
                control.Scrollable = _ => scrollable.Value;
            }

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// A modal implementing the interface as it stood before the icon and the badge.
        /// </summary>
        private sealed class EarlierModal : Control, IControlModal
        {
            /// <summary>
            /// Gets the content.
            /// </summary>
            public IEnumerable<IControl> Content => [];

            /// <summary>
            /// Gets the header.
            /// </summary>
            public Func<IRenderControlContext, string> Header => null;

            /// <summary>
            /// Gets the size.
            /// </summary>
            public Func<IRenderControlContext, TypeModalSize> Size => null;

            /// <summary>
            /// Gets the label of the close button.
            /// </summary>
            public Func<IRenderControlContext, string> CloseLabel => null;

            /// <summary>
            /// Gets whether the body scrolls.
            /// </summary>
            public Func<IRenderControlContext, bool> Scrollable => null;

            /// <summary>
            /// Adds nothing.
            /// </summary>
            /// <param name="controls">The controls.</param>
            /// <returns>The modal.</returns>
            public IControlModal Add(params IControl[] controls) => this;

            /// <summary>
            /// Adds nothing.
            /// </summary>
            /// <param name="controls">The controls.</param>
            /// <returns>The modal.</returns>
            public IControlModal Add(IEnumerable<IControl> controls) => this;

            /// <summary>
            /// Removes nothing.
            /// </summary>
            /// <param name="control">The control.</param>
            /// <returns>The modal.</returns>
            public IControlModal Remove(IControl control) => this;

            /// <summary>
            /// Renders nothing.
            /// </summary>
            /// <param name="renderContext">The context in which the control is rendered.</param>
            /// <param name="visualTree">The visual tree representing the control's structure.</param>
            /// <returns>No node.</returns>
            public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree) => null;
        }
    }
}
