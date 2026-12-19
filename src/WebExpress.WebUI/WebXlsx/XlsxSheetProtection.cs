namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Protects a worksheet against changes: locked cells (see <see cref="XlsxProtection"/>)
    /// refuse edits, and only the actions allowed here stay available.
    /// <para>
    /// Sheet protection guards against accidental edits, not against a determined reader: the
    /// file is not encrypted, and the password only gates the "Unprotect" command. It is stored
    /// as a salted SHA-512 hash, never in plain text.
    /// </para>
    /// </summary>
    public sealed class XlsxSheetProtection
    {
        /// <summary>
        /// Gets or sets the password needed to remove the protection, or null for none.
        /// </summary>
        public string Password { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether locked cells can be selected.
        /// </summary>
        public bool AllowSelectLockedCells { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether unlocked cells can be selected.
        /// </summary>
        public bool AllowSelectUnlockedCells { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether cells may be formatted.
        /// </summary>
        public bool AllowFormatCells { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether columns may be formatted.
        /// </summary>
        public bool AllowFormatColumns { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether rows may be formatted.
        /// </summary>
        public bool AllowFormatRows { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether columns may be inserted.
        /// </summary>
        public bool AllowInsertColumns { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether rows may be inserted.
        /// </summary>
        public bool AllowInsertRows { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether hyperlinks may be inserted.
        /// </summary>
        public bool AllowInsertHyperlinks { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether columns may be deleted.
        /// </summary>
        public bool AllowDeleteColumns { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether rows may be deleted.
        /// </summary>
        public bool AllowDeleteRows { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether ranges may be sorted.
        /// </summary>
        public bool AllowSort { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether auto filters may be used.
        /// </summary>
        public bool AllowAutoFilter { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether pivot tables may be used.
        /// </summary>
        public bool AllowPivotTables { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether pictures, charts and other objects may be edited.
        /// </summary>
        public bool AllowEditObjects { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether scenarios may be edited.
        /// </summary>
        public bool AllowEditScenarios { get; set; }
    }
}
