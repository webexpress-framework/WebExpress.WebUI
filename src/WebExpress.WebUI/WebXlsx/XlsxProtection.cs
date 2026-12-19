namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Describes how a cell behaves once its sheet is protected. Without sheet protection both
    /// settings have no effect.
    /// </summary>
    public sealed record XlsxProtection
    {
        /// <summary>
        /// Returns the protection Excel uses by default: locked, formula visible.
        /// </summary>
        public static XlsxProtection Default { get; } = new();

        /// <summary>
        /// Returns the protection of a cell the user may still edit on a protected sheet.
        /// </summary>
        public static XlsxProtection Unlocked { get; } = new() { Locked = false };

        /// <summary>
        /// Gets a value indicating whether the cell refuses changes on a protected sheet.
        /// </summary>
        public bool Locked { get; init; } = true;

        /// <summary>
        /// Gets a value indicating whether the formula of the cell is hidden from the formula bar
        /// on a protected sheet.
        /// </summary>
        public bool Hidden { get; init; }
    }
}
