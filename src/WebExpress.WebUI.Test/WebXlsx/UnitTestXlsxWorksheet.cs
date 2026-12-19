using System.Xml.Linq;
using WebExpress.WebUI.WebXlsx;

namespace WebExpress.WebUI.Test.WebXlsx
{
    /// <summary>
    /// Tests the features of a worksheet: layout, view, links, notes, validations,
    /// conditional formats, filters, print settings and protection.
    /// </summary>
    public class UnitTestXlsxWorksheet
    {
        private static readonly XNamespace Main = XlsxInspector.Main;

        /// <summary>
        /// Tests that column widths, row heights, hidden and grouped rows and columns are written.
        /// </summary>
        [Fact]
        public void RowsAndColumnsAreWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.Column("A").Width = 20;
            sheet.Column("B").Width = 20;
            sheet.Column("C").Hidden = true;
            sheet.Row(0).Height = 30;
            sheet.GroupRows(2, 4, collapsed: true);
            sheet.GroupColumns(4, 5);

            var xml = new XlsxInspector(workbook.ToArray()).Sheet();
            var cols = xml.Descendants(Main + "col").ToList();
            var rows = xml.Descendants(Main + "row").ToDictionary(x => (string)x.Attribute("r"));

            Assert.Equal("1", (string)cols[0].Attribute("min"));
            Assert.Equal("2", (string)cols[0].Attribute("max"));
            Assert.Equal("20.7109375", (string)cols[0].Attribute("width"));
            Assert.Equal("1", (string)cols[1].Attribute("hidden"));
            Assert.Equal("1", (string)cols[2].Attribute("outlineLevel"));
            Assert.Equal("30", (string)rows["1"].Attribute("ht"));
            Assert.Equal("1", (string)rows["3"].Attribute("hidden"));
            Assert.Equal("1", (string)rows["3"].Attribute("outlineLevel"));
            Assert.Equal("1", (string)rows["6"].Attribute("collapsed"));
            Assert.Equal("1", (string)xml.Descendants(Main + "sheetFormatPr").Single().Attribute("outlineLevelRow"));
        }

        /// <summary>
        /// Tests that merges are written and overlapping ones refused.
        /// </summary>
        [Fact]
        public void MergesAreWrittenAndChecked()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.Range("A1:C1").Merge();
            sheet.Merge("A1:C1");

            Assert.Throws<InvalidOperationException>(() => sheet.Merge("B1:B2"));

            var merges = new XlsxInspector(workbook.ToArray()).Sheet().Descendants(Main + "mergeCell").ToList();
            Assert.Equal("A1:C1", (string)merges.Single().Attribute("ref"));
        }

        /// <summary>
        /// Tests that frozen panes, zoom and grid settings reach the sheet view.
        /// </summary>
        [Fact]
        public void ViewIsWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet().Freeze(1, 2);
            sheet.View.Zoom = 85;
            sheet.View.ShowGridLines = false;
            sheet.View.ActiveCell = "D5";
            sheet.TabColor = "#ff0000";

            var xml = new XlsxInspector(workbook.ToArray()).Sheet();
            var view = xml.Descendants(Main + "sheetView").Single();
            var pane = view.Element(Main + "pane");

            Assert.Equal("85", (string)view.Attribute("zoomScale"));
            Assert.Equal("0", (string)view.Attribute("showGridLines"));
            Assert.Equal("2", (string)pane.Attribute("xSplit"));
            Assert.Equal("1", (string)pane.Attribute("ySplit"));
            Assert.Equal("C2", (string)pane.Attribute("topLeftCell"));
            Assert.Equal("frozen", (string)pane.Attribute("state"));
            Assert.Equal("D5", (string)view.Element(Main + "selection").Attribute("activeCell"));
            Assert.Equal("FFFF0000", (string)xml.Descendants(Main + "tabColor").Single().Attribute("rgb"));
        }

        /// <summary>
        /// Tests that external links go through relationships, internal ones stay inline, and
        /// unsafe schemes are refused.
        /// </summary>
        [Fact]
        public void HyperlinksAreWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet("Links");
            workbook.AddWorksheet("Target");
            sheet.AddHyperlink("A1", "https://example.org/?a=1&b=2", "Example", "Open");
            sheet.AddInternalLink("A2", "'Target'!B2", "Jump");
            sheet.AddHyperlink("A3", "mailto:team@example.org");

            Assert.Throws<ArgumentException>(() => sheet.AddHyperlink("A4", "javascript:alert(1)"));
            Assert.Throws<ArgumentException>(() => sheet.AddHyperlink("A4", "file://server/share/x.xlsx"));
            Assert.Throws<ArgumentException>(() => sheet.AddHyperlink("A4", "/relative"));

            var xlsx = new XlsxInspector(workbook.ToArray());
            var links = xlsx.Sheet().Descendants(Main + "hyperlink").ToList();
            var rels = xlsx.Relationships("xl/worksheets/sheet1.xml");
            var id = (string)links[0].Attribute(XlsxInspector.R + "id");

            Assert.Equal("https://example.org/?a=1&b=2", rels[id].Target);
            Assert.True(rels[id].External);
            Assert.Equal("Open", (string)links[0].Attribute("tooltip"));
            Assert.Equal("'Target'!B2", (string)links[1].Attribute("location"));
            Assert.Equal("Example", xlsx.Text("A1"));
            Assert.Equal("mailto:team@example.org", xlsx.Text("A3"));
        }

        /// <summary>
        /// Tests that notes get their comment part and the VML boxes Excel needs to show them.
        /// </summary>
        [Fact]
        public void CommentsAreWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.AddComment("B2", "Check this", "Anna");
            sheet.AddComment("A1", "Second", "Ben").Visible = true;

            var xlsx = new XlsxInspector(workbook.ToArray());
            var comments = xlsx.Xml("xl/comments1.xml").Descendants(Main + "comment").ToList();
            var vml = xlsx.Xml("xl/drawings/vmlDrawing1.vml");
            XNamespace x = "urn:schemas-microsoft-com:office:excel";

            Assert.Equal(new[] { "A1", "B2" }, comments.Select(c => (string)c.Attribute("ref")));
            Assert.Equal(2, xlsx.Xml("xl/comments1.xml").Descendants(Main + "author").Count());
            Assert.Equal(2, vml.Descendants(x + "ClientData").Count());
            Assert.Single(vml.Descendants(x + "Visible"));
            Assert.NotNull(xlsx.Sheet().Descendants(Main + "legacyDrawing").SingleOrDefault());
        }

        /// <summary>
        /// Tests that validations are written with their formulas and refuse lists Excel cannot hold.
        /// </summary>
        [Fact]
        public void DataValidationsAreWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.AddDataValidation(XlsxDataValidation.List("A2:A100", "Open", "Done").WithErrorMessage("Status", "Pick a status"));
            sheet.AddDataValidation(XlsxDataValidation.Whole("B2:B100", XlsxDataValidationOperator.Between, 1, 10));
            sheet.AddDataValidation(XlsxDataValidation.Date("C2:C100", XlsxDataValidationOperator.GreaterThan, new DateOnly(2026, 1, 1)));

            Assert.Throws<ArgumentException>(() => XlsxDataValidation.List("A1", "a,b"));
            Assert.Throws<ArgumentException>(() => XlsxDataValidation.List("A1", Enumerable.Range(0, 100).Select(i => "item" + i)));
            Assert.Throws<ArgumentException>(() => XlsxDataValidation.Whole("A1", XlsxDataValidationOperator.Between, 1));

            var validations = new XlsxInspector(workbook.ToArray()).Sheet().Descendants(Main + "dataValidation").ToList();

            Assert.Equal("list", (string)validations[0].Attribute("type"));
            Assert.Equal("\"Open,Done\"", validations[0].Element(Main + "formula1").Value);
            Assert.Equal("Pick a status", (string)validations[0].Attribute("error"));
            Assert.Null(validations[1].Attribute("operator"));
            Assert.Equal("10", validations[1].Element(Main + "formula2").Value);
            Assert.Equal("greaterThan", (string)validations[2].Attribute("operator"));
            Assert.Equal("DATE(2026,1,1)", validations[2].Element(Main + "formula1").Value);
        }

        /// <summary>
        /// Tests that conditional formats get ascending priorities, differential formats and the
        /// formulas Excel expects for text and date rules.
        /// </summary>
        [Fact]
        public void ConditionalFormatsAreWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.AddConditionalFormat("B2:B20",
                XlsxConditionalRule.CellIs(XlsxConditionalOperator.GreaterThan, XlsxDifferentialStyle.LightRed, "100"),
                XlsxConditionalRule.ContainsText("err\"or", XlsxDifferentialStyle.LightYellow));
            sheet.AddConditionalFormat("C2:C20", XlsxConditionalRule.ColorScale("#f8696b", "#ffeb84", "#63be7b"));
            sheet.AddConditionalFormat("D2:D20", XlsxConditionalRule.DataBar("#638ec6"));
            sheet.AddConditionalFormat("E2:E20", XlsxConditionalRule.Icons(XlsxIconSetType.ThreeTrafficLights1));
            sheet.AddConditionalFormat("F2:F20", XlsxConditionalRule.DateIn(XlsxTimePeriod.Today, XlsxDifferentialStyle.LightGreen));
            sheet.AddConditionalFormat("G2:G20", XlsxConditionalRule.Top(10, XlsxDifferentialStyle.LightGreen, percent: true));

            Assert.Throws<ArgumentException>(() => XlsxConditionalRule.Icons(XlsxIconSetType.FiveArrows, XlsxConditionalThreshold.Min));

            var xlsx = new XlsxInspector(workbook.ToArray());
            var rules = xlsx.Sheet().Descendants(Main + "cfRule").ToList();

            Assert.Equal(new[] { "1", "2", "3", "4", "5", "6", "7" }, rules.Select(x => (string)x.Attribute("priority")));
            Assert.Equal("cellIs", (string)rules[0].Attribute("type"));
            Assert.Equal("NOT(ISERROR(SEARCH(\"err\"\"or\",B2)))", rules[1].Element(Main + "formula").Value);
            Assert.Equal(3, rules[2].Descendants(Main + "cfvo").Count());
            Assert.Equal("3TrafficLights1", (string)rules[4].Element(Main + "iconSet").Attribute("iconSet"));
            Assert.Equal("FLOOR(F2,1)=TODAY()", rules[5].Element(Main + "formula").Value);
            Assert.Equal("1", (string)rules[6].Attribute("percent"));
            Assert.Equal(3, xlsx.Xml("xl/styles.xml").Descendants(Main + "dxf").Count());
        }

        /// <summary>
        /// Tests that an auto filter is written and the rows it excludes are hidden, because
        /// Excel does not apply filters when it opens a file.
        /// </summary>
        [Fact]
        public void AutoFilterHidesExcludedRows()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.SetData(
            [
                ["Name", "Status", "Amount"],
                ["A", "Open", 10],
                ["B", "Done", 20],
                ["C", "Open", 30],
                ["D", "Open", 40]
            ]);
            sheet.AutoFilter = new XlsxAutoFilter("A1:C5")
                .FilterValues(1, "Open")
                .FilterCustom(2, XlsxFilterOperator.GreaterThan, "15");

            var xml = new XlsxInspector(workbook.ToArray()).Sheet();
            var hidden = xml.Descendants(Main + "row").Where(x => (string)x.Attribute("hidden") == "1").Select(x => (string)x.Attribute("r"));

            Assert.Equal(new[] { "2", "3" }, hidden);
            Assert.Equal("1", (string)xml.Descendants(Main + "sheetPr").Single().Attribute("filterMode"));
            Assert.Equal("A1:C5", (string)xml.Descendants(Main + "autoFilter").Single().Attribute("ref"));
            Assert.Equal("greaterThan", (string)xml.Descendants(Main + "customFilter").Single().Attribute("operator"));
        }

        /// <summary>
        /// Tests that print settings, headers and page breaks are written.
        /// </summary>
        [Fact]
        public void PrintSettingsAreWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            var setup = sheet.PageSetup;
            setup.Orientation = XlsxPageOrientation.Landscape;
            setup.PaperSize = XlsxPaperSize.A4;
            setup.FitToPages(1, 0);
            setup.PrintGridLines = true;
            setup.Margins = XlsxPageMargins.FromMillimeters(25.4, 25.4, 25.4, 25.4);
            setup.HeaderFooter.OddHeader = XlsxHeaderFooter.Compose(center: XlsxHeaderFooter.Literal("R&D"));
            setup.HeaderFooter.OddFooter = XlsxHeaderFooter.Compose(right: $"Page {XlsxHeaderFooter.PageNumber} of {XlsxHeaderFooter.PageCount}");
            setup.RowBreaks.Add(40);

            var xml = new XlsxInspector(workbook.ToArray()).Sheet();
            var page = xml.Descendants(Main + "pageSetup").Single();

            Assert.Equal("landscape", (string)page.Attribute("orientation"));
            Assert.Equal("9", (string)page.Attribute("paperSize"));
            Assert.Equal("0", (string)page.Attribute("fitToHeight"));
            Assert.Equal("1", (string)xml.Descendants(Main + "pageSetUpPr").Single().Attribute("fitToPage"));
            Assert.Equal("1", (string)xml.Descendants(Main + "pageMargins").Single().Attribute("left"));
            Assert.Equal("&CR&&D", xml.Descendants(Main + "oddHeader").Single().Value);
            Assert.Equal("&RPage &P of &N", xml.Descendants(Main + "oddFooter").Single().Value);
            Assert.Equal("40", (string)xml.Descendants(Main + "brk").Single().Attribute("id"));
        }

        /// <summary>
        /// Tests that sheet protection hashes its password and writes the permissions inverted,
        /// as the format names what is locked.
        /// </summary>
        [Fact]
        public void SheetProtectionIsWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            var protection = sheet.Protect("pw");
            protection.AllowFormatCells = true;
            protection.AllowSelectLockedCells = false;
            sheet["A1"].Style = XlsxStyle.Default.WithLocked(false);

            var xml = new XlsxInspector(workbook.ToArray()).Sheet().Descendants(Main + "sheetProtection").Single();

            Assert.Equal("1", (string)xml.Attribute("sheet"));
            Assert.Equal("0", (string)xml.Attribute("formatCells"));
            Assert.Equal("1", (string)xml.Attribute("selectLockedCells"));
            Assert.Equal("1", (string)xml.Attribute("objects"));
            Assert.Null(xml.Attribute("formatRows"));
            Assert.Equal(
                (string)xml.Attribute("hashValue"),
                UnitTestXlsxWorkbook.Hash("pw", Convert.FromBase64String((string)xml.Attribute("saltValue")), (int)xml.Attribute("spinCount")));
        }

        /// <summary>
        /// Tests that the column width estimate follows the longest text.
        /// </summary>
        [Fact]
        public void AutoFitWidensToContent()
        {
            var sheet = new XlsxWorkbook().AddWorksheet();
            sheet["A1"].Value = "short";
            sheet["A2"].Value = "a considerably longer text";
            sheet["B1"].Value = "x";

            sheet.AutoFitColumns();

            Assert.True(sheet.Column(0).Width > 25);
            Assert.Equal(4, sheet.Column(1).Width);
        }
    }
}
