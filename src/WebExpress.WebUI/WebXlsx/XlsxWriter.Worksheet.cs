using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;

namespace WebExpress.WebUI.WebXlsx
{
    internal sealed partial class XlsxWriter
    {
        /// <summary>
        /// The width Excel stores for a column of the default 8.43 characters of an 11 point
        /// Calibri.
        /// </summary>
        private const double DefaultStoredWidth = 9.140625;

        /// <summary>
        /// The parts attached to one worksheet, with the relationship ids the sheet refers to
        /// them by.
        /// </summary>
        private sealed class SheetParts
        {
            /// <summary>
            /// Gets the relationship id of each external hyperlink.
            /// </summary>
            public Dictionary<XlsxHyperlink, string> Hyperlinks { get; } = [];

            /// <summary>
            /// Gets or sets the relationship id of the drawing, or null.
            /// </summary>
            public string Drawing { get; set; }

            /// <summary>
            /// Gets or sets the relationship id of the note shapes, or null.
            /// </summary>
            public string LegacyDrawing { get; set; }

            /// <summary>
            /// Gets the relationship ids of the tables.
            /// </summary>
            public List<string> Tables { get; } = [];
        }

        /// <summary>
        /// Writes a worksheet with the parts attached to it.
        /// </summary>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="index">The zero-based position among the sheets.</param>
        /// <param name="path">The path of the part.</param>
        private void WriteWorksheet(XlsxWorksheet sheet, int index, string path)
        {
            var relationships = new Relationships();
            var parts = new SheetParts();

            foreach (var table in sheet.Tables)
            {
                PrepareTable(sheet, table);
            }

            foreach (var link in sheet.Hyperlinks.Where(x => x.Address is not null))
            {
                parts.Hyperlinks[link] = relationships.Add("hyperlink", link.Address, true);
            }

            if (sheet.Images.Count > 0 || sheet.Charts.Count > 0)
            {
                var number = ++_drawingParts;
                parts.Drawing = relationships.Add("drawing", $"../drawings/drawing{number}.xml");
                WriteDrawing(sheet, number);
            }

            if (sheet.Comments.Any())
            {
                var number = ++_commentParts;
                relationships.Add("comments", $"../comments{number}.xml");
                parts.LegacyDrawing = relationships.Add("vmlDrawing", $"../drawings/vmlDrawing{number}.vml");
                WriteComments(sheet, number);
            }

            foreach (var table in sheet.Tables)
            {
                var number = ++_tableParts;
                table.Id = number;
                parts.Tables.Add(relationships.Add("table", $"../tables/table{number}.xml"));
                WritePart($"xl/tables/table{number}.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.table+xml", w => WriteTable(w, table));
            }

            WriteXml(path, w => WriteSheet(w, sheet, index, parts));
            WriteRelationships(path, relationships);
        }

        /// <summary>
        /// Brings the cells of a table in line with its description: headings, totals row and
        /// calculated columns.
        /// </summary>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="table">The table.</param>
        private static void PrepareTable(XlsxWorksheet sheet, XlsxTable table)
        {
            var area = table.Area;

            if (table.Columns.Count == 0)
            {
                for (var column = area.FirstColumn; column <= area.LastColumn; column++)
                {
                    var heading = table.ShowHeaderRow ? XlsxAutoFilter.DisplayText(sheet.GetCell(area.FirstRow, column)?.Value) : "";
                    table.Columns.Add(new XlsxTableColumn(heading));
                }
            }

            if (table.Columns.Count != area.ColumnCount)
            {
                throw new InvalidOperationException($"The table {table.Name} spans {area.ColumnCount} columns but describes {table.Columns.Count}.");
            }

            // headings must be unique and non-empty, or Excel repairs the table away
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (var i = 0; i < table.Columns.Count; i++)
            {
                var name = table.Columns[i].Name?.Replace("\r", "").Replace("\n", " ").Trim();
                name = string.IsNullOrEmpty(name) ? $"Column{i + 1}" : name;

                var unique = name;

                for (var n = 2; !used.Add(unique); n++)
                {
                    unique = name + n.ToString(CultureInfo.InvariantCulture);
                }

                table.Columns[i].Name = unique;

                if (table.ShowHeaderRow)
                {
                    sheet.Cell(area.FirstRow, area.FirstColumn + i).SetFormula(null, unique);
                }
            }

            var (firstData, lastData) = table.DataRows();

            for (var i = 0; i < table.Columns.Count; i++)
            {
                var column = table.Columns[i];
                var sheetColumn = area.FirstColumn + i;

                if (column.CalculatedFormula is not null)
                {
                    var formula = table.ExpandThisRow(column.CalculatedFormula);

                    for (var row = firstData; row <= lastData; row++)
                    {
                        sheet.Cell(row, sheetColumn).Formula = formula;
                    }
                }

                if (!table.ShowTotalsRow)
                {
                    continue;
                }

                var cell = sheet.Cell(area.LastRow, sheetColumn);

                if (column.TotalsRowLabel is not null)
                {
                    cell.SetFormula(null, column.TotalsRowLabel);
                }
                else if (column.TotalsRowFunction == XlsxTotalsRowFunction.Custom && column.TotalsRowFormula is not null)
                {
                    cell.Formula = table.ExpandThisRow(column.TotalsRowFormula);
                }
                else if (column.TotalsRowFunction is not (XlsxTotalsRowFunction.None or XlsxTotalsRowFunction.Custom))
                {
                    var code = XlsxTableColumn.SubtotalCode(column.TotalsRowFunction).ToString(CultureInfo.InvariantCulture);
                    cell.Formula = $"SUBTOTAL({code},{table.ColumnReference(column.Name)})";
                }
            }
        }

        /// <summary>
        /// Writes the worksheet part.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="index">The zero-based position among the sheets.</param>
        /// <param name="parts">The attached parts.</param>
        private void WriteSheet(XmlWriter writer, XlsxWorksheet sheet, int index, SheetParts parts)
        {
            var ns = XlsxXml.Main;
            var filterHidden = sheet.AutoFilter?.EvaluateHiddenRows(sheet) ?? new HashSet<int>();
            var filterActive = sheet.AutoFilter?.Columns.Any(XlsxAutoFilter.IsActive) == true;

            writer.WriteStartElement("worksheet", ns);
            writer.WriteAttributeString("xmlns", "r", null, XlsxXml.Relationships);

            WriteSheetProperties(writer, sheet, filterActive);

            writer.WriteStartElement("dimension", ns);
            writer.WriteAttributeString("ref", sheet.UsedArea()?.Reference ?? "A1");
            writer.WriteEndElement();

            WriteSheetView(writer, sheet, index == ActiveSheetIndex());
            WriteSheetFormat(writer, sheet);
            WriteColumns(writer, sheet);
            WriteSheetData(writer, sheet, filterHidden);
            WriteSheetProtection(writer, sheet.Protection);
            WriteAutoFilter(writer, sheet.AutoFilter);
            WriteMerges(writer, sheet);
            WriteConditionalFormats(writer, sheet);
            WriteDataValidations(writer, sheet);
            WriteHyperlinks(writer, sheet, parts);
            WritePrintSettings(writer, sheet.PageSetup);

            if (parts.Drawing is not null)
            {
                writer.WriteStartElement("drawing", ns);
                writer.WriteAttributeString("id", XlsxXml.Relationships, parts.Drawing);
                writer.WriteEndElement();
            }

            if (parts.LegacyDrawing is not null)
            {
                writer.WriteStartElement("legacyDrawing", ns);
                writer.WriteAttributeString("id", XlsxXml.Relationships, parts.LegacyDrawing);
                writer.WriteEndElement();
            }

            if (parts.Tables.Count > 0)
            {
                writer.WriteStartElement("tableParts", ns);
                writer.WriteAttributeString("count", XlsxXml.Number(parts.Tables.Count));

                foreach (var id in parts.Tables)
                {
                    writer.WriteStartElement("tablePart", ns);
                    writer.WriteAttributeString("id", XlsxXml.Relationships, id);
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the sheet properties: tab color, outline direction, fitting and filter state.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="filterActive">Whether a filter hides rows.</param>
        private static void WriteSheetProperties(XmlWriter writer, XlsxWorksheet sheet, bool filterActive)
        {
            var ns = XlsxXml.Main;
            var outline = !sheet.OutlineSummaryBelow || !sheet.OutlineSummaryRight;
            var fit = sheet.PageSetup.FitToWidth is not null;

            if (sheet.TabColor is null && !outline && !fit && !filterActive)
            {
                return;
            }

            writer.WriteStartElement("sheetPr", ns);

            if (filterActive)
            {
                writer.WriteAttributeString("filterMode", "1");
            }

            if (sheet.TabColor is { } color)
            {
                XlsxXml.WriteColor(writer, "tabColor", color);
            }

            if (outline)
            {
                writer.WriteStartElement("outlinePr", ns);
                writer.WriteAttributeString("summaryBelow", XlsxXml.Bool(sheet.OutlineSummaryBelow));
                writer.WriteAttributeString("summaryRight", XlsxXml.Bool(sheet.OutlineSummaryRight));
                writer.WriteEndElement();
            }

            if (fit)
            {
                writer.WriteStartElement("pageSetUpPr", ns);
                writer.WriteAttributeString("fitToPage", "1");
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the view of the sheet: zoom, grid, frozen panes and selection.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="selected">Whether the sheet is the active one.</param>
        private static void WriteSheetView(XmlWriter writer, XlsxWorksheet sheet, bool selected)
        {
            var ns = XlsxXml.Main;
            var view = sheet.View;
            var frozen = view.FrozenRows > 0 || view.FrozenColumns > 0;

            writer.WriteStartElement("sheetViews", ns);
            writer.WriteStartElement("sheetView", ns);

            if (selected)
            {
                writer.WriteAttributeString("tabSelected", "1");
            }

            if (view.ShowFormulas)
            {
                writer.WriteAttributeString("showFormulas", "1");
            }

            if (!view.ShowGridLines)
            {
                writer.WriteAttributeString("showGridLines", "0");
            }

            if (!view.ShowHeadings)
            {
                writer.WriteAttributeString("showRowColHeaders", "0");
            }

            if (!view.ShowZeros)
            {
                writer.WriteAttributeString("showZeros", "0");
            }

            if (view.RightToLeft)
            {
                writer.WriteAttributeString("rightToLeft", "1");
            }

            if (!view.ShowOutlineSymbols)
            {
                writer.WriteAttributeString("showOutlineSymbols", "0");
            }

            if (view.Mode != XlsxViewMode.Normal)
            {
                writer.WriteAttributeString("view", XlsxXml.Camel(view.Mode));
            }

            if (!frozen && view.TopLeftCell is not null)
            {
                writer.WriteAttributeString("topLeftCell", view.TopLeftCell);
            }

            if (view.Zoom != 100)
            {
                writer.WriteAttributeString("zoomScale", XlsxXml.Number(view.Zoom));
                writer.WriteAttributeString(view.Mode switch
                {
                    XlsxViewMode.PageLayout => "zoomScalePageLayoutView",
                    XlsxViewMode.PageBreakPreview => "zoomScaleSheetLayoutView",
                    _ => "zoomScaleNormal"
                }, XlsxXml.Number(view.Zoom));
            }

            writer.WriteAttributeString("workbookViewId", "0");

            string pane = null;

            if (frozen)
            {
                pane = view.FrozenRows > 0 && view.FrozenColumns > 0 ? "bottomRight" : view.FrozenRows > 0 ? "bottomLeft" : "topRight";

                writer.WriteStartElement("pane", ns);

                if (view.FrozenColumns > 0)
                {
                    writer.WriteAttributeString("xSplit", XlsxXml.Number(view.FrozenColumns));
                }

                if (view.FrozenRows > 0)
                {
                    writer.WriteAttributeString("ySplit", XlsxXml.Number(view.FrozenRows));
                }

                writer.WriteAttributeString("topLeftCell", view.TopLeftCell ?? XlsxReference.Cell(view.FrozenRows, view.FrozenColumns));
                writer.WriteAttributeString("activePane", pane);
                writer.WriteAttributeString("state", "frozen");
                writer.WriteEndElement();
            }

            if (pane is not null || view.ActiveCell is not null)
            {
                writer.WriteStartElement("selection", ns);

                if (pane is not null)
                {
                    writer.WriteAttributeString("pane", pane);
                }

                if (view.ActiveCell is not null)
                {
                    writer.WriteAttributeString("activeCell", view.ActiveCell);
                    writer.WriteAttributeString("sqref", view.ActiveCell);
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the default row height, column width and outline depth.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        private static void WriteSheetFormat(XmlWriter writer, XlsxWorksheet sheet)
        {
            var rowLevel = sheet.Rows.Select(x => x.OutlineLevel).DefaultIfEmpty(0).Max();
            var columnLevel = sheet.Columns.Select(x => x.OutlineLevel).DefaultIfEmpty(0).Max();

            writer.WriteStartElement("sheetFormatPr", XlsxXml.Main);

            if (sheet.DefaultColumnWidth is { } width)
            {
                writer.WriteAttributeString("defaultColWidth", XlsxXml.Number(StoredWidth(width)));
            }

            writer.WriteAttributeString("defaultRowHeight", XlsxXml.Number(sheet.DefaultRowHeight));

            if (sheet.DefaultRowHeight != 15)
            {
                writer.WriteAttributeString("customHeight", "1");
            }

            if (rowLevel > 0)
            {
                writer.WriteAttributeString("outlineLevelRow", XlsxXml.Number(rowLevel));
            }

            if (columnLevel > 0)
            {
                writer.WriteAttributeString("outlineLevelCol", XlsxXml.Number(columnLevel));
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the column settings, joining neighbors with equal settings into one entry.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        private void WriteColumns(XmlWriter writer, XlsxWorksheet sheet)
        {
            var entries = new List<(int Min, int Max, ColumnKey Key)>();

            foreach (var column in sheet.Columns)
            {
                var key = new ColumnKey(
                    column.Width,
                    column.Hidden,
                    column.OutlineLevel,
                    column.Collapsed,
                    column.Style is null ? -1 : _styles.StyleId(column.Style, null));

                if (key == ColumnKey.Empty)
                {
                    continue;
                }

                if (entries.Count > 0 && entries[^1].Max == column.Index - 1 && entries[^1].Key == key)
                {
                    entries[^1] = (entries[^1].Min, column.Index, key);
                }
                else
                {
                    entries.Add((column.Index, column.Index, key));
                }
            }

            if (entries.Count == 0)
            {
                return;
            }

            var ns = XlsxXml.Main;
            var defaultWidth = sheet.DefaultColumnWidth is { } w ? StoredWidth(w) : DefaultStoredWidth;

            writer.WriteStartElement("cols", ns);

            foreach (var (min, max, key) in entries)
            {
                writer.WriteStartElement("col", ns);
                writer.WriteAttributeString("min", XlsxXml.Number(min + 1));
                writer.WriteAttributeString("max", XlsxXml.Number(max + 1));
                writer.WriteAttributeString("width", XlsxXml.Number(key.Width is { } width ? StoredWidth(width) : defaultWidth));

                if (key.StyleId >= 0)
                {
                    writer.WriteAttributeString("style", XlsxXml.Number(key.StyleId));
                }

                if (key.Hidden)
                {
                    writer.WriteAttributeString("hidden", "1");
                }

                if (key.Width is not null)
                {
                    writer.WriteAttributeString("customWidth", "1");
                }

                if (key.OutlineLevel > 0)
                {
                    writer.WriteAttributeString("outlineLevel", XlsxXml.Number(key.OutlineLevel));
                }

                if (key.Collapsed)
                {
                    writer.WriteAttributeString("collapsed", "1");
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// The settings of a column that decide whether neighbors can share one entry.
        /// </summary>
        private readonly record struct ColumnKey(double? Width, bool Hidden, int OutlineLevel, bool Collapsed, int StyleId)
        {
            /// <summary>
            /// Returns the settings of a column that needs no entry.
            /// </summary>
            public static ColumnKey Empty { get; } = new(null, false, 0, false, -1);
        }

        /// <summary>
        /// Converts a width in characters into the width Excel stores, which includes the cell
        /// padding: Excel shows the stored width minus five pixels of an assumed seven-pixel digit.
        /// </summary>
        /// <param name="characters">The width in characters.</param>
        /// <returns>The stored width.</returns>
        private static double StoredWidth(double characters)
        {
            return characters <= 0 ? 0 : Math.Truncate((characters * 7 + 5) / 7 * 256) / 256;
        }

        /// <summary>
        /// Writes the rows and cells.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="filterHidden">The rows a filter hides.</param>
        private void WriteSheetData(XmlWriter writer, XlsxWorksheet sheet, ISet<int> filterHidden)
        {
            var ns = XlsxXml.Main;
            var rows = new SortedSet<int>(sheet.Rows.Select(x => x.Index));
            var columnStyles = sheet.Columns.Where(x => x.Style is not null).ToDictionary(x => x.Index, x => x.Style);

            rows.UnionWith(filterHidden);

            writer.WriteStartElement("sheetData", ns);

            XlsxStyle lastStyle = null;
            string lastFormat = null;
            var lastId = 0;

            foreach (var index in rows)
            {
                var row = sheet.FindRow(index);
                var hidden = (row?.Hidden ?? false) || filterHidden.Contains(index);
                var cells = row?.Cells.ToList() ?? [];

                if (cells.Count == 0 && !(row?.HasSettings ?? false) && !hidden)
                {
                    continue;
                }

                writer.WriteStartElement("row", ns);
                writer.WriteAttributeString("r", XlsxXml.Number(index + 1));

                if (row?.Style is not null)
                {
                    writer.WriteAttributeString("s", XlsxXml.Number(_styles.StyleId(row.Style, null)));
                    writer.WriteAttributeString("customFormat", "1");
                }

                if (row?.Height is { } height)
                {
                    writer.WriteAttributeString("ht", XlsxXml.Number(height));
                    writer.WriteAttributeString("customHeight", "1");
                }

                if (hidden)
                {
                    writer.WriteAttributeString("hidden", "1");
                }

                if (row?.OutlineLevel > 0)
                {
                    writer.WriteAttributeString("outlineLevel", XlsxXml.Number(row.OutlineLevel));
                }

                if (row?.Collapsed == true)
                {
                    writer.WriteAttributeString("collapsed", "1");
                }

                foreach (var cell in cells)
                {
                    var style = cell.Style ?? row.Style ?? columnStyles.GetValueOrDefault(cell.Column);
                    var format = DefaultNumberFormat(cell.Value);
                    int styleId;

                    // a range formatted in one step shares one style instance; skip hashing it per cell
                    if (ReferenceEquals(style, lastStyle) && format == lastFormat)
                    {
                        styleId = lastId;
                    }
                    else
                    {
                        styleId = _styles.StyleId(style, format);
                        (lastStyle, lastFormat, lastId) = (style, format, styleId);
                    }

                    WriteCell(writer, cell, styleId);
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Returns the number format a value needs to be read as what it is, when its style
        /// names none: dates and times are numbers that only their format makes dates.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The format code, or null.</returns>
        private static string DefaultNumberFormat(object value)
        {
            return value switch
            {
                DateTime date => date.TimeOfDay == TimeSpan.Zero ? XlsxNumberFormat.ShortDate : XlsxNumberFormat.DateTime,
                TimeOnly => XlsxNumberFormat.Time,
                TimeSpan => XlsxNumberFormat.Duration,
                _ => null
            };
        }

        /// <summary>
        /// Writes one cell.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="cell">The cell.</param>
        /// <param name="styleId">The index of its format.</param>
        private void WriteCell(XmlWriter writer, XlsxCell cell, int styleId)
        {
            var ns = XlsxXml.Main;
            var value = cell.Value;
            var formula = cell.Formula;

            if (formula is null && value is null or string { Length: 0 } && styleId == 0)
            {
                return;
            }

            // a value outside the date system is kept readable as text instead of being lost
            if (value is DateTime date && XlsxDate.ToSerial(date, _workbook.Date1904) is null)
            {
                value = date.ToString(date.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }

            writer.WriteStartElement("c", ns);
            writer.WriteAttributeString("r", cell.Reference);

            if (styleId != 0)
            {
                writer.WriteAttributeString("s", XlsxXml.Number(styleId));
            }

            if (formula is not null)
            {
                _hasFormulas = true;

                var type = value switch
                {
                    string or XlsxRichText => "str",
                    bool => "b",
                    XlsxError => "e",
                    _ => null
                };

                if (type is not null)
                {
                    writer.WriteAttributeString("t", type);
                }

                writer.WriteStartElement("f", ns);

                if (cell.ArrayRange is not null)
                {
                    writer.WriteAttributeString("t", "array");
                    writer.WriteAttributeString("ref", cell.ArrayRange);
                }

                writer.WriteString(XlsxXml.Clean(formula));
                writer.WriteEndElement();

                if (value is not null)
                {
                    writer.WriteElementString("v", ns, value switch
                    {
                        XlsxRichText rich => XlsxXml.Encode(rich.PlainText),
                        string text => XlsxXml.Encode(text),
                        _ => ValueText(value)
                    });
                }
            }
            else
            {
                switch (value)
                {
                    case null:
                        break;
                    case string text when text.Length == 0:
                        break;
                    case string or XlsxRichText:
                        writer.WriteAttributeString("t", "s");
                        writer.WriteElementString("v", ns, XlsxXml.Number(SharedString(value)));
                        break;
                    case bool:
                        writer.WriteAttributeString("t", "b");
                        writer.WriteElementString("v", ns, ValueText(value));
                        break;
                    case XlsxError:
                        writer.WriteAttributeString("t", "e");
                        writer.WriteElementString("v", ns, ValueText(value));
                        break;
                    default:
                        writer.WriteElementString("v", ns, ValueText(value));
                        break;
                }
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Returns the stored text of a value that is not a string.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The text.</returns>
        private string ValueText(object value)
        {
            return value switch
            {
                double number => XlsxXml.Number(number),
                bool flag => XlsxXml.Bool(flag),
                XlsxError error => XlsxXml.ErrorText(error),
                DateTime date => XlsxXml.Number(XlsxDate.ToSerial(date, _workbook.Date1904) ?? 0),
                TimeOnly time => XlsxXml.Number(time.ToTimeSpan().TotalDays),
                TimeSpan span => XlsxXml.Number(span.TotalDays),
                _ => XlsxXml.Encode(Convert.ToString(value, CultureInfo.InvariantCulture))
            };
        }

        /// <summary>
        /// Writes the sheet protection.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="protection">The protection, or null.</param>
        private static void WriteSheetProtection(XmlWriter writer, XlsxSheetProtection protection)
        {
            if (protection is null)
            {
                return;
            }

            writer.WriteStartElement("sheetProtection", XlsxXml.Main);

            if (!string.IsNullOrEmpty(protection.Password))
            {
                var (hash, salt) = XlsxPassword.Hash(protection.Password);
                writer.WriteAttributeString("algorithmName", XlsxPassword.Algorithm);
                writer.WriteAttributeString("hashValue", hash);
                writer.WriteAttributeString("saltValue", salt);
                writer.WriteAttributeString("spinCount", XlsxXml.Number(XlsxPassword.SpinCount));
            }

            writer.WriteAttributeString("sheet", "1");

            // the attributes name what is locked: an allowed action that is locked by default
            // is written as "0", a forbidden action that is free by default as "1"
            void Locked(string name, bool allowed, bool lockedByDefault)
            {
                if (allowed == lockedByDefault)
                {
                    writer.WriteAttributeString(name, allowed ? "0" : "1");
                }
            }

            Locked("objects", protection.AllowEditObjects, false);
            Locked("scenarios", protection.AllowEditScenarios, false);
            Locked("formatCells", protection.AllowFormatCells, true);
            Locked("formatColumns", protection.AllowFormatColumns, true);
            Locked("formatRows", protection.AllowFormatRows, true);
            Locked("insertColumns", protection.AllowInsertColumns, true);
            Locked("insertRows", protection.AllowInsertRows, true);
            Locked("insertHyperlinks", protection.AllowInsertHyperlinks, true);
            Locked("deleteColumns", protection.AllowDeleteColumns, true);
            Locked("deleteRows", protection.AllowDeleteRows, true);
            Locked("selectLockedCells", protection.AllowSelectLockedCells, false);
            Locked("sort", protection.AllowSort, true);
            Locked("autoFilter", protection.AllowAutoFilter, true);
            Locked("pivotTables", protection.AllowPivotTables, true);
            Locked("selectUnlockedCells", protection.AllowSelectUnlockedCells, false);

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the auto filter of the sheet.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="filter">The filter, or null.</param>
        private static void WriteAutoFilter(XmlWriter writer, XlsxAutoFilter filter)
        {
            if (filter is null)
            {
                return;
            }

            var ns = XlsxXml.Main;

            writer.WriteStartElement("autoFilter", ns);
            writer.WriteAttributeString("ref", filter.Range);

            foreach (var column in filter.Columns)
            {
                if (!XlsxAutoFilter.IsActive(column) && !column.HideButton)
                {
                    continue;
                }

                writer.WriteStartElement("filterColumn", ns);
                writer.WriteAttributeString("colId", XlsxXml.Number(column.Offset));

                if (column.HideButton)
                {
                    writer.WriteAttributeString("hiddenButton", "1");
                }

                if (column.TopCount is { } top)
                {
                    writer.WriteStartElement("top10", ns);

                    if (column.Bottom)
                    {
                        writer.WriteAttributeString("top", "0");
                    }

                    if (column.TopPercent)
                    {
                        writer.WriteAttributeString("percent", "1");
                    }

                    writer.WriteAttributeString("val", XlsxXml.Number(top));
                    writer.WriteEndElement();
                }
                else if (column.Custom.Count > 0)
                {
                    writer.WriteStartElement("customFilters", ns);

                    if (column.CustomAnd)
                    {
                        writer.WriteAttributeString("and", "1");
                    }

                    foreach (var (op, value) in column.Custom.Take(2))
                    {
                        writer.WriteStartElement("customFilter", ns);

                        if (op != XlsxFilterOperator.Equal)
                        {
                            writer.WriteAttributeString("operator", XlsxXml.Camel(op));
                        }

                        writer.WriteAttributeString("val", XlsxXml.Clean(value));
                        writer.WriteEndElement();
                    }

                    writer.WriteEndElement();
                }
                else if (column.Values.Count > 0 || column.IncludeBlanks)
                {
                    writer.WriteStartElement("filters", ns);

                    if (column.IncludeBlanks)
                    {
                        writer.WriteAttributeString("blank", "1");
                    }

                    foreach (var value in column.Values)
                    {
                        writer.WriteStartElement("filter", ns);
                        writer.WriteAttributeString("val", XlsxXml.Clean(value));
                        writer.WriteEndElement();
                    }

                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the merged ranges.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        private static void WriteMerges(XmlWriter writer, XlsxWorksheet sheet)
        {
            if (sheet.MergedAreas.Count == 0)
            {
                return;
            }

            var ns = XlsxXml.Main;

            writer.WriteStartElement("mergeCells", ns);
            writer.WriteAttributeString("count", XlsxXml.Number(sheet.MergedAreas.Count));

            foreach (var area in sheet.MergedAreas)
            {
                writer.WriteStartElement("mergeCell", ns);
                writer.WriteAttributeString("ref", area.Reference);
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the conditional formats; priorities follow the order of the rules on the sheet.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        private void WriteConditionalFormats(XmlWriter writer, XlsxWorksheet sheet)
        {
            var ns = XlsxXml.Main;
            var priority = 1;

            foreach (var format in sheet.ConditionalFormats.Where(x => x.Rules.Count > 0))
            {
                var cell = format.Areas[0].TopLeft;

                writer.WriteStartElement("conditionalFormatting", ns);
                writer.WriteAttributeString("sqref", format.Range);

                foreach (var rule in format.Rules)
                {
                    WriteRule(writer, rule, cell, priority++);
                }

                writer.WriteEndElement();
            }
        }

        /// <summary>
        /// Writes one conditional formatting rule.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="rule">The rule.</param>
        /// <param name="cell">The top-left cell the formulas are written against.</param>
        /// <param name="priority">The priority.</param>
        private void WriteRule(XmlWriter writer, XlsxConditionalRule rule, string cell, int priority)
        {
            var ns = XlsxXml.Main;
            var text = rule.Text is null ? null : "\"" + rule.Text.Replace("\"", "\"\"") + "\"";

            writer.WriteStartElement("cfRule", ns);
            writer.WriteAttributeString("type", XlsxXml.Camel(rule.Type));

            if (rule.Style is not null)
            {
                writer.WriteAttributeString("dxfId", XlsxXml.Number(_styles.DifferentialId(rule.Style)));
            }

            writer.WriteAttributeString("priority", XlsxXml.Number(priority));

            if (rule.StopIfTrue)
            {
                writer.WriteAttributeString("stopIfTrue", "1");
            }

            IEnumerable<string> formulas = rule.Formulas;

            switch (rule.Type)
            {
                case XlsxConditionalRuleType.CellIs:
                    writer.WriteAttributeString("operator", XlsxXml.Camel(rule.Operator));
                    break;
                case XlsxConditionalRuleType.Top10:
                    if (rule.Percent)
                    {
                        writer.WriteAttributeString("percent", "1");
                    }

                    if (rule.Bottom)
                    {
                        writer.WriteAttributeString("bottom", "1");
                    }

                    writer.WriteAttributeString("rank", XlsxXml.Number(rule.Rank));
                    break;
                case XlsxConditionalRuleType.AboveAverage:
                    if (rule.Bottom)
                    {
                        writer.WriteAttributeString("aboveAverage", "0");
                    }

                    if (rule.EqualAverage)
                    {
                        writer.WriteAttributeString("equalAverage", "1");
                    }

                    if (rule.StandardDeviations > 0)
                    {
                        writer.WriteAttributeString("stdDev", XlsxXml.Number(rule.StandardDeviations));
                    }

                    break;
                case XlsxConditionalRuleType.ContainsText:
                    writer.WriteAttributeString("operator", "containsText");
                    writer.WriteAttributeString("text", XlsxXml.Clean(rule.Text));
                    formulas = [$"NOT(ISERROR(SEARCH({text},{cell})))"];
                    break;
                case XlsxConditionalRuleType.NotContainsText:
                    writer.WriteAttributeString("operator", "notContains");
                    writer.WriteAttributeString("text", XlsxXml.Clean(rule.Text));
                    formulas = [$"ISERROR(SEARCH({text},{cell}))"];
                    break;
                case XlsxConditionalRuleType.BeginsWith:
                    writer.WriteAttributeString("operator", "beginsWith");
                    writer.WriteAttributeString("text", XlsxXml.Clean(rule.Text));
                    formulas = [$"LEFT({cell},LEN({text}))={text}"];
                    break;
                case XlsxConditionalRuleType.EndsWith:
                    writer.WriteAttributeString("operator", "endsWith");
                    writer.WriteAttributeString("text", XlsxXml.Clean(rule.Text));
                    formulas = [$"RIGHT({cell},LEN({text}))={text}"];
                    break;
                case XlsxConditionalRuleType.ContainsBlanks:
                    formulas = [$"LEN(TRIM({cell}))=0"];
                    break;
                case XlsxConditionalRuleType.NotContainsBlanks:
                    formulas = [$"LEN(TRIM({cell}))>0"];
                    break;
                case XlsxConditionalRuleType.ContainsErrors:
                    formulas = [$"ISERROR({cell})"];
                    break;
                case XlsxConditionalRuleType.NotContainsErrors:
                    formulas = [$"NOT(ISERROR({cell}))"];
                    break;
                case XlsxConditionalRuleType.TimePeriod:
                    writer.WriteAttributeString("timePeriod", XlsxXml.Camel(rule.TimePeriod));
                    formulas = [TimePeriodFormula(rule.TimePeriod, cell)];
                    break;
            }

            foreach (var formula in formulas)
            {
                writer.WriteElementString("formula", ns, XlsxXml.Clean(formula));
            }

            switch (rule.Type)
            {
                case XlsxConditionalRuleType.ColorScale:
                    writer.WriteStartElement("colorScale", ns);

                    foreach (var threshold in rule.Thresholds)
                    {
                        WriteThreshold(writer, threshold);
                    }

                    foreach (var color in rule.Colors)
                    {
                        XlsxXml.WriteColor(writer, "color", color);
                    }

                    writer.WriteEndElement();
                    break;
                case XlsxConditionalRuleType.DataBar:
                    writer.WriteStartElement("dataBar", ns);

                    if (!rule.ShowValue)
                    {
                        writer.WriteAttributeString("showValue", "0");
                    }

                    foreach (var threshold in rule.Thresholds)
                    {
                        WriteThreshold(writer, threshold);
                    }

                    XlsxXml.WriteColor(writer, "color", rule.Colors[0]);
                    writer.WriteEndElement();
                    break;
                case XlsxConditionalRuleType.IconSet:
                    writer.WriteStartElement("iconSet", ns);
                    writer.WriteAttributeString("iconSet", IconSetName(rule.IconSet));

                    if (!rule.ShowValue)
                    {
                        writer.WriteAttributeString("showValue", "0");
                    }

                    if (rule.Reverse)
                    {
                        writer.WriteAttributeString("reverse", "1");
                    }

                    foreach (var threshold in rule.Thresholds)
                    {
                        WriteThreshold(writer, threshold);
                    }

                    writer.WriteEndElement();
                    break;
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a threshold of a color scale, data bar or icon set.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="threshold">The threshold.</param>
        private static void WriteThreshold(XmlWriter writer, XlsxConditionalThreshold threshold)
        {
            writer.WriteStartElement("cfvo", XlsxXml.Main);
            writer.WriteAttributeString("type", threshold.Type == XlsxConditionalValueType.Number ? "num" : XlsxXml.Camel(threshold.Type));

            if (threshold.Value is not null)
            {
                writer.WriteAttributeString("val", XlsxXml.Clean(threshold.Value));
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Returns the name SpreadsheetML gives an icon set.
        /// </summary>
        /// <param name="iconSet">The icon set.</param>
        /// <returns>The name, such as "3TrafficLights1".</returns>
        private static string IconSetName(XlsxIconSetType iconSet)
        {
            var name = iconSet.ToString();

            return name.StartsWith("Three", StringComparison.Ordinal) ? "3" + name[5..]
                : name.StartsWith("Four", StringComparison.Ordinal) ? "4" + name[4..]
                : "5" + name[4..];
        }

        /// <summary>
        /// Returns the formula Excel evaluates for a date rule; the file must carry it, although
        /// the rule names its period.
        /// </summary>
        /// <param name="period">The period.</param>
        /// <param name="cell">The top-left cell.</param>
        /// <returns>The formula.</returns>
        private static string TimePeriodFormula(XlsxTimePeriod period, string cell)
        {
            return period switch
            {
                XlsxTimePeriod.Today => $"FLOOR({cell},1)=TODAY()",
                XlsxTimePeriod.Yesterday => $"FLOOR({cell},1)=TODAY()-1",
                XlsxTimePeriod.Tomorrow => $"FLOOR({cell},1)=TODAY()+1",
                XlsxTimePeriod.Last7Days => $"AND(TODAY()-FLOOR({cell},1)<=6,FLOOR({cell},1)<=TODAY())",
                XlsxTimePeriod.ThisWeek => $"AND(TODAY()-ROUNDDOWN({cell},0)<=WEEKDAY(TODAY())-1,ROUNDDOWN({cell},0)-TODAY()<=7-WEEKDAY(TODAY()))",
                XlsxTimePeriod.LastWeek => $"AND(TODAY()-ROUNDDOWN({cell},0)>=(WEEKDAY(TODAY())),TODAY()-ROUNDDOWN({cell},0)<(WEEKDAY(TODAY())+7))",
                XlsxTimePeriod.NextWeek => $"AND(ROUNDDOWN({cell},0)-TODAY()>(7-WEEKDAY(TODAY())),ROUNDDOWN({cell},0)-TODAY()<(15-WEEKDAY(TODAY())))",
                XlsxTimePeriod.ThisMonth => $"AND(MONTH({cell})=MONTH(TODAY()),YEAR({cell})=YEAR(TODAY()))",
                XlsxTimePeriod.LastMonth => $"AND(MONTH({cell})=MONTH(EDATE(TODAY(),0-1)),YEAR({cell})=YEAR(EDATE(TODAY(),0-1)))",
                _ => $"AND(MONTH({cell})=MONTH(EDATE(TODAY(),0+1)),YEAR({cell})=YEAR(EDATE(TODAY(),0+1)))"
            };
        }

        /// <summary>
        /// Writes the data validations.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        private static void WriteDataValidations(XmlWriter writer, XlsxWorksheet sheet)
        {
            if (sheet.DataValidations.Count == 0)
            {
                return;
            }

            var ns = XlsxXml.Main;

            writer.WriteStartElement("dataValidations", ns);
            writer.WriteAttributeString("count", XlsxXml.Number(sheet.DataValidations.Count));

            foreach (var validation in sheet.DataValidations)
            {
                writer.WriteStartElement("dataValidation", ns);

                if (validation.Type != XlsxDataValidationType.Any)
                {
                    writer.WriteAttributeString("type", XlsxXml.Camel(validation.Type));
                }

                if (validation.ErrorStyle != XlsxDataValidationErrorStyle.Stop)
                {
                    writer.WriteAttributeString("errorStyle", XlsxXml.Camel(validation.ErrorStyle));
                }

                if (validation.Operator != XlsxDataValidationOperator.Between
                    && validation.Type is not (XlsxDataValidationType.List or XlsxDataValidationType.Custom or XlsxDataValidationType.Any))
                {
                    writer.WriteAttributeString("operator", XlsxXml.Camel(validation.Operator));
                }

                if (validation.AllowBlank)
                {
                    writer.WriteAttributeString("allowBlank", "1");
                }

                // the attribute is named the opposite of what it does: set, it hides the dropdown
                if (!validation.ShowDropDown && validation.Type == XlsxDataValidationType.List)
                {
                    writer.WriteAttributeString("showDropDown", "1");
                }

                if (validation.ShowInputMessage)
                {
                    writer.WriteAttributeString("showInputMessage", "1");
                }

                if (validation.ShowErrorMessage)
                {
                    writer.WriteAttributeString("showErrorMessage", "1");
                }

                void Optional(string name, string value)
                {
                    if (!string.IsNullOrEmpty(value))
                    {
                        writer.WriteAttributeString(name, XlsxXml.Clean(value));
                    }
                }

                Optional("errorTitle", validation.ErrorTitle);
                Optional("error", validation.ErrorMessage);
                Optional("promptTitle", validation.InputTitle);
                Optional("prompt", validation.InputMessage);
                writer.WriteAttributeString("sqref", validation.Range);

                if (!string.IsNullOrEmpty(validation.Formula1))
                {
                    writer.WriteElementString("formula1", ns, XlsxXml.Clean(validation.Formula1));
                }

                if (!string.IsNullOrEmpty(validation.Formula2))
                {
                    writer.WriteElementString("formula2", ns, XlsxXml.Clean(validation.Formula2));
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the hyperlinks.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="parts">The attached parts, which hold the ids of the external links.</param>
        private static void WriteHyperlinks(XmlWriter writer, XlsxWorksheet sheet, SheetParts parts)
        {
            if (sheet.Hyperlinks.Count == 0)
            {
                return;
            }

            var ns = XlsxXml.Main;

            writer.WriteStartElement("hyperlinks", ns);

            foreach (var link in sheet.Hyperlinks)
            {
                writer.WriteStartElement("hyperlink", ns);
                writer.WriteAttributeString("ref", link.Reference);

                if (parts.Hyperlinks.TryGetValue(link, out var id))
                {
                    writer.WriteAttributeString("id", XlsxXml.Relationships, id);
                }
                else
                {
                    writer.WriteAttributeString("location", XlsxXml.Clean(link.Location));
                }

                if (!string.IsNullOrEmpty(link.Tooltip))
                {
                    writer.WriteAttributeString("tooltip", XlsxXml.Clean(link.Tooltip.Length > 255 ? link.Tooltip[..255] : link.Tooltip));
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes print options, margins, page setup, headers and page breaks.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="setup">The page setup.</param>
        private static void WritePrintSettings(XmlWriter writer, XlsxPageSetup setup)
        {
            var ns = XlsxXml.Main;

            if (setup.CenterHorizontally || setup.CenterVertically || setup.PrintHeadings || setup.PrintGridLines)
            {
                writer.WriteStartElement("printOptions", ns);

                if (setup.CenterHorizontally)
                {
                    writer.WriteAttributeString("horizontalCentered", "1");
                }

                if (setup.CenterVertically)
                {
                    writer.WriteAttributeString("verticalCentered", "1");
                }

                if (setup.PrintHeadings)
                {
                    writer.WriteAttributeString("headings", "1");
                }

                if (setup.PrintGridLines)
                {
                    writer.WriteAttributeString("gridLines", "1");
                }

                writer.WriteEndElement();
            }

            var margins = setup.Margins;

            writer.WriteStartElement("pageMargins", ns);
            writer.WriteAttributeString("left", XlsxXml.Number(margins.Left));
            writer.WriteAttributeString("right", XlsxXml.Number(margins.Right));
            writer.WriteAttributeString("top", XlsxXml.Number(margins.Top));
            writer.WriteAttributeString("bottom", XlsxXml.Number(margins.Bottom));
            writer.WriteAttributeString("header", XlsxXml.Number(margins.Header));
            writer.WriteAttributeString("footer", XlsxXml.Number(margins.Footer));
            writer.WriteEndElement();

            if (setup.HasPageSetup)
            {
                writer.WriteStartElement("pageSetup", ns);

                if (setup.PaperSize != XlsxPaperSize.Default)
                {
                    writer.WriteAttributeString("paperSize", XlsxXml.Number((int)setup.PaperSize));
                }

                if (setup.Scale != 100)
                {
                    writer.WriteAttributeString("scale", XlsxXml.Number(setup.Scale));
                }

                if (setup.FirstPageNumber is { } first)
                {
                    writer.WriteAttributeString("firstPageNumber", XlsxXml.Number(first));
                }

                if (setup.FitToWidth is { } width)
                {
                    writer.WriteAttributeString("fitToWidth", XlsxXml.Number(width));
                    writer.WriteAttributeString("fitToHeight", XlsxXml.Number(setup.FitToHeight ?? 0));
                }

                if (setup.PageOrder != XlsxPageOrder.DownThenOver)
                {
                    writer.WriteAttributeString("pageOrder", XlsxXml.Camel(setup.PageOrder));
                }

                if (setup.Orientation != XlsxPageOrientation.Default)
                {
                    writer.WriteAttributeString("orientation", XlsxXml.Camel(setup.Orientation));
                }

                if (setup.BlackAndWhite)
                {
                    writer.WriteAttributeString("blackAndWhite", "1");
                }

                if (setup.Draft)
                {
                    writer.WriteAttributeString("draft", "1");
                }

                if (setup.FirstPageNumber is not null)
                {
                    writer.WriteAttributeString("useFirstPageNumber", "1");
                }

                writer.WriteEndElement();
            }

            var headers = setup.HeaderFooter;

            if (!headers.IsEmpty)
            {
                writer.WriteStartElement("headerFooter", ns);

                if (headers.DifferentOddEven)
                {
                    writer.WriteAttributeString("differentOddEven", "1");
                }

                if (headers.DifferentFirst)
                {
                    writer.WriteAttributeString("differentFirst", "1");
                }

                if (!headers.ScaleWithDocument)
                {
                    writer.WriteAttributeString("scaleWithDoc", "0");
                }

                if (!headers.AlignWithMargins)
                {
                    writer.WriteAttributeString("alignWithMargins", "0");
                }

                void Text(string name, string value)
                {
                    if (value is not null)
                    {
                        writer.WriteElementString(name, ns, XlsxXml.Clean(value));
                    }
                }

                Text("oddHeader", headers.OddHeader);
                Text("oddFooter", headers.OddFooter);
                Text("evenHeader", headers.EvenHeader);
                Text("evenFooter", headers.EvenFooter);
                Text("firstHeader", headers.FirstHeader);
                Text("firstFooter", headers.FirstFooter);
                writer.WriteEndElement();
            }

            WriteBreaks(writer, "rowBreaks", setup.RowBreaks, XlsxReference.MaxColumns - 1);
            WriteBreaks(writer, "colBreaks", setup.ColumnBreaks, XlsxReference.MaxRows - 1);
        }

        /// <summary>
        /// Writes manual page breaks.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="name">The element name.</param>
        /// <param name="breaks">The zero-based rows or columns a new page starts at.</param>
        /// <param name="max">The last column or row the break spans.</param>
        private static void WriteBreaks(XmlWriter writer, string name, ISet<int> breaks, int max)
        {
            var valid = breaks.Where(x => x > 0).Order().ToList();

            if (valid.Count == 0)
            {
                return;
            }

            var ns = XlsxXml.Main;

            writer.WriteStartElement(name, ns);
            writer.WriteAttributeString("count", XlsxXml.Number(valid.Count));
            writer.WriteAttributeString("manualBreakCount", XlsxXml.Number(valid.Count));

            foreach (var position in valid)
            {
                writer.WriteStartElement("brk", ns);
                writer.WriteAttributeString("id", XlsxXml.Number(position));
                writer.WriteAttributeString("max", XlsxXml.Number(max));
                writer.WriteAttributeString("man", "1");
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a table part.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="table">The table.</param>
        private static void WriteTable(XmlWriter writer, XlsxTable table)
        {
            var ns = XlsxXml.Main;

            writer.WriteStartElement("table", ns);
            writer.WriteAttributeString("id", XlsxXml.Number(table.Id));
            writer.WriteAttributeString("name", table.Name);
            writer.WriteAttributeString("displayName", table.Name);
            writer.WriteAttributeString("ref", table.Range);

            if (!table.ShowHeaderRow)
            {
                writer.WriteAttributeString("headerRowCount", "0");
            }

            if (table.ShowTotalsRow)
            {
                writer.WriteAttributeString("totalsRowCount", "1");
            }
            else
            {
                writer.WriteAttributeString("totalsRowShown", "0");
            }

            if (table.ShowHeaderRow && table.ShowFilterButtons)
            {
                var area = table.Area;
                var filterArea = area with { LastRow = area.LastRow - (table.ShowTotalsRow ? 1 : 0) };

                writer.WriteStartElement("autoFilter", ns);
                writer.WriteAttributeString("ref", filterArea.Reference);
                writer.WriteEndElement();
            }

            writer.WriteStartElement("tableColumns", ns);
            writer.WriteAttributeString("count", XlsxXml.Number(table.Columns.Count));

            for (var i = 0; i < table.Columns.Count; i++)
            {
                var column = table.Columns[i];

                writer.WriteStartElement("tableColumn", ns);
                writer.WriteAttributeString("id", XlsxXml.Number(i + 1));
                writer.WriteAttributeString("name", XlsxXml.Clean(column.Name));

                if (table.ShowTotalsRow && column.TotalsRowLabel is not null)
                {
                    writer.WriteAttributeString("totalsRowLabel", XlsxXml.Clean(column.TotalsRowLabel));
                }
                else if (table.ShowTotalsRow && column.TotalsRowFunction != XlsxTotalsRowFunction.None
                    && (column.TotalsRowFunction != XlsxTotalsRowFunction.Custom || column.TotalsRowFormula is not null))
                {
                    writer.WriteAttributeString("totalsRowFunction", column.TotalsRowFunction switch
                    {
                        XlsxTotalsRowFunction.CountNumbers => "countNums",
                        XlsxTotalsRowFunction.StandardDeviation => "stdDev",
                        XlsxTotalsRowFunction.Variance => "var",
                        _ => XlsxXml.Camel(column.TotalsRowFunction)
                    });
                }

                if (column.CalculatedFormula is not null)
                {
                    writer.WriteElementString("calculatedColumnFormula", ns, XlsxXml.Clean(table.ExpandThisRow(column.CalculatedFormula)));
                }

                if (table.ShowTotalsRow && column.TotalsRowLabel is null
                    && column.TotalsRowFunction == XlsxTotalsRowFunction.Custom && column.TotalsRowFormula is not null)
                {
                    writer.WriteElementString("totalsRowFormula", ns, XlsxXml.Clean(table.ExpandThisRow(column.TotalsRowFormula)));
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();

            if (table.StyleName is not null)
            {
                writer.WriteStartElement("tableStyleInfo", ns);
                writer.WriteAttributeString("name", XlsxXml.Clean(table.StyleName));
                writer.WriteAttributeString("showFirstColumn", XlsxXml.Bool(table.ShowFirstColumn));
                writer.WriteAttributeString("showLastColumn", XlsxXml.Bool(table.ShowLastColumn));
                writer.WriteAttributeString("showRowStripes", XlsxXml.Bool(table.ShowRowStripes));
                writer.WriteAttributeString("showColumnStripes", XlsxXml.Bool(table.ShowColumnStripes));
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }
    }
}
