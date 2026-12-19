![WebExpress](https://raw.githubusercontent.com/webexpress-framework/.github/main/docs/assets/img/banner.png)

# Excel workbooks

The namespace `WebExpress.WebUI.WebXlsx` writes Excel workbooks (`.xlsx`, Office Open XML) with nothing but .NET: the package is a `ZipArchive`, its parts are written with `XmlWriter`. There is no dependency on Office, on the Open XML SDK or on any other library, so a server can offer an export wherever WebExpress runs. It also reads workbooks into the spreadsheet control (see [Reading a workbook](#reading-a-workbook)).

The model `XlsxWorkbook` is write-only; a file is read into the model of the spreadsheet control instead. It describes a workbook the way Excel shows it - sheets, cells, formats, tables, charts - and the writer turns it into the parts Excel expects, in the order the schema prescribes. What Excel would otherwise "repair" when opening a file is refused while the model is built: overlapping merges, tables over merged cells, duplicate names, unsafe link targets.

## A first workbook

```csharp
var workbook = new XlsxWorkbook();
workbook.Properties.Title = "Monthly revenue";

var sheet = workbook.AddWorksheet("Revenue");
sheet.SetData(
[
    ["Month", "Revenue", "Costs"],
    [new DateOnly(2026, 1, 1), 12500, 9100],
    [new DateOnly(2026, 2, 1), 13900, 9800],
    [new DateOnly(2026, 3, 1), 11200, 9400]
]);

sheet.Range("A1:C1").SetStyle(XlsxStyle.Default.WithBold().WithFill("#dde7f5"));
sheet.Range("B2:C4").SetStyle(XlsxStyle.Default.WithNumberFormat(XlsxNumberFormat.Currency("€", 2, symbolFirst: false)));
sheet["A5"].Value = "Total";
sheet["B5"].Formula = "=SUM(B2:B4)";
sheet.Freeze(rows: 1);
sheet.AutoFitColumns();

// in a resource or REST endpoint
return workbook.ToResponse("revenue");
```

`ToResponse` answers with the Excel media type and a download name; the name is cleaned so that it cannot break out of the `Content-Disposition` header, and non-ASCII names are sent as `filename*`. `Save(Stream)` and `ToArray()` write the file anywhere else.

## Cells and values

A cell takes the value it is given and stores it with the matching cell type:

|Value                                   |Stored as
|----------------------------------------|----------------------------------------------------
|`string`, `char`, enum values           |shared text (equal texts share one entry)
|any number type                         |number; `NaN` and infinities become `#NUM!`
|`bool`                                  |logical value
|`DateTime`, `DateOnly`, `DateTimeOffset`|date serial with a date format; before 1900 as ISO text
|`TimeOnly`, `TimeSpan`                  |fraction of a day with a time or duration format
|`XlsxRichText`                          |text with runs in their own fonts
|`XlsxError`                             |error value such as `#N/A`

Texts are limited to 32767 characters and formulas to 8192, as in Excel. Characters XML cannot carry are escaped the way Excel escapes them, so control characters survive the round trip.

A formula is written in English notation with commas, with or without the leading `=`. Excel recalculates formulas when it opens the file; `SetFormula(formula, cachedResult)` also stores a result for viewers that do not calculate. `ArrayRange` turns a formula into an array formula.

## Formats

`XlsxStyle` is an immutable record made of font, fill, border, alignment, protection and number format. Equal styles collapse into one format entry, so building a new style per cell costs nothing in the file. A cell without a style uses the style of its row, then of its column.

```csharp
var warning = XlsxStyle.Default
    .WithBold()
    .WithColor("#9c0006")
    .WithFill("#ffc7ce")
    .WithBorder(XlsxBorderStyle.Thin, "#9c0006")
    .WithAlignment(XlsxHorizontalAlignment.Center)
    .WithWrapText();

// whole parts are replaced with the record syntax
var heading = XlsxStyle.Default with
{
    Font = new XlsxFont { Name = "Arial", Size = 14, Underline = XlsxUnderline.Single },
    Fill = XlsxFill.Gradient("#ffffff", "#4472c4", 90)
};
```

Colors are written as css values (`#0d6efd`, `rgb(...)`, `navy`) or as theme colors with a tint (`XlsxColor.FromTheme(XlsxThemeColor.Accent1, 0.4)`). `XlsxNumberFormat` holds the common formats; any Excel format code can be used directly.

## Sheet features

|Feature                            |API
|-----------------------------------|---------------------------------------------------------------------
|column widths, row heights, hiding |`Column("B").Width`, `Row(0).Height`, `Hidden`
|outline groups                     |`GroupRows`, `GroupColumns`, `OutlineSummaryBelow`
|merged cells                       |`Merge("A1:C1")`, `Range(...).Merge()`
|frozen panes, zoom, grid           |`Freeze`, `View`
|hyperlinks                         |`AddHyperlink` (http, https, mailto, ftp, ftps, tel), `AddInternalLink`
|notes                              |`AddComment`
|data validation                    |`AddDataValidation(XlsxDataValidation.List(...))`, `Whole`, `Decimal`, `Date`, `Time`, `TextLength`, `Custom`
|conditional formats                |`AddConditionalFormat` with cell rules, formulas, color scales, data bars, icon sets, top/bottom, averages, duplicates, text and date rules
|auto filter                        |`AutoFilter = new XlsxAutoFilter("A1:D20").FilterValues(...)`
|tables                             |`AddTable` with totals row and calculated columns
|pictures                           |`AddImage` (PNG, JPEG, GIF, BMP)
|charts                             |`AddChart` (column, bar, line, area, pie, doughnut, scatter, radar)
|print settings                     |`PageSetup`: paper, orientation, fit to pages, margins, header and footer, print area and titles, page breaks
|protection                         |`Protect(password)`, `XlsxWorkbook.Protection`
|names                              |`XlsxWorkbook.DefineName`, `XlsxWorksheet.DefineName`

Excel does not apply an auto filter when it opens a file; the writer therefore hides the rows the filter excludes itself, so the sheet opens filtered.

Link targets are limited to the schemes above on purpose: a workbook is often built from user data, and Excel follows `file:` or script targets with a single click.

## Tables

```csharp
var table = sheet.AddTable("Orders", "A1", ["Item", "Price", "Qty", "Total"], rows);
table.ShowTotalsRow = true;
table.Columns[0].TotalsRowLabel = "Sum";
table.Columns[3].CalculatedFormula = "[@Price]*[@Qty]";
table.Columns[3].TotalsRowFunction = XlsxTotalsRowFunction.Sum;
```

Switching the totals row on adds a row below the data, as in Excel, so no data row is taken over. The writer keeps the cells in step with the table: headings are written into the header row and made unique, calculated columns are filled for every data row and the totals row gets its `SUBTOTAL` formulas. Table names share one namespace with defined names and must not look like cell references (`T1` is refused).

## Charts

```csharp
var chart = sheet.AddChart(XlsxChartType.ColumnClustered, "F2");
chart.Title = "Revenue";
chart.AddSeries("Revenue", "A2:A4", "B2:B4", "#4472c4");
chart.AddSeries("Costs", "A2:A4", "C2:C4", "#ed7d31");
```

References without a sheet point to the chart's sheet. The chart stores the current cell values as its cache, so viewers that do not calculate still draw it.

## Passwords

Sheet and workbook protection store a salted SHA-512 hash with 100000 iterations, as current Excel versions do. The protection keeps honest users from changing a sheet by accident; it is no encryption, and the data stays readable to anyone who opens the package.

## From the spreadsheet control

`XlsxWorkbook.FromSpreadsheet(SpreadsheetWorkbook)` converts the model of the [spreadsheet control](js/spreadsheet.md) - values, formulas, formats, merges, frozen panes, sizes, hidden rows and columns, notes, list cells and names - so that a sheet edited in the browser can be downloaded for Excel. Pixel sizes are converted into Excel's units, sheet names Excel would refuse are cleaned and kept unique.

## Reading a workbook

`XlsxWorkbook.ReadSpreadsheet` reads an `.xlsx` file into a `SpreadsheetWorkbook`, the model of the [spreadsheet control](js/spreadsheet.md), so that a file a user uploads can be edited in the browser. It takes a `Stream` or the bytes of an upload:

```csharp
if (request.GetParameter("file") is ParameterFile file)
{
    try
    {
        var spreadsheet = XlsxWorkbook.ReadSpreadsheet(file.Data);
        // show it in the control, or store spreadsheet.ToJson()
    }
    catch (InvalidDataException ex)
    {
        // no workbook, encrypted, malformed or too large: ex.Message says which
    }
}
```

|Read                                         |Becomes
|---------------------------------------------|------------------------------------------------------------
|values, shared and inline strings, rich text |values; rich text loses its formatting
|formulas                                     |formulas with their last results; shared formulas reach every cell, prefixes such as `_xlfn.` are removed
|dates                                        |serial numbers with their format; dates of 1904 workbooks and dates stored as text are converted
|formats                                      |fonts, colors by value, theme or palette (with tints), solid fills, borders, alignment, number formats
|layout                                       |merged cells, frozen panes, column widths, custom row heights, hidden rows, columns and sheets, tab colors, gridlines
|links                                        |link cells for `http`, `https` and `mailto` addresses
|lists                                        |list cells, written out or taken from a range, a name or another sheet
|notes                                        |notes and threaded comments with their replies
|names, properties                            |names of the workbook, title and author

What the control cannot show is left out: charts, pictures, conditional formats, tables, filters, outline groups, protection and print settings. The font of the workbook's default format is left out as well, because the control shows its own. Built-in formats Excel renders in the reader's regional format, its short date above all, are read as a neutral equivalent such as `yyyy-mm-dd`.

A file from a user is not trusted. The reader refuses document type declarations, stops when the parts unpack to more than `MaxReadSize` (256 MB) or the workbook holds more than `MaxReadCells` (1,000,000) cells, keeps only web and mail links, and passes every value through the same validation as a workbook the client posts. Files protected by a password and the old `.xls` format cannot be read.

## Tutorials

- The spreadsheet page of the [WebUI tutorial](https://github.com/webexpress-framework/WebExpress.Tutorial.WebUI#readme) downloads the workbook edited in the browser (step 10) and reads an uploaded file back into it (step 11).
