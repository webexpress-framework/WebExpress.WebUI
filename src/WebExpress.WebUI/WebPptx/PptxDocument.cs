using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebPptx
{
    /// <summary>
    /// A PowerPoint presentation (.pptx), rendered as a page that shows each slide as a drawing:
    /// backgrounds, layouts, shapes, texts, pictures, tables, diagrams and charts. No office
    /// installation is involved.
    /// </summary>
    /// <remarks>
    /// Animations, transitions, sound, films and speaker notes are not shown, nor are hidden
    /// slides. Fonts are those of the reader's computer, so a line may break elsewhere where one
    /// is missing. Every text is a text node, so nothing of a presentation ever becomes markup,
    /// and what the archive may unpack to is bounded.
    /// </remarks>
    public sealed class PptxDocument
    {
        /// <summary>
        /// The size of a slide in pixels.
        /// </summary>
        private readonly double _width, _height;

        /// <summary>
        /// The slides.
        /// </summary>
        private readonly IReadOnlyList<XElement> _slides;

        /// <summary>
        /// What the slides refer to.
        /// </summary>
        private readonly XElement _definitions;

        /// <summary>
        /// Gets the number of the slides that are shown.
        /// </summary>
        public int SlideCount => _slides.Count;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="reader">The reader of the archive.</param>
        private PptxDocument(PptxReader reader)
        {
            (_width, _height, _slides, _definitions) = reader.Read();
        }

        /// <summary>
        /// Reads a presentation.
        /// </summary>
        /// <param name="content">The .pptx file.</param>
        /// <returns>The presentation.</returns>
        /// <exception cref="InvalidDataException">The file is no readable .pptx presentation or
        /// unpacks to more than the limit.</exception>
        public static PptxDocument Load(byte[] content)
        {
            ArgumentNullException.ThrowIfNull(content);

            try
            {
                using var archive = new ZipArchive(new MemoryStream(content, false), ZipArchiveMode.Read);

                return new PptxDocument(new PptxReader(new OfficePackage(archive)));
            }
            catch (System.Xml.XmlException exception)
            {
                throw new InvalidDataException("The presentation could not be read.", exception);
            }
        }

        /// <summary>
        /// Writes the slides as a page without scripts. Each slide has the window it is shown in to
        /// itself, and scrolling stops at the next one.
        /// </summary>
        /// <param name="title">The title of the page.</param>
        /// <returns>The page, valid as XHTML and as HTML.</returns>
        public string ToHtml(string title)
        {
            var ratio = OfficeMarkup.Number(_width / _height);

            return OfficeMarkup.Page(title,
                "html{color-scheme:light;scroll-snap-type:y mandatory}body{margin:0;background:#e4e4e4}"
                + "section{box-sizing:border-box;height:100vh;padding:12px;display:flex;align-items:center;justify-content:center;scroll-snap-align:start;scroll-snap-stop:always}"
                + $".slide{{display:block;width:min(100%,calc((100vh - 24px)*{ratio}));background:#fff;box-shadow:0 1px 6px rgba(0,0,0,.35)}}"
                + "td{overflow-wrap:break-word}",
                [_definitions, .. _slides.Select((x, i) => new XElement(OfficeMarkup.Html + "section", new XAttribute("aria-label", $"{i + 1} / {_slides.Count}"), x))]);
        }
    }
}
