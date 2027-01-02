using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the form file input control.
    /// </summary>
    public class UnitTestControlFormItemInputFile
    {
        /// <summary>
        /// Tests the id property of the form file input control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<input id=""file"" name=""file"" type=""file"" class=""form-control me-2"">")]
        [InlineData("id", @"<input id=""id"" name=""id"" type=""file"" class=""form-control me-2"">")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputFile(id)
            {
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the auto id property of the form file input control.
        /// </summary>
        [Theory]
        [InlineData(@"<input id=""*"" name=""*"" type=""file"" class=""form-control me-2"">")]
        public void AutoId(string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputFile()
            {
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the name property of the form file input control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<input id=""file"" type=""file"" class=""form-control me-2"">")]
        [InlineData("abc", @"<input id=""file"" name=""abc"" type=""file"" class=""form-control me-2"">")]
        public void Name(string name, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputFile(null)
            {
                Name = _ => name
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the required property of the form file input control.
        /// </summary>
        [Theory]
        [InlineData(false, @"<input id=""file"" name=""file"" type=""file"" class=""form-control me-2"">")]
        [InlineData(true, @"<input id=""file"" name=""file"" type=""file"" class=""form-control me-2"">")]
        public void Required(bool required, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputFile(null)
            {
                Required = _ => required
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the accept property of the form file input control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<input id=""file"" name=""file"" type=""file"" class=""form-control me-2"">")]
        [InlineData("image/*", @"<input id=""file"" name=""file"" type=""file"" class=""form-control me-2"" accept=""image/*"">")]
        public void Accept(string accept, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputFile(null);

            // act
            control.AddAcceptFile(accept);
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the check of a submitted file against the accepted types. The name decides over
        /// the declared type wherever it says something.
        /// </summary>
        [Theory]
        [InlineData("a.png", "image/png", null, true)]
        [InlineData("a.exe", "application/octet-stream", "*/*", true)]
        [InlineData("a.png", "image/png", "image/*", true)]
        [InlineData("a.PNG", "", "image/png", true)]
        [InlineData("a.exe", "image/png", "image/*", false)]
        [InlineData("a.html", "image/png", "image/png", false)]
        [InlineData("a.csv", "application/vnd.ms-excel", "text/csv", true)]
        [InlineData("a.heic", "image/heic", "image/*", true)]
        [InlineData("a.heic", "", "image/*", false)]
        [InlineData("a.xlsx", "application/octet-stream", ".csv, .XLSX", true)]
        [InlineData("a.xlsx.js", "application/octet-stream", ".xlsx", false)]
        [InlineData("a", "imagex/png", "image/*", false)]
        [InlineData(null, null, ".png", false)]
        public void IsAccepted(string name, string contentType, string accept, bool expected)
        {
            Assert.Equal(expected, ControlFormItemInputFile.IsAccepted(name, contentType, [accept]));
        }
    }
}
