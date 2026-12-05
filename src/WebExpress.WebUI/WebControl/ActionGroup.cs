namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Chooses a grouping of the quickbar scope; choosing the active grouping again lifts it.
    /// </summary>
    public class ActionGroup : ActionArrange
    {
        /// <summary>
        /// Returns the facet the action arranges.
        /// </summary>
        protected override string Facet => "group";
    }
}
