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
    }
}
