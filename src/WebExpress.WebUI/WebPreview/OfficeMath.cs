using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// Converts the formulas of office files (OMML) to MathML, which browsers draw themselves.
    /// </summary>
    internal static class OfficeMath
    {
        /// <summary>
        /// Renders a formula.
        /// </summary>
        /// <param name="node">The formula, or the paragraph of formulas.</param>
        /// <returns>The element.</returns>
        public static XElement Render(XElement node)
        {
            var block = node.Name.LocalName == "oMathPara" || OfficePackage.Named(node, "oMathPara").Any();

            return new XElement(OfficeMarkup.Math + "math", new XAttribute("display", block ? "block" : "inline"), Row(node));
        }

        /// <summary>
        /// Converts the content of a node to one row.
        /// </summary>
        /// <param name="node">The node, or null.</param>
        /// <returns>The row.</returns>
        private static XElement Row(XElement node)
        {
            return Element("mrow", [.. (node?.Elements() ?? []).SelectMany(Convert)]);
        }

        /// <summary>
        /// Creates an element.
        /// </summary>
        /// <param name="name">The tag.</param>
        /// <param name="content">The content.</param>
        /// <returns>The element.</returns>
        private static XElement Element(string name, params object[] content) => new(OfficeMarkup.Math + name, content);

        /// <summary>
        /// Converts a node.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <returns>The elements.</returns>
        private static IEnumerable<XElement> Convert(XElement node)
        {
            XElement Part(string name) => Row(OfficePackage.Child(node, name));
            var properties = OfficePackage.Child(node, node.Name.LocalName + "Pr");
            string Sign(string name, string fallback) => OfficePackage.Child(properties, name) is { } sign ? OfficePackage.Value(sign) ?? string.Empty : fallback;

            switch (node.Name.LocalName)
            {
                case "r":
                    return Run(node);
                case "f":
                    return [Element("mfrac", OfficePackage.Value(OfficePackage.Child(properties, "type")) == "noBar" ? new XAttribute("linethickness", "0") : null, Part("num"), Part("den"))];
                case "sSup":
                    return [Element("msup", Part("e"), Part("sup"))];
                case "sSub":
                    return [Element("msub", Part("e"), Part("sub"))];
                case "sSubSup":
                    return [Element("msubsup", Part("e"), Part("sub"), Part("sup"))];
                case "sPre":
                    return [Element("mmultiscripts", Part("e"), Element("mprescripts"), Part("sub"), Part("sup"))];
                case "rad":
                    return OfficePackage.IsOn(OfficePackage.Child(properties, "degHide")) || !OfficePackage.Named(OfficePackage.Child(node, "deg"), "t").Any()
                        ? [Element("msqrt", Part("e"))]
                        : [Element("mroot", Part("e"), Part("deg"))];
                case "nary":
                    {
                        var sign = Element("mo", new XAttribute("largeop", "true"), Sign("chr", "∫"));
                        var under = OfficePackage.Value(OfficePackage.Child(properties, "limLoc")) == "undOvr";

                        return [Element(under ? "munderover" : "msubsup", sign, Part("sub"), Part("sup")), Part("e")];
                    }

                case "d":
                    {
                        var row = Element("mrow", Fence(Sign("begChr", "(")));

                        foreach (var (item, index) in OfficePackage.Children(node, "e").Select((x, i) => (x, i)))
                        {
                            if (index > 0)
                            {
                                row.Add(Element("mo", Sign("sepChr", "|")));
                            }

                            row.Add(Row(item));
                        }

                        row.Add(Fence(Sign("endChr", ")")));

                        return [row];
                    }

                case "m":
                    return OfficePackage.Children(node, "mr").Any()
                        ? [Element("mtable", OfficePackage.Children(node, "mr").Select(x => Element("mtr", OfficePackage.Children(x, "e").Select(y => Element("mtd", Row(y))))))]
                        : [Row(node)];
                case "eqArr":
                    return [Element("mtable", OfficePackage.Children(node, "e").Select(x => Element("mtr", Element("mtd", Row(x)))))];
                case "acc":
                    return [Element("mover", new XAttribute("accent", "true"), Part("e"), Element("mo", Sign("chr", "\u0302")))];
                case "bar":
                    return [Element(OfficePackage.Value(OfficePackage.Child(properties, "pos")) == "top" ? "mover" : "munder", Part("e"), Element("mo", "¯"))];
                case "groupChr":
                    return [Element(OfficePackage.Value(OfficePackage.Child(properties, "pos")) == "top" ? "mover" : "munder", Part("e"), Element("mo", Sign("chr", "⏟")))];
                case "limLow":
                    return [Element("munder", Part("e"), Part("lim"))];
                case "limUpp":
                    return [Element("mover", Part("e"), Part("lim"))];
                case "func":
                    return [Part("fName"), Element("mo", "\u2061"), Part("e")];
                case "oMath" or "oMathPara" or "box" or "borderBox" or "phant" or "e" or "ins" or "sdt" or "sdtContent":
                    return [Row(node)];
                default:
                    return [];
            }
        }

        /// <summary>
        /// Creates a bracket that grows with its content.
        /// </summary>
        /// <param name="sign">The bracket, or an empty text.</param>
        /// <returns>The element, or <see langword="null"/>.</returns>
        private static XElement Fence(string sign)
        {
            return sign.Length == 0 ? null : Element("mo", new XAttribute("stretchy", "true"), new XAttribute("fence", "true"), sign);
        }

        /// <summary>
        /// Splits the text of a run into numbers, names and operators.
        /// </summary>
        /// <param name="run">The run.</param>
        /// <returns>The elements.</returns>
        private static List<XElement> Run(XElement run)
        {
            var text = string.Concat(OfficePackage.Children(run, "t").Select(x => x.Value));
            var properties = OfficePackage.Child(run, "rPr");

            if (OfficePackage.IsOn(OfficePackage.Child(properties, "nor")))
            {
                return [Element("mtext", text)];
            }

            var upright = OfficePackage.Value(OfficePackage.Child(properties, "sty")) is "p" or "b";
            var elements = new List<XElement>();

            for (var index = 0; index < text.Length;)
            {
                var end = index + 1;

                if (char.IsDigit(text[index]))
                {
                    while (end < text.Length && (char.IsDigit(text[end]) || text[end] is '.' or ',' && end + 1 < text.Length && char.IsDigit(text[end + 1])))
                    {
                        end++;
                    }

                    elements.Add(Element("mn", text[index..end]));
                }
                else if (char.IsLetter(text[index]) || char.IsSurrogate(text[index]))
                {
                    while (end < text.Length && (char.IsLowSurrogate(text[end]) || upright && char.IsLetter(text[end])))
                    {
                        end++;
                    }

                    elements.Add(Element("mi", upright ? new XAttribute("mathvariant", "normal") : null, text[index..end]));
                }
                else if (!char.IsWhiteSpace(text[index]))
                {
                    // a typed bracket keeps its size, only one of the structure grows
                    elements.Add(Element("mo", text[index] is '(' or ')' or '[' or ']' or '{' or '}' or '|' ? new XAttribute("stretchy", "false") : null, text[index..end]));
                }

                index = end;
            }

            return elements;
        }
    }
}
