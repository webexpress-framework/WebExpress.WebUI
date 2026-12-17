using System;
using System.Collections.Generic;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// The metadata of a workbook, shown in Excel under File > Info and indexed by search tools.
    /// </summary>
    public sealed class XlsxDocumentProperties
    {
        /// <summary>
        /// Gets or sets the title.
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Gets or sets the subject.
        /// </summary>
        public string Subject { get; set; }

        /// <summary>
        /// Gets or sets the author.
        /// </summary>
        public string Author { get; set; }

        /// <summary>
        /// Gets or sets the keywords, separated as the reader expects them, usually by commas.
        /// </summary>
        public string Keywords { get; set; }

        /// <summary>
        /// Gets or sets the description.
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Gets or sets the category.
        /// </summary>
        public string Category { get; set; }

        /// <summary>
        /// Gets or sets the status, such as "Draft" or "Final".
        /// </summary>
        public string Status { get; set; }

        /// <summary>
        /// Gets or sets the person who changed the workbook last.
        /// </summary>
        public string LastModifiedBy { get; set; }

        /// <summary>
        /// Gets or sets the language as a BCP 47 tag, for example <c>de-DE</c>.
        /// </summary>
        public string Language { get; set; }

        /// <summary>
        /// Gets or sets the company.
        /// </summary>
        public string Company { get; set; }

        /// <summary>
        /// Gets or sets the manager.
        /// </summary>
        public string Manager { get; set; }

        /// <summary>
        /// Gets or sets the base address relative hyperlinks are resolved against.
        /// </summary>
        public string HyperlinkBase { get; set; }

        /// <summary>
        /// Gets or sets the application named as the creator.
        /// </summary>
        public string Application { get; set; } = "WebExpress";

        /// <summary>
        /// Gets or sets the creation time, or null for the moment the file is written. A fixed
        /// time makes the output reproducible.
        /// </summary>
        public DateTimeOffset? Created { get; set; }

        /// <summary>
        /// Gets or sets the time of the last change, or null for the creation time.
        /// </summary>
        public DateTimeOffset? Modified { get; set; }

        /// <summary>
        /// Returns properties of the workbook's own, shown under File > Info > Properties >
        /// Custom. A value is a text, a number, a <see cref="bool"/> or a date.
        /// </summary>
        public IDictionary<string, object> Custom { get; } = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }
}
