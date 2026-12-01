namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// The quickbar item that orders the records of its scope. The user picks one of its orders
    /// and may reverse the direction; a click on a table header takes part in the same order, so
    /// bar and header never disagree.
    /// </summary>
    public class ControlQuicksortItem : ControlQuickbarArrangeItem<ControlQuicksortOption>
    {
        /// <summary>
        /// Returns the css name of the item kind.
        /// </summary>
        protected override string Kind => "quicksort";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the item.</param>
        public ControlQuicksortItem(string id = null)
            : base(id)
        {
        }
    }
}
