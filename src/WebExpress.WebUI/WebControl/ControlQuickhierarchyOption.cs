using WebExpress.WebCore.WebHtml;

namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// A hierarchy a quickhierarchy item offers. It names the field that holds the parent of a
    /// record, so the tree is a view of the records rather than a property of the data model:
    /// the same records can form a parent/child tree in one view and a dependency chain in the
    /// next.
    /// </summary>
    public class ControlQuickhierarchyOption : ControlQuickbarArrangeOption
    {
        /// <summary>
        /// Gets or sets the field that holds the id of the parent record, or several ids
        /// separated by commas when a record hangs below more than one record, as in a
        /// dependency chain. A REST endpoint resolves the option by its id instead.
        /// </summary>
        public string ParentField { get; set; }

        /// <summary>
        /// Returns the css name of the item kind the option belongs to.
        /// </summary>
        protected override string Kind => "quickhierarchy";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the option.</param>
        public ControlQuickhierarchyOption(string id)
            : base(id)
        {
        }

        /// <summary>
        /// Adds the parent field.
        /// </summary>
        /// <param name="html">The element of the option.</param>
        protected override void ApplyAttributes(IHtmlNode html)
        {
            html.AddUserAttribute("data-parent", ParentField);
        }
    }
}
