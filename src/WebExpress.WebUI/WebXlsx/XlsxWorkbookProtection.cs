namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Protects the structure of a workbook: sheets cannot be added, removed, renamed, moved or
    /// unhidden. Like sheet protection it is no encryption; the password is stored as a
    /// salted SHA-512 hash.
    /// </summary>
    public sealed class XlsxWorkbookProtection
    {
        /// <summary>
        /// Gets or sets the password needed to remove the protection, or null for none.
        /// </summary>
        public string Password { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the sheets are locked.
        /// </summary>
        public bool LockStructure { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the window arrangement is locked. Only older
        /// Excel versions honor it.
        /// </summary>
        public bool LockWindows { get; set; }
    }
}
