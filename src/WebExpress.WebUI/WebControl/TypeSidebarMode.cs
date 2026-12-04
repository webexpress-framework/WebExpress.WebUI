
namespace WebExpress.WebUI.WebControl
{
    /// <summary>
    /// Enumeration representing different types of sidebar mode.
    /// </summary>
    public enum TypeSidebarMode
    {
        /// <summary>
        /// Default sidebar mode.
        /// </summary>
        Default,

        /// <summary>
        /// Hide sidebar mode.
        /// </summary>
        Hide,

        /// <summary>
        /// The entry stays in the reduced sidebar (the rail) as its icon alone, named by a
        /// tooltip, so a reader can still reach it without opening the sidebar. Meant for the
        /// few entries that navigate between the main areas of a page; an entry without an
        /// icon shows the first letter of its label.
        /// </summary>
        Icon
    }

    /// <summary>
    /// Extension methods for the <see cref="TypeSidebarMode"/> enumeration.
    /// </summary>
    public static class TypeSidebarModeExtensions
    {
        /// <summary>
        /// Converts the TypeSidebarMode to a corresponding data value.
        /// </summary>
        /// <param name="layout">The TypeSidebarMode to be converted.</param>
        /// <returns>The data value corresponding to the TypeSidebarMode.</returns>
        public static string ToData(this TypeSidebarMode layout)
        {
            return layout switch
            {
                TypeSidebarMode.Hide => "hide",
                TypeSidebarMode.Icon => "icon",
                _ => string.Empty,
            };
        }
    }
}
