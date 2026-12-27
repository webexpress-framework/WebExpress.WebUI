using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the upload control.
    /// </summary>
    public class UnitTestControlUpload
    {
        /// <summary>
        /// Tests the id property of the upload control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        [InlineData("id", @"<div id=""id"" class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        [InlineData("03C6031F-04A9-451F-B817-EBD6D32F8B0C", @"<div id=""03C6031F-04A9-451F-B817-EBD6D32F8B0C"" class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlUpload(id)
            {
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the uri property of the upload control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        [InlineData("http://www.example.com", @"<div class=""wx-webui-upload"" data-uri=""http://www.example.com/"" name=""*""></div>")]
        public void Uri(string uri, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlUpload(null)
            {
                Uri = _ => !string.IsNullOrEmpty(uri)
                    ? new UriEndpoint(uri)
                    : null
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the multiple property of the upload control.
        /// </summary>
        [Theory]
        [InlineData(false, @"<div class=""wx-webui-upload"" data-uri=""*"" data-multiple=""false"" name=""*""></div>")]
        [InlineData(true, @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        public void Multiple(bool multiple, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlUpload(null)
            {
                Multiple = _ => multiple
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the accept property of the upload control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        [InlineData("", @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        [InlineData("*/*", @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        public void Accept(string accept, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlUpload(null)
            {
                Accept = _ => accept
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the auto upload property of the upload control.
        /// </summary>
        [Theory]
        [InlineData(false, @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        [InlineData(true, @"<div class=""wx-webui-upload"" data-uri=""*"" data-autoupload=""true"" name=""*""></div>")]
        public void AutoUpload(bool autoupload, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlUpload(null)
            {
                AutoUpload = _ => autoupload
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the full screen dropzone property of the upload control.
        /// </summary>
        [Theory]
        [InlineData(false, @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        [InlineData(true, @"<div class=""wx-webui-upload"" data-uri=""*"" data-fullscreen-dropzone=""true"" name=""*""></div>")]
        public void FullScreenDropzone(bool fullScreenDropzone, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlUpload(null)
            {
                FullScreenDropzone = _ => fullScreenDropzone
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the placeholder property of the upload control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        [InlineData("abc", @"<div class=""wx-webui-upload"" data-uri=""*"" placeholder=""abc"" name=""*""></div>")]
        [InlineData("webexpress.webui:plugin.name", @"<div class=""wx-webui-upload"" data-uri=""*"" placeholder=""WebExpress.WebUI"" name=""*""></div>")]
        public void Placeholder(string placeholder, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlUpload(null)
            {
                Placeholder = _ => placeholder
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests what the upload control declares to follow an upload.
        /// </summary>
        [Fact]
        public void AfterUpload()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlUpload(null)
            {
                ReloadOnSuccess = _ => true,
                TargetField = _ => "location",
                TargetProperty = _ => "name"
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(@"<div class=""wx-webui-upload"" data-uri=""*"" data-reload=""true"" data-target-field=""location"" data-target-property=""name"" name=""*""></div>", html);
        }
    }
}
