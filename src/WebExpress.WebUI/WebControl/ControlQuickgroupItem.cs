namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// The quickbar item that splits the records of its scope into sections by the value of a
    /// field, such as bundling the active tasks of a standup by their assignee.
    /// </summary>
    public class ControlQuickgroupItem : ControlQuickbarArrangeItem<ControlQuickgroupOption>
    {
        /// <summary>
        /// Returns the css name of the item kind.
        /// </summary>
        protected override string Kind => "quickgroup";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the item.</param>
        public ControlQuickgroupItem(string id = null)
            : base(id)
        {
        }
    }
}
