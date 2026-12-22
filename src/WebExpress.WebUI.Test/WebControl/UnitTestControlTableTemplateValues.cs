using System;
using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the read-only table templates for moments, chips, codes, links and checks.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestControlTableTemplateValues
    {
        /// <summary>
        /// Renders a template.
        /// </summary>
        /// <param name="template">The template.</param>
        /// <returns>The markup.</returns>
        private static string Render(IControlTableTemplate template)
        {
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);

            return template.Render(context, visualTree).ToString();
        }

        /// <summary>
        /// Verifies the options the client-side renderers read.
        /// </summary>
        [Fact]
        public void Options()
        {
            var moment = Render(new ControlTableTemplateDateTime() { TimeZone = _ => "Europe/Berlin", Format = _ => "dd.MM.yyyy", Show = _ => TypeTableDateTime.Time, Seconds = _ => true });

            Assert.Contains("data-type=\"datetime\"", moment);
            Assert.Contains("data-time-zone=\"Europe/Berlin\"", moment);
            Assert.Contains("data-format=\"dd.MM.yyyy\"", moment);
            Assert.Contains("data-show=\"time\"", moment);
            Assert.Contains("data-seconds=\"true\"", moment);
            Assert.DoesNotContain("data-relative", moment);

            var chip = Render(new ControlTableTemplateChip() { Items = _ => [new("done", "Done", "success")], Color = _ => "secondary" });

            Assert.Contains("data-type=\"chip\"", chip);
            Assert.Contains("data-color=\"secondary\"", chip);
            Assert.Contains("\"label\":\"Done\"", System.Net.WebUtility.HtmlDecode(chip));

            Assert.Contains("data-type=\"code\"", Render(new ControlTableTemplateCode()));
            Assert.Contains("data-type=\"link\"", Render(new ControlTableTemplateLink()));
            Assert.Contains("data-icon=\"star\"", Render(new ControlTableTemplateCheck() { Icon = _ => "star" }));
        }

        /// <summary>
        /// Verifies that a moment travels in universal time.
        /// </summary>
        [Fact]
        public void Moment()
        {
            var universal = new DateTime(2026, 12, 22, 17, 16, 54, DateTimeKind.Utc);

            Assert.Equal("2026-12-22T17:16:54Z", ControlTableTemplateDateTime.ToValue(universal));
            Assert.Equal("2026-12-22T17:16:54Z", ControlTableTemplateDateTime.ToValue(universal.ToLocalTime()));
            Assert.Equal("2026-12-22T17:16:54Z", ControlTableTemplateDateTime.ToValue(DateTime.SpecifyKind(universal, DateTimeKind.Unspecified)));
            Assert.Null(ControlTableTemplateDateTime.ToValue(null));
        }
    }
}
