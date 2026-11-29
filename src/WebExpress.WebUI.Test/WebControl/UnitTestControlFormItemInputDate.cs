using System.Globalization;
using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the form datepicker control.
    /// </summary>
    public class UnitTestControlFormItemInputDate
    {
        /// <summary>
        /// Tests the id property of the form datepicker control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-date"" *></div>")]
        [InlineData("id", @"<div id=""id"" class=""wx-webui-input-date"" name=""id"" *></div>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputDate(id)
            {
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the name property of the form datepicker control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-date"" *></div>")]
        [InlineData("abc", @"<div class=""wx-webui-input-date"" name=""abc"" *></div>")]
        public void Name(string name, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputDate(null)
            {
                Name = _ => name
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the value property of the form datepicker control.
        /// </summary>
        [Theory]
        [InlineData(null, @"*<div id=""*"" class=""wx-webui-input-date"" *></div>*")]
        [InlineData("2023-10-10", @"*<div id=""*"" class=""wx-webui-input-date"" data-value=""2023-10-10"" *></div>*")]
        public void Value(string value, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputDate(null)
            {
                Format = _ => "yyyy-mm-dd"
            };
            var form = new ControlForm().Add(control).Initialize(renderContext =>
            {
                renderContext.SetValue
                (
                    control,
                    new ControlFormInputValueDate
                    (
                        value is not null
                            ? DateTime.ParseExact
                            (
                                value,
                                "yyyy-mm-dd",
                                CultureInfo.InvariantCulture
                            )
                            : null
                    )
                );
            });

            // act
            var html = form.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Verifies that the date value uses the separator expected by the client when the request culture differs from the server culture.
        /// </summary>
        /// <param name="format">The explicit input pattern, or an empty value to use the request pattern.</param>
        /// <param name="expectedFormat">The pattern published to the client.</param>
        /// <param name="expectedValue">The initial value published to the client.</param>
        [Theory]
        [InlineData(null, "M/d/yyyy", "8/7/2020")]
        [InlineData(" ", "M/d/yyyy", "8/7/2020")]
        [InlineData("MM/dd/yyyy", "MM/dd/yyyy", "08/07/2020")]
        public void Value_UsesRequestCulture(string format, string expectedFormat, string expectedValue)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var requestCulture = CultureInfo.GetCultureInfo("en-US");
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(requestCulture), new ControlForm());
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var input = new ControlFormItemInputDate(null) { Format = _ => format };
            context.SetValue(input, new ControlFormInputValueDate(new DateTime(2020, 8, 7)));

            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

                // act
                var html = input.Render(context, visualTree).ToString();

                // validation
                Assert.Contains($"data-format=\"{expectedFormat}\"", html);
                Assert.Contains($"data-value=\"{expectedValue}\"", html);
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        /// <summary>
        /// Tests the placeholder property of the form datepicker control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-date"" *></div>")]
        [InlineData("select a date", @"<div class=""wx-webui-input-date"" placeholder=""select a date"" *></div>")]
        [InlineData("webexpress.webui:plugin.name", @"<div class=""wx-webui-input-date"" placeholder=""WebExpress.WebUI"" *></div>")]
        public void Placeholder(string placeholder, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputDate(null)
            {
                Placeholder = _ => placeholder
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the format property of the form datepicker control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-input-date"" data-format=""M/d/yyyy""></div>")]
        [InlineData("yyyy-mm-dd", @"<div class=""wx-webui-input-date"" data-format=""yyyy-mm-dd""></div>")]
        public void Format(string format, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputDate(null)
            {
                Format = _ => format
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests the required property of the form datepicker control.
        /// </summary>
        [Theory]
        [InlineData(false, @"<div class=""wx-webui-input-date"" *></div>")]
        [InlineData(true, @"<div class=""wx-webui-input-date"" *></div>")]
        public void Required(bool required, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var form = new ControlForm();
            var context = new RenderControlFormContext(UnitTestControlFixture.CreateRenderContextMock(), form);
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlFormItemInputDate(null)
            {
                Required = _ => required
            };

            // act
            var html = control.Render(context, visualTree);

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }
    }
}
