using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebDocx
{
    /// <summary>
    /// A Word document (.docx), rendered as a page that shows its sheets one below the other:
    /// margins, headers and footers, styles, lists, tables, pictures, drawings, formulas and
    /// notes. No office installation is involved.
    /// </summary>
    /// <remarks>
    /// A sheet ends where Word recorded it when it last laid the document out, and at the breaks
    /// the document sets; a file without these records gets longer sheets. Fonts are those of
    /// the reader's computer. Comments and deleted text are left out. Every text is a text node,
    /// so nothing of a document ever becomes markup, and what the archive may unpack to is
    /// bounded.
    /// </remarks>
    public sealed class DocxDocument
    {
        /// <summary>
        /// The sheets.
        /// </summary>
        private readonly IReadOnlyList<XElement> _pages;

        /// <summary>
        /// What the drawings refer to.
        /// </summary>
        private readonly XElement _definitions;

        /// <summary>
        /// Gets the number of sheets.
        /// </summary>
        public int PageCount => _pages.Count;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="reader">The reader of the archive.</param>
        private DocxDocument(DocxReader reader)
        {
            (_pages, _definitions) = reader.Read();
        }

        /// <summary>
        /// Reads a document.
        /// </summary>
        /// <param name="content">The .docx file.</param>
        /// <returns>The document.</returns>
        /// <exception cref="InvalidDataException">The file is no readable .docx document or
        /// unpacks to more than the limit.</exception>
        public static DocxDocument Load(byte[] content)
        {
            ArgumentNullException.ThrowIfNull(content);

            try
            {
                using var archive = new ZipArchive(new MemoryStream(content, false), ZipArchiveMode.Read);

                return new DocxDocument(new DocxReader(new OfficePackage(archive)));
            }
            catch (System.Xml.XmlException exception)
            {
                throw new InvalidDataException("The document could not be read.", exception);
            }
        }

        /// <summary>
        /// Writes the sheets as a page without scripts.
        /// </summary>
        /// <param name="title">The title of the page.</param>
        /// <returns>The page, valid as XHTML and as HTML.</returns>
        public string ToHtml(string title)
        {
            return OfficeMarkup.Page(title,
                "html{color-scheme:light}body{margin:0;padding:12px;background:#e4e4e4;color:#000}"
                + ".page{position:relative;isolation:isolate;display:flex;flex-direction:column;box-sizing:border-box;margin:0 auto 16px;overflow:hidden;background:#fff;box-shadow:0 1px 6px rgba(0,0,0,.35)}"
                + ".body{flex:1 0 auto}.p{white-space:pre-wrap;overflow-wrap:break-word;min-width:0}.p svg{overflow:visible}"
                + "table{border-collapse:collapse}td{overflow-wrap:break-word}"
                + ".notes{border-top:1px solid #000;margin-top:12px;padding-top:4px;clear:both}",
                [_definitions, .. _pages]);
        }
    }
}
