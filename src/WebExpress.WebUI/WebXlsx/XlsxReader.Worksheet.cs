using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using WebExpress.WebUI.WebSpreadsheet;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Reads the worksheets of a workbook: cells with values, formulas and formats, the sizes
    /// and visibility of rows and columns, merged cells, frozen panes, links, lists and notes.
    /// </summary>
    internal sealed partial class XlsxReader
    {
        // a single list or link may not create more cells than this, whatever range it names
        private const int MaxCellsPerRule = 100000;

        private readonly List<(SpreadsheetSheet Sheet, string Ranges, string Source)> _lists = [];

        /// <summary>
        /// Reads a worksheet, streaming, so that a large sheet never sits in memory as a whole.
        /// </summary>
        /// <param name="sheet">The sheet to fill.</param>
        /// <param name="path">The worksheet part.</param>
        private void ReadWorksheet(SpreadsheetSheet sheet, string path)
        {
            var relationships = ReadRelationships(path);
            var shared = new Dictionary<string, (int Row, int Column, string Formula)>(StringComparer.Ordinal);
            var columns = new List<XElement>();
            var hyperlinks = new List<XElement>();

            using (var stream = OpenPart(path))
            {
                if (stream is null)
                {
                    return;
                }

                using var reader = XmlReader.Create(stream, _settings);
                var row = -1;
                var viewRead = false;

                while (!reader.EOF)
                {
                    if (reader.NodeType != XmlNodeType.Element)
                    {
                        reader.Read();
                        continue;
                    }

                    switch (reader.LocalName)
                    {
                        case "sheetPr":
                            sheet.TabColor = Color(Child(Load(reader), "tabColor"));
                            break;
                        case "sheetView":
                            var view = Load(reader);

                            // further views belong to further windows of the workbook
                            if (!viewRead)
                            {
                                ReadView(sheet, view);
                                viewRead = true;
                            }

                            break;
                        case "col":
                            columns.Add(Load(reader));
                            break;
                        case "row":
                            row = ReadRow(sheet, Load(reader), row, shared);
                            break;
                        case "mergeCell":
                            ReadMerge(sheet, Load(reader));
                            break;
                        case "hyperlink":
                            hyperlinks.Add(Load(reader));
                            break;
                        case "dataValidation":
                            ReadValidation(sheet, Load(reader));
                            break;
                        default:
                            reader.Read();
                            break;
                    }
                }
            }

            // columns are applied once the cells are known, as a column range often runs to
            // the last column of the grid and only the used part matters
            ApplyColumns(sheet, columns);
            ApplyHyperlinks(sheet, hyperlinks, relationships);
            ReadComments(sheet, Target(relationships, "comments"));
            ReadThreadedComments(sheet, Target(relationships, "threadedComment"));
        }

        /// <summary>
        /// Loads the element the reader stands on and moves past it.
        /// </summary>
        /// <param name="reader">The reader.</param>
        /// <returns>The element.</returns>
        private static XElement Load(XmlReader reader) => (XElement)XNode.ReadFrom(reader);

        /// <summary>
        /// Reads the gridlines and the frozen pane of the first view.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="view">The view element.</param>
        private static void ReadView(SpreadsheetSheet sheet, XElement view)
        {
            if (Attribute(view, "showGridLines") is "0" or "false")
            {
                sheet.Gridlines = false;
            }

            var pane = Child(view, "pane");

            // a split that is not frozen is a window setting the control does not have
            if (Attribute(pane, "state") is "frozen" or "frozenSplit")
            {
                sheet.FrozenColumns = (int)Math.Clamp(Math.Floor(Number(pane, "xSplit") ?? 0), 0, SpreadsheetAddress.MaxColumns - 1);
                sheet.FrozenRows = (int)Math.Clamp(Math.Floor(Number(pane, "ySplit") ?? 0), 0, SpreadsheetAddress.MaxRows - 1);
            }
        }

        /// <summary>
        /// Reads a row with its cells.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="element">The row element.</param>
        /// <param name="previous">The index of the previous row, for a row without a number.</param>
        /// <param name="shared">The shared formulas read so far.</param>
        /// <returns>The index of the row.</returns>
        private int ReadRow(SpreadsheetSheet sheet, XElement element, int previous, Dictionary<string, (int Row, int Column, string Formula)> shared)
        {
            var index = Integer(element, "r") is int number && number >= 1 ? number - 1 : previous + 1;

            if (index >= SpreadsheetAddress.MaxRows)
            {
                return previous;
            }

            // a height Excel computed from the content is left to the control, which computes its own
            if (Flag(element, "customHeight") && Number(element, "ht") is double height)
            {
                sheet.RowHeights[index] = (int)Math.Clamp(Math.Round(height / 0.75), 0, 2000);
            }

            if (Flag(element, "hidden"))
            {
                sheet.HiddenRows.Add(index);
            }

            if (Flag(element, "customFormat") && StyleAt(Integer(element, "s") ?? 0) is { } style)
            {
                sheet.RowStyles[index] = style;
            }

            var column = -1;

            foreach (var cell in Children(element, "c"))
            {
                // a cell without a reference follows the previous one
                var (row, position) = SpreadsheetAddress.TryParseCell(Attribute(cell, "r"), out var r, out var c) ? (r, c) : (index, column + 1);
                column = position;

                if (position < SpreadsheetAddress.MaxColumns)
                {
                    ReadCell(sheet, cell, row, position, shared);
                }
            }

            return index;
        }

        /// <summary>
        /// Reads a cell: its value, its formula with the last result and its format.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="element">The cell element.</param>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        /// <param name="shared">The shared formulas read so far.</param>
        private void ReadCell(SpreadsheetSheet sheet, XElement element, int row, int column, Dictionary<string, (int Row, int Column, string Formula)> shared)
        {
            var type = Attribute(element, "t") ?? "n";
            var styleIndex = Integer(element, "s") ?? 0;
            var raw = Child(element, "v")?.Value;
            var cell = new SpreadsheetCell { Style = StyleAt(styleIndex) };

            object value = type switch
            {
                "s" => int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < _sharedStrings.Count ? _sharedStrings[index] : null,
                "inlineStr" => Text(Child(element, "is")),
                "str" => raw is null ? null : Limit(XlsxXml.Decode(raw), 32767),
                "b" => raw is null ? null : raw is "1" or "true",
                "e" => raw is null ? null : Limit(raw, 16),
                "d" => IsoDate(raw, cell),
                // a 1904 workbook counts days from 1904; the control, like Excel by default, from 1900.
                // a time or a duration counts from no day, so it keeps its value
                _ => Number(raw) is double number ? (_date1904 && IsCalendarStyle(styleIndex) ? number + 1462 : number) : null
            };

            var formula = ReadFormula(Child(element, "f"), row, column, shared);

            if (formula is not null)
            {
                cell.Formula = formula;

                if (type == "e")
                {
                    cell.Error = value as string;
                }
                else
                {
                    cell.Result = value;
                }
            }
            else
            {
                cell.Value = value;
            }

            if (cell.IsEmpty && cell.Style is null)
            {
                return;
            }

            CountCell();
            sheet.SetCell(row, column, cell);
        }

        /// <summary>
        /// Reads the formula of a cell. A cell sharing the formula of another gets it with its
        /// references moved; a what-if table keeps only its values, as the control has none.
        /// </summary>
        /// <param name="element">The formula element, or null.</param>
        /// <param name="row">The zero-based row of the cell.</param>
        /// <param name="column">The zero-based column of the cell.</param>
        /// <param name="shared">The shared formulas read so far.</param>
        /// <returns>The formula starting with "=", or null.</returns>
        private string ReadFormula(XElement element, int row, int column, Dictionary<string, (int Row, int Column, string Formula)> shared)
        {
            if (element is null || Attribute(element, "t") == "dataTable")
            {
                return null;
            }

            var text = element.Value;

            if (Attribute(element, "t") == "shared" && Attribute(element, "si") is { } id)
            {
                if (!string.IsNullOrWhiteSpace(text))
                {
                    shared[id] = (row, column, text);
                }
                else if (shared.TryGetValue(id, out var origin))
                {
                    text = XlsxFormula.Translate(origin.Formula, row - origin.Row, column - origin.Column);

                    return Formula(text);
                }
            }

            return Formula(XlsxFormula.Translate(text, 0, 0));
        }

        /// <summary>
        /// Prefixes a formula with "=", as the control writes it, and refers to the sheets by the
        /// names they got; one beyond its length limit is dropped and the cell keeps its last value.
        /// </summary>
        /// <param name="text">The formula without "=".</param>
        /// <returns>The formula, or null.</returns>
        private string Formula(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var formula = "=" + RenameSheets(text.Trim());

            return formula.Length <= 8192 ? formula : null;
        }

        /// <summary>
        /// Reads a date stored as text, which the strict variant uses instead of a serial, and
        /// gives the cell a date format when it has none.
        /// </summary>
        /// <param name="text">The ISO 8601 date.</param>
        /// <param name="cell">The cell.</param>
        /// <returns>The serial, or null.</returns>
        private static object IsoDate(string text, SpreadsheetCell cell)
        {
            if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return null;
            }

            if (!XlsxNumberFormat.IsDateFormat(cell.Style?.NumberFormat))
            {
                cell.Style ??= new SpreadsheetStyle();
                cell.Style.NumberFormat = date.TimeOfDay == TimeSpan.Zero ? XlsxNumberFormat.IsoDate : "yyyy-mm-dd hh:mm";
            }

            return SpreadsheetDate.ToSerial(date);
        }

        /// <summary>
        /// Reads a merged range.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="element">The merge element.</param>
        private void ReadMerge(SpreadsheetSheet sheet, XElement element)
        {
            if (SpreadsheetAddress.TryParseRange(Attribute(element, "ref"), out var first, out var last) && first != last)
            {
                // merges cost memory like cells, so they count against the same limit
                CountCell();
                sheet.Merges.Add(SpreadsheetAddress.CellName(first.Row, first.Column) + ":" + SpreadsheetAddress.CellName(last.Row, last.Column));
            }
        }

        /// <summary>
        /// Applies widths, visibility and formats of columns within the used part of the sheet.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="columns">The column elements.</param>
        private void ApplyColumns(SpreadsheetSheet sheet, List<XElement> columns)
        {
            foreach (var element in columns)
            {
                var min = Integer(element, "min") ?? 0;
                var max = Math.Min(Integer(element, "max") ?? min, sheet.ColumnCount);

                if (min < 1)
                {
                    continue;
                }

                var width = Number(element, "width");
                var hidden = Flag(element, "hidden");
                var styleIndex = Integer(element, "style");

                for (var index = min - 1; index < max; index++)
                {
                    // the stored width already includes the padding, in digits seven pixels wide
                    if (width is > 0)
                    {
                        sheet.ColumnWidths[index] = (int)Math.Clamp(Math.Round(width.Value * 7), 0, 2000);
                    }

                    if (hidden)
                    {
                        sheet.HiddenColumns.Add(index);
                    }

                    if (styleIndex is int style && StyleAt(style) is { } columnStyle)
                    {
                        sheet.ColumnStyles[index] = columnStyle;
                    }
                }
            }
        }

        /// <summary>
        /// Turns cells with a link into link cells of the control. Only addresses the control
        /// opens as links are taken; links to places inside the workbook lead nowhere in the
        /// browser and are dropped.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="hyperlinks">The hyperlink elements.</param>
        /// <param name="relationships">The relationships of the worksheet, which hold the addresses.</param>
        private void ApplyHyperlinks(SpreadsheetSheet sheet, List<XElement> hyperlinks, List<XlsxRelationship> relationships)
        {
            foreach (var link in hyperlinks)
            {
                var id = RelationshipId(link);
                var href = relationships.FirstOrDefault(r => r.External && r.Id == id)?.Target;

                if (href is not null && Attribute(link, "location") is { Length: > 0 } location)
                {
                    href += "#" + location;
                }

                if (!IsLinkAddress(href) || !TryParseArea(Attribute(link, "ref"), out var area))
                {
                    continue;
                }

                foreach (var (row, column) in Cells(area, sheet).Take(MaxCellsPerRule))
                {
                    var cell = sheet.GetCell(row, column);

                    if (cell?.Formula is not null)
                    {
                        continue;
                    }

                    var text = cell?.Value switch
                    {
                        string { Length: > 0 } s => s,
                        double number => number.ToString(CultureInfo.InvariantCulture),
                        bool flag => flag ? "TRUE" : "FALSE",
                        _ => Attribute(link, "display") ?? href
                    };

                    if (cell is null)
                    {
                        cell = new SpreadsheetCell();
                        CountCell();
                        sheet.SetCell(row, column, cell);
                    }

                    cell.Type = "link";
                    cell.Value = text == href ? new JsonObject { ["href"] = href } : new JsonObject { ["text"] = text, ["href"] = href };
                }
            }
        }

        /// <summary>
        /// Determines whether an address is one the link cells of the control open.
        /// </summary>
        /// <param name="address">The address.</param>
        /// <returns>True for http, https and mailto addresses.</returns>
        private static bool IsLinkAddress(string address)
        {
            return address is { Length: <= 2000 } && Uri.TryCreate(address, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto);
        }

        /// <summary>
        /// Notes a list validation; the lists are applied once every sheet is read, because a
        /// list may take its options from another sheet.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="element">The validation, in the form of Excel 2007 or of its extension.</param>
        private void ReadValidation(SpreadsheetSheet sheet, XElement element)
        {
            var source = Child(element, "formula1")?.Value.Trim();
            var ranges = Attribute(element, "sqref") ?? Child(element, "sqref")?.Value;

            if (Attribute(element, "type") == "list" && !string.IsNullOrEmpty(source) && !string.IsNullOrWhiteSpace(ranges))
            {
                _lists.Add((sheet, ranges, source));
            }
        }

        /// <summary>
        /// Turns the cells of every list validation into list cells of the control.
        /// </summary>
        private void ApplyLists()
        {
            foreach (var (sheet, ranges, source) in _lists)
            {
                var options = ListOptions(sheet, source);

                if (options.Count == 0)
                {
                    continue;
                }

                var positions = ranges.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .SelectMany(range => TryParseArea(range, out var area) ? Cells(area, sheet) : [])
                    .Take(MaxCellsPerRule);

                foreach (var (row, column) in positions)
                {
                    var cell = sheet.GetCell(row, column);

                    if (cell is null)
                    {
                        cell = new SpreadsheetCell();
                        CountCell();
                        sheet.SetCell(row, column, cell);
                    }

                    if (cell.Type is null or "list")
                    {
                        cell.Type = "list";
                        cell.Meta = ListMeta(options);
                    }
                }
            }
        }

        /// <summary>
        /// Reads the options of a list: written out in the rule, or taken from a range, a named
        /// range or a range on another sheet.
        /// </summary>
        /// <param name="sheet">The sheet the rule belongs to.</param>
        /// <param name="source">The source of the options.</param>
        /// <returns>The distinct options, at most 1000.</returns>
        private List<string> ListOptions(SpreadsheetSheet sheet, string source)
        {
            if (source.StartsWith('"'))
            {
                return [.. source.Trim('"').Replace("\"\"", "\"").Split(',').Select(o => o.Trim()).Where(o => o.Length > 0).Distinct().Take(1000)];
            }

            var reference = source.TrimStart('=');
            var named = _workbook.Names.FirstOrDefault(n => string.Equals(n.Key, reference, StringComparison.OrdinalIgnoreCase)).Value;

            // a defined name already refers to the sheets by the names they got
            XlsxReference.SplitSheet(named ?? RenameSheets(reference), out var sheetName, out var range);

            var target = sheetName is null ? sheet : _workbook.GetSheet(sheetName);
            var options = new List<string>();

            if (target is null || !TryParseArea(range, out var area))
            {
                return options;
            }

            foreach (var (row, column) in Cells(area, target))
            {
                var text = target.GetCell(row, column)?.EffectiveValue switch
                {
                    string s => s,
                    double number => number.ToString(CultureInfo.InvariantCulture),
                    bool flag => flag ? "TRUE" : "FALSE",
                    JsonObject link => (string)(link["text"] ?? link["href"]),
                    _ => null
                };

                if (!string.IsNullOrEmpty(text) && !options.Contains(text))
                {
                    options.Add(text);

                    if (options.Count == 1000)
                    {
                        break;
                    }
                }
            }

            return options;
        }

        /// <summary>
        /// Reads the notes of a sheet.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="path">The comments part, or null.</param>
        private void ReadComments(SpreadsheetSheet sheet, string path)
        {
            var root = LoadXml(path)?.Root;

            if (root is null)
            {
                return;
            }

            var authors = Children(Child(root, "authors"), "author").Select(a => a.Value).ToList();

            foreach (var comment in Children(Child(root, "commentList"), "comment"))
            {
                if (!SpreadsheetAddress.TryParseCell(Attribute(comment, "ref"), out var row, out var column))
                {
                    continue;
                }

                var author = Integer(comment, "authorId") is int index && index >= 0 && index < authors.Count ? authors[index] : null;
                var text = Text(Child(comment, "text"));

                // Excel opens a note with the name of its author, which the control shows apart
                if (!string.IsNullOrEmpty(author) && text.StartsWith(author + ":", StringComparison.Ordinal))
                {
                    text = text[(author.Length + 1)..].TrimStart('\r', '\n');
                }

                SetComment(sheet, row, column, text, author);
            }
        }

        /// <summary>
        /// Reads the threaded comments of a sheet; a thread becomes one note, its replies
        /// following the first comment with the name of their authors. A thread replaces the
        /// placeholder note Excel writes for older versions.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="path">The threaded comments part, or null.</param>
        private void ReadThreadedComments(SpreadsheetSheet sheet, string path)
        {
            var comments = Children(LoadXml(path)?.Root, "threadedComment").ToList();
            var replies = comments.Where(c => Attribute(c, "parentId") is not null).ToLookup(c => Attribute(c, "parentId"));

            string Person(XElement comment) => Attribute(comment, "personId") is { } id && _persons.TryGetValue(id, out var name) ? name : null;
            string Message(XElement comment) => Child(comment, "text")?.Value ?? "";

            foreach (var thread in comments.Where(c => Attribute(c, "parentId") is null))
            {
                if (!SpreadsheetAddress.TryParseCell(Attribute(thread, "ref"), out var row, out var column))
                {
                    continue;
                }

                var lines = new List<string> { Message(thread) };

                foreach (var reply in replies[Attribute(thread, "id") ?? ""])
                {
                    lines.Add((Person(reply) is { } name ? name + ": " : "") + Message(reply));
                }

                SetComment(sheet, row, column, string.Join("\n", lines), Person(thread));
            }
        }

        /// <summary>
        /// Gives a cell a note, creating the cell if needed.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        /// <param name="text">The note.</param>
        /// <param name="author">The author, or null.</param>
        private void SetComment(SpreadsheetSheet sheet, int row, int column, string text, string author)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var cell = sheet.GetCell(row, column);

            if (cell is null)
            {
                cell = new SpreadsheetCell();
                CountCell();
                sheet.SetCell(row, column, cell);
            }

            cell.Comment = Limit(text, 32767);
            cell.CommentAuthor = string.IsNullOrEmpty(author) ? null : Limit(author, 200);
        }

        /// <summary>
        /// Reads a reference that may name whole columns (B:D) or whole rows (2:5) as well as
        /// cells, as validations and links do.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <param name="area">The area, zero-based and ordered.</param>
        /// <returns>True when the reference is valid.</returns>
        private static bool TryParseArea(string reference, out (int FirstRow, int FirstColumn, int LastRow, int LastColumn) area)
        {
            area = default;

            var parts = (reference ?? "").Replace("$", "").Trim().Split(':');

            if (parts.Length > 2 || parts[0].Length == 0)
            {
                return false;
            }

            var end = parts.Length == 2 ? parts[1] : parts[0];

            if (SpreadsheetAddress.TryParseRange(parts[0] + ":" + end, out var first, out var last))
            {
                area = (Math.Min(first.Row, last.Row), Math.Min(first.Column, last.Column), Math.Max(first.Row, last.Row), Math.Max(first.Column, last.Column));

                return true;
            }

            if (parts.Length == 2 && parts.All(p => p.Length is > 0 and <= 3 && p.All(char.IsAsciiLetter)))
            {
                var a = SpreadsheetAddress.ColumnIndex(parts[0]);
                var b = SpreadsheetAddress.ColumnIndex(parts[1]);

                if (Math.Max(a, b) < SpreadsheetAddress.MaxColumns)
                {
                    area = (0, Math.Min(a, b), SpreadsheetAddress.MaxRows - 1, Math.Max(a, b));

                    return true;
                }
            }

            if (parts.Length == 2 && parts.All(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= SpreadsheetAddress.MaxRows))
            {
                var a = int.Parse(parts[0], CultureInfo.InvariantCulture) - 1;
                var b = int.Parse(parts[1], CultureInfo.InvariantCulture) - 1;
                area = (Math.Min(a, b), 0, Math.Max(a, b), SpreadsheetAddress.MaxColumns - 1);

                return true;
            }

            return false;
        }

        /// <summary>
        /// Visits the cells of an area that lie within the size of a sheet, row by row, so a
        /// rule on whole columns does not reach a million rows of an empty sheet.
        /// </summary>
        /// <param name="area">The area.</param>
        /// <param name="sheet">The sheet.</param>
        /// <returns>The positions.</returns>
        private static IEnumerable<(int Row, int Column)> Cells((int FirstRow, int FirstColumn, int LastRow, int LastColumn) area, SpreadsheetSheet sheet)
        {
            var lastRow = Math.Min(area.LastRow, sheet.RowCount - 1);
            var lastColumn = Math.Min(area.LastColumn, sheet.ColumnCount - 1);

            for (var row = area.FirstRow; row <= lastRow; row++)
            {
                for (var column = area.FirstColumn; column <= lastColumn; column++)
                {
                    yield return (row, column);
                }
            }
        }
    }
}
