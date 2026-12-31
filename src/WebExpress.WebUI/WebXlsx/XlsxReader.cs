using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using WebExpress.WebUI.WebSpreadsheet;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Reads an Excel workbook into the model of the spreadsheet control, so that a file a user
    /// uploads can be edited in the browser.
    /// <para>
    /// The package comes from outside and is treated as hostile. Every part is read through a
    /// budget of unpacked bytes, so a small archive cannot unpack into gigabytes; document type
    /// declarations are refused, so no entity can expand or reach out; the number of cells is
    /// capped; and every value passes the same validation as a workbook the client posts.
    /// What the control cannot show - charts, pictures, conditional formats, tables, filters,
    /// protection, print settings - is left out.
    /// </para>
    /// <para>
    /// Elements are matched by their local names, so workbooks in the strict variant of the
    /// format, whose namespaces differ, are read as well.
    /// </para>
    /// </summary>
    internal sealed partial class XlsxReader
    {
        private static readonly byte[] _compoundFile = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];

        private static readonly XmlReaderSettings _settings = new()
        {
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            CloseInput = true
        };

        private readonly Dictionary<string, ZipArchiveEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
        private readonly SpreadsheetWorkbook _workbook = new();
        private readonly List<string> _sharedStrings = [];
        private readonly Dictionary<string, string> _persons = new(StringComparer.OrdinalIgnoreCase);
        private readonly int _maxCells;
        private long _budget;
        private int _cells;
        private bool _date1904;
        private readonly Dictionary<string, string> _sheetNames = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _sheetNamesLoose = new(StringComparer.OrdinalIgnoreCase);
        private bool _sheetsRenamed;
        private readonly string _dateFormat;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="archive">The opened package.</param>
        /// <param name="maxSize">The most bytes all parts may unpack to.</param>
        /// <param name="maxCells">The most cells the workbook may hold.</param>
        /// <param name="dateFormat">The format code of a regional short date, or null for ISO 8601.</param>
        private XlsxReader(ZipArchive archive, long maxSize, int maxCells, string dateFormat)
        {
            _dateFormat = dateFormat ?? XlsxNumberFormat.IsoDate;
            _budget = maxSize;
            _maxCells = maxCells;

            // the entry count is bounded too, as each costs memory before a byte is unpacked
            if (archive.Entries.Count > 10000)
            {
                throw new InvalidDataException("The workbook consists of too many parts.");
            }

            foreach (var entry in archive.Entries)
            {
                _entries.TryAdd(entry.FullName.Replace('\\', '/').TrimStart('/'), entry);
            }
        }

        /// <summary>
        /// Reads a workbook with the limits of <see cref="XlsxWorkbook"/>.
        /// </summary>
        /// <param name="package">The package.</param>
        /// <returns>The spreadsheet.</returns>
        /// <exception cref="InvalidDataException">The file is no readable workbook or exceeds a limit.</exception>
        public static SpreadsheetWorkbook Read(Stream package) => Read(package, XlsxWorkbook.MaxReadSize, XlsxWorkbook.MaxReadCells);

        /// <summary>
        /// Reads a workbook with the given limits, which tests lower to reach them cheaply.
        /// </summary>
        /// <param name="package">The package.</param>
        /// <param name="maxSize">The most bytes the package may take, both packed and unpacked.</param>
        /// <param name="maxCells">The most cells the workbook may hold.</param>
        /// <param name="dateFormat">The format code of a regional short date, or null for ISO 8601.</param>
        /// <returns>The spreadsheet.</returns>
        /// <exception cref="InvalidDataException">The file is no readable workbook or exceeds a limit.</exception>
        internal static SpreadsheetWorkbook Read(Stream package, long maxSize, int maxCells, string dateFormat = null)
        {
            ArgumentNullException.ThrowIfNull(package);

            var seekable = Seekable(package, maxSize);

            try
            {
                CheckSignature(seekable);

                ZipArchive archive;

                try
                {
                    archive = new ZipArchive(seekable, ZipArchiveMode.Read, leaveOpen: true);
                }
                catch (InvalidDataException ex)
                {
                    throw new InvalidDataException("The file is not an Excel workbook (.xlsx).", ex);
                }

                using (archive)
                {
                    try
                    {
                        return new XlsxReader(archive, maxSize, maxCells, dateFormat).ReadWorkbook();
                    }
                    catch (XmlException ex)
                    {
                        throw new InvalidDataException("The workbook contains malformed XML: " + ex.Message, ex);
                    }
                    catch (NotSupportedException ex)
                    {
                        throw new InvalidDataException("The workbook uses a compression that cannot be read.", ex);
                    }
                }
            }
            finally
            {
                if (!ReferenceEquals(seekable, package))
                {
                    seekable.Dispose();
                }
            }
        }

        /// <summary>
        /// Returns a stream the archive can seek in, copying one that cannot seek - an upload,
        /// say - into memory, but never more than the limit.
        /// </summary>
        /// <param name="package">The package.</param>
        /// <param name="maxSize">The most bytes the package may take.</param>
        /// <returns>The package itself or a copy.</returns>
        private static Stream Seekable(Stream package, long maxSize)
        {
            if (package.CanSeek)
            {
                return package.Length - package.Position > maxSize ? throw TooLarge(maxSize) : package;
            }

            var copy = new MemoryStream();
            var chunk = new byte[81920];
            int read;

            while ((read = package.Read(chunk)) > 0)
            {
                if (copy.Length + read > maxSize)
                {
                    copy.Dispose();
                    throw TooLarge(maxSize);
                }

                copy.Write(chunk, 0, read);
            }

            copy.Position = 0;

            return copy;
        }

        /// <summary>
        /// Refuses the compound file container, which holds both encrypted workbooks and the
        /// binary format of Excel 97, with a message that says so.
        /// </summary>
        /// <param name="stream">The seekable package.</param>
        private static void CheckSignature(Stream stream)
        {
            var start = stream.Position;
            Span<byte> head = stackalloc byte[8];
            var read = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
            stream.Position = start;

            if (read == head.Length && head.SequenceEqual(_compoundFile))
            {
                throw new InvalidDataException("The workbook is protected by a password or saved in the old format (.xls); only unencrypted .xlsx files can be read.");
            }
        }

        /// <summary>
        /// Reads the workbook part and everything it refers to.
        /// </summary>
        /// <returns>The spreadsheet.</returns>
        private SpreadsheetWorkbook ReadWorkbook()
        {
            var packageRelationships = ReadRelationships("");
            var workbookPath = packageRelationships.FirstOrDefault(r => IsType(r.Type, "officeDocument"))?.Target ?? "xl/workbook.xml";
            var root = LoadXml(workbookPath)?.Root ?? throw new InvalidDataException("The package holds no workbook.");
            var relationships = ReadRelationships(workbookPath);

            ReadTheme(Target(relationships, "theme"));
            ReadStyles(Target(relationships, "styles"));
            ReadSharedStrings(Target(relationships, "sharedStrings"));
            ReadPersons(Target(relationships, "person"));

            _date1904 = Child(root, "workbookPr") is { } properties && Flag(properties, "date1904");

            // the active tab counts every sheet, including those that are not worksheets
            var tabs = new List<SpreadsheetSheet>();
            var parts = new List<(SpreadsheetSheet Sheet, string Path)>();

            var worksheets = Children(Child(root, "sheets"), "sheet")
                .Select(x => (Element: x, Relationship: relationships.FirstOrDefault(r => r.Id == RelationshipId(x))))
                .Select(x => (x.Element, Relationship: x.Relationship is not null && IsType(x.Relationship.Type, "worksheet") ? x.Relationship : null))
                .ToList();
            var names = SheetNames([.. worksheets.Where(x => x.Relationship is not null).Select(x => Attribute(x.Element, "name"))]);
            var index = 0;

            foreach (var (element, relationship) in worksheets)
            {
                if (relationship is null)
                {
                    tabs.Add(null);
                    continue;
                }

                var sheet = new SpreadsheetSheet(names[index++])
                {
                    Hidden = Attribute(element, "state") is "hidden" or "veryHidden"
                };

                _workbook.Sheets.Add(sheet);
                tabs.Add(sheet);
                parts.Add((sheet, relationship.Target));
            }

            foreach (var (sheet, path) in parts)
            {
                ReadWorksheet(sheet, path);
            }

            ReadNames(root);
            ApplyLists();

            if (_workbook.Sheets.Count == 0)
            {
                _workbook.AddSheet("Sheet1");
            }

            if (_workbook.Sheets.All(s => s.Hidden))
            {
                _workbook.Sheets[0].Hidden = false;
            }

            var activeTab = Integer(Children(Child(root, "bookViews"), "workbookView").FirstOrDefault(), "activeTab") ?? 0;

            if (activeTab >= 0 && activeTab < tabs.Count && tabs[activeTab] is { Hidden: false } active)
            {
                _workbook.ActiveSheet = active.Name;
            }

            ReadProperties(packageRelationships.FirstOrDefault(r => IsType(r.Type, "core-properties"))?.Target);

            return _workbook;
        }

        /// <summary>
        /// Returns the names the sheets get, in their order, and notes which name of the file
        /// became which, so formulas, defined names and lists follow a renamed sheet. A name the
        /// spreadsheet accepts as written is kept; only then are the others trimmed, as the
        /// control trims a name, and a name it still refuses or that is taken becomes the next
        /// free "SheetN", as when the client reads a workbook.
        /// </summary>
        /// <param name="written">The names in the file, of the worksheets only.</param>
        /// <returns>The names.</returns>
        private string[] SheetNames(IReadOnlyList<string> written)
        {
            // the workbook holds no sheet yet, so it judges the form of a name alone
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names = written.Select(x => x is not null && x == x.Trim() && _workbook.IsValidSheetName(x) && taken.Add(x) ? x : null).ToArray();

            for (var i = 0; i < names.Length; i++)
            {
                var candidate = written[i]?.Trim();

                for (var n = i + 1; names[i] is null; n++)
                {
                    if (_workbook.IsValidSheetName(candidate) && taken.Add(candidate))
                    {
                        names[i] = candidate;
                    }

                    candidate = "Sheet" + n.ToString(CultureInfo.InvariantCulture);
                }

                if (written[i] is not null)
                {
                    // the first sheet of a name wins, as Excel itself refuses a second one
                    _sheetNames.TryAdd(written[i], names[i]);
                    _sheetNamesLoose.TryAdd(written[i], names[i]);
                }
            }

            _sheetsRenamed = _sheetNames.Any(x => x.Key != x.Value);

            return names;
        }

        /// <summary>
        /// Refers to the sheets of a formula or a reference by the names they got.
        /// </summary>
        /// <param name="formula">The formula or reference, as written in the file.</param>
        /// <returns>The formula; unchanged when no sheet was renamed.</returns>
        private string RenameSheets(string formula)
        {
            if (!_sheetsRenamed)
            {
                return formula;
            }

            return XlsxFormula.RenameSheets(formula, x => _sheetNames.GetValueOrDefault(x) ?? _sheetNamesLoose.GetValueOrDefault(x));
        }

        /// <summary>
        /// Reads the defined names. Names Excel defines for itself - print areas, filters - and
        /// hidden names are left out; a name scoped to one sheet is kept unless another sheet
        /// uses the same name, because the spreadsheet knows only names of the workbook.
        /// </summary>
        /// <param name="root">The workbook element.</param>
        private void ReadNames(XElement root)
        {
            var names = Children(Child(root, "definedNames"), "definedName")
                .Where(n => !Flag(n, "hidden"))
                .Select(n => (Name: Attribute(n, "name"), Scoped: Attribute(n, "localSheetId") is not null, Reference: RenameSheets(XlsxFormula.Translate(n.Value.Trim().TrimStart('='), 0, 0))))
                .Where(n => n.Name is not null && !n.Name.StartsWith("_xlnm.", StringComparison.OrdinalIgnoreCase) && SpreadsheetWorkbook.IsValidName(n.Name))
                .Where(n => n.Reference.Length is > 0 and <= 1000)
                .ToList();

            foreach (var name in names.OrderBy(n => n.Scoped))
            {
                var taken = _workbook.Names.Keys.Any(k => string.Equals(k, name.Name, StringComparison.OrdinalIgnoreCase));

                if (!taken && (!name.Scoped || names.Count(n => string.Equals(n.Name, name.Name, StringComparison.OrdinalIgnoreCase)) == 1))
                {
                    _workbook.Names[name.Name] = name.Reference;
                }
            }
        }

        /// <summary>
        /// Reads the title and the author of the document into the metadata of the spreadsheet.
        /// </summary>
        /// <param name="path">The core properties part, or null.</param>
        private void ReadProperties(string path)
        {
            var root = LoadXml(path)?.Root;

            if (root is null)
            {
                return;
            }

            foreach (var (element, key) in new[] { ("title", "title"), ("creator", "author") })
            {
                var value = Child(root, element)?.Value.Trim();

                if (!string.IsNullOrEmpty(value))
                {
                    _workbook.Meta[key] = Limit(value, 1000);
                }
            }
        }

        /// <summary>
        /// Reads the people threaded comments name by id.
        /// </summary>
        /// <param name="path">The persons part, or null.</param>
        private void ReadPersons(string path)
        {
            foreach (var person in Children(LoadXml(path)?.Root, "person"))
            {
                if (Attribute(person, "id") is { } id && Attribute(person, "displayName") is { } name)
                {
                    _persons[id] = Limit(name, 200);
                }
            }
        }

        /// <summary>
        /// Reads the shared strings, streaming, as a large workbook may hold millions.
        /// </summary>
        /// <param name="path">The shared strings part, or null.</param>
        private void ReadSharedStrings(string path)
        {
            using var stream = OpenPart(path);

            if (stream is null)
            {
                return;
            }

            using var reader = XmlReader.Create(stream, _settings);

            while (!reader.EOF)
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "si")
                {
                    _sharedStrings.Add(Text((XElement)XNode.ReadFrom(reader)));
                }
                else
                {
                    reader.Read();
                }
            }
        }

        /// <summary>
        /// Counts a new cell against the limit.
        /// </summary>
        private void CountCell()
        {
            if (++_cells > _maxCells)
            {
                throw new InvalidDataException($"The workbook holds more than {_maxCells.ToString(CultureInfo.InvariantCulture)} cells.");
            }
        }

        /// <summary>
        /// Opens a part through the budget of unpacked bytes.
        /// </summary>
        /// <param name="path">The part, or null.</param>
        /// <returns>The stream, or null when the package lacks the part.</returns>
        private Stream OpenPart(string path)
        {
            return path is not null && _entries.TryGetValue(path, out var entry)
                ? new XlsxLimitedStream(entry.Open(), Consume)
                : null;
        }

        /// <summary>
        /// Charges unpacked bytes to the budget.
        /// </summary>
        /// <param name="count">The bytes read.</param>
        private void Consume(int count)
        {
            _budget -= count;

            if (_budget < 0)
            {
                throw new InvalidDataException("The workbook unpacks to more data than may be read.");
            }
        }

        /// <summary>
        /// Loads a part as a document; white space is kept, as a text cell may consist of it.
        /// </summary>
        /// <param name="path">The part, or null.</param>
        /// <returns>The document, or null when the package lacks the part.</returns>
        private XDocument LoadXml(string path)
        {
            using var stream = OpenPart(path);

            if (stream is null)
            {
                return null;
            }

            using var reader = XmlReader.Create(stream, _settings);

            return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }

        /// <summary>
        /// Reads the relationships of a part, resolving internal targets to package paths.
        /// </summary>
        /// <param name="part">The part, or "" for the package.</param>
        /// <returns>The relationships.</returns>
        private List<XlsxRelationship> ReadRelationships(string part)
        {
            var folder = part.Contains('/') ? part[..(part.LastIndexOf('/') + 1)] : "";
            var file = part[folder.Length..];
            var root = LoadXml(folder + "_rels/" + file + ".rels")?.Root;
            var relationships = new List<XlsxRelationship>();

            foreach (var element in Children(root, "Relationship"))
            {
                var target = Attribute(element, "Target");
                var external = string.Equals(Attribute(element, "TargetMode"), "External", StringComparison.OrdinalIgnoreCase);

                if (target is null)
                {
                    continue;
                }

                relationships.Add(new XlsxRelationship(Attribute(element, "Id"), Attribute(element, "Type") ?? "", external ? target : Resolve(folder, target), external));
            }

            return relationships;
        }

        /// <summary>
        /// Returns the internal target of the first relationship of a type.
        /// </summary>
        /// <param name="relationships">The relationships.</param>
        /// <param name="type">The last segment of the type, such as "styles".</param>
        /// <returns>The package path, or null.</returns>
        private static string Target(IEnumerable<XlsxRelationship> relationships, string type)
        {
            return relationships.FirstOrDefault(r => !r.External && IsType(r.Type, type))?.Target;
        }

        /// <summary>
        /// Compares a relationship type by its last segment, which the transitional and the
        /// strict variant share.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <param name="name">The last segment.</param>
        /// <returns>True when the type ends with the segment.</returns>
        private static bool IsType(string type, string name) => type.EndsWith("/" + name, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Resolves a target against the folder of its source. Paths only select entries of
        /// the package, so ".." cannot reach outside of it.
        /// </summary>
        /// <param name="folder">The folder of the source, ending with "/".</param>
        /// <param name="target">The target.</param>
        /// <returns>The package path.</returns>
        private static string Resolve(string folder, string target)
        {
            var path = target.StartsWith('/') ? target : folder + target;
            var parts = new List<string>();

            foreach (var part in Uri.UnescapeDataString(path).Replace('\\', '/').Split('/'))
            {
                if (part == "..")
                {
                    if (parts.Count > 0)
                    {
                        parts.RemoveAt(parts.Count - 1);
                    }
                }
                else if (part is not ("" or "."))
                {
                    parts.Add(part);
                }
            }

            return string.Join('/', parts);
        }

        /// <summary>
        /// Returns the relationship id an element refers to.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns>The id, or null.</returns>
        private static string RelationshipId(XElement element)
        {
            return element.Attributes()
                .FirstOrDefault(a => a.Name.LocalName == "id" && a.Name.NamespaceName.EndsWith("relationships", StringComparison.Ordinal))?.Value;
        }

        /// <summary>
        /// Returns the first child with a local name.
        /// </summary>
        /// <param name="element">The parent, or null.</param>
        /// <param name="name">The local name.</param>
        /// <returns>The child, or null.</returns>
        private static XElement Child(XElement element, string name) => Children(element, name).FirstOrDefault();

        /// <summary>
        /// Returns the children with a local name.
        /// </summary>
        /// <param name="element">The parent, or null.</param>
        /// <param name="name">The local name.</param>
        /// <returns>The children.</returns>
        private static IEnumerable<XElement> Children(XElement element, string name)
        {
            return element?.Elements().Where(e => e.Name.LocalName == name) ?? [];
        }

        /// <summary>
        /// Returns an attribute without a namespace.
        /// </summary>
        /// <param name="element">The element, or null.</param>
        /// <param name="name">The name.</param>
        /// <returns>The value, or null.</returns>
        private static string Attribute(XElement element, string name) => element?.Attribute(name)?.Value;

        /// <summary>
        /// Reads a flag, which the format writes as 1 or true.
        /// </summary>
        /// <param name="element">The element, or null.</param>
        /// <param name="name">The attribute.</param>
        /// <returns>True when set.</returns>
        private static bool Flag(XElement element, string name) => Attribute(element, name) is "1" or "true";

        /// <summary>
        /// Reads a flag element such as &lt;b/&gt;, which is set unless its value says otherwise.
        /// </summary>
        /// <param name="element">The parent.</param>
        /// <param name="name">The element.</param>
        /// <returns>True when set.</returns>
        private static bool FlagElement(XElement element, string name)
        {
            return Child(element, name) is { } flag && Attribute(flag, "val") is not ("0" or "false");
        }

        /// <summary>
        /// Reads an integer attribute.
        /// </summary>
        /// <param name="element">The element, or null.</param>
        /// <param name="name">The attribute.</param>
        /// <returns>The value, or null.</returns>
        private static int? Integer(XElement element, string name)
        {
            return int.TryParse(Attribute(element, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
        }

        /// <summary>
        /// Reads a number attribute.
        /// </summary>
        /// <param name="element">The element, or null.</param>
        /// <param name="name">The attribute.</param>
        /// <returns>The value, or null when missing or not finite.</returns>
        private static double? Number(XElement element, string name) => Number(Attribute(element, name));

        /// <summary>
        /// Reads a number.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The value, or null when missing or not finite.</returns>
        private static double? Number(string text)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? value : null;
        }

        /// <summary>
        /// Reads the text of a string item: its own text or that of its runs, without the
        /// phonetic guides East Asian texts carry.
        /// </summary>
        /// <param name="element">The string item, or null.</param>
        /// <returns>The text.</returns>
        private static string Text(XElement element)
        {
            if (element is null)
            {
                return "";
            }

            var text = string.Concat(element.Elements().SelectMany(e => e.Name.LocalName switch
            {
                "t" => [e.Value],
                "r" => Children(e, "t").Select(t => t.Value),
                _ => []
            }));

            return Limit(XlsxXml.Decode(text), 32767);
        }

        /// <summary>
        /// Cuts a text at a length the spreadsheet accepts.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="length">The most characters.</param>
        /// <returns>The text, shortened if needed.</returns>
        private static string Limit(string text, int length) => text.Length > length ? text[..length] : text;

        /// <summary>
        /// Creates the error for a package beyond the size limit.
        /// </summary>
        /// <param name="maxSize">The limit.</param>
        /// <returns>The exception.</returns>
        private static InvalidDataException TooLarge(long maxSize)
        {
            return new InvalidDataException($"The workbook is larger than {(maxSize / (1024 * 1024)).ToString(CultureInfo.InvariantCulture)} MB.");
        }

        /// <summary>
        /// Builds the metadata a list cell keeps its options in.
        /// </summary>
        /// <param name="options">The options.</param>
        /// <returns>The metadata of a list cell.</returns>
        private static JsonObject ListMeta(IEnumerable<string> options)
        {
            return new JsonObject { ["options"] = new JsonArray([.. options.Select(o => (JsonNode)o)]) };
        }
    }
}
