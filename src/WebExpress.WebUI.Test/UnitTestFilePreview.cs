using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;
using WebExpress.WebUI.WebXlsx;

namespace WebExpress.WebUI.Test
{
    /// <summary>
    /// Tests the server side rendering of the file preview.
    /// </summary>
    public class UnitTestFilePreview
    {
        /// <summary>
        /// The namespace of the references of an office archive.
        /// </summary>
        private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        /// <summary>
        /// Quoted separators, quotes and line breaks stay inside their field.
        /// </summary>
        [Fact]
        public void CsvKeepsQuotedFields()
        {
            var rows = FilePreview.ParseCsv("name;text\r\n\"a;b\";\"say \"\"hi\"\"\nagain\"\r\n");

            Assert.Equal(2, rows.Count);
            Assert.Equal(["a;b", "say \"hi\"\nagain"], rows[1]);
        }

        /// <summary>
        /// The values of a CSV file stay the texts of the file, no formula, number or markup.
        /// </summary>
        [Fact]
        public void CsvBecomesWorkbookOfTexts()
        {
            var sheet = FilePreview.ReadWorkbook("list.csv", Encoding.UTF8.GetBytes("no;text\n007;=1+1\n;<b>x</b>")).Sheets.Single();

            Assert.Equal("list", sheet.Name);
            Assert.Equal("007", sheet["A2"].Value);
            Assert.Equal("=1+1", sheet["B2"].Value);
            Assert.Null(sheet["B2"].Formula);
            Assert.Null(sheet["A3"]);
            Assert.Equal("<b>x</b>", sheet["B3"].Value);
        }

        /// <summary>
        /// A CSV file of more fields than the control takes is refused rather than cut.
        /// </summary>
        [Fact]
        public void OversizedCsvIsRefused()
        {
            Assert.Throws<InvalidDataException>(() => FilePreview.ParseCsv(new string(';', XlsxWorkbook.MaxReadCells + 1)));
        }

        /// <summary>
        /// A formula shows the result of the file, one without a result stays a formula, and a
        /// hidden sheet is left out.
        /// </summary>
        [Fact]
        public void WorkbookShowsStoredResults()
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet("One");
            sheet.Cell("A1").SetValue("Due date");
            sheet.Cell("A2").SetFormula("UNKNOWN(1)", 42.5);
            sheet.Cell("A3").SetFormula("1+1");
            workbook.AddWorksheet("Secret").Visibility = XlsxSheetVisibility.Hidden;

            var result = FilePreview.ReadWorkbook("a.xlsx", workbook.ToArray()).Sheets.Single();

            Assert.Equal("One", result.Name);
            Assert.Equal("Due date", result["A1"].Value);
            Assert.Equal(42.5, result["A2"].Value);
            Assert.Null(result["A2"].Formula);
            Assert.Equal("=1+1", result["A3"].Formula);
        }

        /// <summary>
        /// The short date of the region is written the way the reader is used to, and a date with
        /// a pattern of its own keeps it.
        /// </summary>
        /// <param name="culture">The culture of the reader, or null.</param>
        /// <param name="expected">The format code of the regional date.</param>
        [Theory]
        [InlineData("de-DE", "dd.mm.yyyy")]
        [InlineData("en-US", "m/d/yyyy")]
        [InlineData(null, "yyyy-mm-dd")]
        public void RegionalDateFollowsTheReader(string culture, string expected)
        {
            var workbook = new XlsxWorkbook();
            var sheet = workbook.AddWorksheet("One");
            var date = new System.DateTime(2020, 8, 6);
            sheet.Cell("A1").SetValue(date).Style = new XlsxStyle { NumberFormat = "mm-dd-yy" };
            sheet.Cell("A2").SetValue(date).Style = new XlsxStyle { NumberFormat = "yyyy-mm-dd" };

            var result = FilePreview.ReadWorkbook("a.xlsx", workbook.ToArray(), culture is null ? null : System.Globalization.CultureInfo.GetCultureInfo(culture)).Sheets.Single();

            Assert.Equal(expected, result["A1"].Style.NumberFormat);
            Assert.Equal("yyyy-mm-dd", result["A2"].Style.NumberFormat);
        }

        /// <summary>
        /// A workbook is answered as JSON the spreadsheet control reads.
        /// </summary>
        [Fact]
        public void WorkbookIsAnsweredAsJson()
        {
            var response = FilePreviewResponse.Create("a.csv", Encoding.UTF8.GetBytes("a;b"));

            Assert.Equal("application/json", response.Header.ContentType);
            Assert.Equal("b", WebUI.WebSpreadsheet.SpreadsheetWorkbook.Parse(Encoding.UTF8.GetString((byte[])response.Content)).Sheets[0]["B1"].Value);
        }

        /// <summary>
        /// Styles, labels, tables and pictures of a document reach the sheet.
        /// </summary>
        [Fact]
        public void DocumentKeepsItsLayout()
        {
            var page = Render("a.docx", Word("<w:p><w:pPr><w:pStyle w:val='berschrift2'/></w:pPr><w:r><w:t>Title</w:t></w:r></w:p>"
                + "<w:p><w:pPr><w:numPr><w:ilvl w:val='0'/><w:numId w:val='1'/></w:numPr></w:pPr><w:r><w:t>Item</w:t></w:r></w:p>"
                + "<w:p><w:pPr><w:numPr><w:ilvl w:val='0'/><w:numId w:val='1'/></w:numPr></w:pPr><w:r><w:t>Item</w:t></w:r></w:p>"
                + "<w:tbl><w:tblGrid><w:gridCol w:w='1500'/></w:tblGrid><w:tr><w:tc><w:p><w:r><w:t>&lt;script&gt;</w:t></w:r></w:p></w:tc></w:tr></w:tbl>"
                + "<w:p><w:r><w:object><v:shape xmlns:v='urn:v' style='width:75pt;height:30pt'><v:imagedata r:id='p'/></v:shape></w:object></w:r></w:p>"
                + "<w:sectPr><w:pgSz w:w='11906' w:h='16838'/></w:sectPr>"));

            var heading = page.Descendants().Single(x => (string)x.Attribute("role") == "heading");

            Assert.Equal("Title", heading.Value);
            Assert.Contains("font-weight:bold", heading.ToString());
            Assert.Equal(["(i) Item", "(ii) Item"], page.Descendants().Where(x => (string)x.Attribute("class") == "p" && x.Value.EndsWith("Item", StringComparison.Ordinal)).Select(x => x.Value));
            Assert.Equal("<script>", page.Descendants().Single(x => x.Name.LocalName == "td").Value);
            Assert.DoesNotContain(page.Descendants(), x => x.Name.LocalName == "script");
            Assert.Contains("width:793.733px", (string)Sheets(page).Single().Attribute("style"));
            Assert.Contains(page.Descendants(), x => x.Name.LocalName == "svg" && (string)x.Attribute("width") == "100" && (string)x.Attribute("height") == "40" && x.Descendants().Any(y => y.Name.LocalName == "use"));
            Assert.StartsWith("data:image/png;base64,", (string)page.Descendants().Single(x => x.Name.LocalName == "image").Attribute("href"));
        }

        /// <summary>
        /// A document breaks where it says so and where Word recorded it, but not twice at the
        /// same place, and every sheet shows its number.
        /// </summary>
        [Fact]
        public void DocumentBreaksIntoSheets()
        {
            var page = Render("a.docx", Word("<w:p><w:r><w:t>one</w:t></w:r><w:r><w:br w:type='page'/></w:r></w:p>"
                + "<w:p><w:r><w:lastRenderedPageBreak/><w:t xml:space='preserve'>two </w:t></w:r><w:r><w:lastRenderedPageBreak/><w:t>three</w:t></w:r></w:p>"
                + "<w:sectPr><w:footerReference w:type='default' r:id='f'/></w:sectPr>"));

            Assert.Equal(["one1/3", "two 2/3", "three3/3"], Sheets(page).Select(x => x.Value));
        }

        /// <summary>
        /// A right tab stop beyond the margin, as tables of contents have it, keeps the entry on
        /// one line.
        /// </summary>
        [Fact]
        public void TabStopBeyondTheMarginKeepsTheLine()
        {
            var page = Render("a.docx", Word("<w:p><w:pPr><w:tabs><w:tab w:val='right' w:leader='dot' w:pos='9300'/></w:tabs></w:pPr>"
                + "<w:r><w:t>Entry</w:t><w:tab/><w:t>7</w:t></w:r></w:p>"
                + "<w:sectPr><w:pgSz w:w='11906' w:h='16838'/><w:pgMar w:left='1440' w:right='1440'/></w:sectPr>"));

            // 9300 twips are 620 px, the text is 601.733 px wide
            Assert.Contains(page.Descendants(), x => ((string)x.Attribute("style"))?.Contains("margin-right:-18.267px") == true);
        }

        /// <summary>
        /// A predefined form is drawn with its own outline, not as the box it stands in.
        /// </summary>
        [Theory]
        [InlineData("bentArrow")]
        [InlineData("sun")]
        [InlineData("noSmoking")]
        [InlineData("borderCallout2")]
        [InlineData("actionButtonHome")]
        public void PredefinedFormHasItsOutline(string form)
        {
            string Paths(string preset) => string.Join(' ', Render("a.pptx", Zip(
                ("ppt/presentation.xml", $"<p:presentation xmlns:p='urn:p' xmlns:r='{Relations}'><p:sldIdLst><p:sldId id='256' r:id='a'/></p:sldIdLst></p:presentation>"),
                ("ppt/_rels/presentation.xml.rels", "<Relationships><Relationship Id='a' Target='slides/slide1.xml'/></Relationships>"),
                ("ppt/slides/slide1.xml", "<p:sld xmlns:p='urn:p' xmlns:a='urn:a'><p:cSld><p:spTree><p:sp><p:spPr><a:xfrm><a:off x='0' y='0'/><a:ext cx='952500' cy='952500'/></a:xfrm>"
                    + $"<a:prstGeom prst='{preset}'/><a:solidFill><a:srgbClr val='FF0000'/></a:solidFill><a:ln><a:solidFill><a:srgbClr val='000000'/></a:solidFill></a:ln></p:spPr></p:sp></p:spTree></p:cSld></p:sld>")))
                .Descendants().Where(x => x.Name.LocalName == "path").Select(x => (string)x.Attribute("d")));

            Assert.NotEqual(Paths("rect"), Paths(form));
        }

        /// <summary>
        /// A check box of a form stores no result, so its state is written for it.
        /// </summary>
        [Fact]
        public void FormCheckBoxShowsItsState()
        {
            var page = Render("a.docx", Word("<w:p><w:r><w:fldChar w:fldCharType='begin'><w:ffData><w:checkBox><w:checked/></w:checkBox></w:ffData></w:fldChar></w:r>"
                + "<w:r><w:instrText>FORMCHECKBOX</w:instrText></w:r><w:r><w:fldChar w:fldCharType='end'/></w:r></w:p>"));

            Assert.Contains("\u2612", Sheets(page).Single().Value);
        }

        /// <summary>
        /// A vector picture of Windows becomes a drawing.
        /// </summary>
        [Fact]
        public void MetafileBecomesDrawing()
        {
            static byte[] Record(ushort function, params short[] words) =>
                [.. BitConverter.GetBytes(3 + words.Length), .. BitConverter.GetBytes(function), .. words.SelectMany(BitConverter.GetBytes)];

            var drawing = XDocument.Parse(Metafile.ToSvg([.. new byte[18],
                .. Record(0x020B, 0, 0), .. Record(0x020C, 100, 200),
                .. Record(0x041B, 50, 60, 10, 20),
                .. Record(0x0521, 2, BitConverter.ToInt16("ab"u8), 30, 40),
                .. Record(0)])).Root;

            Assert.Equal("0 0 200 100", (string)drawing.Attribute("viewBox"));
            Assert.Equal("M20 10 L60 10 60 50 20 50 Z", (string)drawing.Elements().First().Attribute("d"));
            Assert.Equal("ab", drawing.Elements().Last().Value);
            Assert.Null(Metafile.ToSvg([1, 2, 3]));
        }

        /// <summary>
        /// A placeholder takes its place and format over from the layout and the master, whose
        /// own drawings show while their placeholders do not.
        /// </summary>
        [Fact]
        public void SlideInheritsFromLayoutAndMaster()
        {
            static string Shape(string place, string properties, string text) => $"<p:sp><p:nvSpPr><p:cNvPr id='1' name=''/><p:nvPr>{place}</p:nvPr></p:nvSpPr><p:spPr>{properties}</p:spPr><p:txBody><a:bodyPr/><a:p><a:r><a:t>{text}</a:t></a:r></a:p></p:txBody></p:sp>";
            static string Root(string name, string tree, string more = "") => $"<p:{name} xmlns:p='urn:p' xmlns:a='urn:a' xmlns:r='REL'><p:cSld><p:spTree>{tree}</p:spTree></p:cSld>{more}</p:{name}>".Replace("REL", Relations);
            const string Frame = "<a:xfrm><a:off x='952500' y='190500'/><a:ext cx='1905000' cy='952500'/></a:xfrm>";

            var page = Render("a.pptx", Zip(
                ("ppt/presentation.xml", $"<p:presentation xmlns:p='urn:p' xmlns:r='{Relations}'><p:sldIdLst><p:sldId id='256' r:id='s'/></p:sldIdLst></p:presentation>"),
                ("ppt/_rels/presentation.xml.rels", "<Relationships><Relationship Id='s' Target='slides/slide1.xml'/></Relationships>"),
                ("ppt/slides/slide1.xml", Root("sld", Shape("<p:ph type='title'/>", "", "Topic") + Shape("<p:ph type='body' idx='1'/>", Frame, ""))),
                ("ppt/slides/_rels/slide1.xml.rels", "<Relationships><Relationship Id='l' Type='x/slideLayout' Target='../slideLayouts/l.xml'/></Relationships>"),
                ("ppt/slideLayouts/l.xml", Root("sldLayout", Shape("<p:ph type='title'/>", Frame, "Click here"))),
                ("ppt/slideLayouts/_rels/l.xml.rels", "<Relationships><Relationship Id='m' Type='x/slideMaster' Target='../slideMasters/m.xml'/></Relationships>"),
                ("ppt/slideMasters/m.xml", Root("sldMaster", Shape("", Frame + "<a:solidFill><a:srgbClr val='112233'/></a:solidFill>", "Brand"),
                    "<p:txStyles><p:titleStyle><a:lvl1pPr algn='ctr'><a:defRPr sz='3600'><a:solidFill><a:srgbClr val='AA0000'/></a:solidFill></a:defRPr></a:lvl1pPr></p:titleStyle></p:txStyles>"))));

            var title = page.Descendants().Last(x => x.Name.LocalName == "foreignObject");

            Assert.Equal(["Brand", "Topic"], page.Descendants().Where(x => x.Name.LocalName == "foreignObject").Select(x => x.Value));
            Assert.Equal("translate(100 20)", (string)title.Parent.Parent.Attribute("transform"));
            Assert.Contains("font-size:48px", title.ToString());
            Assert.Contains("color:#aa0000", title.ToString());
            Assert.Contains("text-align:center", title.ToString());
            Assert.Contains(page.Descendants(), x => (string)x.Attribute("fill") == "#112233");
        }

        /// <summary>
        /// A chart is drawn from the values stored with it.
        /// </summary>
        [Fact]
        public void ChartIsDrawn()
        {
            const string Series = "<c:ser><c:tx><c:v>Sales</c:v></c:tx><c:cat><c:pt idx='0'><c:v>May</c:v></c:pt><c:pt idx='1'><c:v>June</c:v></c:pt></c:cat><c:val><c:ptCount val='2'/><c:pt idx='0'><c:v>5</c:v></c:pt><c:pt idx='1'><c:v>10</c:v></c:pt></c:val></c:ser>";

            foreach (var kind in new[] { "bar", "line", "area", "pie", "doughnut" })
            {
                var chart = ChartRenderer.Render(XElement.Parse($"<c:chartSpace xmlns:c='urn:c'><c:chart><c:plotArea><c:{kind}Chart>{Series}</c:{kind}Chart></c:plotArea><c:legend/></c:chart></c:chartSpace>"), new OfficeTheme(null), 400, 300);

                Assert.Contains(chart.Elements(), x => x.Value is "May");
                Assert.DoesNotContain("NaN", chart.ToString());

                if (kind == "bar")
                {
                    var heights = chart.Elements().Where(x => x.Name.LocalName == "rect" && x.Attribute("rx") is null).Select(x => (double)x.Attribute("height")).Where(x => x > 10).ToList();
                    Assert.Equal(2, heights.Count);
                    Assert.Equal(2, heights[1] / heights[0], 0.01);
                }
            }
        }

        /// <summary>
        /// A part nested deeper than any document is refused before a reader follows it.
        /// </summary>
        [Fact]
        public void DeepNestingIsRefused()
        {
            var deep = string.Concat(Enumerable.Repeat("<w:sdt><w:sdtContent>", 20000)) + string.Concat(Enumerable.Repeat("</w:sdtContent></w:sdt>", 20000));

            Assert.Throws<InvalidDataException>(() => FilePreview.Render("a.docx", Word(deep)));
        }

        /// <summary>
        /// A diagram whose drawing refers to itself ends instead of taking the server down.
        /// </summary>
        [Fact]
        public void DiagramNamingItselfEnds()
        {
            const string Frame = "<p:graphicFrame><p:xfrm><a:off x='0' y='0'/><a:ext cx='9525' cy='9525'/></p:xfrm><a:graphic><a:graphicData><d:relIds r:dm='none'/></a:graphicData></a:graphic></p:graphicFrame>";
            const string Shape = "<p:sp><p:spPr><a:xfrm><a:off x='0' y='0'/><a:ext cx='9525' cy='9525'/></a:xfrm><a:prstGeom prst='rect'/><a:solidFill><a:srgbClr val='ABCDEF'/></a:solidFill></p:spPr></p:sp>";
            var names = $"xmlns:p='urn:p' xmlns:a='urn:a' xmlns:d='urn:d' xmlns:r='{Relations}'";

            var page = Render("a.pptx", Zip(
                ("ppt/presentation.xml", $"<p:presentation {names}><p:sldIdLst><p:sldId id='256' r:id='a'/></p:sldIdLst></p:presentation>"),
                ("ppt/_rels/presentation.xml.rels", "<Relationships><Relationship Id='a' Target='slides/slide1.xml'/></Relationships>"),
                ("ppt/slides/slide1.xml", $"<p:sld {names}><p:cSld><p:spTree>{Frame}</p:spTree></p:cSld></p:sld>"),
                ("ppt/slides/_rels/slide1.xml.rels", "<Relationships><Relationship Id='g' Type='x/diagramDrawing' Target='../g.xml'/></Relationships>"),
                ("ppt/g.xml", $"<d:drawing {names}><d:spTree>{Shape}{Frame}{Frame}</d:spTree></d:drawing>"),
                ("ppt/_rels/g.xml.rels", "<Relationships><Relationship Id='g' Type='x/diagramDrawing' Target='g.xml'/></Relationships>")));

            Assert.Single(page.Descendants(), x => ((string)x.Attribute("fill"))?.ToLowerInvariant() == "#abcdef");
        }

        /// <summary>
        /// Equal or close values still have bars, on either side of zero.
        /// </summary>
        /// <param name="first">The first value.</param>
        /// <param name="second">The second value.</param>
        [Theory]
        [InlineData(5, 5)]
        [InlineData(-5, -5)]
        [InlineData(95, 96)]
        [InlineData(-96, -95)]
        public void CloseValuesHaveBars(int first, int second)
        {
            var chart = ChartRenderer.Render(XElement.Parse($"<c:chartSpace xmlns:c='urn:c'><c:chart><c:plotArea><c:barChart><c:ser><c:val><c:ptCount val='2'/><c:pt idx='0'><c:v>{first}</c:v></c:pt><c:pt idx='1'><c:v>{second}</c:v></c:pt></c:val></c:ser></c:barChart></c:plotArea></c:chart></c:chartSpace>"), new OfficeTheme(null), 400, 300);

            Assert.Equal(2, chart.Elements().Count(x => x.Name.LocalName == "rect" && x.Attribute("rx") is null && (double)x.Attribute("height") > 10));
        }

        /// <summary>
        /// Lists of one definition count on as in Word, and one with a start of its own begins anew.
        /// </summary>
        [Fact]
        public void ListsOfOneDefinitionCountOn()
        {
            static string Item(string list) => $"<w:p><w:pPr><w:numPr><w:ilvl w:val='0'/><w:numId w:val='{list}'/></w:numPr></w:pPr></w:p>";

            var page = Render("a.docx", Zip(
                ("word/numbering.xml", "<w:numbering xmlns:w='urn:w'><w:abstractNum w:abstractNumId='0'><w:lvl w:ilvl='0'><w:numFmt w:val='decimal'/><w:lvlText w:val='%1)'/></w:lvl></w:abstractNum>"
                    + "<w:num w:numId='1'><w:abstractNumId w:val='0'/></w:num><w:num w:numId='2'><w:abstractNumId w:val='0'/></w:num>"
                    + "<w:num w:numId='3'><w:abstractNumId w:val='0'/><w:lvlOverride w:ilvl='0'><w:startOverride w:val='1'/></w:lvlOverride></w:num></w:numbering>"),
                ("word/document.xml", $"<w:document xmlns:w='urn:w'><w:body>{Item("1")}{Item("2")}{Item("3")}{Item("3")}</w:body></w:document>")));

            Assert.Equal("1)2)1)2)", string.Concat(Sheets(page).Single().Value.Where(x => !char.IsWhiteSpace(x))));
        }

        /// <summary>
        /// The ending of a TSV file fixes its separator, whatever its first line holds.
        /// </summary>
        [Fact]
        public void TsvIsSplitAtTabs()
        {
            var sheet = FilePreview.ReadWorkbook("a.tsv", Encoding.UTF8.GetBytes("a,b,c\td;e;f\n1\t2")).Sheets.Single();

            Assert.Equal("a,b,c", sheet["A1"].Value);
            Assert.Equal("d;e;f", sheet["B1"].Value);
        }

        /// <summary>
        /// The slides come in the order of the presentation, not of their part names.
        /// </summary>
        [Fact]
        public void SlidesFollowThePresentation()
        {
            static string Slide(string text) => "<p:sld xmlns:p='urn:p' xmlns:a='urn:a'><p:cSld><p:spTree><p:sp><p:spPr><a:xfrm><a:off x='0' y='0'/><a:ext cx='9525' cy='9525'/></a:xfrm></p:spPr><p:txBody><a:p><a:r><a:t>"
                + text + "</a:t></a:r></a:p></p:txBody></p:sp></p:spTree></p:cSld></p:sld>";

            var page = Render("a.pptx", Zip(
                ("ppt/presentation.xml", "<p:presentation xmlns:p='urn:p' xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><p:sldIdLst><p:sldId id='256' r:id='b'/><p:sldId id='257' r:id='a'/></p:sldIdLst></p:presentation>"),
                ("ppt/_rels/presentation.xml.rels", "<Relationships><Relationship Id='a' Target='slides/slide1.xml'/><Relationship Id='b' Target='/ppt/slides/slide2.xml'/></Relationships>"),
                ("ppt/slides/slide1.xml", Slide("first file")),
                ("ppt/slides/slide2.xml", Slide("shown first"))));

            Assert.Equal(["shown first", "first file"], page.Descendants().Where(x => x.Name.LocalName == "section").Select(x => x.Value));
        }

        /// <summary>
        /// A file that is not what its name says is refused.
        /// </summary>
        [Fact]
        public void BrokenDocumentIsRefused()
        {
            Assert.Throws<InvalidDataException>(() => FilePreview.Render("a.docx", [1, 2, 3]));
        }

        /// <summary>
        /// A PDF is answered as it is and in place, whatever only claims to be one is not.
        /// </summary>
        [Fact]
        public void PdfIsAnsweredInPlace()
        {
            var content = Encoding.ASCII.GetBytes("%PDF-1.7 test");
            var response = FilePreviewResponse.Create("a.pdf", content);

            Assert.Equal(content, response.Content);
            Assert.Equal("inline", response.Header.ContentDisposition);
            Assert.IsType<WebCore.WebMessage.ResponseNotFound>(FilePreviewResponse.Create("a.pdf", Encoding.ASCII.GetBytes("<script>")));
            Assert.IsType<WebCore.WebMessage.ResponseNotFound>(FilePreviewResponse.Create("a.pdf", null));
        }

        /// <summary>
        /// A document is answered as a page of its own type, which no error page carries.
        /// </summary>
        [Fact]
        public void DocumentIsAnsweredAsPage()
        {
            var response = FilePreviewResponse.Create("a.docx", Word("<w:p/>"));

            Assert.Equal("application/xhtml+xml; charset=utf-8", response.Header.ContentType);
            Assert.Equal("inline", response.Header.ContentDisposition);
            Assert.IsType<WebCore.WebMessage.ResponseBadRequest>(FilePreviewResponse.Create("a.docx", [1, 2, 3]));
        }

        /// <summary>
        /// Renders a file. That the page is read as XML also proves it well formed.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <param name="content">The file.</param>
        /// <returns>The page.</returns>
        private static XElement Render(string fileName, byte[] content)
        {
            var page = XDocument.Parse(FilePreview.Render(fileName, content), LoadOptions.PreserveWhitespace).Root;

            // an HTML parser takes no notice of the end of an element that closes itself
            Assert.DoesNotContain(page.Descendants(), x => x.IsEmpty && x.Name.NamespaceName == "http://www.w3.org/1999/xhtml" && x.Name.LocalName is "div" or "span" or "td" && x.IsEmpty);

            return page;
        }

        /// <summary>
        /// Returns the sheets of a document.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <returns>The sheets.</returns>
        private static IEnumerable<XElement> Sheets(XElement page) => page.Descendants().Where(x => (string)x.Attribute("class") == "page");

        /// <summary>
        /// Builds a document with a style, a list, a footer and a picture to refer to.
        /// </summary>
        /// <param name="body">The content of the body.</param>
        /// <returns>The archive.</returns>
        private static byte[] Word(string body)
        {
            return Zip(("word/styles.xml", "<w:styles xmlns:w='urn:w'><w:style w:styleId='berschrift2'><w:name w:val='heading 2'/><w:pPr><w:outlineLvl w:val='1'/></w:pPr><w:rPr><w:b/></w:rPr></w:style></w:styles>"),
                ("word/numbering.xml", "<w:numbering xmlns:w='urn:w'><w:abstractNum w:abstractNumId='0'><w:lvl w:ilvl='0'><w:numFmt w:val='lowerRoman'/><w:suff w:val='space'/><w:lvlText w:val='(%1)'/></w:lvl></w:abstractNum><w:num w:numId='1'><w:abstractNumId w:val='0'/></w:num></w:numbering>"),
                ("word/_rels/document.xml.rels", "<Relationships><Relationship Id='f' Target='footer1.xml'/><Relationship Id='p' Target='media/a.png'/></Relationships>"),
                ("word/media/a.png", "png"),
                ("word/footer1.xml", "<w:ftr xmlns:w='urn:w'><w:p><w:fldSimple w:instr=' PAGE '><w:r><w:t>9</w:t></w:r></w:fldSimple><w:r><w:t>/</w:t></w:r><w:r><w:fldChar w:fldCharType='begin'/></w:r><w:r><w:instrText>NUMPAGES</w:instrText></w:r><w:r><w:fldChar w:fldCharType='separate'/></w:r><w:r><w:t>8</w:t></w:r><w:r><w:t>8</w:t></w:r><w:r><w:fldChar w:fldCharType='end'/></w:r></w:p></w:ftr>"),
                ("word/document.xml", $"<w:document xmlns:w='urn:w' xmlns:r='{Relations}'><w:body>{body}</w:body></w:document>"));
        }

        /// <summary>
        /// Builds an office archive of the given parts.
        /// </summary>
        /// <param name="parts">The names and texts of the parts.</param>
        /// <returns>The archive.</returns>
        private static byte[] Zip(params (string Name, string Text)[] parts)
        {
            using var stream = new MemoryStream();

            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                foreach (var (name, text) in parts)
                {
                    using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                    writer.Write(text);
                }
            }

            return stream.ToArray();
        }
    }
}
