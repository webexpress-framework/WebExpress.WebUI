using System.Xml.Linq;
using WebExpress.WebUI.WebXlsx;

namespace WebExpress.WebUI.Test.WebXlsx
{
    /// <summary>
    /// Tests how cell values, formulas and formats are stored.
    /// </summary>
    public class UnitTestXlsxCell
    {
        private static readonly XNamespace Main = XlsxInspector.Main;

        /// <summary>
        /// Tests that column letters and references convert both ways within the sheet limits.
        /// </summary>
        [Theory]
        [InlineData(0, "A")]
        [InlineData(25, "Z")]
        [InlineData(26, "AA")]
        [InlineData(16383, "XFD")]
        public void ColumnNamesRoundTrip(int index, string name)
        {
            Assert.Equal(name, XlsxReference.ColumnName(index));
            Assert.Equal(index, XlsxReference.ColumnIndex(name));
        }

        /// <summary>
        /// Tests the reference helpers.
        /// </summary>
        [Fact]
        public void ReferencesAreBuilt()
        {
            Assert.Equal("$B$3", XlsxReference.Cell(2, 1, true));
            Assert.Equal("A1:C3", XlsxReference.Range(2, 2, 0, 0));
            Assert.Equal("'It''s'!$A$1", XlsxReference.Qualify("It's", "$A$1"));
            Assert.Throws<ArgumentOutOfRangeException>(() => XlsxReference.ColumnName(16384));
            Assert.Throws<ArgumentOutOfRangeException>(() => XlsxReference.Cell(1048576, 0));
        }

        /// <summary>
        /// Tests that each kind of value is stored with its cell type.
        /// </summary>
        [Fact]
        public void ValuesAreStoredWithTheirType()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.SetData([["Text", 42, 1.5m, true, XlsxError.DivisionByZero, null, 7L]]);

            var xlsx = new XlsxInspector(workbook.ToArray());

            Assert.Equal("Text", xlsx.Text("A1"));
            Assert.Equal("42", xlsx.Cell("B1").Element(Main + "v").Value);
            Assert.Null(xlsx.Cell("B1").Attribute("t"));
            Assert.Equal("1.5", xlsx.Cell("C1").Element(Main + "v").Value);
            Assert.Equal("b", (string)xlsx.Cell("D1").Attribute("t"));
            Assert.Equal("1", xlsx.Cell("D1").Element(Main + "v").Value);
            Assert.Equal("e", (string)xlsx.Cell("E1").Attribute("t"));
            Assert.Equal("#DIV/0!", xlsx.Cell("E1").Element(Main + "v").Value);
            Assert.Null(xlsx.Cell("F1"));
            Assert.Equal("7", xlsx.Cell("G1").Element(Main + "v").Value);
        }

        /// <summary>
        /// Tests that values a cell cannot hold become the matching error or are refused.
        /// </summary>
        [Fact]
        public void UnrepresentableValuesAreHandled()
        {
            var sheet = new XlsxWorkbook().AddWorksheet();

            sheet["A1"].Value = double.NaN;
            Assert.Equal(XlsxError.Number, sheet["A1"].Value);
            Assert.Throws<ArgumentException>(() => sheet["A2"].Value = new string('x', XlsxCell.MaxTextLength + 1));
            Assert.Throws<ArgumentException>(() => sheet["A3"].Formula = new string('1', XlsxCell.MaxFormulaLength + 1));
        }

        /// <summary>
        /// Tests that dates become serial numbers with a date format, including Excel's leap
        /// year bug of 1900 and the 1904 date system.
        /// </summary>
        [Theory]
        [InlineData(1900, 1, 1, false, "1")]
        [InlineData(1900, 2, 28, false, "59")]
        [InlineData(1900, 3, 1, false, "61")]
        [InlineData(2026, 1, 1, false, "46023")]
        [InlineData(2026, 1, 1, true, "44561")]
        public void DatesBecomeSerialNumbers(int year, int month, int day, bool date1904, string serial)
        {
            var workbook = new XlsxWorkbook { Date1904 = date1904 };
            workbook.AddWorksheet()["A1"].Value = new DateOnly(year, month, day);

            var xlsx = new XlsxInspector(workbook.ToArray());
            var cell = xlsx.Cell("A1");
            var xf = xlsx.Xml("xl/styles.xml").Descendants(Main + "cellXfs").Single().Elements().ElementAt((int)cell.Attribute("s"));

            Assert.Equal(serial, cell.Element(Main + "v").Value);
            Assert.Equal("14", (string)xf.Attribute("numFmtId"));
        }

        /// <summary>
        /// Tests that times of day, durations and date times get their own formats.
        /// </summary>
        [Fact]
        public void TimesGetTimeFormats()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet["A1"].Value = new DateTime(2026, 1, 1, 12, 0, 0);
            sheet["A2"].Value = new TimeOnly(6, 0);
            sheet["A3"].Value = TimeSpan.FromHours(36);
            sheet["A4"].Value = new DateTime(1850, 1, 1);

            var xlsx = new XlsxInspector(workbook.ToArray());
            var xfs = xlsx.Xml("xl/styles.xml").Descendants(Main + "cellXfs").Single().Elements().ToList();
            string Format(string cell) => (string)xfs[(int)xlsx.Cell(cell).Attribute("s")].Attribute("numFmtId");

            Assert.Equal("46023.5", xlsx.Cell("A1").Element(Main + "v").Value);
            Assert.Equal("22", Format("A1"));
            Assert.Equal("0.25", xlsx.Cell("A2").Element(Main + "v").Value);
            Assert.Equal("21", Format("A2"));
            Assert.Equal("1.5", xlsx.Cell("A3").Element(Main + "v").Value);
            Assert.Equal("46", Format("A3"));
            Assert.Equal("1850-01-01", xlsx.Text("A4"));
        }

        /// <summary>
        /// Tests that text survives characters XML cannot hold, literal escape sequences and
        /// surrounding white space.
        /// </summary>
        [Fact]
        public void TextIsEncoded()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet["A1"].Value = "bell\u0007";
            sheet["A2"].Value = "_x0041_";
            sheet["A3"].Value = "  padded ";
            sheet["A4"].Value = "line\nbreak";

            var xlsx = new XlsxInspector(workbook.ToArray());
            var strings = xlsx.Xml("xl/sharedStrings.xml").Descendants(Main + "t").ToList();

            Assert.Equal("bell_x0007_", strings[0].Value);
            Assert.Equal("_x005F_x0041_", strings[1].Value);
            Assert.Equal("preserve", (string)strings[2].Attribute(XNamespace.Xml + "space"));
            Assert.Equal("line\nbreak", strings[3].Value);
        }

        /// <summary>
        /// Tests that equal texts share one entry of the string table.
        /// </summary>
        [Fact]
        public void EqualTextsAreShared()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.Range("A1:A100").SetValue("same");

            var table = new XlsxInspector(workbook.ToArray()).Xml("xl/sharedStrings.xml").Root;

            Assert.Equal("100", (string)table.Attribute("count"));
            Assert.Equal("1", (string)table.Attribute("uniqueCount"));
        }

        /// <summary>
        /// Tests that rich text is stored with its runs.
        /// </summary>
        [Fact]
        public void RichTextKeepsRuns()
        {
            var workbook = new XlsxWorkbook();
            workbook.AddWorksheet()["A1"].Value = new XlsxRichText()
                .Add("Total: ", new XlsxFont { Bold = true })
                .Add("42", new XlsxFont { Color = XlsxColor.Parse("#ff0000") });

            var si = new XlsxInspector(workbook.ToArray()).Xml("xl/sharedStrings.xml").Descendants(Main + "si").Single();
            var runs = si.Elements(Main + "r").ToList();

            Assert.Equal(2, runs.Count);
            Assert.NotNull(runs[0].Element(Main + "rPr").Element(Main + "b"));
            Assert.Equal("FFFF0000", (string)runs[1].Descendants(Main + "color").Single().Attribute("rgb"));
            Assert.Equal("preserve", (string)runs[0].Element(Main + "t").Attribute(XNamespace.Xml + "space"));
        }

        /// <summary>
        /// Tests that formulas are stored without the equals sign, with their cached result and
        /// as array formulas.
        /// </summary>
        [Fact]
        public void FormulasAreStored()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet["A1"].SetFormula("=SUM(B1:B3)", 6);
            sheet["A2"].SetFormula("CONCAT(\"a\",\"b\")", "ab");
            sheet["A3"].Formula = "B1:B3*2";
            sheet["A3"].ArrayRange = "A3:A5";

            var xlsx = new XlsxInspector(workbook.ToArray());

            Assert.Equal("SUM(B1:B3)", xlsx.Cell("A1").Element(Main + "f").Value);
            Assert.Equal("6", xlsx.Cell("A1").Element(Main + "v").Value);
            Assert.Equal("str", (string)xlsx.Cell("A2").Attribute("t"));
            Assert.Equal("ab", xlsx.Cell("A2").Element(Main + "v").Value);
            Assert.Equal("array", (string)xlsx.Cell("A3").Element(Main + "f").Attribute("t"));
            Assert.Equal("A3:A5", (string)xlsx.Cell("A3").Element(Main + "f").Attribute("ref"));
            Assert.Null(xlsx.Cell("A3").Element(Main + "v"));
            Assert.Throws<ArgumentException>(() => sheet["B1"].ArrayRange = "A1:A3");
        }

        /// <summary>
        /// Tests that equal styles share one format entry, and that fonts, fills, borders and
        /// number formats are folded as well.
        /// </summary>
        [Fact]
        public void EqualStylesAreShared()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();

            for (var i = 0; i < 50; i++)
            {
                // a new instance per cell, equal by value
                sheet.Cell(i, 0).SetValue(i, XlsxStyle.Default.WithBold().WithFill("#ffff00").WithNumberFormat("0.000"));
                sheet.Cell(i, 1).SetValue(i, XlsxStyle.Default.WithBold().WithNumberFormat("0.00"));
            }

            var styles = new XlsxInspector(workbook.ToArray()).Xml("xl/styles.xml").Root;

            Assert.Equal(3, styles.Element(Main + "cellXfs").Elements().Count());
            Assert.Equal(2, styles.Element(Main + "fonts").Elements().Count());
            Assert.Equal(3, styles.Element(Main + "fills").Elements().Count());
            Assert.Equal("164", (string)styles.Element(Main + "numFmts").Elements().Single().Attribute("numFmtId"));
            Assert.Equal("0.000", (string)styles.Element(Main + "numFmts").Elements().Single().Attribute("formatCode"));
        }

        /// <summary>
        /// Tests that every part of a style is written.
        /// </summary>
        [Fact]
        public void StyleIsWrittenCompletely()
        {
            var workbook = new XlsxWorkbook();
            workbook.AddWorksheet()["A1"].SetValue("x", new XlsxStyle
            {
                Font = new XlsxFont { Name = "Arial", Size = 14, Italic = true, Underline = XlsxUnderline.Double, Color = XlsxColor.FromTheme(XlsxThemeColor.Accent1, 0.4) },
                Fill = XlsxFill.Gradient("#ffffff", "#0000ff", 90),
                Border = new XlsxBorder { Bottom = new XlsxBorderEdge(XlsxBorderStyle.Double, XlsxColor.Black), Diagonal = new XlsxBorderEdge(XlsxBorderStyle.Thin), DiagonalUp = true },
                Alignment = new XlsxAlignment { Horizontal = XlsxHorizontalAlignment.Center, Vertical = XlsxVerticalAlignment.Top, WrapText = true, TextRotation = -45 },
                Protection = XlsxProtection.Unlocked
            });

            var styles = new XlsxInspector(workbook.ToArray()).Xml("xl/styles.xml").Root;
            var font = styles.Element(Main + "fonts").Elements().Last();
            var xf = styles.Element(Main + "cellXfs").Elements().Last();

            Assert.Equal("Arial", (string)font.Element(Main + "name").Attribute("val"));
            Assert.Equal("double", (string)font.Element(Main + "u").Attribute("val"));
            Assert.Equal("4", (string)font.Element(Main + "color").Attribute("theme"));
            Assert.Equal("0.4", (string)font.Element(Main + "color").Attribute("tint"));
            Assert.Equal("90", (string)styles.Descendants(Main + "gradientFill").Single().Attribute("degree"));
            Assert.Equal("double", (string)styles.Element(Main + "borders").Elements().Last().Element(Main + "bottom").Attribute("style"));
            Assert.Equal("135", (string)xf.Element(Main + "alignment").Attribute("textRotation"));
            Assert.Equal("0", (string)xf.Element(Main + "protection").Attribute("locked"));
        }

        /// <summary>
        /// Tests that a cell falls back to the style of its row, then of its column.
        /// </summary>
        [Fact]
        public void CellsInheritRowAndColumnStyles()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.Column("B").Style = XlsxStyle.Default.WithItalic();
            sheet.Row(1).Style = XlsxStyle.Default.WithBold();
            sheet["B1"].Value = "column";
            sheet["B2"].Value = "row";

            var xlsx = new XlsxInspector(workbook.ToArray());

            Assert.Equal((string)xlsx.Sheet().Descendants(Main + "col").Single().Attribute("style"), (string)xlsx.Cell("B1").Attribute("s"));
            Assert.Equal((string)xlsx.Sheet().Descendants(Main + "row").Single(x => (string)x.Attribute("r") == "2").Attribute("s"), (string)xlsx.Cell("B2").Attribute("s"));
        }

        /// <summary>
        /// Tests that colors are read from css notations.
        /// </summary>
        [Theory]
        [InlineData("#0d6efd", "0D6EFD")]
        [InlineData("#fff", "FFFFFF")]
        [InlineData("rgb(255, 0, 0)", "FF0000")]
        [InlineData("navy", "000080")]
        public void ColorsAreParsed(string css, string rgb)
        {
            Assert.Equal(rgb, XlsxColor.Parse(css).Rgb);
        }
    }
}
