using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;

namespace WebExpress.WebUI.WebXlsx
{
    internal sealed partial class XlsxWriter
    {
        /// <summary>
        /// Writes the notes of a sheet: the comment part with their text and the VML part with
        /// the boxes Excel draws them in. Excel shows no note without its box.
        /// </summary>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="number">The number of the parts.</param>
        private void WriteComments(XlsxWorksheet sheet, int number)
        {
            var comments = sheet.Comments.ToList();
            var authors = comments.Select(x => x.Author ?? "").Distinct(StringComparer.Ordinal).ToList();

            WritePart($"xl/comments{number}.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.comments+xml", writer =>
            {
                var ns = XlsxXml.Main;

                writer.WriteStartElement("comments", ns);
                writer.WriteStartElement("authors", ns);

                foreach (var author in authors)
                {
                    writer.WriteElementString("author", ns, XlsxXml.Clean(author));
                }

                writer.WriteEndElement();
                writer.WriteStartElement("commentList", ns);

                foreach (var comment in comments)
                {
                    writer.WriteStartElement("comment", ns);
                    writer.WriteAttributeString("ref", comment.Reference);
                    writer.WriteAttributeString("authorId", XlsxXml.Number(authors.IndexOf(comment.Author ?? "")));
                    writer.WriteStartElement("text", ns);
                    XlsxXml.WriteText(writer, null, "t", ns, XlsxXml.Encode(comment.Text ?? ""));
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
                writer.WriteEndElement();
            });

            _defaults.Add("vml");
            WriteXml($"xl/drawings/vmlDrawing{number}.vml", writer => WriteNoteShapes(writer, comments, number));
        }

        /// <summary>
        /// Writes the VML boxes of the notes.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="comments">The notes.</param>
        /// <param name="number">The number of the part, which keeps shape ids unique across sheets.</param>
        private static void WriteNoteShapes(XmlWriter writer, IReadOnlyList<XlsxComment> comments, int number)
        {
            const string v = "urn:schemas-microsoft-com:vml";
            const string o = "urn:schemas-microsoft-com:office:office";
            const string x = "urn:schemas-microsoft-com:office:excel";

            writer.WriteStartElement("xml");
            writer.WriteAttributeString("xmlns", "v", null, v);
            writer.WriteAttributeString("xmlns", "o", null, o);
            writer.WriteAttributeString("xmlns", "x", null, x);

            writer.WriteStartElement("o", "shapelayout", o);
            writer.WriteAttributeString("v", "ext", v, "edit");
            writer.WriteStartElement("o", "idmap", o);
            writer.WriteAttributeString("v", "ext", v, "edit");
            writer.WriteAttributeString("data", XlsxXml.Number(number));
            writer.WriteEndElement();
            writer.WriteEndElement();

            writer.WriteStartElement("v", "shapetype", v);
            writer.WriteAttributeString("id", "_x0000_t202");
            writer.WriteAttributeString("coordsize", "21600,21600");
            writer.WriteAttributeString("o", "spt", o, "202");
            writer.WriteAttributeString("path", "m,l,21600r21600,l21600,xe");
            writer.WriteStartElement("v", "stroke", v);
            writer.WriteAttributeString("joinstyle", "miter");
            writer.WriteEndElement();
            writer.WriteStartElement("v", "path", v);
            writer.WriteAttributeString("gradientshapeok", "t");
            writer.WriteAttributeString("o", "connecttype", o, "rect");
            writer.WriteEndElement();
            writer.WriteEndElement();

            for (var i = 0; i < comments.Count; i++)
            {
                var comment = comments[i];

                // the box is anchored by cells; a default column is 64 and a row 20 pixels
                var columns = Math.Max(1, (int)Math.Ceiling(comment.Width / 64.0));
                var rows = Math.Max(1, (int)Math.Ceiling(comment.Height / 20.0));
                var left = comment.Column + 1;
                var top = Math.Max(0, comment.Row - 1);
                var anchor = string.Create(CultureInfo.InvariantCulture, $"{left}, 15, {top}, 10, {left + columns}, 15, {top + rows}, 4");
                var style = string.Create(CultureInfo.InvariantCulture,
                    $"position:absolute;margin-left:{(left * 48) + 11.25}pt;margin-top:{top * 15 + 1.5}pt;width:{comment.Width * 0.75}pt;height:{comment.Height * 0.75}pt;z-index:{i + 1};visibility:{(comment.Visible ? "visible" : "hidden")}");

                writer.WriteStartElement("v", "shape", v);
                writer.WriteAttributeString("id", string.Create(CultureInfo.InvariantCulture, $"_x0000_s{number * 1024 + i + 1}"));
                writer.WriteAttributeString("type", "#_x0000_t202");
                writer.WriteAttributeString("style", style);
                writer.WriteAttributeString("fillcolor", "#ffffe1");
                writer.WriteAttributeString("o", "insetmode", o, "auto");

                writer.WriteStartElement("v", "fill", v);
                writer.WriteAttributeString("color2", "#ffffe1");
                writer.WriteEndElement();
                writer.WriteStartElement("v", "shadow", v);
                writer.WriteAttributeString("on", "t");
                writer.WriteAttributeString("color", "black");
                writer.WriteAttributeString("obscured", "t");
                writer.WriteEndElement();
                writer.WriteStartElement("v", "path", v);
                writer.WriteAttributeString("o", "connecttype", o, "none");
                writer.WriteEndElement();
                writer.WriteStartElement("v", "textbox", v);
                writer.WriteAttributeString("style", "mso-direction-alt:auto");
                writer.WriteStartElement("div");
                writer.WriteAttributeString("style", "text-align:left");
                writer.WriteEndElement();
                writer.WriteEndElement();

                writer.WriteStartElement("x", "ClientData", x);
                writer.WriteAttributeString("ObjectType", "Note");
                writer.WriteElementString("x", "MoveWithCells", x, "");
                writer.WriteElementString("x", "SizeWithCells", x, "");
                writer.WriteElementString("x", "Anchor", x, anchor);
                writer.WriteElementString("x", "AutoFill", x, "False");
                writer.WriteElementString("x", "Row", x, XlsxXml.Number(comment.Row));
                writer.WriteElementString("x", "Column", x, XlsxXml.Number(comment.Column));

                if (comment.Visible)
                {
                    writer.WriteElementString("x", "Visible", x, "");
                }

                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes the drawing of a sheet with its pictures and charts.
        /// </summary>
        /// <param name="sheet">The worksheet.</param>
        /// <param name="number">The number of the drawing part.</param>
        private void WriteDrawing(XlsxWorksheet sheet, int number)
        {
            var path = $"xl/drawings/drawing{number}.xml";
            var relationships = new Relationships();
            var images = new List<(XlsxImage Image, string Id)>();
            var charts = new List<(XlsxChart Chart, string Id)>();

            foreach (var image in sheet.Images)
            {
                var media = ++_imageParts;
                var target = $"media/image{media}.{image.Extension}";

                _defaults.Add(image.Extension);
                WriteBinary("xl/" + target, image.Data.Span);
                images.Add((image, relationships.Add("image", "../" + target)));
            }

            foreach (var chart in sheet.Charts)
            {
                var chartNumber = ++_chartParts;

                WritePart($"xl/charts/chart{chartNumber}.xml", "application/vnd.openxmlformats-officedocument.drawingml.chart+xml", w => WriteChart(w, sheet, chart));
                charts.Add((chart, relationships.Add("chart", $"../charts/chart{chartNumber}.xml")));
            }

            WritePart(path, "application/vnd.openxmlformats-officedocument.drawing+xml", writer =>
            {
                var xdr = XlsxXml.SpreadsheetDrawing;
                var a = XlsxXml.Drawing;
                var shapeId = 2;

                writer.WriteStartElement("xdr", "wsDr", xdr);
                writer.WriteAttributeString("xmlns", "a", null, a);
                writer.WriteAttributeString("xmlns", "r", null, XlsxXml.Relationships);

                foreach (var (image, id) in images)
                {
                    WriteAnchorStart(writer, image.Row, image.Column, image.OffsetX, image.OffsetY, image.Width, image.Height);

                    writer.WriteStartElement("xdr", "pic", xdr);
                    writer.WriteStartElement("xdr", "nvPicPr", xdr);
                    writer.WriteStartElement("xdr", "cNvPr", xdr);
                    writer.WriteAttributeString("id", XlsxXml.Number(shapeId));
                    writer.WriteAttributeString("name", XlsxXml.Clean(image.Name ?? $"Picture {shapeId - 1}"));

                    if (!string.IsNullOrEmpty(image.Description))
                    {
                        writer.WriteAttributeString("descr", XlsxXml.Clean(image.Description));
                    }

                    writer.WriteEndElement();
                    writer.WriteStartElement("xdr", "cNvPicPr", xdr);
                    writer.WriteStartElement("a", "picLocks", a);
                    writer.WriteAttributeString("noChangeAspect", "1");
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                    writer.WriteEndElement();

                    writer.WriteStartElement("xdr", "blipFill", xdr);
                    writer.WriteStartElement("a", "blip", a);
                    writer.WriteAttributeString("r", "embed", XlsxXml.Relationships, id);
                    writer.WriteEndElement();
                    writer.WriteStartElement("a", "stretch", a);
                    writer.WriteElementString("a", "fillRect", a, null);
                    writer.WriteEndElement();
                    writer.WriteEndElement();

                    writer.WriteStartElement("xdr", "spPr", xdr);
                    WriteTransform(writer, "a", a, image.Width, image.Height);
                    writer.WriteStartElement("a", "prstGeom", a);
                    writer.WriteAttributeString("prst", "rect");
                    writer.WriteElementString("a", "avLst", a, null);
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                    writer.WriteEndElement();

                    WriteAnchorEnd(writer);
                    shapeId++;
                }

                foreach (var (chart, id) in charts)
                {
                    WriteAnchorStart(writer, chart.Row, chart.Column, chart.OffsetX, chart.OffsetY, chart.Width, chart.Height);

                    writer.WriteStartElement("xdr", "graphicFrame", xdr);
                    writer.WriteAttributeString("macro", "");
                    writer.WriteStartElement("xdr", "nvGraphicFramePr", xdr);
                    writer.WriteStartElement("xdr", "cNvPr", xdr);
                    writer.WriteAttributeString("id", XlsxXml.Number(shapeId));
                    writer.WriteAttributeString("name", XlsxXml.Clean(chart.Name ?? $"Chart {shapeId - 1}"));
                    writer.WriteEndElement();
                    writer.WriteElementString("xdr", "cNvGraphicFramePr", xdr, null);
                    writer.WriteEndElement();
                    WriteTransform(writer, "xdr", xdr, 0, 0);
                    writer.WriteStartElement("a", "graphic", a);
                    writer.WriteStartElement("a", "graphicData", a);
                    writer.WriteAttributeString("uri", XlsxXml.Chart);
                    writer.WriteStartElement("c", "chart", XlsxXml.Chart);
                    writer.WriteAttributeString("r", "id", XlsxXml.Relationships, id);
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                    writer.WriteEndElement();

                    WriteAnchorEnd(writer);
                    shapeId++;
                }

                writer.WriteEndElement();
            });

            WriteRelationships(path, relationships);
        }

        /// <summary>
        /// Opens an anchor that pins an object to a cell and gives it a fixed size.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        /// <param name="offsetX">The horizontal offset in pixels.</param>
        /// <param name="offsetY">The vertical offset in pixels.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        private static void WriteAnchorStart(XmlWriter writer, int row, int column, int offsetX, int offsetY, int width, int height)
        {
            var xdr = XlsxXml.SpreadsheetDrawing;

            writer.WriteStartElement("xdr", "oneCellAnchor", xdr);
            writer.WriteStartElement("xdr", "from", xdr);
            writer.WriteElementString("xdr", "col", xdr, XlsxXml.Number(column));
            writer.WriteElementString("xdr", "colOff", xdr, XlsxXml.Number(Math.Max(0, offsetX) * XlsxXml.EmuPerPixel));
            writer.WriteElementString("xdr", "row", xdr, XlsxXml.Number(row));
            writer.WriteElementString("xdr", "rowOff", xdr, XlsxXml.Number(Math.Max(0, offsetY) * XlsxXml.EmuPerPixel));
            writer.WriteEndElement();
            writer.WriteStartElement("xdr", "ext", xdr);
            writer.WriteAttributeString("cx", XlsxXml.Number(width * XlsxXml.EmuPerPixel));
            writer.WriteAttributeString("cy", XlsxXml.Number(height * XlsxXml.EmuPerPixel));
            writer.WriteEndElement();
        }

        /// <summary>
        /// Closes an anchor.
        /// </summary>
        /// <param name="writer">The writer.</param>
        private static void WriteAnchorEnd(XmlWriter writer)
        {
            writer.WriteElementString("xdr", "clientData", XlsxXml.SpreadsheetDrawing, null);
            writer.WriteEndElement();
        }

        /// <summary>
        /// Writes a transform; the anchor decides the actual position.
        /// </summary>
        /// <param name="writer">The writer.</param>
        /// <param name="prefix">The prefix of the transform element.</param>
        /// <param name="ns">The namespace of the transform element.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        private static void WriteTransform(XmlWriter writer, string prefix, string ns, int width, int height)
        {
            var a = XlsxXml.Drawing;

            writer.WriteStartElement(prefix, "xfrm", ns);
            writer.WriteStartElement("a", "off", a);
            writer.WriteAttributeString("x", "0");
            writer.WriteAttributeString("y", "0");
            writer.WriteEndElement();
            writer.WriteStartElement("a", "ext", a);
            writer.WriteAttributeString("cx", XlsxXml.Number(width * XlsxXml.EmuPerPixel));
            writer.WriteAttributeString("cy", XlsxXml.Number(height * XlsxXml.EmuPerPixel));
            writer.WriteEndElement();
            writer.WriteEndElement();
        }
    }
}
