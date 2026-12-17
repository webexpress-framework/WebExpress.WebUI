using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Writes a workbook as an Office Open XML package: a zip archive of XML parts tied
    /// together by relationship parts and a content type part.
    /// <para>
    /// The parts are written in one pass. Shared strings and styles are collected while the
    /// sheets are written and stored afterwards, which the package allows because a part is
    /// found through its relationships, not through its position in the archive.
    /// </para>
    /// </summary>
    internal sealed partial class XlsxWriter
    {
        private readonly XlsxWorkbook _workbook;
        private readonly ZipArchive _zip;
        private readonly DateTime _timestamp;
        private readonly XlsxStyleTable _styles;
        private readonly Dictionary<string, int> _stringIndex = new(StringComparer.Ordinal);
        private readonly List<object> _strings = [];
        private readonly Dictionary<string, string> _overrides = new(StringComparer.Ordinal);
        private readonly HashSet<string> _defaults = new(StringComparer.Ordinal);
        private int _stringCount;
        private int _commentParts;
        private int _drawingParts;
        private int _imageParts;
        private int _chartParts;
        private int _tableParts;
        private bool _hasFormulas;

        /// <summary>
        /// Collects the relationships of one part and writes them as its relationship part.
        /// </summary>
        private sealed class Relationships
        {
            private readonly List<(string Id, string Type, string Target, bool External)> _items = [];

            /// <summary>
            /// Returns a value indicating whether the part has relationships.
            /// </summary>
            public bool IsEmpty => _items.Count == 0;

            /// <summary>
            /// Adds a relationship.
            /// </summary>
            /// <param name="type">The relationship type, without the common prefix unless absolute.</param>
            /// <param name="target">The target, relative to the part.</param>
            /// <param name="external">Whether the target lies outside the package.</param>
            /// <returns>The relationship id.</returns>
            public string Add(string type, string target, bool external = false)
            {
                var id = "rId" + (_items.Count + 1).ToString(CultureInfo.InvariantCulture);
                _items.Add((id, type.Contains("://") ? type : XlsxXml.RelationshipType + type, target, external));

                return id;
            }

            /// <summary>
            /// Writes the relationship part.
            /// </summary>
            /// <param name="writer">The writer.</param>
            public void Write(XmlWriter writer)
            {
                writer.WriteStartElement("Relationships", XlsxXml.PackageRelationships);

                foreach (var (id, type, target, external) in _items)
                {
                    writer.WriteStartElement("Relationship", XlsxXml.PackageRelationships);
                    writer.WriteAttributeString("Id", id);
                    writer.WriteAttributeString("Type", type);
                    writer.WriteAttributeString("Target", target);

                    if (external)
                    {
                        writer.WriteAttributeString("TargetMode", "External");
                    }

                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="workbook">The workbook.</param>
        /// <param name="zip">The archive to write to.</param>
        private XlsxWriter(XlsxWorkbook workbook, ZipArchive zip)
        {
            _workbook = workbook;
            _zip = zip;
            _styles = new XlsxStyleTable(workbook);
            _timestamp = (workbook.Properties.Created ?? DateTimeOffset.UtcNow).UtcDateTime;
        }

        /// <summary>
        /// Writes a workbook as an .xlsx file.
        /// </summary>
        /// <param name="workbook">The workbook.</param>
        /// <param name="stream">The stream to write to; it stays open.</param>
        public static void Write(XlsxWorkbook workbook, Stream stream)
        {
            Validate(workbook);

            using var zip = new ZipArchive(stream, ZipArchiveMode.Create, true);

            new XlsxWriter(workbook, zip).WritePackage();
        }

        /// <summary>
        /// Checks the conditions Excel refuses a file for, before anything is written.
        /// </summary>
        /// <param name="workbook">The workbook.</param>
        private static void Validate(XlsxWorkbook workbook)
        {
            if (workbook.Worksheets.Count == 0)
            {
                throw new InvalidOperationException("A workbook needs at least one worksheet.");
            }

            if (workbook.Worksheets.All(x => x.Visibility != XlsxSheetVisibility.Visible))
            {
                throw new InvalidOperationException("A workbook needs at least one visible worksheet.");
            }

            foreach (var sheet in workbook.Worksheets)
            {
                foreach (var table in sheet.Tables)
                {
                    // a totals row switched on after adding the table may run into its neighbour
                    if (sheet.Tables.Any(x => x != table && x.Area.Intersects(table.Area)))
                    {
                        throw new InvalidOperationException($"The table {table.Name} overlaps another table.");
                    }

                    if (sheet.MergedAreas.Any(x => x.Intersects(table.Area)))
                    {
                        throw new InvalidOperationException($"The table {table.Name} overlaps merged cells.");
                    }

                    if (sheet.AutoFilter is not null && sheet.AutoFilter.Area.Intersects(table.Area))
                    {
                        throw new InvalidOperationException($"The table {table.Name} overlaps the auto filter of its sheet.");
                    }

                    var (first, last) = table.DataRows();

                    if (last < first)
                    {
                        throw new InvalidOperationException($"The table {table.Name} needs at least one data row.");
                    }
                }
            }
        }

        /// <summary>
        /// Writes all parts of the package.
        /// </summary>
        private void WritePackage()
        {
            var workbookRels = new Relationships();
            var sheetIds = new List<string>();

            for (var i = 0; i < _workbook.Worksheets.Count; i++)
            {
                var number = i + 1;
                var path = $"xl/worksheets/sheet{number}.xml";

                WriteWorksheet(_workbook.Worksheets[i], i, path);
                sheetIds.Add(workbookRels.Add("worksheet", $"worksheets/sheet{number}.xml"));
                _overrides["/" + path] = "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml";
            }

            workbookRels.Add("theme", "theme/theme1.xml");
            WritePart("xl/theme/theme1.xml", "application/vnd.openxmlformats-officedocument.theme+xml", WriteTheme);

            workbookRels.Add("styles", "styles.xml");
            WritePart("xl/styles.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml", _styles.Write);

            if (_strings.Count > 0)
            {
                workbookRels.Add("sharedStrings", "sharedStrings.xml");
                WritePart("xl/sharedStrings.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.sharedStrings+xml", WriteSharedStrings);
            }

            WritePart("xl/workbook.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml", w => WriteWorkbook(w, sheetIds));
            WriteRelationships("xl/workbook.xml", workbookRels);

            var packageRels = new Relationships();
            packageRels.Add("officeDocument", "xl/workbook.xml");
            packageRels.Add("http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties", "docProps/core.xml");
            packageRels.Add("extended-properties", "docProps/app.xml");
            WritePart("docProps/core.xml", "application/vnd.openxmlformats-package.core-properties+xml", WriteCoreProperties);
            WritePart("docProps/app.xml", "application/vnd.openxmlformats-officedocument.extended-properties+xml", WriteAppProperties);

            if (_workbook.Properties.Custom.Count > 0)
            {
                packageRels.Add("custom-properties", "docProps/custom.xml");
                WritePart("docProps/custom.xml", "application/vnd.openxmlformats-officedocument.custom-properties+xml", WriteCustomProperties);
            }

            WriteXml("_rels/.rels", packageRels.Write);
            WriteXml("[Content_Types].xml", WriteContentTypes);
        }

        /// <summary>
        /// Writes an XML part and records its content type.
        /// </summary>
        /// <param name="path">The path within the package.</param>
        /// <param name="contentType">The content type.</param>
        /// <param name="write">Writes the root element.</param>
        private void WritePart(string path, string contentType, Action<XmlWriter> write)
        {
            _overrides["/" + path] = contentType;
            WriteXml(path, write);
        }

        /// <summary>
        /// Writes an XML entry of the archive.
        /// </summary>
        /// <param name="path">The path within the package.</param>
        /// <param name="write">Writes the root element.</param>
        private void WriteXml(string path, Action<XmlWriter> write)
        {
            var entry = _zip.CreateEntry(path, _workbook.CompressionLevel);
            entry.LastWriteTime = _timestamp;

            using var stream = entry.Open();
            using var writer = XmlWriter.Create(stream, XlsxXml.Settings);

            writer.WriteStartDocument(true);
            write(writer);
            writer.WriteEndDocument();
        }

        /// <summary>
        /// Writes a binary entry of the archive.
        /// </summary>
        /// <param name="path">The path within the package.</param>
        /// <param name="data">The content.</param>
        private void WriteBinary(string path, ReadOnlySpan<byte> data)
        {
            // pictures are compressed already; deflating them again costs time and saves nothing
            var entry = _zip.CreateEntry(path, CompressionLevel.NoCompression);
            entry.LastWriteTime = _timestamp;

            using var stream = entry.Open();
            stream.Write(data);
        }

        /// <summary>
        /// Writes the relationship part of a part, if it has relationships.
        /// </summary>
        /// <param name="partPath">The path of the part.</param>
        /// <param name="relationships">The relationships.</param>
        private void WriteRelationships(string partPath, Relationships relationships)
        {
            if (relationships.IsEmpty)
            {
                return;
            }

            var folder = Path.GetDirectoryName(partPath)?.Replace('\\', '/');
            var name = Path.GetFileName(partPath);
            var path = string.IsNullOrEmpty(folder) ? $"_rels/{name}.rels" : $"{folder}/_rels/{name}.rels";

            WriteXml(path, relationships.Write);
        }

        /// <summary>
        /// Returns the index of a text in the shared string table.
        /// </summary>
        /// <param name="value">The text or rich text.</param>
        /// <returns>The index.</returns>
        private int SharedString(object value)
        {
            _stringCount++;

            if (value is string text)
            {
                if (!_stringIndex.TryGetValue(text, out var index))
                {
                    index = _strings.Count;
                    _strings.Add(text);
                    _stringIndex.Add(text, index);
                }

                return index;
            }

            _strings.Add(value);

            return _strings.Count - 1;
        }

        /// <summary>
        /// Writes the shared string table.
        /// </summary>
        /// <param name="writer">The writer.</param>
        private void WriteSharedStrings(XmlWriter writer)
        {
            writer.WriteStartElement("sst", XlsxXml.Main);
            writer.WriteAttributeString("count", XlsxXml.Number(_stringCount));
            writer.WriteAttributeString("uniqueCount", XlsxXml.Number(_strings.Count));

            foreach (var item in _strings)
            {
                writer.WriteStartElement("si", XlsxXml.Main);

                if (item is XlsxRichText rich)
                {
                    XlsxStyleTable.WriteRichText(writer, rich);
                }
                else
                {
                    XlsxXml.WriteText(writer, null, "t", XlsxXml.Main, XlsxXml.Encode((string)item));
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the workbook part.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheetIds">The relationship ids of the sheets.</param>
        private void WriteWorkbook(XmlWriter writer, IReadOnlyList<string> sheetIds)
        {
            var ns = XlsxXml.Main;
            var sheets = _workbook.Worksheets;
            var active = ActiveSheetIndex();

            writer.WriteStartElement("workbook", ns);
            writer.WriteAttributeString("xmlns", "r", null, XlsxXml.Relationships);

            writer.WriteStartElement("workbookPr", ns);

            if (_workbook.Date1904)
            {
                writer.WriteAttributeString("date1904", "1");
            }

            writer.WriteAttributeString("defaultThemeVersion", "164011");
            writer.WriteEndElement();

            if (_workbook.Protection is { } protection)
            {
                writer.WriteStartElement("workbookProtection", ns);

                if (!string.IsNullOrEmpty(protection.Password))
                {
                    var (hash, salt) = XlsxPassword.Hash(protection.Password);
                    writer.WriteAttributeString("workbookAlgorithmName", XlsxPassword.Algorithm);
                    writer.WriteAttributeString("workbookHashValue", hash);
                    writer.WriteAttributeString("workbookSaltValue", salt);
                    writer.WriteAttributeString("workbookSpinCount", XlsxXml.Number(XlsxPassword.SpinCount));
                }

                writer.WriteAttributeString("lockStructure", XlsxXml.Bool(protection.LockStructure));

                if (protection.LockWindows)
                {
                    writer.WriteAttributeString("lockWindows", "1");
                }

                writer.WriteEndElement();
            }

            writer.WriteStartElement("bookViews", ns);
            writer.WriteStartElement("workbookView", ns);

            if (active > 0)
            {
                writer.WriteAttributeString("activeTab", XlsxXml.Number(active));
            }

            writer.WriteEndElement();
            writer.WriteEndElement();

            writer.WriteStartElement("sheets", ns);

            for (var i = 0; i < sheets.Count; i++)
            {
                writer.WriteStartElement("sheet", ns);
                writer.WriteAttributeString("name", sheets[i].Name);
                writer.WriteAttributeString("sheetId", XlsxXml.Number(i + 1));

                if (sheets[i].Visibility != XlsxSheetVisibility.Visible)
                {
                    writer.WriteAttributeString("state", XlsxXml.Camel(sheets[i].Visibility));
                }

                writer.WriteAttributeString("id", XlsxXml.Relationships, sheetIds[i]);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();

            var names = DefinedNames().ToList();

            if (names.Count > 0)
            {
                writer.WriteStartElement("definedNames", ns);

                foreach (var (name, reference, scope, hidden, comment) in names)
                {
                    writer.WriteStartElement("definedName", ns);
                    writer.WriteAttributeString("name", name);

                    if (comment is not null)
                    {
                        writer.WriteAttributeString("comment", XlsxXml.Clean(comment));
                    }

                    if (scope >= 0)
                    {
                        writer.WriteAttributeString("localSheetId", XlsxXml.Number(scope));
                    }

                    if (hidden)
                    {
                        writer.WriteAttributeString("hidden", "1");
                    }

                    writer.WriteString(XlsxXml.Clean(reference));
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }

            writer.WriteStartElement("calcPr", ns);
            writer.WriteAttributeString("calcId", "191029");

            if (_workbook.CalculationMode != XlsxCalculationMode.Automatic)
            {
                writer.WriteAttributeString("calcMode", _workbook.CalculationMode == XlsxCalculationMode.Manual ? "manual" : "autoNoTable");
            }

            if (_workbook.FullCalculationOnLoad ?? _hasFormulas)
            {
                writer.WriteAttributeString("fullCalcOnLoad", "1");
            }

            writer.WriteEndElement();

            writer.WriteEndElement();
        }

        /// <summary>
        /// Returns the position of the sheet shown first, which must be a visible one.
        /// </summary>
        /// <returns>The zero-based index.</returns>
        private int ActiveSheetIndex()
        {
            var sheets = _workbook.Worksheets;
            var active = _workbook.ActiveSheet;

            if (active is null || active.Visibility != XlsxSheetVisibility.Visible)
            {
                active = sheets.First(x => x.Visibility == XlsxSheetVisibility.Visible);
            }

            return sheets.ToList().IndexOf(active);
        }

        /// <summary>
        /// Returns the defined names of the workbook together with the names Excel derives from
        /// sheet settings: print areas, print titles and filter ranges.
        /// </summary>
        /// <returns>The names with their scope (-1 for the workbook).</returns>
        private IEnumerable<(string Name, string Reference, int Scope, bool Hidden, string Comment)> DefinedNames()
        {
            var sheets = _workbook.Worksheets;

            for (var i = 0; i < sheets.Count; i++)
            {
                var sheet = sheets[i];
                var setup = sheet.PageSetup;

                if (sheet.AutoFilter is { } filter)
                {
                    yield return ("_xlnm._FilterDatabase", XlsxReference.Qualify(sheet.Name, filter.Area.AbsoluteReference), i, true, null);
                }

                if (setup.PrintArea is not null)
                {
                    var area = XlsxReference.ParseArea(setup.PrintArea, nameof(setup.PrintArea));
                    yield return ("_xlnm.Print_Area", XlsxReference.Qualify(sheet.Name, area.AbsoluteReference), i, false, null);
                }

                if (setup.TitleRows is not null || setup.TitleColumns is not null)
                {
                    var parts = new List<string>();

                    if (setup.TitleColumns is { } columns)
                    {
                        parts.Add(XlsxReference.Qualify(sheet.Name, $"${XlsxReference.ColumnName(columns.First)}:${XlsxReference.ColumnName(columns.Last)}"));
                    }

                    if (setup.TitleRows is { } rows)
                    {
                        parts.Add(XlsxReference.Qualify(sheet.Name, string.Create(CultureInfo.InvariantCulture, $"${rows.First + 1}:${rows.Last + 1}")));
                    }

                    yield return ("_xlnm.Print_Titles", string.Join(",", parts), i, false, null);
                }
            }

            foreach (var name in _workbook.DefinedNames)
            {
                var scope = name.Scope is null ? -1 : sheets.ToList().IndexOf(name.Scope);

                yield return (name.Name, name.Reference, scope, name.Hidden, name.Comment);
            }
        }

        /// <summary>
        /// Writes the core properties.
        /// </summary>
        /// <param name="writer">The writer.</param>
        private void WriteCoreProperties(XmlWriter writer)
        {
            const string cp = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties";
            const string dc = "http://purl.org/dc/elements/1.1/";
            const string dcterms = "http://purl.org/dc/terms/";
            const string xsi = "http://www.w3.org/2001/XMLSchema-instance";

            var properties = _workbook.Properties;

            writer.WriteStartElement("cp", "coreProperties", cp);
            writer.WriteAttributeString("xmlns", "dc", null, dc);
            writer.WriteAttributeString("xmlns", "dcterms", null, dcterms);
            writer.WriteAttributeString("xmlns", "dcmitype", null, "http://purl.org/dc/dcmitype/");
            writer.WriteAttributeString("xmlns", "xsi", null, xsi);

            void Element(string prefix, string name, string ns, string value)
            {
                if (!string.IsNullOrEmpty(value))
                {
                    writer.WriteElementString(prefix, name, ns, XlsxXml.Clean(value));
                }
            }

            void Date(string name, DateTime value)
            {
                writer.WriteStartElement("dcterms", name, dcterms);
                writer.WriteAttributeString("xsi", "type", xsi, "dcterms:W3CDTF");
                writer.WriteString(value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
                writer.WriteEndElement();
            }

            Element("dc", "title", dc, properties.Title);
            Element("dc", "subject", dc, properties.Subject);
            Element("dc", "creator", dc, properties.Author);
            Element("cp", "keywords", cp, properties.Keywords);
            Element("dc", "description", dc, properties.Description);
            Element("cp", "lastModifiedBy", cp, properties.LastModifiedBy ?? properties.Author);
            Element("cp", "category", cp, properties.Category);
            Element("cp", "contentStatus", cp, properties.Status);
            Element("dc", "language", dc, properties.Language);
            Date("created", _timestamp);
            Date("modified", (properties.Modified?.UtcDateTime ?? _timestamp));

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the extended properties.
        /// </summary>
        /// <param name="writer">The writer.</param>
        private void WriteAppProperties(XmlWriter writer)
        {
            const string ns = "http://schemas.openxmlformats.org/officeDocument/2006/extended-properties";

            var properties = _workbook.Properties;

            writer.WriteStartElement("Properties", ns);
            writer.WriteAttributeString("xmlns", "vt", null, "http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes");
            writer.WriteElementString("Application", ns, XlsxXml.Clean(properties.Application ?? "WebExpress"));
            writer.WriteElementString("DocSecurity", ns, "0");
            writer.WriteElementString("ScaleCrop", ns, "false");

            if (!string.IsNullOrEmpty(properties.Manager))
            {
                writer.WriteElementString("Manager", ns, XlsxXml.Clean(properties.Manager));
            }

            if (!string.IsNullOrEmpty(properties.Company))
            {
                writer.WriteElementString("Company", ns, XlsxXml.Clean(properties.Company));
            }

            if (!string.IsNullOrEmpty(properties.HyperlinkBase))
            {
                writer.WriteElementString("HyperlinkBase", ns, XlsxXml.Clean(properties.HyperlinkBase));
            }

            writer.WriteElementString("LinksUpToDate", ns, "false");
            writer.WriteElementString("SharedDoc", ns, "false");
            writer.WriteElementString("HyperlinksChanged", ns, "false");
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the custom properties.
        /// </summary>
        /// <param name="writer">The writer.</param>
        private void WriteCustomProperties(XmlWriter writer)
        {
            const string ns = "http://schemas.openxmlformats.org/officeDocument/2006/custom-properties";
            const string vt = "http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes";

            writer.WriteStartElement("Properties", ns);
            writer.WriteAttributeString("xmlns", "vt", null, vt);

            // ids 0 and 1 are reserved by the property set format
            var id = 2;

            foreach (var (name, value) in _workbook.Properties.Custom)
            {
                if (string.IsNullOrWhiteSpace(name) || value is null)
                {
                    continue;
                }

                var (type, text) = value switch
                {
                    bool flag => ("bool", flag ? "true" : "false"),
                    sbyte or byte or short or ushort or int => ("i4", Convert.ToInt32(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)),
                    uint or long or ulong or float or double or decimal => ("r8", Convert.ToDouble(value, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture)),
                    DateTime date => ("filetime", date.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)),
                    DateTimeOffset date => ("filetime", date.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)),
                    DateOnly date => ("filetime", date.ToString("yyyy-MM-dd'T'00:00:00'Z'", CultureInfo.InvariantCulture)),
                    _ => ("lpwstr", Convert.ToString(value, CultureInfo.InvariantCulture))
                };

                writer.WriteStartElement("property", ns);
                writer.WriteAttributeString("fmtid", "{D5CDD505-2E9C-101B-9397-08002B2CF9AE}");
                writer.WriteAttributeString("pid", XlsxXml.Number(id++));
                writer.WriteAttributeString("name", XlsxXml.Clean(name.Length > 255 ? name[..255] : name));
                writer.WriteElementString("vt", type, vt, XlsxXml.Clean(text));
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the content type part.
        /// </summary>
        /// <param name="writer">The writer.</param>
        private void WriteContentTypes(XmlWriter writer)
        {
            var ns = XlsxXml.ContentTypes;

            writer.WriteStartElement("Types", ns);

            void Default(string extension, string contentType)
            {
                writer.WriteStartElement("Default", ns);
                writer.WriteAttributeString("Extension", extension);
                writer.WriteAttributeString("ContentType", contentType);
                writer.WriteEndElement();
            }

            Default("rels", "application/vnd.openxmlformats-package.relationships+xml");
            Default("xml", "application/xml");

            foreach (var extension in _defaults.Order(StringComparer.Ordinal))
            {
                Default(extension, extension == "vml" ? "application/vnd.openxmlformats-officedocument.vmlDrawing" : "image/" + extension);
            }

            foreach (var (part, contentType) in _overrides.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                writer.WriteStartElement("Override", ns);
                writer.WriteAttributeString("PartName", part);
                writer.WriteAttributeString("ContentType", contentType);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the theme part. The theme carries the default font, so that the "body" font of
        /// Excel's font list is the one the cells use.
        /// </summary>
        /// <param name="writer">The writer.</param>
        private void WriteTheme(XmlWriter writer)
        {
            var a = XlsxXml.Drawing;
            var minor = _workbook.DefaultFontName;
            var major = minor == "Calibri" ? "Calibri Light" : minor;

            writer.WriteStartElement("a", "theme", a);
            writer.WriteAttributeString("name", "Office Theme");
            writer.WriteStartElement("a", "themeElements", a);

            writer.WriteStartElement("a", "clrScheme", a);
            writer.WriteAttributeString("name", "Office");

            void SystemColor(string name, string value, string last)
            {
                writer.WriteStartElement("a", name, a);
                writer.WriteStartElement("a", "sysClr", a);
                writer.WriteAttributeString("val", value);
                writer.WriteAttributeString("lastClr", last);
                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            void Rgb(string name, string value)
            {
                writer.WriteStartElement("a", name, a);
                writer.WriteStartElement("a", "srgbClr", a);
                writer.WriteAttributeString("val", value);
                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            SystemColor("dk1", "windowText", "000000");
            SystemColor("lt1", "window", "FFFFFF");
            Rgb("dk2", "44546A");
            Rgb("lt2", "E7E6E6");
            Rgb("accent1", "4472C4");
            Rgb("accent2", "ED7D31");
            Rgb("accent3", "A5A5A5");
            Rgb("accent4", "FFC000");
            Rgb("accent5", "5B9BD5");
            Rgb("accent6", "70AD47");
            Rgb("hlink", "0563C1");
            Rgb("folHlink", "954F72");
            writer.WriteEndElement();

            writer.WriteStartElement("a", "fontScheme", a);
            writer.WriteAttributeString("name", "Office");

            void Font(string name, string typeface)
            {
                writer.WriteStartElement("a", name, a);
                writer.WriteStartElement("a", "latin", a);
                writer.WriteAttributeString("typeface", XlsxXml.Clean(typeface));
                writer.WriteEndElement();
                writer.WriteStartElement("a", "ea", a);
                writer.WriteAttributeString("typeface", "");
                writer.WriteEndElement();
                writer.WriteStartElement("a", "cs", a);
                writer.WriteAttributeString("typeface", "");
                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            Font("majorFont", major);
            Font("minorFont", minor);
            writer.WriteEndElement();

            writer.WriteStartElement("a", "fmtScheme", a);
            writer.WriteAttributeString("name", "Office");

            void SchemeFill(string modifier, int amount)
            {
                writer.WriteStartElement("a", "solidFill", a);
                writer.WriteStartElement("a", "schemeClr", a);
                writer.WriteAttributeString("val", "phClr");

                if (modifier is not null)
                {
                    writer.WriteStartElement("a", modifier, a);
                    writer.WriteAttributeString("val", XlsxXml.Number(amount));
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            writer.WriteStartElement("a", "fillStyleLst", a);
            SchemeFill(null, 0);
            SchemeFill("tint", 50000);
            SchemeFill("shade", 80000);
            writer.WriteEndElement();

            writer.WriteStartElement("a", "lnStyleLst", a);

            foreach (var width in new[] { 6350, 12700, 19050 })
            {
                writer.WriteStartElement("a", "ln", a);
                writer.WriteAttributeString("w", XlsxXml.Number(width));
                writer.WriteAttributeString("cap", "flat");
                writer.WriteAttributeString("cmpd", "sng");
                writer.WriteAttributeString("algn", "ctr");
                SchemeFill(null, 0);
                writer.WriteStartElement("a", "prstDash", a);
                writer.WriteAttributeString("val", "solid");
                writer.WriteEndElement();
                writer.WriteStartElement("a", "miter", a);
                writer.WriteAttributeString("lim", "800000");
                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            writer.WriteEndElement();

            writer.WriteStartElement("a", "effectStyleLst", a);

            for (var i = 0; i < 3; i++)
            {
                writer.WriteStartElement("a", "effectStyle", a);
                writer.WriteElementString("a", "effectLst", a, null);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();

            writer.WriteStartElement("a", "bgFillStyleLst", a);
            SchemeFill(null, 0);
            SchemeFill("tint", 95000);
            SchemeFill("shade", 90000);
            writer.WriteEndElement();

            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteElementString("a", "objectDefaults", a, null);
            writer.WriteElementString("a", "extraClrSchemeLst", a, null);
            writer.WriteEndElement();
        }
    }
}
