using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using WebExpress.WebUI.WebSpreadsheet;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Converts the model of the spreadsheet control into a workbook, so that a sheet edited
    /// in the browser can be downloaded for Excel.
    /// <para>
    /// The control measures in pixels and writes css values, Excel in characters, points and
    /// its own enumerations; the conversion maps one onto the other. What the control knows and
    /// Excel does not - free metadata, custom cell types beyond checkbox, link and list - is
    /// left out.
    /// </para>
    /// </summary>
    internal static class XlsxSpreadsheetConverter
    {
        /// <summary>
        /// Converts a spreadsheet.
        /// </summary>
        /// <param name="spreadsheet">The spreadsheet.</param>
        /// <returns>The workbook.</returns>
        public static XlsxWorkbook Convert(SpreadsheetWorkbook spreadsheet)
        {
            var workbook = new XlsxWorkbook();
            var converted = new Dictionary<SpreadsheetSheet, XlsxWorksheet>();
            var exact = new Dictionary<string, string>(StringComparer.Ordinal);
            var loose = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // every sheet is named before any formula is written, since a formula may refer to a
            // sheet further on; a name the control holds twice refers to the first of its sheets
            foreach (var source in spreadsheet.Sheets)
            {
                var sheet = workbook.AddWorksheet(SheetName(workbook, source.Name));
                converted[source] = sheet;
                exact.TryAdd(source.Name ?? "", sheet.Name);
                loose.TryAdd(source.Name ?? "", sheet.Name);
            }

            string Resolve(string name) => exact.TryGetValue(name, out var final) || loose.TryGetValue(name, out final) ? final : null;

            foreach (var (source, sheet) in converted)
            {
                ConvertSheet(spreadsheet, source, sheet, Resolve);
            }

            if (workbook.Worksheets.Count == 0)
            {
                workbook.AddWorksheet();
            }

            foreach (var (name, reference) in spreadsheet.Names)
            {
                if (XlsxDefinedName.IsValidName(name) && !string.IsNullOrWhiteSpace(reference)
                    && workbook.DefinedNames.All(x => !string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    workbook.DefineName(name, XlsxFormula.RenameSheets(reference, Resolve));
                }
            }

            var active = spreadsheet.Sheets.FirstOrDefault(x => x.Name == spreadsheet.ActiveSheet || (x.Id is not null && x.Id == spreadsheet.ActiveSheet));

            if (active is not null && converted.TryGetValue(active, out var activeSheet) && activeSheet.Visibility == XlsxSheetVisibility.Visible)
            {
                workbook.ActiveSheet = activeSheet;
            }

            if (workbook.Worksheets.All(x => x.Visibility != XlsxSheetVisibility.Visible))
            {
                workbook.Worksheets[0].Visibility = XlsxSheetVisibility.Visible;
            }

            return workbook;
        }

        /// <summary>
        /// Converts one sheet.
        /// </summary>
        /// <param name="spreadsheet">The spreadsheet, which holds the named styles.</param>
        /// <param name="source">The sheet of the control.</param>
        /// <param name="sheet">The worksheet to fill.</param>
        /// <param name="resolve">Returns the name a sheet of the control got in the workbook, or null.</param>
        private static void ConvertSheet(SpreadsheetWorkbook spreadsheet, SpreadsheetSheet source, XlsxWorksheet sheet, Func<string, string> resolve)
        {
            sheet.Visibility = source.Hidden ? XlsxSheetVisibility.Hidden : XlsxSheetVisibility.Visible;
            sheet.View.ShowGridLines = source.Gridlines;
            sheet.TabColor = XlsxColor.TryParse(source.TabColor, out var tab) ? tab : (XlsxColor?)null;
            sheet.Freeze(Math.Clamp(source.FrozenRows, 0, XlsxReference.MaxRows - 1), Math.Clamp(source.FrozenColumns, 0, XlsxReference.MaxColumns - 1));

            foreach (var (index, pixels) in source.ColumnWidths.Where(x => IsColumn(x.Key)))
            {
                // Excel adds five pixels of padding to the digits of a seven-pixel font
                sheet.Column(index).Width = Math.Clamp(Math.Round((pixels - 5) / 7.0, 2), 0, 255);
            }

            foreach (var index in source.HiddenColumns.Where(IsColumn))
            {
                sheet.Column(index).Hidden = true;
            }

            foreach (var (index, style) in source.ColumnStyles.Where(x => IsColumn(x.Key)))
            {
                sheet.Column(index).Style = ConvertStyle(style);
            }

            foreach (var (index, pixels) in source.RowHeights.Where(x => IsRow(x.Key)))
            {
                sheet.Row(index).Height = Math.Clamp(pixels * 0.75, 0, 409);
            }

            foreach (var index in source.HiddenRows.Where(IsRow))
            {
                sheet.Row(index).Hidden = true;
            }

            foreach (var (index, style) in source.RowStyles.Where(x => IsRow(x.Key)))
            {
                sheet.Row(index).Style = ConvertStyle(style);
            }

            foreach (var (row, column, cell) in source.EnumerateCells())
            {
                if (IsRow(row) && IsColumn(column))
                {
                    ConvertCell(spreadsheet, cell, sheet, row, column, resolve);
                }
            }

            foreach (var merge in source.Merges)
            {
                if (XlsxReference.TryParseRange(merge, out _, out _, out _, out _))
                {
                    try
                    {
                        sheet.Merge(merge);
                    }
                    catch (InvalidOperationException)
                    {
                        // an overlapping merge cannot be shown by Excel; the first one wins
                    }
                }
            }
        }

        /// <summary>
        /// Converts one cell with its comment, link and list.
        /// </summary>
        /// <param name="spreadsheet">The spreadsheet.</param>
        /// <param name="source">The cell of the control.</param>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        /// <param name="resolve">Returns the name a sheet of the control got in the workbook, or null.</param>
        private static void ConvertCell(SpreadsheetWorkbook spreadsheet, SpreadsheetCell source, XlsxWorksheet sheet, int row, int column, Func<string, string> resolve)
        {
            var cell = sheet.Cell(row, column);
            var named = source.StyleName is not null && spreadsheet.Styles.TryGetValue(source.StyleName, out var template) ? template : null;
            var style = Merge(named, source.Style);

            if (style is not null)
            {
                cell.Style = ConvertStyle(style);
            }

            if (!string.IsNullOrEmpty(source.Formula) && source.Formula.Length > 1 && source.Formula.StartsWith('='))
            {
                cell.Formula = XlsxFormula.RenameSheets(source.Formula, resolve);
                cell.Value = source.Error is not null ? ParseError(source.Error) : Plain(source.Result);
            }
            else if (source.Type == "link" && source.Value is JsonObject link)
            {
                // a link the control parsed from [text](address) keeps both apart
                cell.Value = Plain(link["text"]) is string { Length: > 0 } text ? text : Plain(link["href"]);
            }
            else
            {
                var value = Plain(source.Value);
                cell.Value = source.Type == "checkbox" && value is not bool ? IsTruthy(value) : value;
            }

            var address = source.Type != "link" ? null : source.Value is JsonObject target ? Plain(target["href"]) as string : cell.Value as string;

            if (address is not null && XlsxHyperlink.IsAllowedAddress(address))
            {
                sheet.AddHyperlink(cell.Reference, address);
            }

            if (source.Meta?["options"] is JsonArray options)
            {
                var items = options.Select(x => x is JsonValue v && v.TryGetValue<string>(out var s) ? s : x?.ToJsonString()).Where(x => x is not null).ToArray();

                try
                {
                    sheet.AddDataValidation(XlsxDataValidation.List(cell.Reference, items));
                }
                catch (ArgumentException)
                {
                    // a list Excel cannot hold inline is dropped; the value itself is kept
                }
            }

            if (!string.IsNullOrEmpty(source.Comment))
            {
                sheet.AddComment(cell.Reference, source.Comment, source.CommentAuthor);
            }
        }

        /// <summary>
        /// Converts a format of the control.
        /// </summary>
        /// <param name="style">The format.</param>
        /// <returns>The style.</returns>
        internal static XlsxStyle ConvertStyle(SpreadsheetStyle style)
        {
            var font = new XlsxFont
            {
                Name = string.IsNullOrWhiteSpace(style.Font) ? null : style.Font.Split(',')[0].Trim().Trim('"', '\''),
                Size = style.Size is > 0 and <= 409 ? style.Size : null,
                Bold = style.Bold,
                Italic = style.Italic,
                Underline = style.Underline ? XlsxUnderline.Single : XlsxUnderline.None,
                Strike = style.Strike,
                Color = XlsxColor.TryParse(style.Color, out var color) ? color : (XlsxColor?)null
            };

            var alignment = new XlsxAlignment
            {
                Horizontal = style.Align switch
                {
                    "left" => XlsxHorizontalAlignment.Left,
                    "center" => XlsxHorizontalAlignment.Center,
                    "right" => XlsxHorizontalAlignment.Right,
                    "justify" => XlsxHorizontalAlignment.Justify,
                    _ => XlsxHorizontalAlignment.General
                },
                Vertical = style.VerticalAlign switch
                {
                    "top" => XlsxVerticalAlignment.Top,
                    "middle" => XlsxVerticalAlignment.Center,
                    _ => XlsxVerticalAlignment.Bottom
                },
                WrapText = style.Wrap,
                Indent = Math.Clamp(style.Indent ?? 0, 0, 250)
            };

            return new XlsxStyle
            {
                Font = font,
                Fill = XlsxColor.TryParse(style.Fill, out var fill) ? XlsxFill.Solid(fill) : XlsxFill.None,
                Border = new XlsxBorder
                {
                    Top = ConvertBorder(style.BorderTop),
                    Right = ConvertBorder(style.BorderRight),
                    Bottom = ConvertBorder(style.BorderBottom),
                    Left = ConvertBorder(style.BorderLeft)
                },
                Alignment = alignment,
                NumberFormat = string.IsNullOrWhiteSpace(style.NumberFormat) ? null : style.NumberFormat
            };
        }

        /// <summary>
        /// Converts a border of the control, such as "thin" or "thick #ff0000".
        /// </summary>
        /// <param name="value">The border.</param>
        /// <returns>The edge, or null for none.</returns>
        private static XlsxBorderEdge ConvertBorder(string value)
        {
            var parts = (value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
            {
                return null;
            }

            var style = parts[0].ToLowerInvariant() switch
            {
                "thin" => XlsxBorderStyle.Thin,
                "medium" => XlsxBorderStyle.Medium,
                "thick" => XlsxBorderStyle.Thick,
                "dashed" => XlsxBorderStyle.Dashed,
                "dotted" => XlsxBorderStyle.Dotted,
                "double" => XlsxBorderStyle.Double,
                _ => XlsxBorderStyle.None
            };

            if (style == XlsxBorderStyle.None)
            {
                return null;
            }

            return new XlsxBorderEdge(style, parts.Length > 1 && XlsxColor.TryParse(string.Join(' ', parts[1..]), out var color) ? color : (XlsxColor?)null);
        }

        /// <summary>
        /// Lays the own format of a cell over its named format.
        /// </summary>
        /// <param name="named">The named format, or null.</param>
        /// <param name="own">The own format, or null.</param>
        /// <returns>The combined format, or null when there is none.</returns>
        private static SpreadsheetStyle Merge(SpreadsheetStyle named, SpreadsheetStyle own)
        {
            if (named is null || own is null)
            {
                return own ?? named;
            }

            return new SpreadsheetStyle
            {
                Font = own.Font ?? named.Font,
                Size = own.Size ?? named.Size,
                Bold = own.Bold || named.Bold,
                Italic = own.Italic || named.Italic,
                Underline = own.Underline || named.Underline,
                Strike = own.Strike || named.Strike,
                Wrap = own.Wrap || named.Wrap,
                Color = own.Color ?? named.Color,
                Fill = own.Fill ?? named.Fill,
                Align = own.Align ?? named.Align,
                VerticalAlign = own.VerticalAlign ?? named.VerticalAlign,
                NumberFormat = own.NumberFormat ?? named.NumberFormat,
                Indent = own.Indent ?? named.Indent,
                BorderTop = own.BorderTop ?? named.BorderTop,
                BorderRight = own.BorderRight ?? named.BorderRight,
                BorderBottom = own.BorderBottom ?? named.BorderBottom,
                BorderLeft = own.BorderLeft ?? named.BorderLeft
            };
        }

        /// <summary>
        /// Unwraps a value the control may carry as a JSON node.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>A text, number, flag or null.</returns>
        private static object Plain(object value)
        {
            return value switch
            {
                JsonValue json when json.GetValueKind() is JsonValueKind.Number or JsonValueKind.String or JsonValueKind.True or JsonValueKind.False => SpreadsheetCell.FromNode(json),
                JsonNode node => node.GetValueKind() == JsonValueKind.Null ? null : node.ToJsonString(),
                JsonElement element => element.ValueKind switch
                {
                    JsonValueKind.Number => element.GetDouble(),
                    JsonValueKind.String => element.GetString(),
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    JsonValueKind.Null or JsonValueKind.Undefined => null,
                    _ => element.GetRawText()
                },
                _ => value
            };
        }

        /// <summary>
        /// Reads a checkbox value that is not a flag.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>True for a checked box.</returns>
        private static bool IsTruthy(object value)
        {
            return value switch
            {
                double number => number != 0,
                string text => text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1",
                _ => false
            };
        }

        /// <summary>
        /// Reads the text of an error value.
        /// </summary>
        /// <param name="text">The text, such as "#DIV/0!".</param>
        /// <returns>The error.</returns>
        private static XlsxError ParseError(string text)
        {
            return text.ToUpperInvariant() switch
            {
                "#NULL!" => XlsxError.Null,
                "#DIV/0!" => XlsxError.DivisionByZero,
                "#VALUE!" => XlsxError.Value,
                "#REF!" => XlsxError.Reference,
                "#NAME?" => XlsxError.Name,
                "#NUM!" => XlsxError.Number,
                "#GETTING_DATA" => XlsxError.GettingData,
                _ => XlsxError.NotAvailable
            };
        }

        /// <summary>
        /// Returns a sheet name Excel accepts and the workbook does not use yet.
        /// </summary>
        /// <param name="workbook">The workbook.</param>
        /// <param name="name">The name in the control.</param>
        /// <returns>The name.</returns>
        private static string SheetName(XlsxWorkbook workbook, string name)
        {
            var cleaned = new string([.. (name ?? "").Select(x => ":\\/?*[]".Contains(x) || char.IsControl(x) ? '_' : x)]).Trim().Trim('\'');

            // the cut may end the name on an apostrophe, or leave just "history", so both are
            // checked on the name as it is written
            cleaned = Cut(cleaned, XlsxWorkbook.MaxSheetNameLength).TrimEnd().TrimEnd('\'');

            if (cleaned.Length == 0 || cleaned.Equals("History", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = "Sheet";
            }

            var candidate = cleaned;

            for (var n = 2; workbook.GetWorksheet(candidate) is not null; n++)
            {
                var suffix = " (" + n.ToString(CultureInfo.InvariantCulture) + ")";
                candidate = Cut(cleaned, XlsxWorkbook.MaxSheetNameLength - suffix.Length) + suffix;
            }

            return candidate;
        }

        /// <summary>
        /// Shortens a text to a length without splitting a character made of two surrogates,
        /// whose halves alone are no valid text in the workbook.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="length">The largest length.</param>
        /// <returns>The text, or its start.</returns>
        private static string Cut(string text, int length)
        {
            if (text.Length <= length)
            {
                return text;
            }

            return text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)];
        }

        /// <summary>
        /// Determines whether an index names a row of a sheet.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>True when it lies within the limits.</returns>
        private static bool IsRow(int index) => index >= 0 && index < XlsxReference.MaxRows;

        /// <summary>
        /// Determines whether an index names a column of a sheet.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>True when it lies within the limits.</returns>
        private static bool IsColumn(int index) => index >= 0 && index < XlsxReference.MaxColumns;
    }
}
