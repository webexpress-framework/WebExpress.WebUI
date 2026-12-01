namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Chooses a hierarchy of the quickbar scope; choosing the active hierarchy again lifts it.
    /// </summary>
    public class ActionHierarchy : ActionArrange
    {
        /// <summary>
        /// Returns the facet the action arranges.
        /// </summary>
        protected override string Facet => "hierarchy";
    }
}
