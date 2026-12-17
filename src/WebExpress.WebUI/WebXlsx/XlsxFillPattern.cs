namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names the pattern of a cell fill.
    /// </summary>
    /// <remarks>
    /// A solid fill paints the foreground color; every other pattern draws the foreground color over the background color.
    /// </remarks>
    public enum XlsxFillPattern
    {
        /// <summary>
        /// No fill.
        /// </summary>
        None,

        /// <summary>
        /// The foreground color covers the cell.
        /// </summary>
        Solid,

        /// <summary>
        /// A 50% dot pattern.
        /// </summary>
        MediumGray,

        /// <summary>
        /// A 75% dot pattern.
        /// </summary>
        DarkGray,

        /// <summary>
        /// A 25% dot pattern.
        /// </summary>
        LightGray,

        /// <summary>
        /// Thick horizontal stripes.
        /// </summary>
        DarkHorizontal,

        /// <summary>
        /// Thick vertical stripes.
        /// </summary>
        DarkVertical,

        /// <summary>
        /// Thick diagonal stripes falling to the right.
        /// </summary>
        DarkDown,

        /// <summary>
        /// Thick diagonal stripes rising to the right.
        /// </summary>
        DarkUp,

        /// <summary>
        /// A thick grid.
        /// </summary>
        DarkGrid,

        /// <summary>
        /// A thick trellis.
        /// </summary>
        DarkTrellis,

        /// <summary>
        /// Thin horizontal stripes.
        /// </summary>
        LightHorizontal,

        /// <summary>
        /// Thin vertical stripes.
        /// </summary>
        LightVertical,

        /// <summary>
        /// Thin diagonal stripes falling to the right.
        /// </summary>
        LightDown,

        /// <summary>
        /// Thin diagonal stripes rising to the right.
        /// </summary>
        LightUp,

        /// <summary>
        /// A thin grid.
        /// </summary>
        LightGrid,

        /// <summary>
        /// A thin trellis.
        /// </summary>
        LightTrellis,

        /// <summary>
        /// A 12.5% dot pattern.
        /// </summary>
        Gray125,

        /// <summary>
        /// A 6.25% dot pattern.
        /// </summary>
        Gray0625
    }
}
