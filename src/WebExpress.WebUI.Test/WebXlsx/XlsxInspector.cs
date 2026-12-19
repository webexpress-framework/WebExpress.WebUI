using System.IO.Compression;
using System.Xml.Linq;

namespace WebExpress.WebUI.Test.WebXlsx
{
    /// <summary>
    /// Opens a written workbook as the package it is and checks what Excel checks before it
    /// shows a file: every part is well-formed, has a content type and is reachable, every
    /// relationship points at a part, and the elements of the main parts keep the order the
    /// schema prescribes - Excel "repairs" a file whose elements are out of order.
    /// </summary>
    public sealed class XlsxInspector
    {
        /// <summary>
        /// The namespace of SpreadsheetML.
        /// </summary>
        public static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        /// <summary>
        /// The namespace of relationship ids.
        /// </summary>
        public static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        /// <summary>
        /// The namespace of charts.
        /// </summary>
        public static readonly XNamespace C = "http://schemas.openxmlformats.org/drawingml/2006/chart";

        private static readonly XNamespace PackageRels = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly XNamespace Types = "http://schemas.openxmlformats.org/package/2006/content-types";

        private static readonly string[] WorksheetOrder =
        [
            "sheetPr", "dimension", "sheetViews", "sheetFormatPr", "cols", "sheetData", "sheetCalcPr", "sheetProtection",
            "protectedRanges", "scenarios", "autoFilter", "sortState", "dataConsolidate", "customSheetViews", "mergeCells",
            "phoneticPr", "conditionalFormatting", "dataValidations", "hyperlinks", "printOptions", "pageMargins",
            "pageSetup", "headerFooter", "rowBreaks", "colBreaks", "customProperties", "cellWatches", "ignoredErrors",
            "smartTags", "drawing", "legacyDrawing", "legacyDrawingHF", "picture", "oleObjects", "controls",
            "webPublishItems", "tableParts", "extLst"
        ];

        private static readonly string[] StyleOrder =
        [
            "numFmts", "fonts", "fills", "borders", "cellStyleXfs", "cellXfs", "cellStyles", "dxfs", "tableStyles", "colors", "extLst"
        ];

        private static readonly string[] WorkbookOrder =
        [
            "fileVersion", "fileSharing", "workbookPr", "workbookProtection", "bookViews", "sheets", "functionGroups",
            "externalReferences", "definedNames", "calcPr", "oleSize", "customWorkbookViews", "pivotCaches", "extLst"
        ];

        private readonly Dictionary<string, byte[]> _entries = new(StringComparer.Ordinal);

        /// <summary>
        /// Returns the paths of all entries.
        /// </summary>
        public IEnumerable<string> Paths => _entries.Keys;

        /// <summary>
        /// Initializes a new instance of the class and checks the package.
        /// </summary>
        /// <param name="data">The file.</param>
        public XlsxInspector(byte[] data)
        {
            using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);

            foreach (var entry in zip.Entries)
            {
                using var stream = entry.Open();
                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                _entries.Add(entry.FullName, buffer.ToArray());
            }

            CheckPackage();
        }

        /// <summary>
        /// Determines whether a part exists.
        /// </summary>
        /// <param name="path">The path within the package.</param>
        /// <returns>True when it exists.</returns>
        public bool Has(string path) => _entries.ContainsKey(path);

        /// <summary>
        /// Returns the bytes of a part.
        /// </summary>
        /// <param name="path">The path within the package.</param>
        /// <returns>The content.</returns>
        public byte[] Bytes(string path) => _entries[path];

        /// <summary>
        /// Parses an XML part.
        /// </summary>
        /// <param name="path">The path within the package.</param>
        /// <returns>The document.</returns>
        public XDocument Xml(string path)
        {
            Assert.True(_entries.ContainsKey(path), $"the package lacks {path}");

            return XDocument.Load(new MemoryStream(_entries[path]));
        }

        /// <summary>
        /// Returns the worksheet part of a sheet.
        /// </summary>
        /// <param name="number">The one-based number.</param>
        /// <returns>The document.</returns>
        public XDocument Sheet(int number = 1) => Xml($"xl/worksheets/sheet{number}.xml");

        /// <summary>
        /// Returns the shared strings in order.
        /// </summary>
        /// <returns>The texts, rich texts flattened.</returns>
        public IReadOnlyList<string> SharedStrings()
        {
            return Has("xl/sharedStrings.xml")
                ? Xml("xl/sharedStrings.xml").Root.Elements(Main + "si").Select(x => string.Concat(x.Descendants(Main + "t").Select(t => t.Value))).ToList()
                : [];
        }

        /// <summary>
        /// Returns a cell element of a sheet.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="sheet">The one-based number of the sheet.</param>
        /// <returns>The element, or null.</returns>
        public XElement Cell(string reference, int sheet = 1)
        {
            return Sheet(sheet).Descendants(Main + "c").FirstOrDefault(x => (string)x.Attribute("r") == reference);
        }

        /// <summary>
        /// Returns the text a cell shows when it holds a shared string.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="sheet">The one-based number of the sheet.</param>
        /// <returns>The text.</returns>
        public string Text(string reference, int sheet = 1)
        {
            var cell = Cell(reference, sheet);
            Assert.NotNull(cell);
            Assert.Equal("s", (string)cell.Attribute("t"));

            return SharedStrings()[int.Parse(cell.Element(Main + "v").Value)];
        }

        /// <summary>
        /// Returns the targets of the relationships of a part.
        /// </summary>
        /// <param name="part">The path of the part.</param>
        /// <returns>The relationships by id.</returns>
        public IReadOnlyDictionary<string, (string Type, string Target, bool External)> Relationships(string part)
        {
            var path = RelsPath(part);

            return Has(path)
                ? Xml(path).Root.Elements(PackageRels + "Relationship").ToDictionary(
                    x => (string)x.Attribute("Id"),
                    x => ((string)x.Attribute("Type"), (string)x.Attribute("Target"), (string)x.Attribute("TargetMode") == "External"))
                : new Dictionary<string, (string, string, bool)>();
        }

        /// <summary>
        /// Checks the package as a whole.
        /// </summary>
        private void CheckPackage()
        {
            Assert.True(Has("[Content_Types].xml"), "content types missing");
            Assert.True(Has("_rels/.rels"), "package relationships missing");

            var types = XDocument.Load(new MemoryStream(_entries["[Content_Types].xml"])).Root;
            var defaults = types.Elements(Types + "Default").ToDictionary(x => (string)x.Attribute("Extension"), x => (string)x.Attribute("ContentType"), StringComparer.OrdinalIgnoreCase);
            var overrides = types.Elements(Types + "Override").ToDictionary(x => (string)x.Attribute("PartName"), x => (string)x.Attribute("ContentType"));

            foreach (var path in _entries.Keys.Where(x => x != "[Content_Types].xml"))
            {
                var extension = Path.GetExtension(path).TrimStart('.');
                Assert.True(overrides.ContainsKey("/" + path) || defaults.ContainsKey(extension), $"{path} has no content type");

                if (extension is "xml" or "rels" or "vml")
                {
                    // every XML part must parse; a broken one makes Excel refuse the file
                    XDocument.Load(new MemoryStream(_entries[path]));
                }
            }

            foreach (var part in overrides.Keys)
            {
                Assert.True(Has(part.TrimStart('/')), $"the content types name {part}, which is missing");
            }

            foreach (var rels in _entries.Keys.Where(x => x.EndsWith(".rels", StringComparison.Ordinal)))
            {
                var source = SourceOf(rels);

                foreach (var relationship in XDocument.Load(new MemoryStream(_entries[rels])).Root.Elements(PackageRels + "Relationship"))
                {
                    if ((string)relationship.Attribute("TargetMode") == "External")
                    {
                        continue;
                    }

                    var target = Resolve(source, (string)relationship.Attribute("Target"));
                    Assert.True(Has(target), $"{rels} points at {target}, which is missing");
                }
            }

            var workbook = XDocument.Load(new MemoryStream(_entries["xl/workbook.xml"])).Root;
            CheckOrder(workbook, WorkbookOrder);
            CheckOrder(XDocument.Load(new MemoryStream(_entries["xl/styles.xml"])).Root, StyleOrder);

            foreach (var sheet in _entries.Keys.Where(x => x.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal) && x.EndsWith(".xml", StringComparison.Ordinal)))
            {
                var root = XDocument.Load(new MemoryStream(_entries[sheet])).Root;
                CheckOrder(root, WorksheetOrder);

                var rows = root.Element(Main + "sheetData").Elements(Main + "row").Select(x => (int)x.Attribute("r")).ToList();
                Assert.Equal(rows.Order().Distinct(), rows);

                foreach (var row in root.Element(Main + "sheetData").Elements(Main + "row"))
                {
                    var columns = row.Elements(Main + "c").Select(x => ColumnOf((string)x.Attribute("r"))).ToList();
                    Assert.Equal(columns.Order().Distinct(), columns);
                }
            }
        }

        /// <summary>
        /// Checks that the children of an element follow the schema order.
        /// </summary>
        /// <param name="root">The element.</param>
        /// <param name="order">The element names in schema order.</param>
        private static void CheckOrder(XElement root, string[] order)
        {
            var last = -1;

            foreach (var child in root.Elements())
            {
                var position = Array.IndexOf(order, child.Name.LocalName);
                Assert.True(position >= 0, $"<{child.Name.LocalName}> is no child of <{root.Name.LocalName}>");
                Assert.True(position >= last, $"<{child.Name.LocalName}> is out of order in <{root.Name.LocalName}>");
                last = position;
            }
        }

        /// <summary>
        /// Returns the part a relationship part belongs to.
        /// </summary>
        /// <param name="rels">The path of the relationship part.</param>
        /// <returns>The path of the source part, empty for the package.</returns>
        private static string SourceOf(string rels)
        {
            if (rels == "_rels/.rels")
            {
                return "";
            }

            var folder = rels[..rels.IndexOf("_rels/", StringComparison.Ordinal)];

            return folder + Path.GetFileNameWithoutExtension(rels);
        }

        /// <summary>
        /// Returns the relationship part of a part.
        /// </summary>
        /// <param name="part">The path of the part.</param>
        /// <returns>The path of its relationship part.</returns>
        private static string RelsPath(string part)
        {
            var slash = part.LastIndexOf('/');

            return slash < 0 ? $"_rels/{part}.rels" : $"{part[..slash]}/_rels/{part[(slash + 1)..]}.rels";
        }

        /// <summary>
        /// Resolves a relative target against its source part.
        /// </summary>
        /// <param name="source">The source part.</param>
        /// <param name="target">The target.</param>
        /// <returns>The path of the target.</returns>
        private static string Resolve(string source, string target)
        {
            var folder = source.Contains('/') ? source[..source.LastIndexOf('/')] : "";
            var parts = (folder.Length == 0 ? [] : folder.Split('/')).ToList();

            foreach (var segment in target.Split('/'))
            {
                if (segment == "..")
                {
                    parts.RemoveAt(parts.Count - 1);
                }
                else if (segment != ".")
                {
                    parts.Add(segment);
                }
            }

            return string.Join("/", parts);
        }

        /// <summary>
        /// Returns the column of a cell reference.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <returns>The zero-based column.</returns>
        private static int ColumnOf(string reference)
        {
            var letters = new string([.. reference.TakeWhile(char.IsLetter)]);

            return WebExpress.WebUI.WebXlsx.XlsxReference.ColumnIndex(letters);
        }
    }
}
