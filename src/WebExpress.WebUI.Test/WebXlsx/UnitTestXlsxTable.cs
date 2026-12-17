using System.Xml.Linq;
using WebExpress.WebUI.WebXlsx;

namespace WebExpress.WebUI.Test.WebXlsx
{
    /// <summary>
    /// Tests tables: their part, the heading and totals cells the writer keeps in step, and
    /// the checks Excel would otherwise answer with a repair.
    /// </summary>
    public class UnitTestXlsxTable
    {
        private static readonly XNamespace Main = XlsxInspector.Main;

        /// <summary>
        /// Tests that a table built from rows writes its part, headings and style.
        /// </summary>
        [Fact]
        public void TableIsWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            var table = sheet.AddTable("Sales", "B2", ["Region", "Amount"], [["North", 10], ["South", 20]]);

            var xlsx = new XlsxInspector(workbook.ToArray());
            var part = xlsx.Xml("xl/tables/table1.xml").Root;

            Assert.Equal("B2:C4", table.Range);
            Assert.Equal("Sales", (string)part.Attribute("name"));
            Assert.Equal("B2:C4", (string)part.Attribute("ref"));
            Assert.Equal("B2:C4", (string)part.Element(Main + "autoFilter").Attribute("ref"));
            Assert.Equal(new[] { "Region", "Amount" }, part.Descendants(Main + "tableColumn").Select(x => (string)x.Attribute("name")));
            Assert.Equal("TableStyleMedium2", (string)part.Element(Main + "tableStyleInfo").Attribute("name"));
            Assert.Equal("Region", xlsx.Text("B2"));
            Assert.Single(xlsx.Sheet().Descendants(Main + "tablePart"));
        }

        /// <summary>
        /// Tests that the totals row gets SUBTOTAL formulas and labels, and that calculated
        /// columns are expanded from the shorthand Excel shows.
        /// </summary>
        [Fact]
        public void TotalsAndCalculatedColumnsAreFilled()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.SetData([["Item", "Price", "Qty", "Total"], ["A", 2, 3, null], ["B", 4, 5, null]]);

            var table = new XlsxTable("Orders", "A1:D3") { ShowTotalsRow = true };
            sheet.AddTable(table);
            table.Columns.Add(new XlsxTableColumn("Item") { TotalsRowLabel = "Sum" });
            table.Columns.Add(new XlsxTableColumn("Price"));
            table.Columns.Add(new XlsxTableColumn("Qty") { TotalsRowFunction = XlsxTotalsRowFunction.Sum });
            table.Columns.Add(new XlsxTableColumn("Total") { CalculatedFormula = "[@Price]*[@[Qty]]", TotalsRowFunction = XlsxTotalsRowFunction.Average });

            var xlsx = new XlsxInspector(workbook.ToArray());
            var part = xlsx.Xml("xl/tables/table1.xml").Root;
            var columns = part.Descendants(Main + "tableColumn").ToList();

            Assert.Equal("1", (string)part.Attribute("totalsRowCount"));
            Assert.Equal("A1:D3", (string)part.Element(Main + "autoFilter").Attribute("ref"));
            Assert.Equal("Sum", (string)columns[0].Attribute("totalsRowLabel"));
            Assert.Equal("sum", (string)columns[2].Attribute("totalsRowFunction"));
            Assert.Equal("Orders[[#This Row],[Price]]*Orders[[#This Row],[Qty]]", columns[3].Element(Main + "calculatedColumnFormula").Value);
            Assert.Equal("Orders[[#This Row],[Price]]*Orders[[#This Row],[Qty]]", xlsx.Cell("D2").Element(Main + "f").Value);
            Assert.Equal("SUBTOTAL(109,Orders[[Qty]])", xlsx.Cell("C4").Element(Main + "f").Value);
            Assert.Equal("SUBTOTAL(101,Orders[[Total]])", xlsx.Cell("D4").Element(Main + "f").Value);
            Assert.Equal("Sum", xlsx.Text("A4"));
            Assert.Equal("B", xlsx.Text("A3"));
        }

        /// <summary>
        /// Tests that the totals row is added below the data and removed again, as in Excel,
        /// so that switching it on never takes over a data row.
        /// </summary>
        [Fact]
        public void TotalsRowKeepsDataRows()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            var table = sheet.AddTable("Orders", "A1", ["Item", "Qty"], [["A", 1], ["B", 2]]);
            sheet.AddTable("Below", "A5", ["x"], [[1]]);

            table.ShowTotalsRow = true;
            Assert.Equal("A1:B4", table.Range);

            table.ShowTotalsRow = false;
            Assert.Equal("A1:B3", table.Range);

            table.ShowTotalsRow = true;
            Assert.Equal("B", new XlsxInspector(workbook.ToArray()).Text("A3"));

            var tight = workbook.AddWorksheet();
            tight.AddTable("Upper", "A1", ["x"], [[1]]);
            tight.AddTable("Lower", "A3", ["y"], [[2]]);
            tight.Tables[0].ShowTotalsRow = true;
            Assert.Throws<InvalidOperationException>(() => workbook.ToArray());
        }

        /// <summary>
        /// Tests that a table without described columns takes its headings from the cells and
        /// makes empty or repeated headings unique.
        /// </summary>
        [Fact]
        public void HeadingsAreTakenFromCellsAndMadeUnique()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.SetData([["Name", "name", null], [1, 2, 3]]);
            sheet.AddTable(new XlsxTable("Data", "A1:C2"));

            var xlsx = new XlsxInspector(workbook.ToArray());
            var names = xlsx.Xml("xl/tables/table1.xml").Descendants(Main + "tableColumn").Select(x => (string)x.Attribute("name"));

            Assert.Equal(new[] { "Name", "name2", "Column3" }, names);
            Assert.Equal("Column3", xlsx.Text("C1"));
        }

        /// <summary>
        /// Tests the checks that keep Excel from repairing a table away.
        /// </summary>
        [Fact]
        public void ConflictsAreRefused()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.AddTable(new XlsxTable("First", "A1:B3"));

            Assert.Throws<ArgumentException>(() => new XlsxTable("has space", "A1:B2"));
            Assert.Throws<ArgumentException>(() => new XlsxTable("T1", "A1:B2"));
            Assert.Throws<ArgumentException>(() => new XlsxTable("Wrong", "A1:B2", "one"));
            Assert.Throws<InvalidOperationException>(() => sheet.AddTable(new XlsxTable("Second", "B2:C4")));
            Assert.Throws<InvalidOperationException>(() => workbook.AddWorksheet().AddTable(new XlsxTable("first", "A1:B3")));
            Assert.Throws<InvalidOperationException>(() => workbook.DefineName("First", "1"));

            sheet.Merge("D1:E1");
            sheet.AddTable(new XlsxTable("Merged", "D1:E3"));
            Assert.Throws<InvalidOperationException>(() => workbook.ToArray());
        }

        /// <summary>
        /// Tests that table ids are unique across sheets.
        /// </summary>
        [Fact]
        public void TableIdsAreUniqueAcrossSheets()
        {
            var workbook = new XlsxWorkbook();
            workbook.AddWorksheet().AddTable("A", "A1", ["x"], [[1]]);
            workbook.AddWorksheet().AddTable("B", "A1", ["y"], [[2]]);

            var xlsx = new XlsxInspector(workbook.ToArray());

            Assert.Equal("1", (string)xlsx.Xml("xl/tables/table1.xml").Root.Attribute("id"));
            Assert.Equal("2", (string)xlsx.Xml("xl/tables/table2.xml").Root.Attribute("id"));
        }
    }
}
