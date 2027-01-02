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
        /// Tests that the largest file size reaches the client, independent of the culture.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-upload"" data-uri=""*"" name=""*""></div>")]
        [InlineData(2097152L, @"<div class=""wx-webui-upload"" data-uri=""*"" data-max-size=""2097152"" name=""*""></div>")]
        public void MaxFileSize(long? size, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlUpload(null)
            {
                MaxFileSize = _ => size
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that an upload sent past the page - and so past every check of the browser - is
        /// held to the declared types and size before the page's handler receives it.
        /// </summary>
        [Theory]
        [InlineData("photo.png", "image/png", 10, true)]
        [InlineData("photo.png", "image/png", 11, false)]
        [InlineData("setup.exe", "image/png", 10, false)]
        [InlineData("notes.txt", "text/plain", 10, false)]
        public void RefusedFileIsNotProcessed(string name, string contentType, int size, bool processed)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var request = UnitTestControlFixture.CreateRequestMock
            (
                "POST / HTTP/1.1\r\nContent-Type: multipart/form-data; boundary=x\r\n\r\n"
                + "--x\r\nContent-Disposition: form-data; name=\"upload_id\"\r\n\r\nid\r\n"
                + $"--x\r\nContent-Disposition: form-data; name=\"file\"; filename=\"{name}\"\r\nContent-Type: {contentType}\r\n\r\n{new string('a', size)}\r\n"
                + "--x--\r\n"
            );
            var context = new RenderControlContext(null, UnitTestControlFixture.CreateRenderContextMock().PageContext, request);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var received = 0;
            var control = new ControlUpload("id")
            {
                Accept = _ => "image/*",
                MaxFileSize = _ => 10
            };
            control.Process(_ => received++);

            // act
            control.Render(context, visualTree);

            // validation
            Assert.Equal(processed ? 1 : 0, received);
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
