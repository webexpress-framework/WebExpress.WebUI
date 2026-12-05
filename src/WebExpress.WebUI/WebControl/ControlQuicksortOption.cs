using WebExpress.WebCore.WebHtml;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// An order a quicksort item offers: the field the records are ordered by and the direction
    /// the order starts in. The user can reverse the direction in the bar.
    /// </summary>
    public class ControlQuicksortOption : ControlQuickbarArrangeOption
    {
        /// <summary>
        /// Gets or sets the field the records are ordered by. A table resolves it to the column
        /// of that id, a REST endpoint to its own sort definition or a property path; when
        /// unset, the id of the option names the field.
        /// </summary>
        public string Field { get; set; }

        /// <summary>
        /// Gets or sets the direction the order starts in.
        /// </summary>
        public TypeSortDirection Direction { get; set; } = TypeSortDirection.Ascending;

        /// <summary>
        /// Returns the css name of the item kind the option belongs to.
        /// </summary>
        protected override string Kind => "quicksort";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the option.</param>
        public ControlQuicksortOption(string id)
            : base(id)
        {
        }

        /// <summary>
        /// Adds the field and the initial direction.
        /// </summary>
        /// <param name="html">The element of the option.</param>
        protected override void ApplyAttributes(IHtmlNode html)
        {
            html.AddUserAttribute("data-field", Field)
                .AddUserAttribute("data-dir", Direction.ToValue());
        }
    }
}
