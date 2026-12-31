using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebDocx
{
    /// <summary>
    /// A section of a Word document: its blocks, the size and margins of its sheets in pixels,
    /// its columns, headers and footers.
    /// </summary>
    internal sealed class DocxSection
    {
        /// <summary>
        /// Gets the blocks of the section.
        /// </summary>
        public IReadOnlyList<XElement> Blocks { get; }

        /// <summary>
        /// Gets the width of a sheet.
        /// </summary>
        public double Width { get; }

        /// <summary>
        /// Gets the height of a sheet.
        /// </summary>
        public double Height { get; }

        /// <summary>
        /// Gets the upper margin.
        /// </summary>
        public double Top { get; }

        /// <summary>
        /// Gets the lower margin.
        /// </summary>
        public double Bottom { get; }

        /// <summary>
        /// Gets the left margin.
        /// </summary>
        public double Left { get; }

        /// <summary>
        /// Gets the right margin.
        /// </summary>
        public double Right { get; }

        /// <summary>
        /// Gets the distance of the header from the edge.
        /// </summary>
        public double Header { get; }

        /// <summary>
        /// Gets the distance of the footer from the edge.
        /// </summary>
        public double Footer { get; }

        /// <summary>
        /// Gets the number of columns.
        /// </summary>
        public int Columns { get; }

        /// <summary>
        /// Gets the space between the columns.
        /// </summary>
        public double Gap { get; }

        /// <summary>
        /// Gets whether the section goes on on the sheet of the one before.
        /// </summary>
        public bool Continuous { get; }

        /// <summary>
        /// Gets whether the first sheet has a header and footer of its own.
        /// </summary>
        public bool Title { get; }

        /// <summary>
        /// Gets the number of the first sheet, or null to count on.
        /// </summary>
        public int? Start { get; }

        /// <summary>
        /// Gets the format of the sheet numbers, or null.
        /// </summary>
        public string NumberFormat { get; }

        /// <summary>
        /// Gets the frame around the sheets, or null.
        /// </summary>
        public XElement Borders { get; }

        /// <summary>
        /// Gets the reference ids of the headers and footers by kind, such as "headerfirst". One
        /// a section does not name is that of the section before.
        /// </summary>
        public Dictionary<string, string> Furniture { get; }

        /// <summary>
        /// Gets the width of the text.
        /// </summary>
        public double TextWidth => Math.Max(1, Width - Left - Right);

        /// <summary>
        /// Gets the width of a column.
        /// </summary>
        public double ColumnWidth => Math.Max(1, (TextWidth - (Columns - 1) * Gap) / Columns);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="blocks">The blocks.</param>
        /// <param name="properties">The properties of the section, or null.</param>
        /// <param name="previous">The section before, or null.</param>
        public DocxSection(IReadOnlyList<XElement> blocks, XElement properties, DocxSection previous)
        {
            Blocks = blocks;

            double Read(string element, string name, double fallback) => DocxStyles.Twips(OfficePackage.Attribute(OfficePackage.Child(properties, element), name)) ?? fallback;
            Width = Math.Clamp(Read("pgSz", "w", 794), 100, 4000);
            Height = Math.Clamp(Read("pgSz", "h", 1123), 100, 4000);
            Top = Math.Abs(Read("pgMar", "top", 96));
            Bottom = Math.Abs(Read("pgMar", "bottom", 96));
            Left = Math.Max(0, Read("pgMar", "left", 96) + Read("pgMar", "gutter", 0));
            Right = Math.Max(0, Read("pgMar", "right", 96));
            Header = Math.Max(0, Read("pgMar", "header", 48));
            Footer = Math.Max(0, Read("pgMar", "footer", 48));
            Columns = (int)Math.Clamp(OfficePackage.Number(OfficePackage.Child(properties, "cols"), "num") ?? 1, 1, 20);
            Gap = Read("cols", "space", 48);
            Continuous = OfficePackage.Value(OfficePackage.Child(properties, "type")) == "continuous";
            Title = OfficePackage.IsOn(OfficePackage.Child(properties, "titlePg"));
            Start = (int?)OfficePackage.Number(OfficePackage.Child(properties, "pgNumType"), "start");
            NumberFormat = OfficePackage.Attribute(OfficePackage.Child(properties, "pgNumType"), "fmt");
            Borders = OfficePackage.Child(properties, "pgBorders");
            Furniture = new Dictionary<string, string>(previous?.Furniture ?? []);

            foreach (var reference in (properties?.Elements() ?? []).Where(x => x.Name.LocalName is "headerReference" or "footerReference"))
            {
                Furniture[reference.Name.LocalName[..6] + (OfficePackage.Attribute(reference, "type") ?? "default")] = OfficePackage.Reference(reference, "id");
            }
        }
    }

    /// <summary>
    /// A sheet while it is being filled.
    /// </summary>
    /// <param name="section">The section that opened the sheet.</param>
    internal sealed class DocxPage(DocxSection section)
    {
        /// <summary>
        /// Gets the section that opened the sheet.
        /// </summary>
        public DocxSection Section { get; } = section;

        /// <summary>
        /// Gets the text of the sheet.
        /// </summary>
        public XElement Body { get; } = new(OfficeMarkup.Html + "div", new XAttribute("class", "body"));

        /// <summary>
        /// Gets the drawings placed on the sheet itself.
        /// </summary>
        public List<XElement> Overlays { get; } = [];

        /// <summary>
        /// Gets the footnotes.
        /// </summary>
        public XElement Notes { get; } = new(OfficeMarkup.Html + "div", new XAttribute("class", "notes"));

        /// <summary>
        /// Gets whether nothing was put on the sheet yet.
        /// </summary>
        public bool IsFresh => !Body.Descendants().Any(x => x.Attribute("class")?.Value != "columns") && Overlays.Count == 0;
    }
}
