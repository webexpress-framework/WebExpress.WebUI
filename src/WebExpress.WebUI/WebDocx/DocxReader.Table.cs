using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebDocx
{
    /// <summary>
    /// The tables of a Word document.
    /// </summary>
    internal sealed partial class DocxReader
    {
        /// <summary>
        /// A cell and where it stands in the grid.
        /// </summary>
        /// <param name="Node">The cell.</param>
        /// <param name="Column">The first column it covers.</param>
        /// <param name="Span">The number of columns it covers.</param>
        /// <param name="Merge">Whether it starts ("restart") or continues ("continue") a merge, or null.</param>
        private sealed record Field(XElement Node, int Column, int Span, string Merge);

        /// <summary>
        /// What the cells of a table share.
        /// </summary>
        /// <param name="Properties">The table properties, the nearest first.</param>
        /// <param name="Style">The styles of the table, the nearest first.</param>
        /// <param name="Look">The parts of the style that are switched on.</param>
        /// <param name="Rows">The cells by row.</param>
        /// <param name="Grid">The widths of the columns in pixels.</param>
        private sealed record Sheet(List<XElement> Properties, List<XElement> Style, HashSet<string> Look, List<(XElement Node, List<Field> Cells)> Rows, List<double> Grid);

        /// <summary>
        /// Renders a table, split where a row started a new sheet.
        /// </summary>
        /// <param name="table">The table.</param>
        /// <param name="flow">Where it goes.</param>
        private void Table(XElement table, Flow flow)
        {
            var own = OfficePackage.Child(table, "tblPr");
            var style = _styles.Chain(OfficePackage.Value(OfficePackage.Child(own, "tblStyle")) ?? _styles.DefaultTable);
            var properties = new[] { own }.Concat(style.Select(x => OfficePackage.Child(x, "tblPr"))).Where(x => x is not null).ToList();
            var rows = Rows(table).Select(x => (x, Fields(x))).Where(x => x.Item2.Count > 0).ToList();

            if (rows.Count == 0)
            {
                return;
            }

            var grid = OfficePackage.Children(OfficePackage.Child(table, "tblGrid"), "gridCol").Select(x => DocxStyles.Twips(OfficePackage.Attribute(x, "w")) ?? 0).ToList();
            var sheet = new Sheet(properties, style, Look(DocxStyles.First(properties, "tblLook")), rows, grid);
            var heads = rows.TakeWhile(x => OfficePackage.IsOn(OfficePackage.Child(x.x, "trPr", "tblHeader"))).Count();
            var start = 0;

            for (var index = 1; index <= rows.Count; index++)
            {
                var breaks = index < rows.Count && flow.Paged && StartsSheet(rows[index].x);

                if (index < rows.Count && !breaks)
                {
                    continue;
                }

                // the head is repeated on every sheet the table goes on on
                Place(Part(sheet, start > 0 && start >= heads ? heads : 0, start, index, flow.Width), flow);
                start = index;

                if (breaks)
                {
                    NewPage(flow);
                }
            }
        }

        /// <summary>
        /// Adds a table to the text.
        /// </summary>
        /// <param name="element">The table.</param>
        /// <param name="flow">Where it goes.</param>
        private static void Place(XElement element, Flow flow)
        {
            if (flow.After > 0)
            {
                element.SetAttributeValue("style", element.Attribute("style").Value + ";margin-top:" + OfficeMarkup.Pixels(flow.After));
            }

            flow.Host.Add(element);
            (flow.After, flow.Style, flow.NewColumn) = (0, null, false);
        }

        /// <summary>
        /// Lists the rows of a table, looking through what only wraps them.
        /// </summary>
        /// <param name="node">The table or wrapper, or null.</param>
        /// <returns>The rows.</returns>
        private static IEnumerable<XElement> Rows(XElement node)
        {
            return (node?.Elements() ?? []).SelectMany(x => x.Name.LocalName switch
            {
                "tr" => OfficePackage.Child(x, "trPr", "del") is null ? [x] : [],
                "sdt" => Rows(OfficePackage.Child(x, "sdtContent")),
                "customXml" or "ins" => Rows(x),
                _ => (IEnumerable<XElement>)[]
            });
        }

        /// <summary>
        /// Lists the cells of a row with their place in the grid.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>The cells.</returns>
        private static List<Field> Fields(XElement row)
        {
            static IEnumerable<XElement> Cells(XElement node) => (node?.Elements() ?? []).SelectMany(x => x.Name.LocalName switch
            {
                "tc" => [x],
                "sdt" => Cells(OfficePackage.Child(x, "sdtContent")),
                "customXml" => Cells(x),
                _ => (IEnumerable<XElement>)[]
            });

            var fields = new List<Field>();
            var column = (int)Math.Clamp(OfficePackage.Number(OfficePackage.Child(row, "trPr", "gridBefore"), "val") ?? 0, 0, 1000);

            foreach (var cell in Cells(row))
            {
                var properties = OfficePackage.Child(cell, "tcPr");
                var span = (int)Math.Clamp(OfficePackage.Number(OfficePackage.Child(properties, "gridSpan"), "val") ?? 1, 1, 1000);
                var merge = OfficePackage.Child(properties, "vMerge");
                fields.Add(new Field(cell, column, span, merge is null ? null : OfficePackage.Value(merge) ?? "continue"));
                column += span;
            }

            return fields;
        }

        /// <summary>
        /// Determines whether a row was the first of a sheet when Word laid the document out.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns><see langword="true"/> when a cell starts with the record of a break.</returns>
        private static bool StartsSheet(XElement row)
        {
            return OfficePackage.Children(row, "tc").Any(cell =>
                OfficePackage.IsOn(OfficePackage.Child(cell, "p", "pPr", "pageBreakBefore"))
                || cell.Descendants().FirstOrDefault(x => x.Name.LocalName is "lastRenderedPageBreak" or "t" or "drawing" or "pict" or "object")?.Name.LocalName == "lastRenderedPageBreak");
        }

        /// <summary>
        /// Reads which parts of the style of a table are switched on.
        /// </summary>
        /// <param name="look">The switches, or null.</param>
        /// <returns>The names of the parts.</returns>
        private static HashSet<string> Look(XElement look)
        {
            var bits = int.TryParse(OfficePackage.Value(look), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value) ? value : look is null ? 0x4A0 : 0;
            bool Set(string name, int bit) => OfficePackage.Attribute(look, name) is { } text ? text is "1" or "true" or "on" : (bits & bit) != 0;
            var parts = new HashSet<string>();

            foreach (var (name, on) in new[] { ("firstRow", Set("firstRow", 0x20)), ("lastRow", Set("lastRow", 0x40)), ("firstCol", Set("firstColumn", 0x80)), ("lastCol", Set("lastColumn", 0x100)), ("Horz", !Set("noHBand", 0x200)), ("Vert", !Set("noVBand", 0x400)) })
            {
                if (on)
                {
                    parts.Add(name);
                }
            }

            return parts;
        }

        /// <summary>
        /// Renders some rows of a table.
        /// </summary>
        /// <param name="sheet">The table.</param>
        /// <param name="heads">The number of head rows repeated above them.</param>
        /// <param name="start">The first row.</param>
        /// <param name="end">The row after the last one.</param>
        /// <param name="room">The width of the text in pixels.</param>
        /// <returns>The table.</returns>
        private XElement Part(Sheet sheet, int heads, int start, int end, double room)
        {
            var wide = DocxStyles.First(sheet.Properties, "tblW");
            var total = sheet.Grid.Sum();
            var asked = OfficePackage.Attribute(wide, "type") switch
            {
                "pct" => room * (OfficePackage.Attribute(wide, "w")?.EndsWith('%') == true ? OfficeTheme.Percent(OfficePackage.Attribute(wide, "w")) : OfficePackage.Number(wide, "w") / 5000) ?? 0,
                "dxa" => DocxStyles.Twips(OfficePackage.Attribute(wide, "w")) ?? 0,
                _ => 0
            };
            var width = total > 0 ? total : asked;
            var margins = DocxStyles.First(sheet.Properties, "tblCellMar");
            var indent = DocxStyles.Twips(OfficePackage.Attribute(DocxStyles.First(sheet.Properties, "tblInd"), "w")) ?? 0;

            // up to Word 2010 the text of the cells, not their border, stood at the margin
            var mode = OfficePackage.Children(OfficePackage.Child(_settings, "compat"), "compatSetting").FirstOrDefault(x => OfficePackage.Attribute(x, "name") == "compatibilityMode");

            if (OfficePackage.Number(mode, "val") is null or < 15)
            {
                indent -= DocxStyles.Twips(OfficePackage.Attribute(OfficePackage.Child(margins, "left") ?? OfficePackage.Child(margins, "start"), "w")) ?? 7.2;
            }

            var align = OfficePackage.Value(DocxStyles.First(sheet.Properties, "jc")) ?? OfficePackage.Attribute(DocxStyles.First(sheet.Properties, "tblpPr"), "tblpXSpec");
            var element = OfficeMarkup.Element("table", OfficeMarkup.Style(
                width > 0 ? "table-layout:fixed;width:" + OfficeMarkup.Pixels(width) : null,
                align switch { "center" => "margin-left:auto;margin-right:auto", "right" or "end" => "margin-left:auto", _ => "margin-left:" + OfficeMarkup.Pixels(indent) }));

            if (total > 0)
            {
                element.Add(new XElement(OfficeMarkup.Html + "colgroup", sheet.Grid.Select(x => OfficeMarkup.Element("col", "width:" + OfficeMarkup.Pixels(x)))));
            }

            var body = OfficeMarkup.Element("tbody", null);
            var rows = Enumerable.Range(0, heads).Concat(Enumerable.Range(start, end - start)).ToList();

            for (var index = 0; index < rows.Count; index++)
            {
                body.Add(Row(sheet, rows, index, margins));
            }

            element.Add(body);

            return element;
        }

        /// <summary>
        /// Renders a row.
        /// </summary>
        /// <param name="sheet">The table.</param>
        /// <param name="shown">The rows rendered together.</param>
        /// <param name="index">The position of the row among them.</param>
        /// <param name="margins">The margins of the cells, or null.</param>
        /// <returns>The row.</returns>
        private XElement Row(Sheet sheet, List<int> shown, int index, XElement margins)
        {
            var (node, cells) = sheet.Rows[shown[index]];
            var height = OfficePackage.Child(node, "trPr", "trHeight");
            var row = OfficeMarkup.Element("tr", DocxStyles.Twips(OfficePackage.Value(height)) is { } pixels ? "height:" + OfficeMarkup.Pixels(pixels) : null);

            if (cells[0].Column > 0)
            {
                row.Add(OfficeMarkup.Element("td", "padding:0", new XAttribute("colspan", cells[0].Column)));
            }

            foreach (var cell in cells)
            {
                Field Below(int position) => sheet.Rows[shown[position]].Cells.FirstOrDefault(x => x.Column == cell.Column && x.Merge == "continue");

                // a merge goes on where the cell at the same column above belongs to it
                if (cell.Merge == "continue" && index > 0 && sheet.Rows[shown[index - 1]].Cells.Any(x => x.Column == cell.Column && x.Merge is not null))
                {
                    continue;
                }

                var span = 1;

                while (cell.Merge is not null && index + span < shown.Count && Below(index + span) is not null)
                {
                    span++;
                }

                row.Add(Cell(sheet, cell, shown[index], shown[index + span - 1], span, margins));
            }

            return row;
        }

        /// <summary>
        /// Renders a cell.
        /// </summary>
        /// <param name="sheet">The table.</param>
        /// <param name="cell">The cell.</param>
        /// <param name="row">Its row.</param>
        /// <param name="last">The last row it covers.</param>
        /// <param name="span">The number of rows it covers.</param>
        /// <param name="margins">The margins of the cells, or null.</param>
        /// <returns>The cell.</returns>
        private XElement Cell(Sheet sheet, Field cell, int row, int last, int span, XElement margins)
        {
            var columns = Math.Max(sheet.Grid.Count, sheet.Rows.Max(x => x.Cells[^1].Column + x.Cells[^1].Span));
            var edges = (Top: row == 0, Bottom: last == sheet.Rows.Count - 1, Left: cell.Column == 0, Right: cell.Column + cell.Span >= columns);
            var parts = Parts(sheet, row, cell.Column, edges.Bottom, edges.Right);
            var own = OfficePackage.Child(cell.Node, "tcPr");
            var formats = new[] { own }.Concat(parts.Select(x => OfficePackage.Child(x, "tcPr"))).Concat(sheet.Style.Select(x => OfficePackage.Child(x, "tcPr"))).Where(x => x is not null).ToList();

            string Border(string side, string other, string inner, bool edge)
            {
                foreach (var borders in formats.Select(x => OfficePackage.Child(x, "tcBorders"))
                    .Concat(parts.Select(x => OfficePackage.Child(x, "tblPr", "tblBorders")))
                    .Concat(sheet.Properties.Select(x => OfficePackage.Child(x, "tblBorders"))))
                {
                    var direct = borders?.Name.LocalName == "tcBorders" || edge;
                    var found = direct ? OfficePackage.Child(borders, side) ?? OfficePackage.Child(borders, other) : null;

                    if (_styles.Border(found ?? (edge ? null : OfficePackage.Child(borders, inner))) is { } value)
                    {
                        return value;
                    }
                }

                return null;
            }

            double Margin(string side, string other, double fallback)
            {
                var set = OfficePackage.Child(own, "tcMar");
                var margin = OfficePackage.Child(set, side) ?? OfficePackage.Child(set, other) ?? OfficePackage.Child(margins, side) ?? OfficePackage.Child(margins, other);

                return DocxStyles.Twips(OfficePackage.Attribute(margin, "w")) ?? fallback;
            }

            static string Side(string name, string value) => value is null ? null : $"border-{name}:{value}";

            var shading = formats.Select(x => OfficePackage.Child(x, "shd")).Where(x => x is not null).Select(_styles.Shading).FirstOrDefault();
            var direction = OfficePackage.Value(DocxStyles.First(formats, "textDirection"));
            var (left, right) = (Margin("left", "start", 7.2), Margin("right", "end", 7.2));
            var element = OfficeMarkup.Element("td", OfficeMarkup.Style(
                $"padding:{OfficeMarkup.Pixels(Margin("top", "top", 0))} {OfficeMarkup.Pixels(right)} {OfficeMarkup.Pixels(Margin("bottom", "bottom", 0))} {OfficeMarkup.Pixels(left)}",
                "vertical-align:" + (OfficePackage.Value(DocxStyles.First(formats, "vAlign")) switch { "center" => "middle", "bottom" => "bottom", _ => "top" }),
                shading is null ? null : "background:" + shading.Value.ToCss(),

                // text of the automatic colour turns white on a dark ground
                shading is { } ground && 0.3 * ground.Red + 0.59 * ground.Green + 0.11 * ground.Blue < 60 ? "color:#fff" : null,
                Side("top", Border("top", "top", "insideH", edges.Top)),
                Side("bottom", Border("bottom", "bottom", "insideH", edges.Bottom)),
                Side("left", Border("left", "start", "insideV", edges.Left)),
                Side("right", Border("right", "end", "insideV", edges.Right))));

            if (cell.Span > 1)
            {
                element.SetAttributeValue("colspan", cell.Span);
            }

            if (span > 1)
            {
                element.SetAttributeValue("rowspan", span);
            }

            var width = sheet.Grid.Skip(cell.Column).Take(cell.Span).Sum();
            var host = element;

            if (direction is "btLr" or "tbRl" or "tbRlV")
            {
                host = OfficeMarkup.Element("div", "writing-mode:vertical-rl;max-height:100%" + (direction == "btLr" ? ";transform:rotate(180deg)" : null));
                element.Add(host);
            }

            var sources = parts.Concat(sheet.Style).ToList();
            Inner(cell.Node, host, width > 0 ? Math.Max(1, width - left - right) : 200, new Lent(
                [.. sources.Select(x => OfficePackage.Child(x, "rPr")).Where(x => x is not null)],
                [.. sources.Select(x => OfficePackage.Child(x, "pPr")).Where(x => x is not null)]));

            return element;
        }

        /// <summary>
        /// Lists the parts of the style of a table that reach a cell.
        /// </summary>
        /// <param name="sheet">The table.</param>
        /// <param name="row">The row.</param>
        /// <param name="column">The column.</param>
        /// <param name="lastRow">Whether it is the last row.</param>
        /// <param name="lastColumn">Whether it is the last column.</param>
        /// <returns>The parts, the strongest first.</returns>
        private static List<XElement> Parts(Sheet sheet, int row, int column, bool lastRow, bool lastColumn)
        {
            var look = sheet.Look;
            var (top, bottom, left, right) = (look.Contains("firstRow") && row == 0, look.Contains("lastRow") && lastRow, look.Contains("firstCol") && column == 0, look.Contains("lastCol") && lastColumn);
            double Size(string name) => OfficePackage.Number(DocxStyles.First(sheet.Properties, name), "val") is > 0 and var size ? size : 1;
            var (down, across) = (row - (look.Contains("firstRow") ? 1 : 0), column - (look.Contains("firstCol") ? 1 : 0));

            var names = new[]
            {
                top && left ? "nwCell" : null, top && right ? "neCell" : null, bottom && left ? "swCell" : null, bottom && right ? "seCell" : null,
                top ? "firstRow" : null, bottom ? "lastRow" : null, left ? "firstCol" : null, right ? "lastCol" : null,
                look.Contains("Horz") && !top && !bottom ? (int)(down / Size("tblStyleRowBandSize")) % 2 == 0 ? "band1Horz" : "band2Horz" : null,
                look.Contains("Vert") && !left && !right ? (int)(across / Size("tblStyleColBandSize")) % 2 == 0 ? "band1Vert" : "band2Vert" : null
            };

            return [.. names.Where(x => x is not null).SelectMany(name => sheet.Style.SelectMany(x => OfficePackage.Children(x, "tblStylePr")).Where(x => OfficePackage.Attribute(x, "type") == name))];
        }
    }
}
