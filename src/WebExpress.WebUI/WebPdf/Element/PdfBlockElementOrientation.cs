using System.Collections.Generic;

namespace WebExpress.WebUI.WebPdf.Element
{
    /// <summary>
    /// Represents blocks that are set on pages of their own orientation, such as a wide table on
    /// landscape pages within a portrait document. The blocks begin on a new page unless the
    /// current one is empty or lies the same way, and what follows them returns to the
    /// orientation of the document.
    /// </summary>
    /// <remarks>
    /// A page has one orientation. Where the blocks share a page with something beside them - in
    /// a table cell, a column, a list or a box - they are set like any other block.
    /// </remarks>
    public class PdfBlockElementOrientation : PdfBlockElementContainer
    {
        /// <summary>
        /// Returns whether the longer edge of the pages is horizontal.
        /// </summary>
        public bool Landscape { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="landscape">Whether the longer edge of the pages is horizontal.</param>
        /// <param name="content">The blocks.</param>
        public PdfBlockElementOrientation(bool landscape, IEnumerable<PdfBlockElement> content = null)
            : base(content)
        {
            Landscape = landscape;
        }

        /// <summary>
        /// Adds blocks.
        /// </summary>
        /// <param name="content">The blocks.</param>
        /// <returns>The current instance for method chaining.</returns>
        public PdfBlockElementOrientation Add(params PdfBlockElement[] content)
        {
            AddContent(content);

            return this;
        }
    }
}
