using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A note attached to a cell, shown when the pointer rests on the cell or permanently.
    /// </summary>
    public sealed class XlsxComment
    {
        private int _width = 144;
        private int _height = 79;

        /// <summary>
        /// Returns the zero-based row of the cell.
        /// </summary>
        public int Row { get; }

        /// <summary>
        /// Returns the zero-based column of the cell.
        /// </summary>
        public int Column { get; }

        /// <summary>
        /// Returns the reference of the cell.
        /// </summary>
        public string Reference => XlsxReference.Cell(Row, Column);

        /// <summary>
        /// Gets or sets the text.
        /// </summary>
        public string Text { get; set; }

        /// <summary>
        /// Gets or sets the author, or null.
        /// </summary>
        public string Author { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the note is always shown.
        /// </summary>
        public bool Visible { get; set; }

        /// <summary>
        /// Gets or sets the width of the note box in pixels.
        /// </summary>
        public int Width
        {
            get => _width;
            set => _width = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Gets or sets the height of the note box in pixels.
        /// </summary>
        public int Height
        {
            get => _height;
            set => _height = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="row">The zero-based row.</param>
        /// <param name="column">The zero-based column.</param>
        /// <param name="text">The text.</param>
        /// <param name="author">The author, or null.</param>
        internal XlsxComment(int row, int column, string text, string author)
        {
            Row = row;
            Column = column;
            Text = text;
            Author = author;
        }
    }
}
