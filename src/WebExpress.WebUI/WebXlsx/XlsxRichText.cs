using System;
using System.Collections.Generic;
using System.Linq;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A cell text whose parts carry fonts of their own, for example a bold label followed by
    /// a plain value. Assign it to <see cref="XlsxCell.Value"/>.
    /// </summary>
    public sealed class XlsxRichText
    {
        private readonly List<XlsxRichTextRun> _runs = [];

        /// <summary>
        /// Returns the parts of the text.
        /// </summary>
        public IReadOnlyList<XlsxRichTextRun> Runs => _runs;

        /// <summary>
        /// Returns the text without formatting.
        /// </summary>
        public string PlainText => string.Concat(_runs.Select(x => x.Text));

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public XlsxRichText()
        {
        }

        /// <summary>
        /// Appends a part of the text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="font">The font of the part, or null for the font of the cell.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxRichText Add(string text, XlsxFont font = null)
        {
            if (string.IsNullOrEmpty(text))
            {
                return this;
            }

            if (PlainText.Length + text.Length > XlsxCell.MaxTextLength)
            {
                throw new ArgumentException($"A cell holds at most {XlsxCell.MaxTextLength} characters.", nameof(text));
            }

            _runs.Add(new XlsxRichTextRun(text, font));

            return this;
        }

        /// <summary>
        /// Returns the text without formatting.
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString() => PlainText;
    }
}
