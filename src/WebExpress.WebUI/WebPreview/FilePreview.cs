using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using WebExpress.WebUI.WebDocx;
using WebExpress.WebUI.WebPptx;
using WebExpress.WebUI.WebSpreadsheet;
using WebExpress.WebUI.WebXlsx;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// Prepares a file for the file preview dialog of <c>webexpress.webui.file.preview.js</c>.
    /// CSV files and XLSX workbooks become a workbook of the spreadsheet control, which the
    /// dialog shows read-only; DOCX and PPTX become a page of their sheets
    /// or slides, which it shows in a closed frame. No office installation is involved.
    /// </summary>
    /// <remarks>
    /// Documents are read with <see cref="DocxDocument"/>, presentations with
    /// <see cref="PptxDocument"/>, workbooks with
    /// <see cref="XlsxWorkbook.ReadSpreadsheet(byte[])"/>. Texts of a file stay texts: they pass
    /// through text nodes or cell values and never become markup or formulas.
    /// </remarks>
    public static class FilePreview
    {
        /// <summary>
        /// The largest document that is rendered, in bytes.
        /// </summary>
        public const int MaxBytes = 25 * 1024 * 1024;

        /// <summary>
        /// The most characters of a cell, as in Excel and in the spreadsheet control.
        /// </summary>
        private const int MaxText = 32767;

        /// <summary>
        /// The width in pixels of a column without a width of its own.
        /// </summary>
        private const int DefaultWidth = 100;

        /// <summary>
        /// The widest column a CSV file gets, in pixels.
        /// </summary>
        private const int MaxWidth = 400;

        /// <summary>
        /// Determines whether a file is shown as a workbook, told by the ending of its name.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <returns><see langword="true"/> for CSV, TSV, XLSX and XLSM.</returns>
        public static bool IsWorkbook(string fileName)
        {
            return Extension(fileName) is "csv" or "tsv" or "xlsx" or "xlsm";
        }

        /// <summary>
        /// Determines whether a file is shown as a page, told by the ending of its name.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <returns><see langword="true"/> for DOCX and PPTX.</returns>
        public static bool IsDocument(string fileName)
        {
            return Extension(fileName) is "docx" or "pptx";
        }

        /// <summary>
        /// Renders a document or presentation.
        /// </summary>
        /// <param name="fileName">The file name, whose ending names the format.</param>
        /// <param name="content">The file.</param>
        /// <returns>The page, without scripts and with its pictures inside.</returns>
        /// <exception cref="NotSupportedException">The format is not rendered here.</exception>
        /// <exception cref="InvalidDataException">The file is not what its name says, or unpacks
        /// to more than the limit.</exception>
        public static string Render(string fileName, byte[] content)
        {
            ArgumentNullException.ThrowIfNull(content);

            var title = Path.GetFileName(fileName);

            return Extension(fileName) switch
            {
                "docx" => DocxDocument.Load(content).ToHtml(title),
                "pptx" => PptxDocument.Load(content).ToHtml(title),
                _ => throw new NotSupportedException("No page preview for this format.")
            };
        }

        /// <summary>
        /// Reads a CSV file or an Excel workbook for reading.
        /// </summary>
        /// <remarks>
        /// A formula gives way to the result the file holds, so the preview shows the numbers the
        /// file was saved with, whatever the spreadsheet control can calculate; only a formula
        /// without a stored result is left to it. Hidden sheets are left out.
        /// </remarks>
        /// <param name="fileName">The file name, whose ending names the format.</param>
        /// <param name="content">The file.</param>
        /// <param name="culture">The culture of the reader, whose short date the regional dates of a
        /// workbook take, or null.</param>
        /// <returns>The workbook.</returns>
        /// <exception cref="NotSupportedException">The format is no workbook.</exception>
        /// <exception cref="InvalidDataException">The file is not what its name says, or holds
        /// more cells than the spreadsheet control takes.</exception>
        public static SpreadsheetWorkbook ReadWorkbook(string fileName, byte[] content, CultureInfo culture = null)
        {
            ArgumentNullException.ThrowIfNull(content);

            if (!IsWorkbook(fileName))
            {
                throw new NotSupportedException("No workbook preview for this format.");
            }

            if (Extension(fileName) is "csv" or "tsv")
            {
                return Workbook(Path.GetFileNameWithoutExtension(fileName), ParseCsv(Decode(content), Extension(fileName) == "tsv" ? '\t' : null));
            }

            var workbook = XlsxWorkbook.ReadSpreadsheet(content, culture);

            foreach (var sheet in workbook.Sheets.Where(x => x.Hidden).ToList())
            {
                if (workbook.Sheets.Count > 1)
                {
                    workbook.Sheets.Remove(sheet);
                }
            }

            foreach (var (_, _, cell) in workbook.Sheets.SelectMany(x => x.EnumerateCells()))
            {
                if (cell.Formula is not null && (cell.Error ?? cell.Result) is { } result)
                {
                    cell.Formula = null;
                    cell.Value = result;
                }
            }

            return workbook;
        }

        /// <summary>
        /// Creates a workbook of one sheet. The values stay the texts of the file, so an article
        /// number keeps its zeros and a text starting with an equals sign is no formula.
        /// </summary>
        /// <param name="name">The name of the sheet, replaced where it is not valid.</param>
        /// <param name="rows">The rows.</param>
        /// <returns>The workbook.</returns>
        /// <exception cref="InvalidDataException">The rows exceed the grid.</exception>
        private static SpreadsheetWorkbook Workbook(string name, IReadOnlyList<IReadOnlyList<string>> rows)
        {
            if (rows.Count > SpreadsheetAddress.MaxRows || rows.Any(x => x.Count > SpreadsheetAddress.MaxColumns))
            {
                throw new InvalidDataException("The file holds more rows or columns than a sheet.");
            }

            var workbook = new SpreadsheetWorkbook();
            var sheet = workbook.AddSheet(workbook.IsValidSheetName(name) ? name : "CSV");
            var lengths = new Dictionary<int, int>();

            for (var row = 0; row < rows.Count; row++)
            {
                for (var column = 0; column < rows[row].Count; column++)
                {
                    var text = rows[row][column];

                    if (text.Length == 0)
                    {
                        continue;
                    }

                    sheet.SetCell(row, column, new SpreadsheetCell { Value = text.Length > MaxText ? text[..MaxText] : text });
                    lengths[column] = Math.Max(lengths.GetValueOrDefault(column), text.Length);
                }
            }

            foreach (var (column, length) in lengths)
            {
                // about the width of a letter plus the padding of a cell
                var width = Math.Min(length, MaxWidth) * 7 + 16;

                if (width > DefaultWidth)
                {
                    sheet.ColumnWidths[column] = Math.Min(width, MaxWidth);
                }
            }

            return workbook;
        }

        /// <summary>
        /// Splits character separated values into rows. The separator is the candidate the first
        /// line holds most often outside quotes: a comma, semicolon or tab.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="separator">The separator where the format fixes it, or null to find it.</param>
        /// <returns>The rows.</returns>
        /// <exception cref="InvalidDataException">The text holds more fields than
        /// <see cref="XlsxWorkbook.MaxReadCells"/>.</exception>
        public static IReadOnlyList<IReadOnlyList<string>> ParseCsv(string text, char? separator = null)
        {
            text ??= string.Empty;

            separator ??= Separator(text);
            var rows = new List<IReadOnlyList<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            var quoted = false;
            var fields = 0;

            for (var index = 0; index < text.Length; index++)
            {
                var character = text[index];

                if (quoted)
                {
                    if (character != '"')
                    {
                        field.Append(character);
                    }
                    else if (index + 1 < text.Length && text[index + 1] == '"')
                    {
                        field.Append(character);
                        index++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else if (character == '"' && field.Length == 0)
                {
                    quoted = true;
                }
                else if (character == separator)
                {
                    Count();
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (character is '\n' or '\r')
                {
                    if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                    {
                        index++;
                    }

                    Count();
                    row.Add(field.ToString());
                    rows.Add(row);
                    row = [];
                    field.Clear();
                }
                else
                {
                    field.Append(character);
                }
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                rows.Add(row);
            }

            return rows;

            // a small file of separators alone would otherwise unfold into millions of fields
            void Count()
            {
                if (++fields > XlsxWorkbook.MaxReadCells)
                {
                    throw new InvalidDataException("The file holds too many fields.");
                }
            }
        }

        /// <summary>
        /// Returns the separator of a text: the candidate its first line holds most often outside
        /// quotes.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>A comma, semicolon or tab.</returns>
        private static char Separator(string text)
        {
            int commas = 0, semicolons = 0, tabs = 0;
            var quoted = false;

            foreach (var character in text)
            {
                if (character == '"')
                {
                    quoted = !quoted;
                }
                else if (!quoted)
                {
                    if (character == '\n')
                    {
                        break;
                    }

                    commas += character == ',' ? 1 : 0;
                    semicolons += character == ';' ? 1 : 0;
                    tabs += character == '\t' ? 1 : 0;
                }
            }

            return semicolons > commas && semicolons >= tabs ? ';' : tabs > commas ? '\t' : ',';
        }

        /// <summary>
        /// Decodes a file as UTF-8, or else as Latin-1, which covers the letters of the Windows
        /// code page spreadsheet programs still write.
        /// </summary>
        /// <param name="content">The file.</param>
        /// <returns>The text without a byte order mark.</returns>
        private static string Decode(byte[] content)
        {
            try
            {
                return new UTF8Encoding(false, true).GetString(content).TrimStart('\uFEFF');
            }
            catch (DecoderFallbackException)
            {
                return Encoding.Latin1.GetString(content);
            }
        }

        /// <summary>
        /// Returns the ending of a file name.
        /// </summary>
        /// <param name="fileName">The file name, or null.</param>
        /// <returns>The ending in lower case without the dot.</returns>
        private static string Extension(string fileName)
        {
            return Path.GetExtension(fileName ?? string.Empty).TrimStart('.').ToLowerInvariant();
        }
    }
}
