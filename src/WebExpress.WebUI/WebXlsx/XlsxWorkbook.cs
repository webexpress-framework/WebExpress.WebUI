using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebSpreadsheet;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// An Excel workbook (Office Open XML, .xlsx) built in memory and written in one step.
    /// <para>
    /// The file is produced entirely in-process from .NET's own zip and XML support, without
    /// Excel, a converter or a third-party library, so it can be created wherever the server
    /// runs - in a REST endpoint, a job or a mail handler. Everything is written as plain
    /// SpreadsheetML that Excel 2007 and later, LibreOffice and the common viewers read.
    /// </para>
    /// <para>
    /// The workbook keeps no reference to a request or a session; build one per file. It is
    /// not thread-safe.
    /// </para>
    /// </summary>
    public sealed class XlsxWorkbook
    {
        /// <summary>
        /// The largest number of characters of a sheet name.
        /// </summary>
        public const int MaxSheetNameLength = 31;

        /// <summary>
        /// The most bytes <see cref="ReadSpreadsheet(Stream)"/> accepts, both for the file and
        /// for all of its parts unpacked. An upload is not trusted, and a small archive can
        /// unpack into gigabytes.
        /// </summary>
        public const long MaxReadSize = 256L * 1024 * 1024;

        /// <summary>
        /// The most cells <see cref="ReadSpreadsheet(Stream)"/> accepts. It keeps a read
        /// workbook within what the spreadsheet control can edit in a browser.
        /// </summary>
        public const int MaxReadCells = 1_000_000;

        private readonly List<XlsxWorksheet> _sheets = [];
        private readonly List<XlsxDefinedName> _names = [];
        private string _defaultFontName = "Calibri";
        private double _defaultFontSize = 11;
        private XlsxWorksheet _activeSheet;

        /// <summary>
        /// Returns the worksheets in tab order.
        /// </summary>
        public IReadOnlyList<XlsxWorksheet> Worksheets => _sheets;

        /// <summary>
        /// Returns the metadata.
        /// </summary>
        public XlsxDocumentProperties Properties { get; } = new();

        /// <summary>
        /// Gets or sets the protection of the workbook structure, or null for none.
        /// </summary>
        public XlsxWorkbookProtection Protection { get; set; }

        /// <summary>
        /// Returns the defined names.
        /// </summary>
        public IReadOnlyList<XlsxDefinedName> DefinedNames => _names;

        /// <summary>
        /// Gets or sets the font of cells without one of their own.
        /// </summary>
        public string DefaultFontName
        {
            get => _defaultFontName;
            set => _defaultFontName = !string.IsNullOrWhiteSpace(value) && value.Length <= 31 ? value : throw new ArgumentException("A font name has 1 to 31 characters.", nameof(value));
        }

        /// <summary>
        /// Gets or sets the font size of cells without one of their own, in points.
        /// </summary>
        public double DefaultFontSize
        {
            get => _defaultFontSize;
            set => _defaultFontSize = value is >= 1 and <= 409 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Gets or sets a value indicating whether dates count from 1904 instead of 1900, as old
        /// Excel versions for Mac did.
        /// </summary>
        public bool Date1904 { get; set; }

        /// <summary>
        /// Gets or sets when Excel recalculates.
        /// </summary>
        public XlsxCalculationMode CalculationMode { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether Excel recalculates every formula when it opens
        /// the file, or null to do so whenever a formula exists. Formula results stored by this
        /// library are only as current as the values given for them, which is why the default
        /// lets Excel recalculate.
        /// </summary>
        public bool? FullCalculationOnLoad { get; set; }

        /// <summary>
        /// Gets or sets the compression of the parts of the file.
        /// </summary>
        public CompressionLevel CompressionLevel { get; set; } = CompressionLevel.Optimal;

        /// <summary>
        /// Gets or sets the sheet shown when the file is opened; the first visible sheet by default.
        /// </summary>
        public XlsxWorksheet ActiveSheet
        {
            get => _activeSheet is not null && _sheets.Contains(_activeSheet) ? _activeSheet : _sheets.FirstOrDefault(x => x.Visibility == XlsxSheetVisibility.Visible);
            set => _activeSheet = value is null || _sheets.Contains(value) ? value : throw new ArgumentException("The sheet belongs to another workbook.", nameof(value));
        }

        /// <summary>
        /// Returns a worksheet by name, ignoring case.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>The worksheet, or null.</returns>
        public XlsxWorksheet this[string name] => GetWorksheet(name);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public XlsxWorkbook()
        {
        }

        /// <summary>
        /// Appends a worksheet.
        /// </summary>
        /// <param name="name">The name, or null for "Sheet1", "Sheet2" and so on.</param>
        /// <returns>The worksheet.</returns>
        public XlsxWorksheet AddWorksheet(string name = null)
        {
            return InsertWorksheet(_sheets.Count, name);
        }

        /// <summary>
        /// Inserts a worksheet.
        /// </summary>
        /// <param name="index">The zero-based position among the tabs.</param>
        /// <param name="name">The name, or null for "Sheet1", "Sheet2" and so on.</param>
        /// <returns>The worksheet.</returns>
        public XlsxWorksheet InsertWorksheet(int index, string name = null)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _sheets.Count);

            if (name is null)
            {
                var number = _sheets.Count + 1;

                while (GetWorksheet($"Sheet{number}") is not null)
                {
                    number++;
                }

                name = $"Sheet{number}";
            }

            CheckSheetName(name, null);

            var sheet = new XlsxWorksheet(this, name);
            _sheets.Insert(index, sheet);

            return sheet;
        }

        /// <summary>
        /// Returns a worksheet by name, ignoring case.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>The worksheet, or null.</returns>
        public XlsxWorksheet GetWorksheet(string name)
        {
            return _sheets.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Removes a worksheet with the names visible on it.
        /// </summary>
        /// <param name="sheet">The worksheet.</param>
        /// <returns>True when the sheet belonged to the workbook.</returns>
        public bool RemoveWorksheet(XlsxWorksheet sheet)
        {
            if (sheet is null || !_sheets.Remove(sheet))
            {
                return false;
            }

            _names.RemoveAll(x => x.Scope == sheet);

            return true;
        }

        /// <summary>
        /// Moves a worksheet to another position among the tabs.
        /// </summary>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="index">The zero-based new position.</param>
        public void MoveWorksheet(XlsxWorksheet sheet, int index)
        {
            ArgumentNullException.ThrowIfNull(sheet);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _sheets.Count);

            if (!_sheets.Remove(sheet))
            {
                throw new ArgumentException("The sheet belongs to another workbook.", nameof(sheet));
            }

            _sheets.Insert(index, sheet);
        }

        /// <summary>
        /// Defines a name.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="reference">What the name stands for, such as <c>'Sales'!$B$2:$B$13</c>, a constant or a formula.</param>
        /// <param name="scope">The sheet the name is visible on, or null for the whole workbook.</param>
        /// <returns>The defined name.</returns>
        /// <exception cref="InvalidOperationException">The name is taken within its scope.</exception>
        public XlsxDefinedName DefineName(string name, string reference, XlsxWorksheet scope = null)
        {
            if (scope is not null && !_sheets.Contains(scope))
            {
                throw new ArgumentException("The sheet belongs to another workbook.", nameof(scope));
            }

            var definedName = new XlsxDefinedName(name, reference, scope);

            if (_names.Any(x => x.Scope == scope && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))
                || _sheets.SelectMany(x => x.Tables).Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"The name {name} is already taken.");
            }

            _names.Add(definedName);

            return definedName;
        }

        /// <summary>
        /// Removes a defined name.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="scope">The sheet the name is visible on, or null for the whole workbook.</param>
        /// <returns>True when the name existed.</returns>
        public bool RemoveName(string name, XlsxWorksheet scope = null)
        {
            return _names.RemoveAll(x => x.Scope == scope && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) > 0;
        }

        /// <summary>
        /// Determines whether a text may serve as a sheet name: 1 to 31 characters, none of
        /// <c>: \ / ? * [ ]</c>, not starting or ending with an apostrophe, and not "History",
        /// which Excel reserves.
        /// </summary>
        /// <param name="name">The text.</param>
        /// <returns>True when the text is a valid sheet name.</returns>
        public static bool IsValidSheetName(string name)
        {
            return !string.IsNullOrWhiteSpace(name)
                && name.Length <= MaxSheetNameLength
                && name.IndexOfAny([':', '\\', '/', '?', '*', '[', ']']) < 0
                && !name.Any(char.IsControl)
                && name[0] != '\''
                && name[^1] != '\''
                && !name.Equals("History", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Writes the workbook as an .xlsx file.
        /// </summary>
        /// <param name="stream">The stream to write to; it stays open.</param>
        /// <exception cref="InvalidOperationException">The workbook has no sheet, or its parts contradict each other.</exception>
        public void Save(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);

            XlsxWriter.Write(this, stream);
        }

        /// <summary>
        /// Returns the workbook as an .xlsx file.
        /// </summary>
        /// <returns>The content of the file.</returns>
        public byte[] ToArray()
        {
            using var stream = new MemoryStream();
            Save(stream);

            return stream.ToArray();
        }

        /// <summary>
        /// Returns the workbook as a response that the browser offers as a download.
        /// </summary>
        /// <param name="fileName">The file name proposed to the user; ".xlsx" is appended when missing.</param>
        /// <returns>The response.</returns>
        public IResponse ToResponse(string fileName = "workbook.xlsx")
        {
            var content = ToArray();
            var response = new ResponseOK { Content = content };

            response.Header.ContentType = ContentType.Xlsx.GetMimeType();
            response.Header.ContentLength = content.Length;
            response.Header.ContentDisposition = ContentDisposition(fileName);

            return response;
        }

        /// <summary>
        /// Creates a workbook from the model of the spreadsheet control, so that a sheet edited
        /// in the browser can be downloaded for Excel.
        /// </summary>
        /// <param name="spreadsheet">The spreadsheet.</param>
        /// <returns>The workbook.</returns>
        public static XlsxWorkbook FromSpreadsheet(SpreadsheetWorkbook spreadsheet)
        {
            ArgumentNullException.ThrowIfNull(spreadsheet);

            return XlsxSpreadsheetConverter.Convert(spreadsheet);
        }

        /// <summary>
        /// Reads an Excel workbook into the model of the spreadsheet control, so that a file a
        /// user uploads can be edited in the browser. Values, formulas with their last results,
        /// formats, merged cells, frozen panes, sizes, hidden rows, columns and sheets, links,
        /// lists, notes and names are read; what the control cannot show - charts, pictures,
        /// conditional formats, tables, filters, protection, print settings - is left out.
        /// </summary>
        /// <param name="package">The .xlsx file. A stream that cannot seek is copied into memory, up to <see cref="MaxReadSize"/>.</param>
        /// <returns>The spreadsheet, which has passed the same validation as a workbook the client posts.</returns>
        /// <exception cref="InvalidDataException">The file is no .xlsx workbook, is encrypted, is malformed or exceeds <see cref="MaxReadSize"/> or <see cref="MaxReadCells"/>.</exception>
        public static SpreadsheetWorkbook ReadSpreadsheet(Stream package)
        {
            return XlsxReader.Read(package);
        }

        /// <summary>
        /// Reads an Excel workbook into the model of the spreadsheet control, such as the
        /// content of an uploaded file.
        /// </summary>
        /// <param name="package">The bytes of the .xlsx file.</param>
        /// <returns>The spreadsheet.</returns>
        /// <exception cref="InvalidDataException">The file is no .xlsx workbook, is encrypted, is malformed or exceeds a limit.</exception>
        public static SpreadsheetWorkbook ReadSpreadsheet(byte[] package)
        {
            ArgumentNullException.ThrowIfNull(package);

            using var stream = new MemoryStream(package, writable: false);

            return XlsxReader.Read(stream);
        }

        /// <summary>
        /// Reads an Excel workbook to be shown to a reader. Excel stores the short date of the
        /// region without a pattern of its own, so it is written the way this reader is used to.
        /// </summary>
        /// <param name="package">The bytes of the .xlsx file.</param>
        /// <param name="culture">The culture of the reader, or null for dates in ISO 8601.</param>
        /// <returns>The spreadsheet.</returns>
        /// <exception cref="InvalidDataException">The file is no .xlsx workbook, is encrypted, is malformed or exceeds a limit.</exception>
        public static SpreadsheetWorkbook ReadSpreadsheet(byte[] package, CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(package);

            using var stream = new MemoryStream(package, writable: false);

            return XlsxReader.Read(stream, MaxReadSize, MaxReadCells, XlsxNumberFormat.RegionalDate(culture));
        }

        /// <summary>
        /// Checks that a name may be given to a sheet.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="sheet">The sheet being renamed, or null for a new sheet.</param>
        internal void CheckSheetName(string name, XlsxWorksheet sheet)
        {
            if (!IsValidSheetName(name))
            {
                throw new ArgumentException($"'{name}' is not a valid sheet name.", nameof(name));
            }

            var other = GetWorksheet(name);

            if (other is not null && other != sheet)
            {
                throw new ArgumentException($"A sheet named {name} already exists.", nameof(name));
            }
        }

        /// <summary>
        /// Checks that a table name is free within the workbook; tables share their names with
        /// the names of the workbook.
        /// </summary>
        /// <param name="name">The table name.</param>
        internal void CheckTableName(string name)
        {
            if (_sheets.SelectMany(x => x.Tables).Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))
                || _names.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"The name {name} is already taken.");
            }
        }

        /// <summary>
        /// Builds the content disposition of a download.
        /// </summary>
        /// <param name="fileName">The proposed file name.</param>
        /// <returns>The header value.</returns>
        /// <remarks>
        /// The name ends up in a response header, so it is reduced to characters that cannot
        /// break out of it: the plain form keeps printable ASCII without quotes and separators,
        /// the RFC 5987 form carries the full name percent-encoded.
        /// </remarks>
        private static string ContentDisposition(string fileName)
        {
            var name = Path.GetFileName((fileName ?? "").Trim());

            if (string.IsNullOrWhiteSpace(name))
            {
                name = "workbook.xlsx";
            }

            if (!name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                name += ".xlsx";
            }

            name = new string([.. name.Where(x => !char.IsControl(x))]);

            var ascii = new StringBuilder();

            foreach (var ch in name)
            {
                ascii.Append(ch is >= ' ' and <= '~' and not '"' and not '\\' and not ';' and not '%' ? ch : '_');
            }

            return $"attachment; filename=\"{ascii}\"; filename*=UTF-8''{Uri.EscapeDataString(name)}";
        }
    }
}
