namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// The quickbar item that shows the records of its scope as a tree. The tree comes from the
    /// chosen option, not from the data model, so the same records can be nested by their
    /// parent in one view and traced along their dependencies in the next. Records a filter
    /// hides stay visible as context when a match lies below them.
    /// </summary>
    public class ControlQuickhierarchyItem : ControlQuickbarArrangeItem<ControlQuickhierarchyOption>
    {
        /// <summary>
        /// Returns the css name of the item kind.
        /// </summary>
        protected override string Kind => "quickhierarchy";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the item.</param>
        public ControlQuickhierarchyItem(string id = null)
            : base(id)
        {
        }
    }
}
