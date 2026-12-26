using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebDocx
{
    /// <summary>
    /// The paragraphs of a Word document: their format, labels, tab stops and runs.
    /// </summary>
    internal sealed partial class DocxReader
    {
        /// <summary>
        /// A part of the content of a paragraph.
        /// </summary>
        private abstract record Token;

        /// <summary>
        /// Text or a picture in the line.
        /// </summary>
        /// <param name="Element">The element.</param>
        /// <param name="Width">The estimated width in pixels.</param>
        private sealed record Piece(XElement Element, double Width) : Token;

        /// <summary>
        /// A drawing placed freely.
        /// </summary>
        /// <param name="Element">The element.</param>
        /// <param name="X">The distance from the left edge of the sheet.</param>
        /// <param name="OnPage">Whether it is placed on the sheet instead of the paragraph.</param>
        private sealed record Placed(XElement Element, double X, bool OnPage) : Token;

        /// <summary>
        /// A break; a recorded one tells where Word started a sheet.
        /// </summary>
        /// <param name="Kind">The kind: line, page, column or recorded.</param>
        private sealed record Break(string Kind) : Token;

        /// <summary>
        /// A tab.
        /// </summary>
        /// <param name="Align">The alignment it brings itself, or null for that of the next stop.</param>
        /// <param name="Leader">The line it brings itself, or null.</param>
        private sealed record Tab(string Align = null, string Leader = null) : Token;

        /// <summary>
        /// The mark of a footnote, whose text goes to the foot of the sheet.
        /// </summary>
        /// <param name="Id">The id of the note.</param>
        /// <param name="Style">The style of the mark.</param>
        private sealed record Mark(string Id, string Style) : Token;

        /// <summary>
        /// A field being read.
        /// </summary>
        private sealed class FieldState
        {
            /// <summary>Gets or sets what a form field shows, as it stores no result.</summary>
            public string Form { get; set; }

            /// <summary>Gets the instruction.</summary>
            public StringBuilder Code { get; } = new();

            /// <summary>Gets or sets whether the result follows.</summary>
            public bool InResult { get; set; }

            /// <summary>Gets or sets whether the number was written in place of the result.</summary>
            public bool Written { get; set; }
        }

        /// <summary>
        /// The format of a paragraph.
        /// </summary>
        /// <param name="Sources">The paragraph properties, the nearest first.</param>
        /// <param name="Runs">The run properties its runs start from, the nearest first.</param>
        /// <param name="Font">The font of its first run.</param>
        /// <param name="Size">The font size of its first run in pixels.</param>
        /// <param name="Left">The left indent.</param>
        /// <param name="Right">The right indent.</param>
        /// <param name="First">The indent of the first line, relative to the left one.</param>
        /// <param name="Line">The line height.</param>
        private sealed record Shape(List<XElement> Sources, List<XElement> Runs, string Font, double Size, double Left, double Right, double First, string Line);

        /// <summary>
        /// Renders a paragraph.
        /// </summary>
        /// <param name="node">The paragraph.</param>
        /// <param name="previous">The block before, or null.</param>
        /// <param name="next">The block after, or null.</param>
        /// <param name="flow">Where it goes.</param>
        /// <param name="lent">The formats a table lends.</param>
        private void Paragraph(XElement node, XElement previous, XElement next, Flow flow, Lent lent)
        {
            var own = OfficePackage.Child(node, "pPr");
            var id = OfficePackage.Value(OfficePackage.Child(own, "pStyle")) ?? _styles.DefaultParagraph;
            var chain = _styles.Chain(id);
            var (list, level) = List(own, chain, id);
            var rules = _numbering.Level(list, level);
            var indent = OfficePackage.Child(rules, "pPr");
            var direct = OfficePackage.Child(own, "numPr") is not null;

            // the indent of a list lies below that of the paragraph and, unless the paragraph
            // itself asks for the list, below that of its style
            var sources = new[] { own, direct ? indent : null }.Concat(chain.Select(x => OfficePackage.Child(x, "pPr"))).Append(direct ? null : indent)
                .Concat(lent.Paragraphs).Append(_styles.ParagraphDefaults).Where(x => x is not null).ToList();
            var runs = chain.Select(x => OfficePackage.Child(x, "rPr")).Concat(lent.Runs).Append(_styles.RunDefaults).Where(x => x is not null).ToList();
            var shape = Format(node, sources, runs);

            if (OfficePackage.IsOn(DocxStyles.First(sources, "pageBreakBefore")) && flow.Paged && !_page.IsFresh)
            {
                NewPage(flow);
            }

            var tokens = new List<Token>();
            Content(node, tokens, runs, flow.Width, []);

            if (rules is not null && !OfficePackage.IsOn(OfficePackage.Child(own, "rPr", "vanish")))
            {
                Label(tokens, rules, _numbering.Next(list, level), own, shape);
            }

            var same = id == flow.Style;
            var contextual = OfficePackage.IsOn(DocxStyles.First(sources, "contextualSpacing"));
            bool Listed(XElement other) => rules is not null && List(OfficePackage.Child(other, "pPr"), _styles.Chain(OfficePackage.Value(OfficePackage.Child(other, "pPr", "pStyle"))), null).List == list;
            var (above, automatic) = Space(sources, "before", Listed(previous));

            // spaces a paragraph sets add up, automatic ones share the room like those of a web page
            var gap = automatic ? Math.Max(flow.After, above) : (same && flow.Contextual ? 0 : flow.After) + (same && contextual ? 0 : above);
            var part = new List<Token>();
            var first = true;

            void Flush(bool last)
            {
                if (part.Count == 0 && !(last && first))
                {
                    return;
                }

                Place(part, first, last, previous, next, shape, gap, flow, chain, own);
                (part, first, gap) = ([], false, 0);
            }

            for (var index = 0; index < tokens.Count; index++)
            {
                switch (tokens[index])
                {
                    case Break { Kind: "page" } when flow.Paged:
                        Flush(false);
                        NewPage(flow);
                        gap = 0;

                        // the mark of a paragraph that ends with a break takes no line of its own
                        if (tokens.Skip(index + 1).All(x => x is Break { Kind: "recorded" }))
                        {
                            Remember();
                            return;
                        }

                        break;
                    case Break { Kind: "recorded" } when flow.Paged:
                        if (part.Count > 0 || !_page.IsFresh)
                        {
                            Flush(false);
                            NewPage(flow);
                            gap = 0;
                        }

                        break;
                    case Break { Kind: "column" }:
                        Flush(false);
                        flow.NewColumn = true;
                        break;
                    case Break { Kind: "page" or "recorded" }:
                        break;
                    default:
                        part.Add(tokens[index]);
                        break;
                }
            }

            Flush(true);
            Remember();

            void Remember()
            {
                (flow.After, flow.Style, flow.Contextual) = (_page.IsFresh && flow.Paged ? 0 : Space(sources, "after", Listed(next)).Space, id, contextual);
            }
        }

        /// <summary>
        /// Finds the list a paragraph belongs to.
        /// </summary>
        /// <param name="own">Its properties, or null.</param>
        /// <param name="chain">Its styles, the nearest first.</param>
        /// <param name="style">The id of its style, or null.</param>
        /// <returns>The id of the list, or null, and the level.</returns>
        private (string List, int Level) List(XElement own, List<XElement> chain, string style)
        {
            var sources = new[] { own }.Concat(chain.Select(x => OfficePackage.Child(x, "pPr"))).Select(x => OfficePackage.Child(x, "numPr")).Where(x => x is not null).ToList();
            var list = OfficePackage.Value(DocxStyles.First(sources, "numId"));

            if (list is null or "0")
            {
                return (null, 0);
            }

            var level = OfficePackage.Number(DocxStyles.First(sources, "ilvl"), "val") ?? _numbering.LevelOf(list, style) ?? 0;

            return (list, (int)Math.Clamp(level, 0, 8));
        }

        /// <summary>
        /// Reads the format of a paragraph.
        /// </summary>
        /// <param name="node">The paragraph.</param>
        /// <param name="sources">The paragraph properties, the nearest first.</param>
        /// <param name="runs">The run properties its runs start from.</param>
        /// <returns>The format.</returns>
        private Shape Format(XElement node, List<XElement> sources, List<XElement> runs)
        {
            var run = OfficePackage.Named(node, "r").FirstOrDefault(x => x.Elements().Any(y => y.Name.LocalName is "t" or "sym" or "tab"));
            var lead = Properties(OfficePackage.Child(run, "rPr") ?? OfficePackage.Child(node, "pPr", "rPr"), runs);
            var (font, size) = (Font(lead), Size(lead));
            var (_, left) = DocxStyles.Find(sources, "ind", "left", "start");
            var (_, right) = DocxStyles.Find(sources, "ind", "right", "end");
            var (kind, first) = DocxStyles.Find(sources, "ind", "hanging", "firstLine");
            var (_, line) = DocxStyles.Find(sources, "spacing", "line");
            var (_, rule) = DocxStyles.Find(sources, "spacing", "lineRule");
            var height = rule switch
            {
                "exact" => OfficeMarkup.Pixels(DocxStyles.Twips(line) ?? size * 1.2),
                "atLeast" => $"max({OfficeMarkup.Pixels(DocxStyles.Twips(line) ?? 0)},{OfficeMarkup.Number(OfficeMarkup.LineHeight(font))}em)",
                _ => OfficeMarkup.Number(Math.Max(0.5, (OfficePackage.Number(line) ?? 240) / 240) * OfficeMarkup.LineHeight(font))
            };

            return new Shape(sources, runs, font, size, DocxStyles.Twips(left) ?? 0, DocxStyles.Twips(right) ?? 0, (DocxStyles.Twips(first) ?? 0) * (kind == "hanging" ? -1 : 1), height);
        }

        /// <summary>
        /// Returns the space above or below a paragraph.
        /// </summary>
        /// <param name="sources">The paragraph properties, the nearest first.</param>
        /// <param name="side">The side: before or after.</param>
        /// <param name="listed">Whether the paragraph beside it belongs to the same list, where an
        /// automatic space is none.</param>
        /// <returns>The space in pixels, and whether it is automatic.</returns>
        private static (double Space, bool Automatic) Space(List<XElement> sources, string side, bool listed)
        {
            return DocxStyles.Find(sources, "spacing", side + "Autospacing").Value is "1" or "true" or "on"
                ? (listed ? 0 : 18.7, true)
                : (DocxStyles.Twips(DocxStyles.Find(sources, "spacing", side).Value) ?? 0, false);
        }

        /// <summary>
        /// Estimates the width of a text, as the fonts of the reader are not known here.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="size">The font size in pixels.</param>
        /// <returns>The width in pixels.</returns>
        private static double Estimate(string text, double size)
        {
            return text.Sum(x => x is '.' or ',' or ':' or ';' or '(' or ')' or ' ' or 'i' or 'l' or 'I' or 'j' or 't' or '|' ? 0.27 : 0.51) * size;
        }

        /// <summary>
        /// Puts the label of a list before the content.
        /// </summary>
        /// <param name="tokens">The content.</param>
        /// <param name="rules">The level of the list.</param>
        /// <param name="text">The label.</param>
        /// <param name="own">The properties of the paragraph, or null.</param>
        /// <param name="shape">The format of the paragraph.</param>
        private void Label(List<Token> tokens, XElement rules, string text, XElement own, Shape shape)
        {
            if (text.Length == 0)
            {
                return;
            }

            var sources = new[] { OfficePackage.Child(rules, "rPr"), OfficePackage.Child(own, "rPr") }.Concat(shape.Runs).Where(x => x is not null).ToList();
            var suffix = OfficePackage.Value(OfficePackage.Child(rules, "suff")) ?? "tab";
            var estimate = Estimate(text, Size(sources));

            // the text starts at the indent, or else at the next tab stop
            var width = suffix != "tab" ? 0 : shape.First < 0 && estimate < -shape.First ? -shape.First
                : (Math.Floor((shape.Left + shape.First + estimate) / _tabs) + 1) * _tabs - shape.Left - shape.First;
            var element = OfficeMarkup.Element("span", OfficeMarkup.Style(Style(sources), "text-decoration:none", width > 0 ? $"display:inline-block;text-indent:0;min-width:{OfficeMarkup.Pixels(width)}" : null), text + (suffix == "space" ? " " : null));

            // a break Word recorded comes before the label
            var at = tokens.TakeWhile(x => x is Break { Kind: "recorded" }).Count();
            tokens.Insert(at, new Piece(element, Math.Max(width, estimate)));
        }

        /// <summary>
        /// Adds a paragraph, or the part of it that stands on one sheet, to the text.
        /// </summary>
        /// <param name="tokens">The content.</param>
        /// <param name="first">Whether it is the start of the paragraph.</param>
        /// <param name="last">Whether it is the end of the paragraph.</param>
        /// <param name="previous">The block before, or null.</param>
        /// <param name="next">The block after, or null.</param>
        /// <param name="shape">The format.</param>
        /// <param name="gap">The space above.</param>
        /// <param name="flow">Where it goes.</param>
        /// <param name="chain">The styles of the paragraph, the nearest first.</param>
        /// <param name="own">The properties of the paragraph, or null.</param>
        private void Place(List<Token> tokens, bool first, bool last, XElement previous, XElement next, Shape shape, double gap, Flow flow, List<XElement> chain, XElement own)
        {
            var sources = shape.Sources;
            var align = OfficePackage.Value(DocxStyles.First(sources, "jc"));
            var rightToLeft = OfficePackage.IsOn(DocxStyles.First(sources, "bidi"));
            var borders = DocxStyles.First(sources, "pBdr");
            var shading = _styles.Shading(DocxStyles.First(sources, "shd"));
            var outline = OfficePackage.Number(DocxStyles.First(sources, "outlineLvl"), "val");
            var drop = OfficePackage.Attribute(OfficePackage.Child(own, "framePr"), "dropCap") is "drop" or "margin";

            // paragraphs of the same frame share it
            bool Joins(XElement other) => borders is not null && other?.Name.LocalName == "p"
                && XNode.DeepEquals(borders, DocxStyles.First(new[] { OfficePackage.Child(other, "pPr") }
                    .Concat(_styles.Chain(OfficePackage.Value(OfficePackage.Child(other, "pPr", "pStyle")) ?? _styles.DefaultParagraph).Select(x => OfficePackage.Child(x, "pPr"))), "pBdr"));
            var (joinsAbove, joinsBelow) = (first && Joins(previous), last && Joins(next));

            string Border(string side, string other)
            {
                var border = OfficePackage.Child(borders, side) ?? OfficePackage.Child(borders, other);

                return _styles.Border(border) is { } value and not "none" ? $"border-{side}:{value};padding-{side}:{OfficeMarkup.Pixels((OfficePackage.Number(border, "space") ?? 0) * 96 / 72)}" : null;
            }

            var element = OfficeMarkup.Element("div", null, new XAttribute("class", "p"));
            var placed = tokens.OfType<Placed>().ToList();
            _page.Overlays.AddRange(placed.Where(x => x.OnPage).Select(x => At(x, x.X)));
            element.Add(placed.Where(x => !x.OnPage).Select(x => At(x, x.X - _page.Section.Left - shape.Left)));
            element.Add(Line([.. tokens.Where(x => x is not Placed)], shape, first, flow.Width));

            var visible = tokens.Any(x => x is Piece or Mark or Tab);

            if (!visible)
            {
                element.Add(OfficeMarkup.Element("br", null));
            }

            element.SetAttributeValue("style", OfficeMarkup.Style(
                gap > 0 && joinsAbove ? $"padding-top:{OfficeMarkup.Pixels(gap)}" : gap > 0 ? $"margin-top:{OfficeMarkup.Pixels(gap)}" : null,
                shape.Left != 0 ? "margin-left:" + OfficeMarkup.Pixels(shape.Left) : null,
                shape.Right != 0 ? "margin-right:" + OfficeMarkup.Pixels(shape.Right) : null,
                first && shape.First != 0 ? "text-indent:" + OfficeMarkup.Pixels(shape.First) : null,
                (align, rightToLeft) switch { ("center", _) => "text-align:center", ("right" or "end", false) or ("left" or "start", true) => "text-align:right", ("both" or "distribute", _) => "text-align:justify", _ => null },
                rightToLeft ? "direction:rtl" : null,
                "font-size:" + OfficeMarkup.Pixels(shape.Size),
                OfficeMarkup.FontFamily(shape.Font) is { } family ? "font-family:" + family : null,
                "line-height:" + shape.Line,
                "tab-size:" + OfficeMarkup.Pixels(_tabs),
                placed.Any(x => !x.OnPage) ? "position:relative" : null,
                shading is null ? null : "background:" + shading.Value.ToCss(),
                shading is { } ground && 0.3 * ground.Red + 0.59 * ground.Green + 0.11 * ground.Blue < 60 ? "color:#fff" : null,
                joinsAbove ? null : Border("top", "top"), joinsBelow ? null : Border("bottom", "bottom"), Border("left", "start"), Border("right", "end"),
                flow.NewColumn ? "break-before:column" : null,
                drop ? "float:left;margin-right:4px" : null));

            if (visible && (outline is >= 0 and < 9 || chain.Any(x => OfficePackage.Value(OfficePackage.Child(x, "name")) is "Title" or "title")))
            {
                element.SetAttributeValue("role", "heading");
                element.SetAttributeValue("aria-level", (int)Math.Min(outline ?? 0, 5) + 1);
            }

            flow.Host.Add(element);
            flow.NewColumn = false;
        }

        /// <summary>
        /// Sets the horizontal place of a free drawing.
        /// </summary>
        /// <param name="placed">The drawing.</param>
        /// <param name="x">The distance from the left edge of what it is placed on.</param>
        /// <returns>The element.</returns>
        private static XElement At(Placed placed, double x)
        {
            placed.Element.SetAttributeValue("style", placed.Element.Attribute("style").Value + ";left:" + OfficeMarkup.Pixels(x));

            return placed.Element;
        }

        /// <summary>
        /// Arranges the content of a paragraph at its tab stops. A browser knows stops at equal
        /// distances only, so a stop of its own becomes a box that ends there.
        /// </summary>
        /// <param name="tokens">The content.</param>
        /// <param name="shape">The format of the paragraph.</param>
        /// <param name="first">Whether it is the start of the paragraph.</param>
        /// <param name="room">The width of the text.</param>
        /// <returns>The elements and texts.</returns>
        private List<object> Line(List<Token> tokens, Shape shape, bool first, double room)
        {
            var result = new List<object>();
            var pending = new List<object>();
            var stops = Stops(shape);
            var start = shape.Left + (first ? shape.First : 0);
            var position = start;

            XElement Box(string style, params object[] content) => OfficeMarkup.Element("span", OfficeMarkup.Style("text-indent:0;text-align:left", style), content);

            for (var index = 0; index < tokens.Count; index++)
            {
                switch (tokens[index])
                {
                    case Piece piece:
                        pending.Add(piece.Element);
                        position += piece.Width;
                        break;
                    case Mark mark:
                        Footnote(mark.Id);
                        pending.Add(OfficeMarkup.Element("span", mark.Style, OfficeNumber.Format(_footnotes, OfficePackage.Value(OfficePackage.Child(_settings, "footnotePr", "numFmt")))));
                        break;
                    case Break:
                        result.AddRange(pending);
                        result.Add(OfficeMarkup.Element("br", null));
                        pending = [];
                        start = position = shape.Left;
                        break;
                    case Tab tab:
                        (double At, string Align, string Leader) stop = tab.Align switch
                        {
                            null => stops.FirstOrDefault(x => x.At > position + 1),
                            "center" => (room / 2, "center", tab.Leader),
                            "right" => (room, "right", tab.Leader),
                            _ => (0, null, null)
                        };

                        if (stop.Align is null)
                        {
                            pending.Add("\t");
                            position = (Math.Floor(position / _tabs + 1e-6) + 1) * _tabs;
                            break;
                        }

                        var width = "width:" + OfficeMarkup.Pixels(Math.Max(0, stop.At - start));
                        var line = stop.Leader switch { "dot" or "middleDot" => "dotted", "hyphen" => "dashed", "underscore" or "heavy" => "solid", _ => null };
                        var leader = OfficeMarkup.Element("span", OfficeMarkup.Style("flex:1;min-width:4px", line is null ? null : $"margin:0 2px;border-bottom:1px {line} currentColor"));

                        if (stop.Align is "center" or "right" or "end")
                        {
                            var following = new List<object>();
                            var length = 0.0;

                            while (index + 1 < tokens.Count && tokens[index + 1] is Piece after)
                            {
                                following.Add(after.Element);
                                length += after.Width;
                                index++;
                            }

                            if (stop.Align == "center")
                            {
                                // the box around the text has no width, so its middle is the stop
                                result.Add(Box("display:inline-block;" + width, pending));
                                result.Add(Box("display:inline-flex;width:0;justify-content:center;white-space:pre", Box(null, following)));
                                position = stop.At + length / 2;
                            }
                            else
                            {
                                // a stop may lie beyond the right margin; without the negative margin
                                // the box would not fit the line and drop to the next one
                                var beyond = stop.At - (room - shape.Right);
                                var overhang = beyond > 0 ? ";margin-right:" + OfficeMarkup.Pixels(-beyond) : null;

                                result.Add(Box("display:inline-flex;align-items:baseline;white-space:pre;" + width + overhang, Box(null, pending), leader, Box(null, following)));
                                position = stop.At;
                            }
                        }
                        else
                        {
                            result.Add(line is null ? Box("display:inline-block;min-" + width, pending) : Box("display:inline-flex;align-items:baseline;white-space:pre;" + width, Box(null, pending), leader));
                            position = stop.At;
                        }

                        pending = [];
                        start = stop.At;
                        break;
                }
            }

            result.AddRange(pending);

            return result;
        }

        /// <summary>
        /// Lists the tab stops a paragraph sets itself.
        /// </summary>
        /// <param name="shape">The format of the paragraph.</param>
        /// <returns>The stops in their order.</returns>
        private static List<(double At, string Align, string Leader)> Stops(Shape shape)
        {
            var stops = new Dictionary<double, (double At, string Align, string Leader)>();

            foreach (var tab in Enumerable.Reverse(shape.Sources).SelectMany(x => OfficePackage.Children(OfficePackage.Child(x, "tabs"), "tab")))
            {
                var at = DocxStyles.Twips(OfficePackage.Attribute(tab, "pos")) ?? 0;

                if (OfficePackage.Value(tab) is "clear" or "bar")
                {
                    stops.Remove(at);
                }
                else
                {
                    stops[at] = (at, OfficePackage.Value(tab) ?? "left", OfficePackage.Attribute(tab, "leader"));
                }
            }

            // the indent of the following lines is a stop for the first one
            if (shape.First < 0)
            {
                stops.TryAdd(shape.Left, (shape.Left, "left", null));
            }

            return [.. stops.Values.OrderBy(x => x.At)];
        }

        /// <summary>
        /// Reads the content of a paragraph.
        /// </summary>
        /// <param name="node">The paragraph or a wrapper of runs.</param>
        /// <param name="tokens">The list the content is added to.</param>
        /// <param name="runs">The run properties of the paragraph, the nearest first.</param>
        /// <param name="room">The width of the text in pixels.</param>
        /// <param name="fields">The open fields.</param>
        private void Content(XElement node, List<Token> tokens, List<XElement> runs, double room, Stack<FieldState> fields)
        {
            foreach (var child in node?.Elements() ?? [])
            {
                switch (child.Name.LocalName)
                {
                    case "r":
                        Run(child, child, tokens, runs, room, fields);
                        break;
                    case "hyperlink" or "ins" or "moveTo" or "smartTag" or "customXml" or "dir" or "bdo":
                        Content(child, tokens, runs, room, fields);
                        break;
                    case "sdt":
                        Content(OfficePackage.Child(child, "sdtContent"), tokens, runs, room, fields);
                        break;
                    case "AlternateContent":
                        Content(OfficePackage.Alternative(child), tokens, runs, room, fields);
                        break;
                    case "fldSimple":
                        var field = new FieldState { InResult = true };
                        field.Code.Append(OfficePackage.Attribute(child, "instr"));
                        fields.Push(field);
                        Content(child, tokens, runs, room, fields);
                        fields.Pop();
                        break;
                    case "oMath" or "oMathPara":
                        tokens.Add(new Piece(OfficeMath.Render(child), child.Value.Length * 8));
                        break;
                }
            }
        }

        /// <summary>
        /// Returns what a check box or a drop-down list of a form shows.
        /// </summary>
        /// <param name="data">The data of the form field, or null.</param>
        /// <returns>The text, or null for another field.</returns>
        private static string FormValue(XElement data)
        {
            if (OfficePackage.Child(data, "checkBox") is { } box)
            {
                return OfficePackage.IsOn(OfficePackage.Child(box, "checked") ?? OfficePackage.Child(box, "default")) ? "\u2612" : "\u2610";
            }

            if (OfficePackage.Child(data, "ddList") is { } list)
            {
                var chosen = OfficePackage.Number(OfficePackage.Child(list, "result") ?? OfficePackage.Child(list, "default"), "val") ?? 0;

                return OfficePackage.Value(OfficePackage.Children(list, "listEntry").ElementAtOrDefault((int)chosen));
            }

            return null;
        }

        /// <summary>
        /// Reads a run.
        /// </summary>
        /// <param name="run">The run, whose properties hold.</param>
        /// <param name="node">The run, or a branch of it for one program version.</param>
        /// <param name="tokens">The list the content is added to.</param>
        /// <param name="runs">The run properties of the paragraph, the nearest first.</param>
        /// <param name="room">The width of the text in pixels.</param>
        /// <param name="fields">The open fields.</param>
        private void Run(XElement run, XElement node, List<Token> tokens, List<XElement> runs, double room, Stack<FieldState> fields)
        {
            var own = OfficePackage.Child(run, "rPr");
            var sources = Properties(own, runs);
            var hidden = OfficePackage.IsOn(DocxStyles.First(sources, "vanish"));
            var size = Size(sources);
            string css = null;

            void Write(string text)
            {
                if (text.Length > 0)
                {
                    tokens.Add(new Piece(OfficeMarkup.Element("span", css ??= Style(sources), text), Estimate(text, size)));
                }
            }

            foreach (var part in node?.Elements() ?? [])
            {
                var name = part.Name.LocalName;

                if (name == "fldChar")
                {
                    switch (OfficePackage.Attribute(part, "fldCharType"))
                    {
                        case "begin":
                            fields.Push(new FieldState { Form = FormValue(OfficePackage.Child(part, "ffData")) });
                            break;
                        case "separate" when fields.Count > 0:
                            fields.Peek().InResult = true;
                            break;
                        case "end" when fields.Count > 0:
                            var done = fields.Pop();

                            if (done.Form is not null)
                            {
                                Write(done.Form);
                            }
                            else if (!done.InResult && Computed(done) is { } number)
                            {
                                Write(number);
                            }

                            break;
                    }

                    continue;
                }

                if (name == "instrText")
                {
                    if (fields.Count > 0)
                    {
                        fields.Peek().Code.Append(part.Value);
                    }

                    continue;
                }

                if (name == "lastRenderedPageBreak")
                {
                    tokens.Add(new Break("recorded"));
                    continue;
                }

                if (hidden || fields.Any(x => !x.InResult))
                {
                    continue;
                }

                // the number of a sheet is written anew, as the stored one is that of any sheet
                if (fields.FirstOrDefault(x => Computed(x) is not null) is { } known)
                {
                    if (!known.Written && name == "t")
                    {
                        known.Written = true;
                        Write(Computed(known));
                    }

                    continue;
                }

                switch (name)
                {
                    case "t":
                        var text = part.Value.Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
                        text = (string)part.Attribute(XNamespace.Xml + "space") == "preserve" ? text : text.Trim();
                        Write(OfficeMarkup.Symbols(Font(sources), text));
                        break;
                    case "sym":
                        if (int.TryParse(OfficePackage.Attribute(part, "char"), System.Globalization.NumberStyles.AllowHexSpecifier, null, out var code) && code is >= 32 and < 0xD800 or > 0xDFFF and < 0xFFFE)
                        {
                            Write(OfficeMarkup.Symbols(OfficePackage.Attribute(part, "font"), ((char)code).ToString()));
                        }

                        break;
                    case "tab":
                        tokens.Add(new Tab());
                        break;
                    case "ptab":
                        tokens.Add(new Tab(OfficePackage.Attribute(part, "alignment") ?? "left", OfficePackage.Attribute(part, "leader")));
                        break;
                    case "br":
                        tokens.Add(new Break(OfficePackage.Attribute(part, "type") switch { "page" => "page", "column" => "column", _ => "line" }));
                        break;
                    case "cr":
                        tokens.Add(new Break("line"));
                        break;
                    case "noBreakHyphen":
                        Write("\u2011");
                        break;
                    case "softHyphen":
                        Write("\u00AD");
                        break;
                    case "pgNum":
                        Write(_numbers?.Page ?? string.Empty);
                        break;
                    case "footnoteReference" when _note is null:
                        tokens.Add(new Mark(OfficePackage.Attribute(part, "id"), css ??= Style(sources)));
                        break;
                    case "endnoteReference" when _note is null:
                        _endnotes.Add(OfficePackage.Attribute(part, "id"));
                        Write(EndnoteNumber(_endnotes.Count));
                        break;
                    case "footnoteRef" or "endnoteRef":
                        Write(_note ?? string.Empty);
                        break;
                    case "drawing":
                        Drawing(part, tokens, room);
                        break;
                    case "pict" or "object":
                        var before = tokens.Count;
                        Vector(part, tokens, room);

                        // an object such as a formula is lowered to the line it stands in
                        if ((OfficePackage.Number(DocxStyles.First(sources, "position"), "val") ?? 0) is not 0 and var shift)
                        {
                            foreach (var piece in tokens.Skip(before).OfType<Piece>())
                            {
                                piece.Element.SetAttributeValue("style", "vertical-align:" + OfficeMarkup.Pixels(shift * 2 / 3));
                            }
                        }

                        break;
                    case "AlternateContent":
                        Run(run, OfficePackage.Alternative(part), tokens, runs, room, fields);
                        break;
                    case "ruby":
                        Content(OfficePackage.Child(part, "rubyBase"), tokens, runs, room, fields);
                        break;
                }
            }
        }

        /// <summary>
        /// Returns the number a field of a header or footer shows on the sheet being written.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns>The number, or <see langword="null"/> for any other field.</returns>
        private string Computed(FieldState field)
        {
            var name = field.Code.ToString().Trim().Split(' ', '\\')[0].ToUpperInvariant();

            return name switch { "PAGE" => _numbers?.Page, "NUMPAGES" or "SECTIONPAGES" => _numbers?.Pages, _ => null };
        }

        /// <summary>
        /// Lists the properties a run takes its format from.
        /// </summary>
        /// <param name="own">Its own properties, or null.</param>
        /// <param name="runs">The run properties of the paragraph, the nearest first.</param>
        /// <returns>The properties, the nearest first.</returns>
        private List<XElement> Properties(XElement own, List<XElement> runs)
        {
            if (own is null)
            {
                return runs;
            }

            return [own, .. _styles.Chain(OfficePackage.Value(OfficePackage.Child(own, "rStyle"))).Select(x => OfficePackage.Child(x, "rPr")).Where(x => x is not null), .. runs];
        }

        /// <summary>
        /// Returns the font of a run.
        /// </summary>
        /// <param name="sources">The run properties, the nearest first.</param>
        /// <returns>The font.</returns>
        private string Font(List<XElement> sources)
        {
            var (_, name) = DocxStyles.Find(sources, "rFonts", "asciiTheme", "ascii", "hAnsiTheme", "hAnsi");

            return _styles.Theme.Font(name) ?? "Times New Roman";
        }

        /// <summary>
        /// Returns the font size of a run.
        /// </summary>
        /// <param name="sources">The run properties, the nearest first.</param>
        /// <returns>The size in pixels.</returns>
        private static double Size(List<XElement> sources)
        {
            // the file counts half points
            return (DocxStyles.Points(OfficePackage.Value(DocxStyles.First(sources, "sz"))) ?? 20) * 2 / 3;
        }

        /// <summary>
        /// Writes the format of a run.
        /// </summary>
        /// <param name="sources">The run properties, the nearest first.</param>
        /// <returns>The style.</returns>
        private string Style(List<XElement> sources)
        {
            bool On(string name) => OfficePackage.IsOn(DocxStyles.First(sources, name));
            var underline = DocxStyles.First(sources, "u");
            var kind = OfficePackage.Value(underline) ?? "none";
            var strike = On("strike") || On("dstrike");
            var script = OfficePackage.Value(DocxStyles.First(sources, "vertAlign"));
            var raised = script is "superscript" or "subscript";
            var color = _styles.Color(DocxStyles.First(sources, "color"));
            var spacing = DocxStyles.Twips(OfficePackage.Value(DocxStyles.First(sources, "spacing"))) ?? 0;
            var shift = OfficePackage.Number(DocxStyles.First(sources, "position"), "val") ?? 0;
            var line = kind switch { "none" => null, "double" => "underline double", "dotted" or "dottedHeavy" => "underline dotted", "wave" or "wavyHeavy" or "wavyDouble" => "underline wavy", _ when kind.StartsWith("dash", StringComparison.Ordinal) => "underline dashed", _ => "underline" };
            var ground = DocxStyles.Highlight(DocxStyles.First(sources, "highlight")) ?? _styles.Shading(DocxStyles.First(sources, "shd"))?.ToCss();
            var border = _styles.Border(DocxStyles.First(sources, "bdr"));

            return OfficeMarkup.Style(
                "font-size:" + OfficeMarkup.Pixels(Size(sources) * (raised ? 0.66 : 1)),
                OfficeMarkup.FontFamily(Font(sources)) is { } family ? "font-family:" + family : null,
                On("b") ? "font-weight:bold" : OfficeMarkup.FontWeight(Font(sources)),
                On("i") ? "font-style:italic" : null,
                line is null && !strike ? null : $"text-decoration:{line}{(line is not null && strike ? " " : null)}{(strike ? "line-through" : null)}",
                color is null ? null : "color:" + color.Value.ToCss(),
                ground is null ? null : "background:" + ground,
                raised ? $"vertical-align:{(script == "superscript" ? "super" : "sub")};line-height:0" : shift != 0 ? "vertical-align:" + OfficeMarkup.Pixels(shift * 2 / 3) : null,
                On("caps") ? "text-transform:uppercase" : null,
                On("smallCaps") ? "font-variant:small-caps" : null,
                spacing != 0 ? "letter-spacing:" + OfficeMarkup.Pixels(spacing) : null,
                border is null or "none" ? null : "border:" + border);
        }
    }
}
