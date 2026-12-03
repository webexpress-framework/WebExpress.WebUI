namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Builds the targets a control places part of itself into once it lives in the
    /// browser (webexpress.webui.Slot), the client side counterpart of the sections
    /// fragments are rendered into. A slot is named after the section it stands for where
    /// there is one; it is looked up from the control outwards, in the nearest enclosing
    /// scope that offers it, so the same control reaches the header of whichever tab it
    /// lives in without knowing its id.
    /// </summary>
    public static class SlotTarget
    {
        /// <summary>
        /// The slot beside the tabs of the enclosing tab control, behind the toolbar the
        /// tab toolbar sections fill on the server.
        /// </summary>
        public const string TabToolbar = "slot:tab-toolbar";

        /// <summary>
        /// Returns the target of the named slot of the nearest enclosing scope that
        /// offers it.
        /// </summary>
        /// <param name="name">The name of the slot.</param>
        /// <returns>The target.</returns>
        public static string Named(string name)
        {
            return $"slot:{name}";
        }

        /// <summary>
        /// Returns the target of an element of the page, addressed by its id.
        /// </summary>
        /// <param name="id">The id of the element.</param>
        /// <returns>The target.</returns>
        public static string Element(string id)
        {
            return $"#{id}";
        }
    }
}
