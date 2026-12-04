using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the sidebar item link control.
    /// </summary>
    public class UnitTestControlSidebarItemLink
    {
        /// <summary>
        /// Tests the id property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData("id", @"<div id=""id"" class=""wx-sidebar-link""></div>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink(id)
            {
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the text property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData("abc", @"<div class=""wx-sidebar-link"" data-label=""abc""></div>")]
        [InlineData("webexpress.WebUI:plugin.name", @"<div class=""wx-sidebar-link"" data-label=""WebExpress.WebUI""></div>")]
        public void Text(string text, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Text = _ => text,
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the tooltip property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData("abc", @"<div class=""wx-sidebar-link"" data-title=""abc""></div>")]
        [InlineData("webexpress.WebUI:plugin.name", @"<div class=""wx-sidebar-link"" data-title=""WebExpress.WebUI""></div>")]
        public void Tooltip(string tooltip, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Tooltip = _ => tooltip,
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the icon property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData(typeof(IconStar), @"<div class=""wx-sidebar-link"" data-icon=""wx-icon-light wx-icon-light-star""></div>")]
        public void Icon(Type icon, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Icon = _ => icon is not null ? Activator.CreateInstance(icon) as IIcon : null
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the active property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(TypeActive.None, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData(TypeActive.Active, @"<div class=""wx-sidebar-link"" data-active=""active""></div>")]
        [InlineData(TypeActive.Disabled, @"<div class=""wx-sidebar-link"" data-active=""disabled""></div>")]
        public void Active(TypeActive active, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Active = _ => active
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the primary action property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData("id", @"<div class=""wx-sidebar-link"" data-wx-primary-action=""modal"" data-wx-primary-target=""#id""></div>")]
        public void PrimaryAction(string modal, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                PrimaryAction = _ => new ActionModal(modal)
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests the primary action property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData("id", @"<div class=""wx-sidebar-link"" data-wx-secondary-action=""modal"" data-wx-secondary-target=""#id""></div>")]
        public void SecondaryAction(string modal, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                SecondaryAction = _ => new ActionModal(modal)
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests the uri property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData("/a", @"<div class=""wx-sidebar-link"" data-uri=""/a""></div>")]
        [InlineData("/a/b", @"<div class=""wx-sidebar-link"" data-uri=""/a/b""></div>")]
        public void Uri(string uri, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Uri = _ => uri is not null ? new UriEndpoint(uri) : null,
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests that a link keeps the query values it was given when the request carries the same
        /// key, so links to saved searches do not all turn into the search that is running.
        /// </summary>
        [Fact]
        public void UriKeepsItsQueryValues()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock(null, null, new Parameter("use", "A", ParameterScope.Url));
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Uri = _ => new UriEndpoint("/search?use=B"),
            };

            // act
            var html = control.Render(context, visualTree).ToString();

            // validation
            Assert.Contains("use=B", html);
            Assert.DoesNotContain("use=A", html);
        }

        /// <summary>
        /// Tests that the variable path segments of a link are still filled from the request.
        /// </summary>
        [Fact]
        public void UriBindsPathVariables()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock(null, null,
                new Parameter(TestParameterSidebarId.Key, "42", ParameterScope.Url),
                new Parameter("use", "A", ParameterScope.Url));
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Uri = _ => new UriEndpoint(new UriEndpoint("/item?use=B"),
                [
                    new UriPathSegmentRoot(),
                    new UriPathSegmentConstant("item"),
                    new UriPathSegmentVariableInt<TestParameterSidebarId>()
                ]),
            };

            // act
            var html = control.Render(context, visualTree).ToString();

            // validation
            Assert.Contains("/item/42?use=B", html);
        }

        /// <summary>
        /// Tests that a path variable the link was given a value for keeps it: on the page of
        /// record 42 the link to record 7 must not come out as a link to 42.
        /// </summary>
        [Fact]
        public void UriKeepsBoundPathVariable()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock(null, null,
                new Parameter(TestParameterSidebarId.Key, "42", ParameterScope.Url));
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var uri = new UriEndpoint(new UriEndpoint("/item"),
            [
                new UriPathSegmentRoot(),
                new UriPathSegmentConstant("item"),
                new UriPathSegmentVariableInt<TestParameterSidebarId>()
            ])
                .BindParameters(new Parameter(TestParameterSidebarId.Key, "7", ParameterScope.Url));
            var control = new ControlSidebarItemLink()
            {
                Uri = _ => uri
            };

            // act
            var html = control.Render(context, visualTree).ToString();

            // validation
            Assert.Contains(@"data-uri=""/item/7""", html);
        }

        /// <summary>
        /// Tests that a query key named like a path variable keeps the value the link was given,
        /// while the path variable takes the value of the request.
        /// </summary>
        [Fact]
        public void UriKeepsQueryNamedLikePathVariable()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock(null, null,
                new Parameter(TestParameterSidebarId.Key, "42", ParameterScope.Url));
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Uri = _ => new UriEndpoint(new UriEndpoint($"/items?{TestParameterSidebarId.Key}=fixed"),
                [
                    new UriPathSegmentRoot(),
                    new UriPathSegmentConstant("items"),
                    new UriPathSegmentVariableInt<TestParameterSidebarId>()
                ]),
            };

            // act
            var html = control.Render(context, visualTree).ToString();

            // validation
            Assert.Contains($"/items/42?{TestParameterSidebarId.Key}=fixed", html);
        }

        /// <summary>
        /// The path variable of the binding test.
        /// </summary>
        private sealed class TestParameterSidebarId : IParameterStatic
        {
            /// <summary>
            /// Gets the key.
            /// </summary>
            public static string Key => "sidebarid";

            /// <summary>
            /// Gets or sets the scope.
            /// </summary>
            public ParameterScope Scope { get; set; }

            /// <summary>
            /// Gets or sets the value.
            /// </summary>
            public string Value { get; set; }

            /// <summary>
            /// Returns the key.
            /// </summary>
            /// <returns>The key.</returns>
            public string GetKey()
            {
                return Key;
            }
        }

        /// <summary>
        /// Tests the color property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(TypeColorText.Default, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData(TypeColorText.Primary, @"<div class=""wx-sidebar-link"" data-color-css=""text-primary""></div>")]
        [InlineData(TypeColorText.Secondary, @"<div class=""wx-sidebar-link"" data-color-css=""text-secondary""></div>")]
        [InlineData(TypeColorText.Warning, @"<div class=""wx-sidebar-link"" data-color-css=""text-warning""></div>")]
        [InlineData(TypeColorText.Danger, @"<div class=""wx-sidebar-link"" data-color-css=""text-danger""></div>")]
        [InlineData(TypeColorText.Dark, @"<div class=""wx-sidebar-link"" data-color-css=""text-dark""></div>")]
        [InlineData(TypeColorText.Light, @"<div class=""wx-sidebar-link"" data-color-css=""text-light""></div>")]
        [InlineData(TypeColorText.Highlight, @"<div class=""wx-sidebar-link"" data-color-css=""text-highlight""></div>")]
        [InlineData(TypeColorText.Muted, @"<div class=""wx-sidebar-link"" data-color-css=""text-muted""></div>")]
        public void Color(TypeColorText color, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Color = _ => new PropertyColorText(color)
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the background color property of the sidebar item link control,
        /// covering the css class emitted for a predefined color.
        /// </summary>
        [Theory]
        [InlineData(TypeColorBackground.Default, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData(TypeColorBackground.Primary, @"<div class=""wx-sidebar-link"" data-background-color-css=""bg-primary""></div>")]
        [InlineData(TypeColorBackground.Secondary, @"<div class=""wx-sidebar-link"" data-background-color-css=""bg-secondary""></div>")]
        [InlineData(TypeColorBackground.Danger, @"<div class=""wx-sidebar-link"" data-background-color-css=""bg-danger""></div>")]
        public void BackgroundColor(TypeColorBackground color, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                BackgroundColor = _ => new PropertyColorBackground(color)
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that user-defined text and background colors are emitted as
        /// inline styles rather than framework classes, covering the style side
        /// of the color pair.
        /// </summary>
        [Fact]
        public void ColorStyle()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Color = _ => new PropertyColorText("#111111"),
                BackgroundColor = _ => new PropertyColorBackground("#222222")
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(
                @"<div class=""wx-sidebar-link"" data-color-style=""color:#111111;"" data-background-color-style=""background:#222222;color:#fff;""></div>",
                html);
        }

        /// <summary>
        /// Tests the target property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(TypeTarget.None, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData(TypeTarget.Blank, @"<div class=""wx-sidebar-link"" data-target=""_blank""></div>")]
        [InlineData(TypeTarget.Self, @"<div class=""wx-sidebar-link"" data-target=""_self""></div>")]
        [InlineData(TypeTarget.Parent, @"<div class=""wx-sidebar-link"" data-target=""_parent""></div>")]
        [InlineData(TypeTarget.Framename, @"<div class=""wx-sidebar-link"" data-target=""_framename""></div>")]
        public void Target(TypeTarget target, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Target = _ => target,
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html.Trim());
        }

        /// <summary>
        /// Tests the mode property of the sidebar item divider control.
        /// </summary>
        [Theory]
        [InlineData(TypeSidebarMode.Default, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData(TypeSidebarMode.Hide, @"<div class=""wx-sidebar-link"" data-mode=""hide""></div>")]
        [InlineData(TypeSidebarMode.Icon, @"<div class=""wx-sidebar-link"" data-mode=""icon""></div>")]
        public void Mode(TypeSidebarMode mode, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Mode = _ => mode
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the dismissibility property of the sidebar item divider control.
        /// </summary>
        [Theory]
        [InlineData(TypeDismissibilitySidebar.None, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData(TypeDismissibilitySidebar.Dismissible, @"<div class=""wx-sidebar-link"" data-dismissibility=""true""></div>")]
        public void Dismissibility(TypeDismissibilitySidebar dismissibility, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Dismissibility = _ => dismissibility
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the badge property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-sidebar-link""></div>")]
        [InlineData("5", @"<div class=""wx-sidebar-link"" data-badge=""5""></div>")]
        [InlineData("webexpress.WebUI:plugin.name", @"<div class=""wx-sidebar-link"" data-badge=""WebExpress.WebUI""></div>")]
        public void Badge(string badge, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Badge = _ => badge
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the badge color property of the sidebar item link control.
        /// </summary>
        [Theory]
        [InlineData(TypeColorBackgroundBadge.Default, @"<div class=""wx-sidebar-link"" data-badge=""1""></div>")]
        [InlineData(TypeColorBackgroundBadge.Primary, @"<div class=""wx-sidebar-link"" data-badge=""1"" data-badge-color=""text-bg-primary""></div>")]
        [InlineData(TypeColorBackgroundBadge.Danger, @"<div class=""wx-sidebar-link"" data-badge=""1"" data-badge-color=""text-bg-danger""></div>")]
        public void BadgeColor(TypeColorBackgroundBadge color, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Badge = _ => "1",
                BadgeColor = _ => new PropertyColorBackgroundBadge(color)
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that nested child items render as a collapsible subtree.
        /// </summary>
        [Fact]
        public void Children()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Text = _ => "Parent"
            };
            control.Add(new ControlSidebarItemLink() { Text = _ => "Child" });

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(
                @"<div class=""wx-sidebar-link"" data-label=""Parent""><div class=""wx-sidebar-children""><div class=""wx-sidebar-link"" data-label=""Child""></div></div></div>",
                html);
        }

        /// <summary>
        /// Tests that a group starts expanded when the expanded flag is set,
        /// while a leaf link never carries the flag.
        /// </summary>
        [Fact]
        public void Expanded()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Text = _ => "Parent",
                Expanded = _ => true
            };
            control.Add(new ControlSidebarItemLink() { Text = _ => "Child" });

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(
                @"<div class=""wx-sidebar-link"" data-label=""Parent"" data-expanded=""true""><div class=""wx-sidebar-children""><div class=""wx-sidebar-link"" data-label=""Child""></div></div></div>",
                html);
        }

        /// <summary>
        /// Tests that added options render into a dedicated container the client
        /// turns into the trailing "..." menu, and that a link without options
        /// stays unchanged.
        /// </summary>
        [Fact]
        public void Options()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Text = _ => "Parent"
            };
            control.AddOption(new ControlDropdownItemLink() { Text = _ => "Edit" });

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(
                @"<div class=""wx-sidebar-link"" data-label=""Parent""><div class=""wx-sidebar-options""><div class=""wx-dropdown-item"">Edit</div></div></div>",
                html);
        }

        /// <summary>
        /// Tests that a group renders its own options ahead of the children
        /// subtree, so a tree node can both expand and expose its actions.
        /// </summary>
        [Fact]
        public void OptionsWithChildren()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlSidebarItemLink()
            {
                Text = _ => "Parent"
            };
            control.AddOption(new ControlDropdownItemLink() { Text = _ => "Edit" });
            control.Add(new ControlSidebarItemLink() { Text = _ => "Child" });

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(
                @"<div class=""wx-sidebar-link"" data-label=""Parent""><div class=""wx-sidebar-options""><div class=""wx-dropdown-item"">Edit</div></div><div class=""wx-sidebar-children""><div class=""wx-sidebar-link"" data-label=""Child""></div></div></div>",
                html);
        }
    }
}
