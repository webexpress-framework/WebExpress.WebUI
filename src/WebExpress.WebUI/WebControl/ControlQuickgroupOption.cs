using WebExpress.WebCore.WebHtml;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A grouping a quickgroup item offers: the field whose values split the records into
    /// sections, such as the assignee or the status.
    /// </summary>
    public class ControlQuickgroupOption : ControlQuickbarArrangeOption
    {
        /// <summary>
        /// Gets or sets the field whose values form the groups. A record with several values,
        /// such as several assignees, appears in each of their groups; when unset, the id of
        /// the option names the field.
        /// </summary>
        public string Field { get; set; }

        /// <summary>
        /// Returns the css name of the item kind the option belongs to.
        /// </summary>
        protected override string Kind => "quickgroup";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the option.</param>
        public ControlQuickgroupOption(string id)
            : base(id)
        {
        }

        /// <summary>
        /// Adds the field.
        /// </summary>
        /// <param name="html">The element of the option.</param>
        protected override void ApplyAttributes(IHtmlNode html)
        {
            html.AddUserAttribute("data-field", Field);
        }
    }
}
