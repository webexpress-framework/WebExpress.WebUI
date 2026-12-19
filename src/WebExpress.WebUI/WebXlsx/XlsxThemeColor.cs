namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names a color of the workbook theme. A theme color follows the theme when the user
    /// switches it in Excel, which a fixed color does not.
    /// </summary>
    /// <remarks>
    /// The values are the indices SpreadsheetML stores. They differ from the order of the theme
    /// part itself, because Excel swaps the first two pairs: index 0 is the light background and
    /// index 1 the dark text.
    /// </remarks>
    public enum XlsxThemeColor
    {
        /// <summary>
        /// The first background color, white in the default theme.
        /// </summary>
        Background1 = 0,

        /// <summary>
        /// The first text color, black in the default theme.
        /// </summary>
        Text1 = 1,

        /// <summary>
        /// The second background color.
        /// </summary>
        Background2 = 2,

        /// <summary>
        /// The second text color.
        /// </summary>
        Text2 = 3,

        /// <summary>
        /// The first accent color.
        /// </summary>
        Accent1 = 4,

        /// <summary>
        /// The second accent color.
        /// </summary>
        Accent2 = 5,

        /// <summary>
        /// The third accent color.
        /// </summary>
        Accent3 = 6,

        /// <summary>
        /// The fourth accent color.
        /// </summary>
        Accent4 = 7,

        /// <summary>
        /// The fifth accent color.
        /// </summary>
        Accent5 = 8,

        /// <summary>
        /// The sixth accent color.
        /// </summary>
        Accent6 = 9,

        /// <summary>
        /// The color of a hyperlink.
        /// </summary>
        Hyperlink = 10,

        /// <summary>
        /// The color of a visited hyperlink.
        /// </summary>
        FollowedHyperlink = 11
    }
}
