using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// The parts of an office archive (DOCX, PPTX), unpacked up to a limit, and what their XML
    /// has in common. Elements and attributes are told by their local name, so the transitional
    /// and the strict variant of the format read alike.
    /// </summary>
    /// <param name="archive">The opened archive.</param>
    internal sealed class OfficePackage(ZipArchive archive)
    {
        /// <summary>
        /// The most one part may unpack to, so a crafted archive cannot exhaust the server.
        /// </summary>
        private const int MaxEntry = 40 * 1024 * 1024;

        /// <summary>
        /// The most all parts together may unpack to.
        /// </summary>
        private const long MaxTotal = 200L * 1024 * 1024;

        /// <summary>
        /// The deepest nesting of a part. The readers follow the nesting by calling themselves,
        /// so a crafted part could otherwise exhaust the stack and end the server.
        /// </summary>
        private const int MaxDepth = 256;

        /// <summary>
        /// The bytes unpacked so far.
        /// </summary>
        private long _total;

        /// <summary>
        /// The XML parts read so far; layouts and masters serve many slides.
        /// </summary>
        private readonly Dictionary<string, XElement> _parts = [];

        /// <summary>
        /// The references read so far, by the part that holds them.
        /// </summary>
        private readonly Dictionary<string, IReadOnlyList<(string Id, string Type, string Target)>> _references = [];

        /// <summary>
        /// Determines whether the archive holds a part.
        /// </summary>
        /// <param name="name">The part name, or null.</param>
        /// <returns><see langword="true"/> when it does.</returns>
        public bool Has(string name) => !string.IsNullOrEmpty(name) && archive.GetEntry(name) is not null;

        /// <summary>
        /// Reads an XML part.
        /// </summary>
        /// <param name="name">The part name.</param>
        /// <returns>The root element, shared by all callers.</returns>
        /// <exception cref="InvalidDataException">The part is missing or too large.</exception>
        public XElement Xml(string name)
        {
            if (!_parts.TryGetValue(name, out var root))
            {
                using var stream = new MemoryStream(Bytes(name), false);

                Check(stream);
                stream.Position = 0;

                // XDocument refuses a document type definition, so no entity is ever expanded
                root = _parts[name] = XDocument.Load(stream, LoadOptions.PreserveWhitespace).Root;
            }

            return root;
        }

        /// <summary>
        /// Reads an XML part that may be missing.
        /// </summary>
        /// <param name="name">The part name, or null.</param>
        /// <returns>The root element, or <see langword="null"/>.</returns>
        public XElement TryXml(string name) => Has(name) ? Xml(name) : null;

        /// <summary>
        /// Reads the references of a part, resolved to part names; external ones are left out.
        /// </summary>
        /// <param name="part">The part name.</param>
        /// <returns>The id, type and part name of each reference.</returns>
        public IReadOnlyList<(string Id, string Type, string Target)> References(string part)
        {
            if (_references.TryGetValue(part, out var known))
            {
                return known;
            }

            var slash = part.LastIndexOf('/');
            var name = $"{part[..(slash + 1)]}_rels/{part[(slash + 1)..]}.rels";
            var links = new List<(string, string, string)>();

            foreach (var relation in Children(TryXml(name), "Relationship"))
            {
                if (Attribute(relation, "TargetMode") != "External")
                {
                    links.Add((Attribute(relation, "Id") ?? string.Empty, Attribute(relation, "Type") ?? string.Empty,
                        Resolve(part, Attribute(relation, "Target") ?? string.Empty)));
                }
            }

            return _references[part] = links;
        }

        /// <summary>
        /// Returns the part a reference id leads to.
        /// </summary>
        /// <param name="part">The part that holds the reference.</param>
        /// <param name="id">The reference id, or null.</param>
        /// <returns>The part name, or <see langword="null"/>.</returns>
        public string Target(string part, string id)
        {
            var target = id is null ? null : References(part).FirstOrDefault(x => x.Id == id).Target;

            return Has(target) ? target : null;
        }

        /// <summary>
        /// Returns the first part of a type a part refers to.
        /// </summary>
        /// <param name="part">The part that holds the reference.</param>
        /// <param name="type">The last segment of the reference type, such as "theme".</param>
        /// <returns>The part name, or <see langword="null"/>.</returns>
        public string Related(string part, string type)
        {
            var target = References(part).FirstOrDefault(x => x.Type.EndsWith("/" + type, StringComparison.Ordinal)).Target;

            return Has(target) ? target : null;
        }

        /// <summary>
        /// Unpacks a part, counting the bytes, as the announced size is only a claim of the archive.
        /// </summary>
        /// <param name="name">The part name.</param>
        /// <returns>The content.</returns>
        /// <exception cref="InvalidDataException">The part is missing or too large.</exception>
        public byte[] Bytes(string name)
        {
            var entry = archive.GetEntry(name) ?? throw new InvalidDataException($"Missing part {name}.");

            using var source = entry.Open();
            using var target = new MemoryStream();
            var buffer = new byte[81920];
            int read;

            while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                _total += read;

                if (target.Length + read > MaxEntry || _total > MaxTotal)
                {
                    throw new InvalidDataException($"Part {name} is too large.");
                }

                target.Write(buffer, 0, read);
            }

            return target.ToArray();
        }

        /// <summary>
        /// Returns the child elements of a local name.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <param name="name">The local name.</param>
        /// <returns>The children; empty without an element.</returns>
        public static IEnumerable<XElement> Children(XElement node, string name)
        {
            return node?.Elements().Where(x => x.Name.LocalName == name) ?? [];
        }

        /// <summary>
        /// Follows a path of child elements.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <param name="path">The local names, from the outside in.</param>
        /// <returns>The first element at the end of the path, or <see langword="null"/>.</returns>
        public static XElement Child(XElement node, params ReadOnlySpan<string> path)
        {
            foreach (var name in path)
            {
                node = Children(node, name).FirstOrDefault();
            }

            return node;
        }

        /// <summary>
        /// Returns the descendant elements of a local name.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <param name="name">The local name.</param>
        /// <returns>The descendants; empty without an element.</returns>
        public static IEnumerable<XElement> Named(XElement node, string name)
        {
            return node?.Descendants().Where(x => x.Name.LocalName == name) ?? [];
        }

        /// <summary>
        /// Returns an attribute by its local name.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <param name="name">The local name.</param>
        /// <returns>The value, or <see langword="null"/>.</returns>
        public static string Attribute(XElement node, string name)
        {
            return node?.Attributes().FirstOrDefault(x => x.Name.LocalName == name)?.Value;
        }

        /// <summary>
        /// Returns the reference id an element carries. Its attribute may share the local name
        /// with a plain one, such as id, and is told by the namespace.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <param name="name">The local name.</param>
        /// <returns>The reference id, or <see langword="null"/>.</returns>
        public static string Reference(XElement node, string name)
        {
            return node?.Attributes().FirstOrDefault(x => x.Name.LocalName == name
                && x.Name.NamespaceName.EndsWith("/relationships", StringComparison.Ordinal))?.Value;
        }

        /// <summary>
        /// Returns the val attribute of an element, whatever prefix the writer chose.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <returns>The value, or <see langword="null"/>.</returns>
        public static string Value(XElement node) => Attribute(node, "val");

        /// <summary>
        /// Returns an attribute as a number.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <param name="name">The local name.</param>
        /// <returns>The number, or <see langword="null"/>.</returns>
        public static double? Number(XElement node, string name) => Number(Attribute(node, name));

        /// <summary>
        /// Reads a number; a percent sign or unit behind it, as the strict format writes, is
        /// told by the caller.
        /// </summary>
        /// <param name="text">The text, or null.</param>
        /// <returns>The number, or <see langword="null"/>.</returns>
        public static double? Number(string text)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
                ? number
                : null;
        }

        /// <summary>
        /// Determines whether a switch is set: an element without a value is.
        /// </summary>
        /// <param name="node">The element, or null.</param>
        /// <returns><see langword="true"/> when the element exists and is not switched off.</returns>
        public static bool IsOn(XElement node) => node is not null && Value(node) is not ("0" or "false" or "off" or "none");

        /// <summary>
        /// Picks the content to read of a node written for several program versions: the first
        /// choice in a notation that is understood here, or else the fallback.
        /// </summary>
        /// <param name="node">The AlternateContent element.</param>
        /// <returns>The branch, or <see langword="null"/>.</returns>
        public static XElement Alternative(XElement node)
        {
            return Children(node, "Choice").FirstOrDefault(x => Attribute(x, "Requires") is "wps" or "wpg" or "wpc" or "a14" or "p14" or "c14"
                    && !Named(x, "contentPart").Any() && !Named(x, "oleObj").Any())
                ?? Child(node, "Fallback");
        }

        /// <summary>
        /// Refuses a part that is nested too deeply.
        /// </summary>
        /// <param name="stream">The part.</param>
        /// <exception cref="InvalidDataException">The part is nested too deeply.</exception>
        private static void Check(Stream stream)
        {
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, CloseInput = false });

            while (reader.Read())
            {
                if (reader.Depth > MaxDepth)
                {
                    throw new InvalidDataException("A part is nested too deeply.");
                }
            }
        }

        /// <summary>
        /// Resolves the target of a reference against the part that holds it.
        /// </summary>
        /// <param name="part">The part name.</param>
        /// <param name="target">The target as written.</param>
        /// <returns>The part name.</returns>
        private static string Resolve(string part, string target)
        {
            var slash = part.LastIndexOf('/');
            var path = target.StartsWith('/') || slash < 0 ? [] : part[..slash].Split('/').ToList();

            foreach (var step in target.Split('/'))
            {
                if (step == "..")
                {
                    if (path.Count > 0)
                    {
                        path.RemoveAt(path.Count - 1);
                    }
                }
                else if (step.Length > 0 && step != ".")
                {
                    path.Add(step);
                }
            }

            return string.Join('/', path);
        }
    }
}
