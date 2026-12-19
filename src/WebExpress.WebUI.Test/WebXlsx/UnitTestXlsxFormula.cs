using WebExpress.WebUI.WebXlsx;

namespace WebExpress.WebUI.Test.WebXlsx
{
    /// <summary>
    /// Tests the translation of formulas Excel shares between cells or marks with prefixes.
    /// </summary>
    public class UnitTestXlsxFormula
    {
        /// <summary>
        /// Tests that relative references move and everything else stays as written.
        /// </summary>
        [Theory]
        [InlineData("A1+B2", 1, 1, "B2+C3")]
        [InlineData("$A$1+A$1+$A1", 2, 3, "$A$1+D$1+$A3")]
        [InlineData("SUM(A1:B2)", 1, 0, "SUM(A2:B3)")]
        [InlineData("SUM(A:B)+SUM($1:2)", 1, 1, "SUM(B:C)+SUM($1:3)")]
        [InlineData("\"A1\"&'My A1'!A1", 1, 0, "\"A1\"&'My A1'!A2")]
        [InlineData("Sheet1!A1+LOG10(A1)", 0, 1, "Sheet1!B1+LOG10(B1)")]
        [InlineData("SUM(Table1[[#This Row],[A1]])", 1, 1, "SUM(Table1[[#This Row],[A1]])")]
        [InlineData("1.5E+3+A1", 1, 0, "1.5E+3+A2")]
        [InlineData("A1+1", -1, 0, "#REF!+1")]
        [InlineData("XFD1", 0, 1, "#REF!")]
        public void ReferencesAreMoved(string formula, int rows, int columns, string expected)
        {
            Assert.Equal(expected, XlsxFormula.Translate(formula, rows, columns));
        }

        /// <summary>
        /// Tests that the prefixes Excel writes before newer functions and parameters are removed.
        /// </summary>
        [Theory]
        [InlineData("_xlfn._xlws.SORT(_xlfn.UNIQUE(A1:A3))", "SORT(UNIQUE(A1:A3))")]
        [InlineData("_xlfn.LET(_xlpm.x,1,_xlpm.x+1)", "LET(x,1,x+1)")]
        [InlineData("_xlfn.XLOOKUP(\"_xlfn.\",A:A,B:B)", "XLOOKUP(\"_xlfn.\",A:A,B:B)")]
        public void PrefixesAreRemoved(string formula, string expected)
        {
            Assert.Equal(expected, XlsxFormula.Translate(formula, 0, 0));
        }

        /// <summary>
        /// Tests that only formats with a date or time placeholder count as dates.
        /// </summary>
        [Theory]
        [InlineData("dd.mm.yyyy", true)]
        [InlineData("[h]:mm", true)]
        [InlineData("[$-409]h:mm AM/PM", true)]
        [InlineData("#,##0.00 €", false)]
        [InlineData("[Red]0.00", false)]
        [InlineData("\"day \"0", false)]
        [InlineData("0.00E+00", false)]
        [InlineData("General", false)]
        [InlineData(null, false)]
        public void DateFormatsAreRecognized(string code, bool expected)
        {
            Assert.Equal(expected, XlsxNumberFormat.IsDateFormat(code));
        }

        /// <summary>
        /// Tests that only formats naming a day, a month or a year count as days of the calendar,
        /// while a time of day or a duration does not.
        /// </summary>
        [Theory]
        [InlineData("dd.mm.yyyy", true)]
        [InlineData("yyyy-mm-dd hh:mm", true)]
        [InlineData("mmm", true)]
        [InlineData("mmmm yy", true)]
        [InlineData("m", true)]
        [InlineData("[h]:mm:ss", false)]
        [InlineData("[mm]:ss", false)]
        [InlineData("hh:mm", false)]
        [InlineData("mm:ss", false)]
        [InlineData("[$-409]h:mm AM/PM", false)]
        [InlineData("\"day \"0", false)]
        [InlineData("General", false)]
        [InlineData(null, false)]
        public void CalendarFormatsAreRecognized(string code, bool expected)
        {
            Assert.Equal(expected, XlsxNumberFormat.IsCalendarFormat(code));
        }
    }
}
