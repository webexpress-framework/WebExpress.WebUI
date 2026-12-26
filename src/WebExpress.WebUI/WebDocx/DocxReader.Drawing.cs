using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebDocx
{
    /// <summary>
    /// The pictures, shapes and text boxes of a Word document, in the line or placed freely.
    /// </summary>
    internal sealed partial class DocxReader
    {
        /// <summary>
        /// Renders a drawing.
        /// </summary>
        /// <param name="node">The drawing.</param>
        /// <param name="tokens">The content of the paragraph it is added to.</param>
        /// <param name="room">The width of the text in pixels.</param>
        private void Drawing(XElement node, List<Token> tokens, double room)
        {
            foreach (var frame in node.Elements().Where(x => x.Name.LocalName is "inline" or "anchor"))
            {
                var extent = OfficePackage.Child(frame, "extent");
                var (width, height) = ((OfficePackage.Number(extent, "cx") ?? 0) / OfficeMarkup.EmuPerPixel, (OfficePackage.Number(extent, "cy") ?? 0) / OfficeMarkup.EmuPerPixel);
                var hidden = OfficePackage.Attribute(OfficePackage.Child(frame, "docPr"), "hidden") is "1" or "true";

                if (hidden)
                {
                    continue;
                }

                var picture = OfficeMarkup.Draw("svg", ("width", OfficeMarkup.Number(width)), ("height", OfficeMarkup.Number(height)), ("overflow", "visible"));
                picture.Add(_renderer.Graphic(OfficePackage.Child(frame, "graphic", "graphicData"), Scene(), width, height));

                if (frame.Name.LocalName == "inline")
                {
                    tokens.Add(new Piece(picture, width));
                    continue;
                }

                var wrap = frame.Elements().Select(x => x.Name.LocalName).FirstOrDefault(x => x.StartsWith("wrap", StringComparison.Ordinal)) ?? "wrapNone";
                var (x, y, onPage) = Position(frame, width, height);
                double Gap(string name) => (OfficePackage.Number(frame, name) ?? 0) / OfficeMarkup.EmuPerPixel;

                if (wrap is "wrapNone" || onPage && _numbers is not null)
                {
                    tokens.Add(Free(picture, x, y, width, height, OfficePackage.Attribute(frame, "behindDoc") is "1" or "true", onPage));
                }
                else if (wrap == "wrapTopAndBottom")
                {
                    var left = Math.Max(0, x - _page.Section.Left);
                    tokens.Add(new Piece(OfficeMarkup.Element("span", $"display:block;text-indent:0;text-align:left;margin:{OfficeMarkup.Pixels(Math.Max(0, onPage ? 0 : y) + Gap("distT"))} 0 {OfficeMarkup.Pixels(Gap("distB"))} {OfficeMarkup.Pixels(left)};line-height:0", picture), 0));
                }
                else
                {
                    // text runs around the drawing on the side with more room
                    var left = x - _page.Section.Left;
                    var right = left + width / 2 > room / 2;
                    var edge = right ? Math.Max(0, room - left - width) : Math.Max(0, left);
                    var top = onPage ? 0 : Math.Max(0, y);
                    tokens.Insert(0, new Piece(OfficeMarkup.Element("span", OfficeMarkup.Style("float:" + (right ? "right" : "left"), "text-indent:0;line-height:0",
                        $"margin:{OfficeMarkup.Pixels(top)} {OfficeMarkup.Pixels(right ? edge : Gap("distR"))} {OfficeMarkup.Pixels(Gap("distB"))} {OfficeMarkup.Pixels(right ? Gap("distL") : edge)}"), picture), 0));
                }
            }
        }

        /// <summary>
        /// Places a drawing above or below the text without moving it.
        /// </summary>
        /// <param name="picture">The drawing.</param>
        /// <param name="x">The distance from the left edge of the sheet.</param>
        /// <param name="y">The distance from the upper edge of the sheet or of the paragraph.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <param name="behind">Whether it lies below the text.</param>
        /// <param name="onPage">Whether it is placed on the sheet instead of the paragraph.</param>
        /// <returns>The content.</returns>
        private static Placed Free(XElement picture, double x, double y, double width, double height, bool behind, bool onPage)
        {
            return new Placed(OfficeMarkup.Element("div", $"position:absolute;text-indent:0;line-height:0;top:{OfficeMarkup.Pixels(y)};width:{OfficeMarkup.Pixels(width)};height:{OfficeMarkup.Pixels(height)};z-index:{(behind ? -1 : 1)}", picture), x, onPage);
        }

        /// <summary>
        /// Finds the place of a free drawing.
        /// </summary>
        /// <param name="frame">The anchor.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <returns>The distance from the left edge of the sheet, that from the upper edge of the
        /// sheet or the paragraph, and whether it is the sheet.</returns>
        private (double X, double Y, bool OnPage) Position(XElement frame, double width, double height)
        {
            // a share of the sheet is written beside the distance it amounts to
            XElement Axis(string name) => OfficePackage.Child(frame, name)
                ?? OfficePackage.Children(frame, "AlternateContent").Select(x => OfficePackage.Child(OfficePackage.Child(x, "Fallback"), name)).FirstOrDefault(x => x is not null);
            var section = _page.Section;

            double Find(XElement axis, double start, double room, double size)
            {
                var offset = (OfficePackage.Number(OfficePackage.Child(axis, "posOffset")?.Value) ?? 0) / OfficeMarkup.EmuPerPixel;

                return OfficePackage.Child(axis, "align")?.Value.Trim() switch
                {
                    "center" => start + (room - size) / 2,
                    "right" or "bottom" or "outside" => start + room - size,
                    "left" or "top" or "inside" => start,
                    _ => start + offset
                };
            }

            var (across, down) = (Axis("positionH"), Axis("positionV"));
            var (left, wide) = OfficePackage.Attribute(across, "relativeFrom") switch
            {
                "page" => (0, section.Width),
                "leftMargin" or "insideMargin" => (0, section.Left),
                "rightMargin" or "outsideMargin" => (section.Width - section.Right, section.Right),
                "margin" => (section.Left, section.TextWidth),
                _ => (section.Left, section.ColumnWidth)
            };
            var from = OfficePackage.Attribute(down, "relativeFrom");
            var onPage = from is "page" or "margin" or "topMargin" or "bottomMargin";
            var (top, tall) = from switch
            {
                "page" => (0, section.Height),
                "margin" => (section.Top, section.Height - section.Top - section.Bottom),
                "topMargin" => (0, section.Top),
                "bottomMargin" => (section.Height - section.Bottom, section.Bottom),
                _ => (0.0, 0.0)
            };

            return (Find(across, left, wide, width), Find(down, top, tall, height), onPage);
        }

        /// <summary>
        /// Describes what the drawings of the part being read refer to.
        /// </summary>
        /// <returns>The scene.</returns>
        private DrawingScene Scene()
        {
            var scene = new DrawingScene { Part = _part, Theme = _styles.Theme };
            var writer = new DrawingText(scene);

            return new DrawingScene
            {
                Part = _part,
                Theme = _styles.Theme,
                Text = (shape, width, height, color) => OfficePackage.Child(shape, "txBody") is { } body
                    ? writer.Box(body, new DrawingTextStyle([], [], color), width, height)
                    : TextBox(OfficePackage.Child(shape, "txbx", "txbxContent"), OfficePackage.Child(shape, "bodyPr"), color, width, height)
            };
        }

        /// <summary>
        /// Renders the text of a shape, which is written like that of the document.
        /// </summary>
        /// <param name="content">The blocks, or null.</param>
        /// <param name="properties">The properties of the text box, or null.</param>
        /// <param name="color">The colour the shape asks for, or null.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <returns>The element, or <see langword="null"/> for no text.</returns>
        private XElement TextBox(XElement content, XElement properties, OfficeColor? color, double width, double height)
        {
            if (content is null)
            {
                return null;
            }

            double Inset(string name, double fallback) => (OfficePackage.Number(properties, name) ?? fallback) / OfficeMarkup.EmuPerPixel;
            var (left, right) = (Inset("lIns", 91440), Inset("rIns", 91440));
            var direction = OfficePackage.Attribute(properties, "vert");
            var turned = direction is "vert" or "vert270" or "eaVert";
            var (w, h) = turned ? (height, width) : (width, height);
            var text = OfficeMarkup.Element("div", null);
            Inner(content, text, Math.Max(1, w - left - right));

            var box = OfficeMarkup.Element("div", OfficeMarkup.Style("display:flex;flex-direction:column;box-sizing:border-box;line-height:normal",
                $"width:{OfficeMarkup.Pixels(w)};height:{OfficeMarkup.Pixels(h)}",
                $"padding:{OfficeMarkup.Pixels(Inset("tIns", 45720))} {OfficeMarkup.Pixels(right)} {OfficeMarkup.Pixels(Inset("bIns", 45720))} {OfficeMarkup.Pixels(left)}",
                "justify-content:" + (OfficePackage.Attribute(properties, "anchor") switch { "ctr" => "center", "b" => "flex-end", _ => "flex-start" }),
                color is null ? null : "color:" + color.Value.ToCss()), text);
            var host = OfficeMarkup.Draw("foreignObject", ("width", OfficeMarkup.Number(w)), ("height", OfficeMarkup.Number(h)), ("overflow", "visible"),
                ("transform", !turned ? null : direction == "vert270" ? $"translate(0 {OfficeMarkup.Number(height)}) rotate(-90)" : $"translate({OfficeMarkup.Number(width)} 0) rotate(90)"));
            host.Add(box);

            return host;
        }

        /// <summary>
        /// Renders a drawing in the older notation, which embedded objects such as formulas
        /// still use: their picture, a text box, a line or the word behind the text.
        /// </summary>
        /// <param name="node">The object or picture.</param>
        /// <param name="tokens">The content of the paragraph it is added to.</param>
        /// <param name="room">The width of the text in pixels.</param>
        private void Vector(XElement node, List<Token> tokens, double room)
        {
            foreach (var shape in node.Elements().SelectMany(x => x.Name.LocalName == "group" ? x.Elements() : [x]).Where(x => x.Name.LocalName is "shape" or "rect" or "roundrect" or "oval" or "line"))
            {
                var style = (OfficePackage.Attribute(shape, "style") ?? string.Empty).Split(';')
                    .Select(x => x.Split(':', 2)).Where(x => x.Length == 2)
                    .GroupBy(x => x[0].Trim().ToLowerInvariant()).ToDictionary(x => x.Key, x => x.Last()[1].Trim());
                double Length(string name) => (DocxStyles.Points(style.GetValueOrDefault(name)) ?? 0) * 96 / 72;

                if (OfficePackage.Attribute(shape, "hr") is "t" or "true")
                {
                    tokens.Add(new Piece(OfficeMarkup.Element("span", "display:inline-block;width:100%;border-top:1px solid #a0a0a0;vertical-align:middle"), 0));
                    continue;
                }

                var (width, height) = (Length("width"), Length("height"));

                // a member of a group is measured in units of the group
                if (width <= 0 || height <= 0 || shape.Parent != node)
                {
                    (width, height) = shape.Parent != node ? (Math.Min(room, 300), 150) : (Math.Max(width, 1), Math.Max(height, 1));
                }

                var picture = OfficeMarkup.Draw("svg", ("width", OfficeMarkup.Number(width)), ("height", OfficeMarkup.Number(height)), ("overflow", "visible"));

                if (OfficePackage.Child(shape, "imagedata") is { } image)
                {
                    picture.Add(_renderer.Image(_package.Target(_part, OfficePackage.Reference(image, "id")), width, height));
                }
                else if (OfficePackage.Child(shape, "textpath") is { } word)
                {
                    picture.Add(Word(shape, OfficePackage.Attribute(word, "string"), OfficePackage.Number(style.GetValueOrDefault("rotation")) ?? 0, width, height));
                }
                else if (OfficePackage.Child(shape, "textbox", "txbxContent") is { } content)
                {
                    if (OfficePackage.Attribute(shape, "stroked") is not ("f" or "false"))
                    {
                        picture.Add(OfficeMarkup.Draw("rect", ("width", OfficeMarkup.Number(width)), ("height", OfficeMarkup.Number(height)), ("fill", "none"), ("stroke", "#000000")));
                    }

                    picture.Add(TextBox(content, null, null, width, height));
                }
                else
                {
                    continue;
                }

                if (style.GetValueOrDefault("position") != "absolute")
                {
                    tokens.Add(new Piece(picture, width));
                    continue;
                }

                var section = _page.Section;
                var onPage = style.GetValueOrDefault("mso-position-vertical-relative") is "page" or "margin";
                var (left, wide) = style.GetValueOrDefault("mso-position-horizontal-relative") == "page" ? (0, section.Width) : (section.Left, section.TextWidth);
                var (top, tall) = !onPage ? (0, 0) : style["mso-position-vertical-relative"] == "page" ? (0, section.Height) : (section.Top, section.Height - section.Top - section.Bottom);
                var x = style.GetValueOrDefault("mso-position-horizontal") switch { "center" => left + (wide - width) / 2, "right" => left + wide - width, "left" => left, _ => left + Length("margin-left") };
                var y = style.GetValueOrDefault("mso-position-vertical") switch { "center" => top + (tall - height) / 2, "bottom" => top + tall - height, "top" => top, _ => top + Length("margin-top") };
                tokens.Add(Free(picture, x, y, width, height, OfficePackage.Number(style.GetValueOrDefault("z-index")) < 0, onPage));
            }
        }

        /// <summary>
        /// Draws a word stretched over its frame, as a watermark is written.
        /// </summary>
        /// <param name="shape">The shape.</param>
        /// <param name="text">The word, or null.</param>
        /// <param name="angle">The rotation in degrees.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <returns>The element.</returns>
        private static XElement Word(XElement shape, string text, double angle, double width, double height)
        {
            var color = OfficePackage.Attribute(shape, "fillcolor") ?? "silver";
            var element = OfficeMarkup.Draw("text", ("x", OfficeMarkup.Number(width / 2)), ("y", OfficeMarkup.Number(height * 0.85)), ("text-anchor", "middle"), ("font-family", "sans-serif"),
                ("font-size", OfficeMarkup.Number(height)), ("textLength", OfficeMarkup.Number(width)), ("lengthAdjust", "spacingAndGlyphs"),
                ("fill", new string([.. color.TakeWhile(x => char.IsAsciiLetterOrDigit(x) || x == '#')])),
                ("fill-opacity", OfficePackage.Child(shape, "fill") is { } fill && OfficePackage.Attribute(fill, "opacity") is not null ? "0.5" : null),
                ("transform", $"rotate({OfficeMarkup.Number(angle)} {OfficeMarkup.Number(width / 2)} {OfficeMarkup.Number(height / 2)})"));
            element.Add(text ?? string.Empty);

            return element;
        }
    }
}
