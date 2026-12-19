using System.Xml.Linq;
using WebExpress.WebUI.WebXlsx;
using WebExpress.WebUI.WebSpreadsheet;

namespace WebExpress.WebUI.Test.WebXlsx
{
    /// <summary>
    /// Tests the conversion of the spreadsheet control's model into a workbook.
    /// </summary>
    public class UnitTestXlsxSpreadsheet
    {
        private static readonly XNamespace Main = XlsxInspector.Main;

        /// <summary>
        /// Tests that values, formulas, formats, layout and notes of the control reach the file.
        /// </summary>
        [Fact]
        public void SpreadsheetIsConverted()
        {
            var spreadsheet = new SpreadsheetWorkbook();
            var plan = spreadsheet.AddSheet("Plan", 20, 5);
            plan.SetData([["Item", "Amount"], ["Rent", 1200], ["Total", "=SUM(B2:B2)"]]);
            plan.Format("A1:B1", s => { s.Bold = true; s.Fill = "#ffeb9c"; s.BorderBottom = "thick #ff0000"; s.Align = "center"; });
            plan.Merge("A5:B5");
            plan.Freeze(1);
            plan.ColumnWidths[0] = 145;
            plan.RowHeights[0] = 40;
            plan["A2"].Comment = "monthly";
            plan["A2"].CommentAuthor = "Anna";
            spreadsheet.DefineName("Rent", "Plan!$B$2");

            var workbook = XlsxWorkbook.FromSpreadsheet(spreadsheet);
            var sheet = workbook["Plan"];

            Assert.Equal("Item", sheet["A1"].Value);
            Assert.Equal(1200d, sheet["B2"].Value);
            Assert.Equal("SUM(B2:B2)", sheet["B3"].Formula);
            Assert.True(sheet["A1"].Style.Font.Bold);
            Assert.Equal("FFEB9C", sheet["A1"].Style.Fill.Foreground?.Rgb);
            Assert.Equal(XlsxBorderStyle.Thick, sheet["A1"].Style.Border.Bottom.Style);
            Assert.Equal(XlsxHorizontalAlignment.Center, sheet["A1"].Style.Alignment.Horizontal);
            Assert.Equal(new[] { "A5:B5" }, sheet.MergedRanges);
            Assert.Equal(1, sheet.View.FrozenRows);
            Assert.Equal(20, sheet.Column(0).Width);
            Assert.Equal(30, sheet.Row(0).Height);
            Assert.Equal("monthly", sheet.Comments.Single().Text);
            Assert.Equal("Rent", workbook.DefinedNames.Single().Name);

            var xlsx = new XlsxInspector(workbook.ToArray());
            Assert.Equal("SUM(B2:B2)", xlsx.Cell("B3").Element(Main + "f").Value);
        }

        /// <summary>
        /// Tests that sheet names Excel would refuse are cleaned and kept unique.
        /// </summary>
        [Fact]
        public void InvalidSheetNamesAreCleaned()
        {
            var spreadsheet = new SpreadsheetWorkbook();
            spreadsheet.Sheets.Add(new SpreadsheetSheet("a/b"));
            spreadsheet.Sheets.Add(new SpreadsheetSheet("a?b"));

            var workbook = XlsxWorkbook.FromSpreadsheet(spreadsheet);

            Assert.Equal(new[] { "a_b", "a_b (2)" }, workbook.Worksheets.Select(x => x.Name));
        }

        /// <summary>
        /// Tests that a name the control accepts but that is longer than Excel allows is cut to a
        /// name Excel accepts too: not ending on an apostrophe, not reserved, no half character.
        /// </summary>
        /// <param name="name">The name in the control.</param>
        /// <param name="expected">The name in the workbook.</param>
        [Theory]
        [InlineData("Quarterly results 123456789012'24", "Quarterly results 123456789012")]
        [InlineData("History" + "''''''''''''''''''''''''" + "x", "Sheet")]
        [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxx\U0001F600", "xxxxxxxxxxxxxxxxxxxxxxxxxxxxxx")]
        public void LongSheetNamesAreCutToValidNames(string name, string expected)
        {
            var spreadsheet = new SpreadsheetWorkbook();
            spreadsheet.Sheets.Add(new SpreadsheetSheet(name));

            var workbook = XlsxWorkbook.FromSpreadsheet(spreadsheet);

            Assert.Equal(expected, workbook.Worksheets.Single().Name);
            Assert.NotEmpty(workbook.ToArray());
        }

        /// <summary>
        /// Tests that a value built in code as a JSON node is written like one read from the
        /// control, whatever number type it holds.
        /// </summary>
        [Fact]
        public void CreatedJsonValuesAreConverted()
        {
            var spreadsheet = new SpreadsheetWorkbook();
            var sheet = spreadsheet.AddSheet("Plan");
            sheet.SetCell(0, 0, new SpreadsheetCell { Value = System.Text.Json.Nodes.JsonValue.Create(1) });
            sheet.SetCell(0, 1, new SpreadsheetCell { Value = System.Text.Json.Nodes.JsonValue.Create(2.5m) });
            sheet.SetCell(0, 2, new SpreadsheetCell { Value = System.Text.Json.Nodes.JsonValue.Create("text") });

            var workbook = XlsxWorkbook.FromSpreadsheet(spreadsheet);

            Assert.Equal(1d, workbook["Plan"]["A1"].Value);
            Assert.Equal(2.5d, workbook["Plan"]["B1"].Value);
            Assert.Equal("text", workbook["Plan"]["C1"].Value);
        }

        /// <summary>
        /// Tests that formulas and defined names follow a sheet whose name was cleaned, even one
        /// further on, while a name that is no sheet, a text and another workbook stay as written.
        /// </summary>
        [Fact]
        public void ReferencesFollowCleanedSheetNames()
        {
            var spreadsheet = new SpreadsheetWorkbook();
            var first = spreadsheet.AddSheet("Summary");
            spreadsheet.AddSheet("History");
            spreadsheet.AddSheet("Sheet");
            spreadsheet.Sheets.Add(new SpreadsheetSheet("Q1/Q2"));
            first.SetData([[
                "=History!A1",
                "='Q1/Q2'!B2+Sheet!C3",
                "=SUM(History:Sheet!A1)",
                "=\"History!A1\"&Summary!A1",
                "=[1]History!A1+'[Book.xlsx]History'!A1"
            ]]);
            spreadsheet.DefineName("Old", "History!$A$1");

            var workbook = XlsxWorkbook.FromSpreadsheet(spreadsheet);
            var summary = workbook["Summary"];

            Assert.Equal(new[] { "Summary", "Sheet", "Sheet (2)", "Q1_Q2" }, workbook.Worksheets.Select(x => x.Name));
            Assert.Equal("'Sheet'!A1", summary["A1"].Formula);
            Assert.Equal("'Q1_Q2'!B2+'Sheet (2)'!C3", summary["B1"].Formula);
            Assert.Equal("SUM('Sheet:Sheet (2)'!A1)", summary["C1"].Formula);
            Assert.Equal("\"History!A1\"&Summary!A1", summary["D1"].Formula);
            Assert.Equal("[1]History!A1+'[Book.xlsx]History'!A1", summary["E1"].Formula);
            Assert.Equal("'Sheet'!$A$1", workbook.DefinedNames.Single().Reference);
        }

        /// <summary>
        /// Tests that a link the control keeps as text and address shows its text in Excel and
        /// opens its address, and that an address Excel should not open stays plain text.
        /// </summary>
        [Fact]
        public void LinkCellsKeepTextAndAddress()
        {
            var spreadsheet = new SpreadsheetWorkbook();
            var sheet = spreadsheet.AddSheet("Links");

            var named = sheet.SetValue("A1", "");
            named.Type = "link";
            named.Value = new System.Text.Json.Nodes.JsonObject { ["text"] = "WebExpress", ["href"] = "https://example.org/" };

            var bare = sheet.SetValue("A2", "https://example.com/");
            bare.Type = "link";

            var unsafeLink = sheet.SetValue("A3", "");
            unsafeLink.Type = "link";
            unsafeLink.Value = new System.Text.Json.Nodes.JsonObject { ["text"] = "Run", ["href"] = "javascript:alert(1)" };

            var xlsx = new XlsxInspector(XlsxWorkbook.FromSpreadsheet(spreadsheet).ToArray());
            var targets = xlsx.Relationships("xl/worksheets/sheet1.xml").Values.Select(x => x.Target).ToList();

            Assert.Equal("WebExpress", xlsx.Text("A1"));
            Assert.Equal("https://example.com/", xlsx.Text("A2"));
            Assert.Equal("Run", xlsx.Text("A3"));
            Assert.Contains("https://example.org/", targets);
            Assert.Contains("https://example.com/", targets);
            Assert.DoesNotContain(targets, x => x.StartsWith("javascript", StringComparison.Ordinal));
        }
    }
}
