using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using WebExpress.WebUI.WebXlsx;
using WebExpress.WebCore.WebMessage;

namespace WebExpress.WebUI.Test.WebXlsx
{
    /// <summary>
    /// Tests the workbook as a package: the parts Excel requires, sheets, names, properties,
    /// protection and the download response.
    /// </summary>
    public class UnitTestXlsxWorkbook
    {
        /// <summary>
        /// Tests that a workbook without sheets is refused, because Excel cannot open one.
        /// </summary>
        [Fact]
        public void WorkbookWithoutSheetIsRefused()
        {
            Assert.Throws<InvalidOperationException>(() => new XlsxWorkbook().ToArray());
        }

        /// <summary>
        /// Tests that the smallest workbook carries every part Excel needs to open it.
        /// </summary>
        [Fact]
        public void MinimalWorkbookHasRequiredParts()
        {
            var workbook = new XlsxWorkbook();
            workbook.AddWorksheet("Data")["A1"].Value = "Hello";

            var xlsx = new XlsxInspector(workbook.ToArray());

            foreach (var part in new[] { "xl/workbook.xml", "xl/styles.xml", "xl/theme/theme1.xml", "xl/sharedStrings.xml", "xl/worksheets/sheet1.xml", "docProps/core.xml", "docProps/app.xml" })
            {
                Assert.True(xlsx.Has(part), part);
            }

            Assert.Equal("Data", (string)xlsx.Xml("xl/workbook.xml").Descendants(XlsxInspector.Main + "sheet").Single().Attribute("name"));
            Assert.Equal("Hello", xlsx.Text("A1"));
        }

        /// <summary>
        /// Tests that sheet names follow Excel's rules and stay unique, ignoring case.
        /// </summary>
        [Theory]
        [InlineData("Plan", true)]
        [InlineData("Sales 2026", true)]
        [InlineData("", false)]
        [InlineData("a/b", false)]
        [InlineData("x[1]", false)]
        [InlineData("'quoted", false)]
        [InlineData("History", false)]
        [InlineData("1234567890123456789012345678901", true)]
        [InlineData("12345678901234567890123456789012", false)]
        public void SheetNamesAreChecked(string name, bool valid)
        {
            Assert.Equal(valid, XlsxWorkbook.IsValidSheetName(name));
        }

        /// <summary>
        /// Tests that sheets get default names, refuse duplicates and can be renamed and moved.
        /// </summary>
        [Fact]
        public void SheetsAreNamedMovedAndRemoved()
        {
            var workbook = new XlsxWorkbook();
            var first = workbook.AddWorksheet();
            var second = workbook.AddWorksheet();

            Assert.Equal("Sheet1", first.Name);
            Assert.Equal("Sheet2", second.Name);
            Assert.Throws<ArgumentException>(() => workbook.AddWorksheet("sheet1"));
            Assert.Throws<ArgumentException>(() => second.Name = "SHEET1");

            second.Name = "Summary";
            workbook.MoveWorksheet(second, 0);
            Assert.Same(second, workbook.Worksheets[0]);
            Assert.Same(second, workbook["summary"]);

            workbook.DefineName("Local", "$A$1", first);
            Assert.True(workbook.RemoveWorksheet(first));
            Assert.Empty(workbook.DefinedNames);
        }

        /// <summary>
        /// Tests that a hidden active sheet is not shown first, because Excel refuses that.
        /// </summary>
        [Fact]
        public void HiddenSheetIsNeverActive()
        {
            var workbook = new XlsxWorkbook();
            var hidden = workbook.AddWorksheet("Hidden");
            workbook.AddWorksheet("Visible");
            hidden.Visibility = XlsxSheetVisibility.VeryHidden;
            workbook.ActiveSheet = hidden;

            var xlsx = new XlsxInspector(workbook.ToArray());
            var book = xlsx.Xml("xl/workbook.xml");

            Assert.Equal("1", (string)book.Descendants(XlsxInspector.Main + "workbookView").Single().Attribute("activeTab"));
            Assert.Equal("veryHidden", (string)book.Descendants(XlsxInspector.Main + "sheet").First().Attribute("state"));
            Assert.Equal("1", (string)xlsx.Sheet(2).Descendants(XlsxInspector.Main + "sheetView").Single().Attribute("tabSelected"));

            hidden.Visibility = XlsxSheetVisibility.Hidden;
            workbook.Worksheets[1].Visibility = XlsxSheetVisibility.Hidden;
            Assert.Throws<InvalidOperationException>(() => workbook.ToArray());
        }

        /// <summary>
        /// Tests that names are checked, scoped and written together with the names Excel
        /// derives from print settings and filters.
        /// </summary>
        [Fact]
        public void DefinedNamesAreWritten()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet("Sales");
            workbook.DefineName("Revenue", "'Sales'!$B$2:$B$13").Comment = "monthly";
            sheet.DefineName("Rate", "0.19");
            sheet.PageSetup.PrintArea = "A1:D20";
            sheet.PageSetup.RepeatRows(0, 1).RepeatColumns(0, 0);
            sheet.AutoFilter = new XlsxAutoFilter("A1:D20");

            Assert.Throws<ArgumentException>(() => workbook.DefineName("A1", "1"));
            Assert.Throws<ArgumentException>(() => workbook.DefineName("R1C1", "1"));
            Assert.Throws<ArgumentException>(() => workbook.DefineName("_xlnm.Print_Area", "1"));
            Assert.Throws<InvalidOperationException>(() => workbook.DefineName("revenue", "1"));

            var names = new XlsxInspector(workbook.ToArray()).Xml("xl/workbook.xml")
                .Descendants(XlsxInspector.Main + "definedName")
                .ToDictionary(x => (string)x.Attribute("name"), x => x);

            Assert.Equal("'Sales'!$B$2:$B$13", names["Revenue"].Value);
            Assert.Equal("monthly", (string)names["Revenue"].Attribute("comment"));
            Assert.Equal("0", (string)names["Rate"].Attribute("localSheetId"));
            Assert.Equal("'Sales'!$A$1:$D$20", names["_xlnm.Print_Area"].Value);
            Assert.Equal("'Sales'!$A:$A,'Sales'!$1:$2", names["_xlnm.Print_Titles"].Value);
            Assert.Equal("1", (string)names["_xlnm._FilterDatabase"].Attribute("hidden"));
        }

        /// <summary>
        /// Tests that document properties reach the core, extended and custom property parts.
        /// </summary>
        [Fact]
        public void PropertiesAreWritten()
        {
            var workbook = new XlsxWorkbook();
            workbook.AddWorksheet();
            workbook.Properties.Title = "Report";
            workbook.Properties.Author = "Team";
            workbook.Properties.Company = "WebExpress";
            workbook.Properties.Created = new DateTimeOffset(2026, 10, 1, 12, 30, 0, TimeSpan.Zero);
            workbook.Properties.Custom["Project"] = "Apollo";
            workbook.Properties.Custom["Version"] = 3;
            workbook.Properties.Custom["Approved"] = true;

            var xlsx = new XlsxInspector(workbook.ToArray());
            var core = xlsx.Xml("docProps/core.xml").ToString();
            var custom = xlsx.Xml("docProps/custom.xml").ToString();

            Assert.Contains("Report", core);
            Assert.Contains("2026-10-01T12:30:00Z", core);
            Assert.Contains("<Company>WebExpress</Company>", xlsx.Xml("docProps/app.xml").ToString());
            Assert.Contains("Apollo", custom);
            Assert.Contains("vt:i4", custom);
            Assert.Contains("vt:bool", custom);
        }

        /// <summary>
        /// Tests that a fixed creation time makes the file reproducible byte for byte.
        /// </summary>
        [Fact]
        public void FixedCreationTimeIsReproducible()
        {
            static byte[] Build()
            {
                var workbook = new XlsxWorkbook();
                workbook.Properties.Created = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                var sheet = workbook.AddWorksheet("A");
                sheet["A1"].Value = 1.5;
                sheet["B1"].Value = "x";

                return workbook.ToArray();
            }

            Assert.Equal(Build(), Build());
        }

        /// <summary>
        /// Tests that workbook protection stores a SHA-512 hash that verifies against the
        /// password and never the password itself.
        /// </summary>
        [Fact]
        public void WorkbookProtectionHashesPassword()
        {
            var workbook = new XlsxWorkbook { Protection = new XlsxWorkbookProtection { Password = "secret" } };
            workbook.AddWorksheet();

            var xlsx = new XlsxInspector(workbook.ToArray());
            var protection = xlsx.Xml("xl/workbook.xml").Descendants(XlsxInspector.Main + "workbookProtection").Single();

            Assert.DoesNotContain("secret", Encoding.UTF8.GetString(xlsx.Bytes("xl/workbook.xml")));
            Assert.Equal("SHA-512", (string)protection.Attribute("workbookAlgorithmName"));
            Assert.Equal("1", (string)protection.Attribute("lockStructure"));
            Assert.Equal(
                (string)protection.Attribute("workbookHashValue"),
                Hash("secret", Convert.FromBase64String((string)protection.Attribute("workbookSaltValue")), (int)protection.Attribute("workbookSpinCount")));
        }

        /// <summary>
        /// Tests that the download response carries the Excel media type and a file name that
        /// cannot break out of its header.
        /// </summary>
        [Fact]
        public void ResponseOffersSafeDownload()
        {
            var workbook = new XlsxWorkbook();
            workbook.AddWorksheet();

            var response = workbook.ToResponse("Bericht \"Q3\"\r\nX-Evil: 1 ä.txt");

            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Header.ContentType);
            Assert.IsType<byte[]>(response.Content);
            Assert.Equal(((byte[])response.Content).Length, response.Header.ContentLength);
            Assert.DoesNotContain('\r', response.Header.ContentDisposition);
            Assert.DoesNotContain('\n', response.Header.ContentDisposition);
            Assert.StartsWith("attachment; filename=\"Bericht _Q3_X-Evil: 1 _.txt.xlsx\"", response.Header.ContentDisposition);
            Assert.Contains("filename*=UTF-8''", response.Header.ContentDisposition);
            Assert.IsType<ResponseOK>(response);
        }

        /// <summary>
        /// Tests that formulas make Excel recalculate on opening unless switched off.
        /// </summary>
        [Fact]
        public void FormulasTriggerFullCalculation()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet["A1"].Value = 2;
            sheet["A2"].SetFormula("=A1*2", 4);

            var calc = new XlsxInspector(workbook.ToArray()).Xml("xl/workbook.xml").Descendants(XlsxInspector.Main + "calcPr").Single();
            Assert.Equal("1", (string)calc.Attribute("fullCalcOnLoad"));

            workbook.FullCalculationOnLoad = false;
            workbook.CalculationMode = XlsxCalculationMode.Manual;
            calc = new XlsxInspector(workbook.ToArray()).Xml("xl/workbook.xml").Descendants(XlsxInspector.Main + "calcPr").Single();
            Assert.Null(calc.Attribute("fullCalcOnLoad"));
            Assert.Equal("manual", (string)calc.Attribute("calcMode"));
        }

        /// <summary>
        /// Recomputes an agile password hash independently of the library.
        /// </summary>
        /// <param name="password">The password.</param>
        /// <param name="salt">The salt.</param>
        /// <param name="spinCount">The iterations.</param>
        /// <returns>The base64 hash.</returns>
        internal static string Hash(string password, byte[] salt, int spinCount)
        {
            var hash = SHA512.HashData(salt.Concat(Encoding.Unicode.GetBytes(password)).ToArray());

            for (var i = 0; i < spinCount; i++)
            {
                var iterator = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(iterator, i);
                hash = SHA512.HashData(hash.Concat(iterator).ToArray());
            }

            return Convert.ToBase64String(hash);
        }
    }
}
