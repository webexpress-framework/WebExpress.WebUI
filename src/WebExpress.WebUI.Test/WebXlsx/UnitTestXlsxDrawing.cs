using System.Xml.Linq;
using WebExpress.WebUI.WebXlsx;

namespace WebExpress.WebUI.Test.WebXlsx
{
    /// <summary>
    /// Tests pictures and charts: the drawing part, the media and chart parts, and the cached
    /// values that let non-calculating viewers show a chart.
    /// </summary>
    public class UnitTestXlsxDrawing
    {
        private static readonly XNamespace Main = XlsxInspector.Main;
        private static readonly XNamespace C = XlsxInspector.C;
        private static readonly XNamespace Xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";

        /// <summary>
        /// A PNG of one by one pixel.
        /// </summary>
        private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

        /// <summary>
        /// Tests that the encoding and size of pictures are recognized from their bytes.
        /// </summary>
        [Fact]
        public void PictureHeadersAreRead()
        {
            var gif = new byte[] { (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a', 3, 0, 2, 0 };
            var jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x20, 0x00, 0x40, 0x03 };
            var bmp = new byte[26];
            bmp[0] = (byte)'B';
            bmp[1] = (byte)'M';
            BitConverter.GetBytes(5).CopyTo(bmp, 18);
            BitConverter.GetBytes(-7).CopyTo(bmp, 22);

            var sheet = new XlsxWorkbook().AddWorksheet();
            var png = sheet.AddImage(Png, "A1");
            var g = sheet.AddImage(gif, "A1");
            var j = sheet.AddImage(jpeg, "A1");
            var b = sheet.AddImage(bmp, "A1");

            Assert.Equal((XlsxImageFormat.Png, 1, 1), (png.Format, png.Width, png.Height));
            Assert.Equal((XlsxImageFormat.Gif, 3, 2), (g.Format, g.Width, g.Height));
            Assert.Equal((XlsxImageFormat.Jpeg, 64, 32), (j.Format, j.Width, j.Height));
            Assert.Equal((XlsxImageFormat.Bmp, 5, 7), (b.Format, b.Width, b.Height));
            Assert.Throws<ArgumentException>(() => sheet.AddImage("<svg/>"u8.ToArray(), "A1"));
        }

        /// <summary>
        /// Tests that a picture is stored as media, anchored by a drawing and sized in EMU.
        /// </summary>
        [Fact]
        public void PictureIsWritten()
        {
            var workbook = new XlsxWorkbook();
            var image = workbook.AddWorksheet().AddImage(Png, "C3");
            image.Width = 100;
            image.Height = 50;
            image.Description = "Logo";

            var xlsx = new XlsxInspector(workbook.ToArray());
            var drawing = xlsx.Xml("xl/drawings/drawing1.xml");
            var anchor = drawing.Root.Element(Xdr + "oneCellAnchor");

            Assert.Equal(Png, xlsx.Bytes("xl/media/image1.png"));
            Assert.Equal("2", anchor.Element(Xdr + "from").Element(Xdr + "col").Value);
            Assert.Equal("952500", (string)anchor.Element(Xdr + "ext").Attribute("cx"));
            Assert.Equal("Logo", (string)drawing.Descendants(Xdr + "cNvPr").Single().Attribute("descr"));
            Assert.Single(xlsx.Sheet().Descendants(Main + "drawing"));
        }

        /// <summary>
        /// Tests that a column chart refers to its ranges with the sheet and caches their values.
        /// </summary>
        [Fact]
        public void ChartIsWrittenWithCachedValues()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet("Sales 2026");
            sheet.SetData([["Month", "Revenue"], ["Jan", 10], ["Feb", 20], ["Mar", 15]]);

            var chart = sheet.AddChart(XlsxChartType.ColumnClustered, "D2");
            chart.Title = "Revenue";
            chart.ValueAxisTitle = "EUR";
            chart.DataLabels = XlsxChartDataLabels.Value;
            chart.AddSeries("Revenue", "A2:A4", "B2:B4", "#4472c4").NameReference = "B1";

            var xlsx = new XlsxInspector(workbook.ToArray());
            var part = xlsx.Xml("xl/charts/chart1.xml");
            var series = part.Descendants(C + "ser").Single();

            Assert.Equal("col", (string)part.Descendants(C + "barDir").Single().Attribute("val"));
            Assert.Equal("'Sales 2026'!$B$2:$B$4", series.Element(C + "val").Descendants(C + "f").Single().Value);
            Assert.Equal(new[] { "10", "20", "15" }, series.Element(C + "val").Descendants(C + "v").Select(x => x.Value));
            Assert.Equal(new[] { "Jan", "Feb", "Mar" }, series.Element(C + "cat").Descendants(C + "strCache").Descendants(C + "v").Select(x => x.Value));
            Assert.Equal("Revenue", series.Element(C + "tx").Descendants(C + "v").Single().Value);
            Assert.Equal(2, part.Descendants(C + "axId").Count(x => x.Parent.Name == C + "barChart"));
            Assert.Equal("Revenue", part.Root.Element(C + "chart").Element(C + "title").Descendants().Single(x => x.Name.LocalName == "t").Value);
            Assert.Contains(xlsx.Relationships("xl/drawings/drawing1.xml").Values, x => x.Target == "../charts/chart1.xml");
        }

        /// <summary>
        /// Tests that every kind of chart produces its chart group, with axes only where the kind has them.
        /// </summary>
        [Theory]
        [InlineData(XlsxChartType.BarStacked, "barChart", true)]
        [InlineData(XlsxChartType.LineMarkers, "lineChart", true)]
        [InlineData(XlsxChartType.AreaPercentStacked, "areaChart", true)]
        [InlineData(XlsxChartType.Pie, "pieChart", false)]
        [InlineData(XlsxChartType.Doughnut, "doughnutChart", false)]
        [InlineData(XlsxChartType.ScatterSmooth, "scatterChart", true)]
        [InlineData(XlsxChartType.RadarFilled, "radarChart", true)]
        public void ChartKindsAreWritten(XlsxChartType type, string group, bool axes)
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet();
            sheet.SetData([[1, 2], [2, 4], [3, 9]]);
            sheet.AddChart(type, "D2").AddSeries("S", "A1:A3", "B1:B3", "#ff0000");

            var part = new XlsxInspector(workbook.ToArray()).Xml("xl/charts/chart1.xml");

            Assert.Single(part.Descendants(C + group));
            Assert.Equal(axes, part.Descendants(C + "valAx").Any());

            if (type == XlsxChartType.ScatterSmooth)
            {
                Assert.Equal(2, part.Descendants(C + "valAx").Count());
                Assert.NotNull(part.Descendants(C + "xVal").SingleOrDefault());
            }
        }
    }
}
