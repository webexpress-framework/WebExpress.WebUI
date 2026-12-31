using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using WebExpress.WebUI.WebPreview;

namespace WebExpress.WebUI.WebDocx
{
    /// <summary>
    /// The lists of a Word document. The file stores the rules only, so the numbers are counted
    /// here in the order the paragraphs come.
    /// </summary>
    internal sealed class DocxNumbering
    {
        /// <summary>
        /// The lists by their id.
        /// </summary>
        private readonly Dictionary<string, XElement> _lists;

        /// <summary>
        /// The definitions by their id.
        /// </summary>
        private readonly Dictionary<string, XElement> _definitions;

        /// <summary>
        /// The styles, which a definition may refer to.
        /// </summary>
        private readonly DocxStyles _styles;

        /// <summary>
        /// The numbers reached, by the definition: as in Word, lists of one definition count on, and
        /// only a list with a start of its own (<c>startOverride</c>) begins anew.
        /// </summary>
        private readonly Dictionary<XElement, int?[]> _counters = [];

        /// <summary>
        /// The lists whose own start was taken already, with the level.
        /// </summary>
        private readonly HashSet<(string, int)> _started = [];

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="numbering">The numbering part, or null.</param>
        /// <param name="styles">The styles.</param>
        public DocxNumbering(XElement numbering, DocxStyles styles)
        {
            _styles = styles;
            _lists = OfficePackage.Children(numbering, "num").GroupBy(x => OfficePackage.Attribute(x, "numId") ?? string.Empty).ToDictionary(x => x.Key, x => x.First());
            _definitions = OfficePackage.Children(numbering, "abstractNum").GroupBy(x => OfficePackage.Attribute(x, "abstractNumId") ?? string.Empty).ToDictionary(x => x.Key, x => x.First());
        }

        /// <summary>
        /// Returns the rules of a level.
        /// </summary>
        /// <param name="list">The id of the list, or null.</param>
        /// <param name="level">The zero-based level.</param>
        /// <returns>The level, or <see langword="null"/> for no list.</returns>
        public XElement Level(string list, int level)
        {
            if (list is null || !_lists.TryGetValue(list, out var entry))
            {
                return null;
            }

            return OfficePackage.Child(Override(entry, level), "lvl") ?? Level(Definition(entry), level);
        }

        /// <summary>
        /// Returns the level a paragraph style is tied to.
        /// </summary>
        /// <param name="list">The id of the list.</param>
        /// <param name="style">The id of the style.</param>
        /// <returns>The zero-based level, or <see langword="null"/>.</returns>
        public int? LevelOf(string list, string style)
        {
            var level = _lists.TryGetValue(list, out var entry)
                ? OfficePackage.Children(Definition(entry), "lvl").FirstOrDefault(x => OfficePackage.Value(OfficePackage.Child(x, "pStyle")) == style)
                : null;

            return (int?)OfficePackage.Number(level, "ilvl");
        }

        /// <summary>
        /// Counts a paragraph and returns its label.
        /// </summary>
        /// <param name="list">The id of the list.</param>
        /// <param name="level">The zero-based level.</param>
        /// <returns>The label, a number or bullet.</returns>
        public string Next(string list, int level)
        {
            var rules = Level(list, level);
            var entry = _lists[list];
            var definition = Definition(entry);

            if (rules is null || definition is null)
            {
                return string.Empty;
            }

            if (!_counters.TryGetValue(definition, out var counters))
            {
                counters = _counters[definition] = new int?[9];
            }

            var own = OfficePackage.Number(OfficePackage.Child(Override(entry, level), "startOverride"), "val");

            counters[level] = own is not null && _started.Add((list, level)) ? (int)own
                : counters[level] is { } last ? last + 1
                : Start(rules);

            for (var deeper = level + 1; deeper < counters.Length; deeper++)
            {
                // a level that counts through names zero as the one that resets it
                if (OfficePackage.Value(OfficePackage.Child(Level(list, deeper), "lvlRestart")) != "0")
                {
                    counters[deeper] = null;
                }
            }

            var text = OfficePackage.Value(OfficePackage.Child(rules, "lvlText")) ?? string.Empty;

            if (OfficePackage.Value(OfficePackage.Child(rules, "numFmt")) == "bullet")
            {
                var fonts = OfficePackage.Child(rules, "rPr", "rFonts");

                return text.Length == 0 ? "•" : OfficeMarkup.Symbols(OfficePackage.Attribute(fonts, "ascii") ?? OfficePackage.Attribute(fonts, "hAnsi"), text);
            }

            for (var index = 0; index <= level; index++)
            {
                var place = "%" + (index + 1).ToString(CultureInfo.InvariantCulture);

                if (text.Contains(place, StringComparison.Ordinal))
                {
                    var above = Level(list, index);
                    counters[index] ??= Start(above);
                    var format = OfficePackage.IsOn(OfficePackage.Child(rules, "isLgl")) ? "decimal" : OfficePackage.Value(OfficePackage.Child(above, "numFmt"));
                    text = text.Replace(place, OfficeNumber.Format(counters[index].Value, format), StringComparison.Ordinal);
                }
            }

            return text;
        }

        /// <summary>
        /// Returns the first number of a level.
        /// </summary>
        /// <param name="level">The level, or null.</param>
        /// <returns>The number.</returns>
        private static int Start(XElement level) => (int)Math.Clamp(OfficePackage.Number(OfficePackage.Child(level, "start"), "val") ?? 1, 0, 1_000_000);

        /// <summary>
        /// Returns what a list changes of a level.
        /// </summary>
        /// <param name="entry">The list.</param>
        /// <param name="level">The zero-based level.</param>
        /// <returns>The change, or <see langword="null"/>.</returns>
        private static XElement Override(XElement entry, int level)
        {
            return OfficePackage.Children(entry, "lvlOverride").FirstOrDefault(x => OfficePackage.Number(x, "ilvl") == level);
        }

        /// <summary>
        /// Returns the rules a definition has for a level.
        /// </summary>
        /// <param name="definition">The definition, or null.</param>
        /// <param name="level">The zero-based level.</param>
        /// <returns>The level, or <see langword="null"/>.</returns>
        private static XElement Level(XElement definition, int level)
        {
            return OfficePackage.Children(definition, "lvl").FirstOrDefault(x => OfficePackage.Number(x, "ilvl") == level);
        }

        /// <summary>
        /// Returns the definition of a list, following the link to a list style.
        /// </summary>
        /// <param name="entry">The list.</param>
        /// <returns>The definition, or <see langword="null"/>.</returns>
        private XElement Definition(XElement entry)
        {
            var definition = _definitions.GetValueOrDefault(OfficePackage.Value(OfficePackage.Child(entry, "abstractNumId")) ?? string.Empty);

            if (OfficePackage.Value(OfficePackage.Child(definition, "numStyleLink")) is { } link)
            {
                var id = _styles.Chain(link).Select(x => OfficePackage.Value(OfficePackage.Child(x, "pPr", "numPr", "numId"))).FirstOrDefault(x => x is not null);

                if (id is not null && _lists.TryGetValue(id, out var other))
                {
                    return _definitions.GetValueOrDefault(OfficePackage.Value(OfficePackage.Child(other, "abstractNumId")) ?? string.Empty) ?? definition;
                }
            }

            return definition;
        }
    }
}
