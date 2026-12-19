using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using WebExpress.WebUI.WebSpreadsheet;
using WebExpress.WebUI.WebXlsx;

namespace WebExpress.WebUI.Test.WebXlsx
{
    /// <summary>
    /// Tests reading Excel workbooks into the model of the spreadsheet control.
    /// </summary>
    public class UnitTestXlsxRead
    {
        private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string Package = "http://schemas.openxmlformats.org/package/2006/relationships";

        /// <summary>
        /// Tests that a workbook of the control survives the way to Excel and back.
        /// </summary>
        [Fact]
        public void SpreadsheetSurvivesTheRoundTrip()
        {
            var spreadsheet = new SpreadsheetWorkbook();
            var plan = spreadsheet.AddSheet("Plan", 20, 6);
            plan.SetData([["Item", "Amount", "Done"], ["Rent", 1200, true], ["Supplies", 150.5, false], ["Total", "=SUM(B2:B3)"]]);
            plan["B4"].Result = 1350.5;
            plan.Format("A1:C1", s => { s.Bold = true; s.Fill = "#ffeb9c"; s.BorderBottom = "thick #ff0000"; s.Align = "center"; });
            plan.Format("B2:B4", s => s.NumberFormat = "#,##0.00");
            plan.Format("A4", s => { s.Italic = true; s.Font = "Arial"; s.Size = 14; s.Color = "#1f4e79"; s.VerticalAlign = "top"; s.Wrap = true; s.Indent = 2; });
            plan.SetValue("A6", "Merged");
            plan.Merge("A6:C6");
            plan.Freeze(1, 1);
            plan.ColumnWidths[0] = 120;
            plan.RowHeights[0] = 30;
            plan.HiddenRows.Add(9);
            plan.HiddenColumns.Add(4);
            plan.TabColor = "#ff0000";
            plan.Gridlines = false;
            plan["A2"].Comment = "Monthly";
            plan["A2"].CommentAuthor = "Anna";

            var status = plan.SetValue("D2", "Open");
            status.Type = "list";
            status.Meta = new JsonObject { ["options"] = new JsonArray("Open", "Done") };

            var link = plan.SetValue("D3", "");
            link.Type = "link";
            link.Value = new JsonObject { ["text"] = "WebExpress", ["href"] = "https://example.org/" };

            spreadsheet.AddSheet("Archive").Hidden = true;
            spreadsheet["Archive"].SetValue("A1", "old");
            spreadsheet.DefineName("Amounts", "Plan!$B$2:$B$3");
            spreadsheet.ActiveSheet = "Plan";

            var read = XlsxWorkbook.ReadSpreadsheet(XlsxWorkbook.FromSpreadsheet(spreadsheet).ToArray());
            var sheet = read["Plan"];

            Assert.Equal(new[] { "Plan", "Archive" }, read.Sheets.Select(s => s.Name));
            Assert.True(read["Archive"].Hidden);
            Assert.Equal("Plan", read.ActiveSheet);

            Assert.Equal("Item", sheet.GetValue("A1"));
            Assert.Equal(1200d, sheet.GetValue("B2"));
            Assert.Equal(true, sheet.GetValue("C2"));
            Assert.Equal(150.5, sheet.GetValue("B3"));
            Assert.Equal("=SUM(B2:B3)", sheet["B4"].Formula);
            Assert.Equal(1350.5, sheet["B4"].Result);

            var header = sheet["A1"].Style;
            Assert.True(header.Bold);
            Assert.Equal("#ffeb9c", header.Fill);
            Assert.Equal("thick #ff0000", header.BorderBottom);
            Assert.Equal("center", header.Align);
            Assert.Null(header.Font);
            Assert.Equal("#,##0.00", sheet["B2"].Style.NumberFormat);

            var total = sheet["A4"].Style;
            Assert.True(total.Italic);
            Assert.Equal("Arial", total.Font);
            Assert.Equal(14, total.Size);
            Assert.Equal("#1f4e79", total.Color);
            Assert.Equal("top", total.VerticalAlign);
            Assert.True(total.Wrap);
            Assert.Equal(2, total.Indent);

            Assert.Equal(new[] { "A6:C6" }, sheet.Merges);
            Assert.Equal((1, 1), (sheet.FrozenRows, sheet.FrozenColumns));
            Assert.Equal(120, sheet.ColumnWidths[0]);
            Assert.Equal(30, sheet.RowHeights[0]);
            Assert.Contains(9, sheet.HiddenRows);
            Assert.Contains(4, sheet.HiddenColumns);
            Assert.Equal("#ff0000", sheet.TabColor);
            Assert.False(sheet.Gridlines);

            Assert.Equal("Monthly", sheet["A2"].Comment);
            Assert.Equal("Anna", sheet["A2"].CommentAuthor);
            Assert.Equal("list", sheet["D2"].Type);
            Assert.Equal(new[] { "Open", "Done" }, sheet["D2"].Meta["options"].AsArray().Select(o => (string)o));
            Assert.Equal("link", sheet["D3"].Type);
            Assert.Equal("WebExpress", (string)((JsonObject)sheet["D3"].Value)["text"]);
            Assert.Equal("https://example.org/", (string)((JsonObject)sheet["D3"].Value)["href"]);
            Assert.Equal("Plan!$B$2:$B$3", read.Names["Amounts"]);

            // what was read passes the validation of a posted workbook unchanged
            Assert.Equal(read.ToJson(), SpreadsheetWorkbook.Parse(read.ToJson()).ToJson());
        }

        /// <summary>
        /// Tests dates of the 1904 system, rich text, errors, encoded characters and properties.
        /// </summary>
        [Fact]
        public void ValuesOfEveryKindAreRead()
        {
            var workbook = new XlsxWorkbook { Date1904 = true };
            workbook.Properties.Title = "Report";
            workbook.Properties.Author = "Anna";

            var sheet = workbook.AddWorksheet("Data");
            sheet["A1"].Value = new DateTime(2026, 10, 20);
            sheet["A2"].Value = new DateTime(2026, 10, 20, 13, 45, 0);
            sheet["A3"].Value = new XlsxRichText().Add("Total: ", new XlsxFont { Bold = true }).Add("42");
            sheet["A4"].Value = XlsxError.NotAvailable;
            sheet["A5"].Value = " padded ";
            sheet["A6"].Value = "_x0041_ stays";
            sheet["A7"].Value = "a\u0001b";

            var read = XlsxWorkbook.ReadSpreadsheet(workbook.ToArray())["Data"];

            Assert.Equal(SpreadsheetDate.ToSerial(new DateTime(2026, 10, 20)), read.GetValue("A1"));
            Assert.True(XlsxNumberFormat.IsDateFormat(read["A1"].Style.NumberFormat));
            Assert.Equal(SpreadsheetDate.ToSerial(new DateTime(2026, 10, 20, 13, 45, 0)), (double)read.GetValue("A2"), 6);
            Assert.Equal("Total: 42", read.GetValue("A3"));
            Assert.Equal("#N/A", read.GetValue("A4"));
            Assert.Equal(" padded ", read.GetValue("A5"));
            Assert.Equal("_x0041_ stays", read.GetValue("A6"));
            Assert.Equal("a\u0001b", read.GetValue("A7"));

            var meta = XlsxWorkbook.ReadSpreadsheet(workbook.ToArray()).Meta;
            Assert.Equal("Report", (string)meta["title"]);
            Assert.Equal("Anna", (string)meta["author"]);
        }

        /// <summary>
        /// Tests that a 1904 workbook moves its dates to the 1900 system of the control, but not
        /// a time or a duration, which counts from no day.
        /// </summary>
        [Fact]
        public void DurationsOfThe1904SystemKeepTheirValue()
        {
            var workbook = new XlsxWorkbook { Date1904 = true };
            var sheet = workbook.AddWorksheet("Data");
            sheet["A1"].Value = 0.5;
            sheet["A1"].Style = new XlsxStyle { NumberFormat = "[h]:mm:ss" };
            sheet["A2"].Value = 0.5;
            sheet["A2"].Style = new XlsxStyle { NumberFormat = "hh:mm" };
            sheet["A3"].Value = 1.0;
            sheet["A3"].Style = new XlsxStyle { NumberFormat = "dd.mm.yyyy" };

            var read = XlsxWorkbook.ReadSpreadsheet(workbook.ToArray())["Data"];

            Assert.Equal(0.5, read.GetValue("A1"));
            Assert.Equal(0.5, read.GetValue("A2"));
            Assert.Equal(1463.0, read.GetValue("A3"));
        }

        /// <summary>
        /// Tests that a sheet whose name the control would trim keeps its references: a sheet
        /// named as the control accepts keeps its name, the other one gets a free name, and
        /// formulas, defined names and lists follow it.
        /// </summary>
        [Fact]
        public void ReferencesFollowSheetsRenamedOnImport()
        {
            var workbook = new XlsxWorkbook();
            var padded = workbook.AddWorksheet(" Sales ");
            var plain = workbook.AddWorksheet("Sales");
            padded["A1"].Value = "padded";
            padded["A2"].Value = "x";
            plain["A1"].Value = "plain";
            plain["B1"].Formula = "' Sales '!A1&Sales!A1";
            plain.AddDataValidation(new XlsxDataValidation("C1") { Type = XlsxDataValidationType.List, Formula1 = "' Sales '!$A$2" });
            workbook.DefineName("First", "' Sales '!$A$1");

            var read = XlsxWorkbook.ReadSpreadsheet(workbook.ToArray());

            Assert.Equal(new[] { "Sheet1", "Sales" }, read.Sheets.Select(x => x.Name));
            Assert.Equal("='Sheet1'!A1&Sales!A1", read["Sales"]["B1"].Formula);
            Assert.Equal("'Sheet1'!$A$1", read.Names["First"]);
            Assert.Equal("list", read["Sales"]["C1"].Type);
            Assert.Contains("x", read["Sales"]["C1"].Meta.ToJsonString());
        }

        /// <summary>
        /// Tests that a formula shared down a column and across a row reaches every cell with
        /// its references moved, and that newer functions lose their prefixes.
        /// </summary>
        [Fact]
        public void SharedFormulasAreSpreadOut()
        {
            var file = Build("""
                <sheetData>
                  <row r="1"><c r="D1"><v>1</v></c></row>
                  <row r="2"><c r="A2"><v>1</v></c><c r="B2"><f t="shared" ref="B2:B3" si="0">A2*2+$A$1+SUM(A:A)</f><v>2</v></c>
                    <c r="D2"><f t="shared" ref="D2:E2" si="1">D1+1</f><v>2</v></c><c r="E2"><f t="shared" si="1"/><v>1</v></c></row>
                  <row r="3"><c r="B3"><f t="shared" si="0"/><v>4</v></c></row>
                  <row r="4"><c r="C4"><f>_xlfn.XLOOKUP(1,A:A,B:B)</f><v>2</v></c><c r="D4"><f t="dataTable" ref="D4" dt2D="0" dtr="0" r1="A1"/><v>9</v></c></row>
                </sheetData>
                """);

            var sheet = XlsxWorkbook.ReadSpreadsheet(file)["Data"];

            Assert.Equal("=A2*2+$A$1+SUM(A:A)", sheet["B2"].Formula);
            Assert.Equal("=A3*2+$A$1+SUM(A:A)", sheet["B3"].Formula);
            Assert.Equal(4d, sheet["B3"].Result);
            Assert.Equal("=E1+1", sheet["E2"].Formula);
            Assert.Equal("=XLOOKUP(1,A:A,B:B)", sheet["C4"].Formula);
            Assert.Null(sheet["D4"].Formula);
            Assert.Equal(9d, sheet["D4"].Value);
        }

        /// <summary>
        /// Tests inline strings, dates written as text, flags, errors and cells that leave out
        /// their reference.
        /// </summary>
        [Fact]
        public void CellsWithoutReferencesAndInlineValuesAreRead()
        {
            var file = Build("""
                <sheetData>
                  <row r="1"><c t="inlineStr"><is><t>first</t></is></c><c t="d"><v>2026-10-20T13:45:00</v></c><c t="b"><v>1</v></c></row>
                  <row><c t="e"><v>#DIV/0!</v></c><c t="str"><f>"x"&amp;"y"</f><v>xy</v></c></row>
                </sheetData>
                """);

            var sheet = XlsxWorkbook.ReadSpreadsheet(file)["Data"];

            Assert.Equal("first", sheet.GetValue("A1"));
            Assert.Equal(SpreadsheetDate.ToSerial(new DateTime(2026, 10, 20, 13, 45, 0)), (double)sheet.GetValue("B1"), 6);
            Assert.Equal("yyyy-mm-dd hh:mm", sheet["B1"].Style.NumberFormat);
            Assert.Equal(true, sheet.GetValue("C1"));
            Assert.Equal("#DIV/0!", sheet.GetValue("A2"));
            Assert.Equal("=\"x\"&\"y\"", sheet["B2"].Formula);
            Assert.Equal("xy", sheet["B2"].Result);
        }

        /// <summary>
        /// Tests colors given by theme, by the indexed palette and by value, with tints.
        /// </summary>
        [Fact]
        public void ColorsAreResolved()
        {
            var styles = $"""
                <styleSheet xmlns="{Main}">
                  <fonts count="3">
                    <font><sz val="11"/><color theme="1"/><name val="Calibri"/></font>
                    <font><sz val="11"/><color theme="4" tint="0.25"/><name val="Calibri"/></font>
                    <font><b/><sz val="12"/><color rgb="FF00B050"/><name val="Calibri"/></font>
                  </fonts>
                  <fills count="3">
                    <fill><patternFill patternType="none"/></fill>
                    <fill><patternFill patternType="gray125"/></fill>
                    <fill><patternFill patternType="solid"><fgColor indexed="2" tint="-0.25"/></patternFill></fill>
                  </fills>
                  <borders count="2">
                    <border><left/><right/><top/><bottom/></border>
                    <border><left style="hair"><color auto="1"/></left><bottom style="mediumDashDot"><color theme="4"/></bottom></border>
                  </borders>
                  <cellXfs count="4">
                    <xf numFmtId="0" fontId="0" fillId="0" borderId="0"/>
                    <xf numFmtId="0" fontId="1" fillId="0" borderId="0"/>
                    <xf numFmtId="14" fontId="0" fillId="2" borderId="1"/>
                    <xf numFmtId="0" fontId="2" fillId="1" borderId="0"><alignment horizontal="centerContinuous" vertical="center"/></xf>
                  </cellXfs>
                </styleSheet>
                """;

            var theme = """
                <a:theme xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"><a:themeElements><a:clrScheme name="Test">
                  <a:dk1><a:sysClr val="windowText" lastClr="000000"/></a:dk1><a:lt1><a:sysClr val="window" lastClr="FFFFFF"/></a:lt1>
                  <a:dk2><a:srgbClr val="44546A"/></a:dk2><a:lt2><a:srgbClr val="E7E6E6"/></a:lt2><a:accent1><a:srgbClr val="808080"/></a:accent1>
                </a:clrScheme></a:themeElements></a:theme>
                """;

            var file = Build("""<sheetData><row r="1"><c r="A1" s="1"><v>1</v></c><c r="B1" s="2"><v>46315</v></c><c r="C1" s="3"><v>3</v></c><c r="D1"><v>4</v></c><c r="E1" s="1"><v>5</v></c></row></sheetData>""",
                ("xl/styles.xml", styles), ("xl/theme/theme1.xml", theme));

            var sheet = XlsxWorkbook.ReadSpreadsheet(file)["Data"];

            Assert.Equal("#a0a0a0", sheet["A1"].Style.Color);
            Assert.Null(sheet["A1"].Style.Font);
            Assert.Equal("#bf0000", sheet["B1"].Style.Fill);
            Assert.Equal("yyyy-mm-dd", sheet["B1"].Style.NumberFormat);
            Assert.Equal("thin", sheet["B1"].Style.BorderLeft);
            Assert.Equal("dashed #808080", sheet["B1"].Style.BorderBottom);
            Assert.Equal("#00b050", sheet["C1"].Style.Color);
            Assert.True(sheet["C1"].Style.Bold);
            Assert.Equal(12, sheet["C1"].Style.Size);
            Assert.Null(sheet["C1"].Style.Fill);
            Assert.Equal(("center", "middle"), (sheet["C1"].Style.Align, sheet["C1"].Style.VerticalAlign));
            Assert.Null(sheet["D1"].Style);

            // every cell owns its style, so changing one never changes another
            Assert.NotSame(sheet["A1"].Style, sheet["E1"].Style);
        }

        /// <summary>
        /// Tests that a thread becomes one note with its replies and replaces the placeholder
        /// Excel writes for older versions, and that a note loses the author Excel puts in front.
        /// </summary>
        [Fact]
        public void NotesAndThreadsAreRead()
        {
            var comments = $"""
                <comments xmlns="{Main}"><authors><author>tc=1</author><author>Anna</author></authors><commentList>
                  <comment ref="A1" authorId="0"><text><t>[Threaded comment] Your version of Excel ...</t></text></comment>
                  <comment ref="B1" authorId="1"><text><r><rPr><b/></rPr><t>Anna:</t></r><r><t xml:space="preserve">
                Plain note</t></r></text></comment>
                </commentList></comments>
                """;

            var threads = """
                <ThreadedComments xmlns="http://schemas.microsoft.com/office/spreadsheetml/2018/threadedcomments">
                  <threadedComment ref="A1" personId="{P1}" id="{T1}"><text>Check this</text></threadedComment>
                  <threadedComment ref="A1" personId="{P2}" id="{T2}" parentId="{T1}"><text>Done</text></threadedComment>
                </ThreadedComments>
                """;

            var persons = """
                <personList xmlns="http://schemas.microsoft.com/office/spreadsheetml/2018/threadedcomments">
                  <person displayName="Anna" id="{P1}"/><person displayName="Ben" id="{P2}"/>
                </personList>
                """;

            var file = Build("<sheetData/>",
                ("xl/worksheets/_rels/sheet1.xml.rels", Relationships(
                    ("rId1", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/comments", "../comments1.xml", false),
                    ("rId2", "http://schemas.microsoft.com/office/2017/10/relationships/threadedComment", "../threadedComments/threadedComment1.xml", false))),
                ("xl/comments1.xml", comments),
                ("xl/threadedComments/threadedComment1.xml", threads),
                ("xl/persons/person.xml", persons));

            var sheet = XlsxWorkbook.ReadSpreadsheet(file)["Data"];

            Assert.Equal("Check this\nBen: Done", sheet["A1"].Comment);
            Assert.Equal("Anna", sheet["A1"].CommentAuthor);
            Assert.Equal("Plain note", sheet["B1"].Comment);
            Assert.Equal("Anna", sheet["B1"].CommentAuthor);
        }

        /// <summary>
        /// Tests lists written out, taken from another sheet in the form of the extension Excel
        /// uses for that, and taken from a named range.
        /// </summary>
        [Fact]
        public void ListsAreResolved()
        {
            var data = """
                <sheetData><row r="2"><c r="B2" t="inlineStr"><is><t>Red</t></is></c></row></sheetData>
                <dataValidations count="2">
                  <dataValidation type="list" sqref="C2"><formula1>Colors</formula1></dataValidation>
                  <dataValidation type="list" sqref="D2:D3 F2"><formula1>"Yes,No"</formula1></dataValidation>
                </dataValidations>
                <extLst><ext uri="{CCE6A557-97BC-4b89-ADB6-D9C93CAAB3DF}" xmlns:x14="http://schemas.microsoft.com/office/spreadsheetml/2009/9/main">
                  <x14:dataValidations count="1" xmlns:xm="http://schemas.microsoft.com/office/excel/2006/main">
                    <x14:dataValidation type="list"><x14:formula1><xm:f>Options!$A$1:$A$3</xm:f></x14:formula1><xm:sqref>B2:B3</xm:sqref></x14:dataValidation>
                  </x14:dataValidations>
                </ext></extLst>
                """;

            var options = $"""<worksheet xmlns="{Main}"><sheetData><row r="1"><c r="A1" t="inlineStr"><is><t>Red</t></is></c></row><row r="2"><c r="A2" t="inlineStr"><is><t>Green</t></is></c></row><row r="3"><c r="A3" t="inlineStr"><is><t>Red</t></is></c></row></sheetData></worksheet>""";

            var workbook = $"""
                <workbook xmlns="{Main}" xmlns:r="{R}"><sheets><sheet name="Data" sheetId="1" r:id="rId1"/><sheet name="Options" sheetId="2" r:id="rId9"/></sheets>
                <definedNames><definedName name="Colors">Options!$A$1:$A$2</definedName><definedName name="_xlnm.Print_Area" localSheetId="0">Data!$A$1:$B$2</definedName></definedNames></workbook>
                """;

            var file = Build(data,
                ("xl/workbook.xml", workbook),
                ("xl/_rels/workbook.xml.rels", Relationships(
                    ("rId1", R + "/worksheet", "worksheets/sheet1.xml", false),
                    ("rId9", R + "/worksheet", "worksheets/sheet2.xml", false))),
                ("xl/worksheets/sheet2.xml", options));

            var read = XlsxWorkbook.ReadSpreadsheet(file);
            var sheet = read["Data"];

            string[] Options(string reference) => [.. sheet[reference].Meta["options"].AsArray().Select(o => (string)o)];

            Assert.Equal(new[] { "Red", "Green" }, Options("B2"));
            Assert.Equal("Red", sheet.GetValue("B2"));
            Assert.Equal(new[] { "Red", "Green" }, Options("B3"));
            Assert.Equal(new[] { "Red", "Green" }, Options("C2"));
            Assert.Equal(new[] { "Yes", "No" }, Options("D3"));
            Assert.Equal(new[] { "Yes", "No" }, Options("F2"));
            Assert.Equal("list", sheet["F2"].Type);
            Assert.Equal(new[] { "Colors" }, read.Names.Keys);
        }

        /// <summary>
        /// Tests that only web and mail addresses become link cells.
        /// </summary>
        [Fact]
        public void OnlySafeLinksAreKept()
        {
            var data = """
                <sheetData><row r="1">
                  <c r="A1" t="inlineStr"><is><t>Site</t></is></c><c r="B1" t="inlineStr"><is><t>Evil</t></is></c><c r="C1" t="inlineStr"><is><t>Jump</t></is></c>
                </row></sheetData>
                <hyperlinks><hyperlink ref="A1" r:id="rId1"/><hyperlink ref="B1" r:id="rId2"/><hyperlink ref="C1" location="Data!A1"/><hyperlink ref="D1" r:id="rId3" display="Mail"/></hyperlinks>
                """;

            var file = Build(data, ("xl/worksheets/_rels/sheet1.xml.rels", Relationships(
                ("rId1", R + "/hyperlink", "https://example.org/", true),
                ("rId2", R + "/hyperlink", "javascript:alert(1)", true),
                ("rId3", R + "/hyperlink", "mailto:team@example.org", true))));

            var sheet = XlsxWorkbook.ReadSpreadsheet(file)["Data"];

            Assert.Equal("link", sheet["A1"].Type);
            Assert.Equal("Site", (string)((JsonObject)sheet["A1"].Value)["text"]);
            Assert.Null(sheet["B1"].Type);
            Assert.Equal("Evil", sheet.GetValue("B1"));
            Assert.Null(sheet["C1"].Type);
            Assert.Equal("mailto:team@example.org", (string)((JsonObject)sheet["D1"].Value)["href"]);
            Assert.Equal("Mail", (string)((JsonObject)sheet["D1"].Value)["text"]);
        }

        /// <summary>
        /// Tests that a workbook in the strict variant of the format, with its own namespaces, is read.
        /// </summary>
        [Fact]
        public void StrictWorkbooksAreRead()
        {
            const string strict = "http://purl.oclc.org/ooxml/spreadsheetml/main";
            const string strictRelationships = "http://purl.oclc.org/ooxml/officeDocument/relationships";

            var file = Zip(
                ("_rels/.rels", Relationships(("rId1", strictRelationships + "/officeDocument", "xl/workbook.xml", false))),
                ("xl/workbook.xml", $"""<workbook xmlns="{strict}" xmlns:r="{strictRelationships}"><sheets><sheet name="Strict" sheetId="1" r:id="rId1"/></sheets></workbook>"""),
                ("xl/_rels/workbook.xml.rels", Relationships(("rId1", strictRelationships + "/worksheet", "worksheets/sheet1.xml", false))),
                ("xl/worksheets/sheet1.xml", $"""<worksheet xmlns="{strict}"><sheetData><row r="1"><c r="A1"><v>5</v></c></row></sheetData></worksheet>"""));

            Assert.Equal(5d, XlsxWorkbook.ReadSpreadsheet(file)["Strict"].GetValue("A1"));
        }

        /// <summary>
        /// Tests that a stream that cannot seek, such as an upload, is read.
        /// </summary>
        [Fact]
        public void StreamsThatCannotSeekAreRead()
        {
            var packed = new MemoryStream();

            using (var gzip = new GZipStream(packed, CompressionMode.Compress, leaveOpen: true))
            {
                gzip.Write(Build("""<sheetData><row r="1"><c r="A1"><v>7</v></c></row></sheetData>"""));
            }

            packed.Position = 0;

            using var upload = new GZipStream(packed, CompressionMode.Decompress);

            Assert.False(upload.CanSeek);
            Assert.Equal(7d, XlsxWorkbook.ReadSpreadsheet(upload)["Data"].GetValue("A1"));
        }

        /// <summary>
        /// Tests that files which are no workbook, or which are hostile, are refused with an
        /// error the caller can show.
        /// </summary>
        [Fact]
        public void HostileFilesAreRefused()
        {
            var compound = new byte[512];
            new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }.CopyTo(compound, 0);

            var entity = Build("""<sheetData><row r="1"><c r="A1" t="inlineStr"><is><t>&x;</t></is></c></row></sheetData>""",
                ("xl/worksheets/sheet1.xml", $"""<!DOCTYPE worksheet [<!ENTITY x "boom">]><worksheet xmlns="{Main}"><sheetData/></worksheet>"""));

            var broken = Build("<sheetData><row>");

            var error = Assert.Throws<InvalidDataException>(() => XlsxWorkbook.ReadSpreadsheet(Encoding.UTF8.GetBytes("no workbook")));
            Assert.Contains(".xlsx", error.Message);
            Assert.Contains("password", Assert.Throws<InvalidDataException>(() => XlsxWorkbook.ReadSpreadsheet(compound)).Message);
            Assert.Throws<InvalidDataException>(() => XlsxWorkbook.ReadSpreadsheet(entity));
            Assert.Throws<InvalidDataException>(() => XlsxWorkbook.ReadSpreadsheet(broken));
            Assert.Throws<ArgumentNullException>(() => XlsxWorkbook.ReadSpreadsheet((byte[])null));
        }

        /// <summary>
        /// Tests that the unpacked size and the number of cells are limited.
        /// </summary>
        [Fact]
        public void LimitsAreEnforced()
        {
            var cells = Build("""<sheetData><row r="1"><c r="A1"><v>1</v></c><c r="B1"><v>2</v></c><c r="C1"><v>3</v></c></row></sheetData>""");

            // a part that packs small but unpacks large, as a zip bomb does
            var bomb = Build($"<sheetData/><extLst>{new string(' ', 200000)}</extLst>");

            Assert.Equal(3, XlsxReader.Read(new MemoryStream(cells), 100000, 3)["Data"].EnumerateCells().Count());
            Assert.Contains("cells", Assert.Throws<InvalidDataException>(() => XlsxReader.Read(new MemoryStream(cells), 100000, 2)).Message);
            Assert.True(bomb.Length < 20000);
            Assert.Contains("unpacks", Assert.Throws<InvalidDataException>(() => XlsxReader.Read(new MemoryStream(bomb), 100000, 10)).Message);
            Assert.Contains("larger", Assert.Throws<InvalidDataException>(() => XlsxReader.Read(new MemoryStream(bomb), 100, 10)).Message);
        }

        /// <summary>
        /// Builds a workbook with one sheet named "Data" whose content is given; further parts
        /// replace or add to the skeleton.
        /// </summary>
        /// <param name="sheet">The content of the worksheet element.</param>
        /// <param name="parts">Further parts.</param>
        /// <returns>The package.</returns>
        private static byte[] Build(string sheet, params (string Path, string Content)[] parts)
        {
            var all = new Dictionary<string, string>
            {
                ["_rels/.rels"] = Relationships(("rId1", R + "/officeDocument", "xl/workbook.xml", false)),
                ["xl/workbook.xml"] = $"""<workbook xmlns="{Main}" xmlns:r="{R}"><sheets><sheet name="Data" sheetId="1" r:id="rId1"/></sheets></workbook>""",
                ["xl/_rels/workbook.xml.rels"] = Relationships(
                    ("rId1", R + "/worksheet", "worksheets/sheet1.xml", false),
                    ("rId2", R + "/styles", "styles.xml", false),
                    ("rId3", R + "/theme", "theme/theme1.xml", false),
                    ("rId4", "http://schemas.microsoft.com/office/2017/10/relationships/person", "persons/person.xml", false)),
                ["xl/worksheets/sheet1.xml"] = $"""<worksheet xmlns="{Main}" xmlns:r="{R}">{sheet}</worksheet>"""
            };

            foreach (var (path, content) in parts)
            {
                all[path] = content;
            }

            return Zip([.. all.Select(x => (x.Key, x.Value))]);
        }

        /// <summary>
        /// Packs parts into an archive.
        /// </summary>
        /// <param name="parts">The parts.</param>
        /// <returns>The archive.</returns>
        private static byte[] Zip(params (string Path, string Content)[] parts)
        {
            var stream = new MemoryStream();

            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var (path, content) in parts)
                {
                    using var writer = new StreamWriter(archive.CreateEntry(path).Open(), new UTF8Encoding(false));
                    writer.Write(content);
                }
            }

            return stream.ToArray();
        }

        /// <summary>
        /// Writes a relationships part.
        /// </summary>
        /// <param name="relationships">The relationships.</param>
        /// <returns>The XML.</returns>
        private static string Relationships(params (string Id, string Type, string Target, bool External)[] relationships)
        {
            var items = relationships.Select(r => $"""<Relationship Id="{r.Id}" Type="{r.Type}" Target="{r.Target}"{(r.External ? " TargetMode=\"External\"" : "")}/>""");

            return $"""<Relationships xmlns="{Package}">{string.Concat(items)}</Relationships>""";
        }
    }
}
