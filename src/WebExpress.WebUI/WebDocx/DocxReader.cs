using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebDocx
{
    /// <summary>
    /// Renders the sheets of a Word document: the blocks of the text flow from sheet to sheet,
    /// then each sheet gets its header, footer and notes.
    /// </summary>
    internal sealed partial class DocxReader
    {
        /// <summary>
        /// The archive.
        /// </summary>
        private readonly OfficePackage _package;

        /// <summary>
        /// The renderer of the drawings, which keeps each picture once.
        /// </summary>
        private readonly DrawingRenderer _renderer;

        /// <summary>
        /// The name of the main part.
        /// </summary>
        private readonly string _main;

        /// <summary>
        /// The styles.
        /// </summary>
        private readonly DocxStyles _styles;

        /// <summary>
        /// The lists.
        /// </summary>
        private readonly DocxNumbering _numbering;

        /// <summary>
        /// The settings, or null.
        /// </summary>
        private readonly XElement _settings;

        /// <summary>
        /// The distance of the tab stops no paragraph sets, in pixels.
        /// </summary>
        private readonly double _tabs;

        /// <summary>
        /// The sheets.
        /// </summary>
        private readonly List<DocxPage> _pages = [];

        /// <summary>
        /// The part being read, whose references its drawings use.
        /// </summary>
        private string _part;

        /// <summary>
        /// The section being read.
        /// </summary>
        private DocxSection _section;

        /// <summary>
        /// The sheet being filled.
        /// </summary>
        private DocxPage _page;

        /// <summary>
        /// The number of the sheet whose header or footer is written, and that of all sheets;
        /// null while the text is read.
        /// </summary>
        private (string Page, string Pages)? _numbers;

        /// <summary>
        /// The ids of the notes at the end, in their order.
        /// </summary>
        private readonly List<string> _endnotes = [];

        /// <summary>
        /// The number of the footnotes so far, and the label of the note being written.
        /// </summary>
        private int _footnotes;

        /// <summary>
        /// The label of the note being written, or null.
        /// </summary>
        private string _note;

        /// <summary>
        /// Blocks that follow each other in one element.
        /// </summary>
        /// <param name="host">The element.</param>
        /// <param name="paged">Whether they may go on on the next sheet.</param>
        /// <param name="width">The width in pixels.</param>
        private sealed class Flow(XElement host, bool paged, double width)
        {
            /// <summary>Gets or sets the element the blocks are added to.</summary>
            public XElement Host { get; set; } = host;

            /// <summary>Gets whether the blocks may go on on the next sheet.</summary>
            public bool Paged { get; } = paged;

            /// <summary>Gets or sets the width in pixels.</summary>
            public double Width { get; set; } = width;

            /// <summary>Gets or sets the space the last paragraph asks for below it.</summary>
            public double After { get; set; }

            /// <summary>Gets or sets the style of the last paragraph, or null.</summary>
            public string Style { get; set; }

            /// <summary>Gets or sets whether the last paragraph drops its space beside its like.</summary>
            public bool Contextual { get; set; }

            /// <summary>Gets or sets whether the next block starts a column.</summary>
            public bool NewColumn { get; set; }
        }

        /// <summary>
        /// The formats a table lends to the text of a cell.
        /// </summary>
        /// <param name="Runs">The run properties, the nearest first.</param>
        /// <param name="Paragraphs">The paragraph properties, the nearest first.</param>
        private sealed record Lent(IReadOnlyList<XElement> Runs, IReadOnlyList<XElement> Paragraphs)
        {
            /// <summary>Gets no formats.</summary>
            public static Lent None { get; } = new([], []);
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="package">The archive.</param>
        public DocxReader(OfficePackage package)
        {
            _package = package;
            _renderer = new DrawingRenderer(package);
            _part = _main = package.Related(string.Empty, "officeDocument") ?? "word/document.xml";
            _settings = Part("settings");
            _styles = new DocxStyles(Part("styles"), new OfficeTheme(Part("theme")));
            _numbering = new DocxNumbering(Part("numbering"), _styles);
            _tabs = DocxStyles.Twips(OfficePackage.Value(OfficePackage.Child(_settings, "defaultTabStop"))) is > 1 and var tab ? tab : 48;
        }

        /// <summary>
        /// Renders the document.
        /// </summary>
        /// <returns>The sheets, and what their drawings refer to.</returns>
        /// <exception cref="InvalidDataException">The archive holds no document.</exception>
        public (IReadOnlyList<XElement> Pages, XElement Definitions) Read()
        {
            var root = _package.Xml(_main);
            var body = OfficePackage.Child(root, "body") ?? throw new InvalidDataException("The document has no body.");
            var sections = Sections(body);
            var flow = new Flow(null, true, 0);

            foreach (var (section, index) in sections.Select((x, i) => (x, i)))
            {
                _section = section;

                if (index == 0 || !section.Continuous)
                {
                    NewPage(flow);
                }
                else
                {
                    Columns(flow);
                }

                Blocks(section.Blocks, flow, Lent.None);
            }

            Endnotes(flow);

            var pages = Finish(OfficePackage.IsOn(OfficePackage.Child(_settings, "displayBackgroundShape")) ? _styles.Color(OfficePackage.Child(root, "background"), "color") : null);

            return (pages, _renderer.Definitions());
        }

        /// <summary>
        /// Reads a part the document refers to.
        /// </summary>
        /// <param name="type">The type of the reference, which is also the usual file name.</param>
        /// <returns>The part, or <see langword="null"/>.</returns>
        private XElement Part(string type) => _package.TryXml(_package.Related(_main, type)) ?? _package.TryXml($"word/{type}.xml");

        /// <summary>
        /// Splits the text into sections. A section ends with the paragraph that holds its
        /// properties, the last one with the document.
        /// </summary>
        /// <param name="body">The body.</param>
        /// <returns>The sections.</returns>
        private static List<DocxSection> Sections(XElement body)
        {
            var sections = new List<DocxSection>();
            var blocks = new List<XElement>();

            foreach (var block in Flatten(body))
            {
                blocks.Add(block);

                if (OfficePackage.Child(block, "pPr", "sectPr") is { } properties)
                {
                    sections.Add(new DocxSection(blocks, properties, sections.LastOrDefault()));
                    blocks = [];
                }
            }

            sections.Add(new DocxSection(blocks, OfficePackage.Child(body, "sectPr"), sections.LastOrDefault()));

            return sections;
        }

        /// <summary>
        /// Lists the paragraphs and tables below an element, looking through what only wraps
        /// them. Deleted content is left out.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <returns>The blocks.</returns>
        private static IEnumerable<XElement> Flatten(XElement node)
        {
            return (node?.Elements() ?? []).SelectMany(x => x.Name.LocalName switch
            {
                "p" or "tbl" => [x],
                "sdt" => Flatten(OfficePackage.Child(x, "sdtContent")),
                "ins" or "moveTo" or "customXml" or "smartTag" => Flatten(x),
                "AlternateContent" => Flatten(OfficePackage.Alternative(x)),
                _ => (IEnumerable<XElement>)[]
            });
        }

        /// <summary>
        /// Starts a sheet.
        /// </summary>
        /// <param name="flow">The blocks that go on on it.</param>
        private void NewPage(Flow flow)
        {
            _page = new DocxPage(_section);
            _pages.Add(_page);
            flow.After = 0;
            flow.Style = null;
            Columns(flow);
        }

        /// <summary>
        /// Lets the blocks go on in the columns of the section.
        /// </summary>
        /// <param name="flow">The blocks.</param>
        private void Columns(Flow flow)
        {
            flow.Host = _page.Body;
            flow.Width = _section.ColumnWidth;
            flow.NewColumn = false;

            if (_section.Columns > 1)
            {
                flow.Host = OfficeMarkup.Element("div", $"column-count:{_section.Columns};column-gap:{OfficeMarkup.Pixels(_section.Gap)}", new XAttribute("class", "columns"));
                _page.Body.Add(flow.Host);
            }
        }

        /// <summary>
        /// Renders blocks one after the other.
        /// </summary>
        /// <param name="blocks">The paragraphs and tables.</param>
        /// <param name="flow">Where they go.</param>
        /// <param name="lent">The formats a table lends.</param>
        private void Blocks(IReadOnlyList<XElement> blocks, Flow flow, Lent lent)
        {
            for (var index = 0; index < blocks.Count; index++)
            {
                if (blocks[index].Name.LocalName == "tbl")
                {
                    Table(blocks[index], flow);
                }
                else
                {
                    Paragraph(blocks[index], index > 0 ? blocks[index - 1] : null, index + 1 < blocks.Count ? blocks[index + 1] : null, flow, lent);
                }
            }
        }

        /// <summary>
        /// Renders the blocks of a cell, text box, header or note into an element of its own.
        /// </summary>
        /// <param name="node">The element that holds the blocks, or null.</param>
        /// <param name="host">The element they go to.</param>
        /// <param name="width">Its width in pixels.</param>
        /// <param name="lent">The formats a table lends, or null.</param>
        private void Inner(XElement node, XElement host, double width, Lent lent = null)
        {
            var flow = new Flow(host, false, width);
            Blocks([.. Flatten(node)], flow, lent ?? Lent.None);

            if (flow.After > 0)
            {
                host.Add(OfficeMarkup.Element("div", "height:" + OfficeMarkup.Pixels(flow.After)));
            }
        }

        /// <summary>
        /// Writes a footnote below the text of the sheet.
        /// </summary>
        /// <param name="id">The id of the note.</param>
        private void Footnote(string id)
        {
            _footnotes++;
            Note("footnotes", id, OfficeNumber.Format(_footnotes, OfficePackage.Value(OfficePackage.Child(_settings, "footnotePr", "numFmt"))), _page.Notes, _page.Section.TextWidth);
        }

        /// <summary>
        /// Writes the notes at the end of the document.
        /// </summary>
        /// <param name="flow">The text they follow.</param>
        private void Endnotes(Flow flow)
        {
            if (_endnotes.Count == 0)
            {
                return;
            }

            var notes = new XElement(OfficeMarkup.Html + "div", new XAttribute("class", "notes"));

            for (var index = 0; index < _endnotes.Count; index++)
            {
                Note("endnotes", _endnotes[index], EndnoteNumber(index + 1), notes, flow.Width);
            }

            flow.Host.Add(notes);
        }

        /// <summary>
        /// Writes the number of a note at the end.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <returns>The label.</returns>
        private string EndnoteNumber(int number)
        {
            return OfficeNumber.Format(number, OfficePackage.Value(OfficePackage.Child(_settings, "endnotePr", "numFmt")) ?? "lowerRoman");
        }

        /// <summary>
        /// Writes a note.
        /// </summary>
        /// <param name="type">The part, footnotes or endnotes.</param>
        /// <param name="id">The id of the note.</param>
        /// <param name="label">Its number.</param>
        /// <param name="host">The element it goes to.</param>
        /// <param name="width">The width in pixels.</param>
        private void Note(string type, string id, string label, XElement host, double width)
        {
            var part = _package.Related(_main, type) ?? $"word/{type}.xml";
            var note = OfficePackage.Children(_package.TryXml(part), type[..^1]).FirstOrDefault(x => OfficePackage.Attribute(x, "id") == id);

            // a note within a note would never end
            if (note is null || _note is not null)
            {
                return;
            }

            (var outer, _part, _note) = (_part, part, label);
            Inner(note, host, width);
            (_part, _note) = (outer, null);
        }

        /// <summary>
        /// Gives the sheets their size, headers, footers and notes, now that their number is
        /// known.
        /// </summary>
        /// <param name="background">The colour of the sheets, or null.</param>
        /// <returns>The sheets.</returns>
        private List<XElement> Finish(OfficeColor? background)
        {
            var sheets = new List<XElement>();
            var opened = new HashSet<DocxSection>();
            var evenOdd = OfficePackage.IsOn(OfficePackage.Child(_settings, "evenAndOddHeaders"));
            var number = 0;

            foreach (var page in _pages)
            {
                var section = page.Section;
                var first = opened.Add(section);
                number = first && section.Start is { } start ? start : number + 1;
                _page = page;
                _numbers = (OfficeNumber.Format(number, section.NumberFormat), OfficeNumber.Format(_pages.Count, null));

                var kind = first && section.Title ? "first" : evenOdd && number % 2 == 0 ? "even" : "default";
                var header = OfficeMarkup.Element("div", $"box-sizing:border-box;padding-top:{OfficeMarkup.Pixels(section.Header)};min-height:{OfficeMarkup.Pixels(section.Top)}");
                var footer = OfficeMarkup.Element("div", $"box-sizing:border-box;display:flex;flex-direction:column;justify-content:flex-end;padding-bottom:{OfficeMarkup.Pixels(section.Footer)};min-height:{OfficeMarkup.Pixels(section.Bottom)}");
                Furniture(section, "header" + kind, header);
                Furniture(section, "footer" + kind, footer);

                if (page.Notes.HasElements)
                {
                    page.Body.SetAttributeValue("style", "display:flow-root");
                }

                sheets.Add(OfficeMarkup.Element("section", OfficeMarkup.Style(
                    "width:" + OfficeMarkup.Pixels(section.Width),
                    "min-height:" + OfficeMarkup.Pixels(section.Height),
                    $"padding:0 {OfficeMarkup.Pixels(section.Right)} 0 {OfficeMarkup.Pixels(section.Left)}",
                    background is null ? null : "background:" + background.Value.ToCss()),
                    new XAttribute("class", "page"), header, page.Body, page.Notes.HasElements ? page.Notes : null, footer, page.Overlays, Frame(section)));
            }

            return sheets;
        }

        /// <summary>
        /// Writes a header or footer.
        /// </summary>
        /// <param name="section">The section of the sheet.</param>
        /// <param name="kind">The kind, such as "headerfirst".</param>
        /// <param name="host">The element it goes to.</param>
        private void Furniture(DocxSection section, string kind, XElement host)
        {
            if (_package.Target(_main, section.Furniture.GetValueOrDefault(kind)) is not { } part)
            {
                return;
            }

            _part = part;

            // one block, as the element around it may arrange its children in its own way
            var content = OfficeMarkup.Element("div", null);
            Inner(_package.Xml(part), content, section.TextWidth);
            host.Add(content);
            _part = _main;
        }

        /// <summary>
        /// Draws the frame around a sheet.
        /// </summary>
        /// <param name="section">The section of the sheet.</param>
        /// <returns>The element, or <see langword="null"/> for none.</returns>
        private XElement Frame(DocxSection section)
        {
            if (section.Borders is null)
            {
                return null;
            }

            var page = OfficePackage.Attribute(section.Borders, "offsetFrom") == "page";

            // the space counts from the edge of the sheet or from the text, in points
            string Side(string side, double margin)
            {
                var border = OfficePackage.Child(section.Borders, side);
                var space = (OfficePackage.Number(border, "space") ?? 0) * 96 / 72;

                return $"{side}:{OfficeMarkup.Pixels(Math.Max(0, page ? space : margin - space))};border-{side}:{_styles.Border(border) ?? "none"}";
            }

            return OfficeMarkup.Element("div", OfficeMarkup.Style("position:absolute;pointer-events:none", Side("top", section.Top), Side("right", section.Right), Side("bottom", section.Bottom), Side("left", section.Left)));
        }
    }
}
