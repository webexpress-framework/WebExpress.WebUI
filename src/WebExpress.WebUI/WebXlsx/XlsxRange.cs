using System;
using System.Collections.Generic;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A rectangle of cells of a worksheet, for setting values and formats in one step.
    /// </summary>
    public sealed class XlsxRange
    {
        private readonly XlsxArea _area;

        /// <summary>
        /// Returns the worksheet the range belongs to.
        /// </summary>
        public XlsxWorksheet Worksheet { get; }

        /// <summary>
        /// Returns the zero-based first row.
        /// </summary>
        public int FirstRow => _area.FirstRow;

        /// <summary>
        /// Returns the zero-based first column.
        /// </summary>
        public int FirstColumn => _area.FirstColumn;

        /// <summary>
        /// Returns the zero-based last row.
        /// </summary>
        public int LastRow => _area.LastRow;

        /// <summary>
        /// Returns the zero-based last column.
        /// </summary>
        public int LastColumn => _area.LastColumn;

        /// <summary>
        /// Returns the reference, such as "A1:C3".
        /// </summary>
        public string Reference => _area.Reference;

        /// <summary>
        /// Returns the absolute reference prefixed with the sheet, as charts and names use it.
        /// </summary>
        public string QualifiedReference => XlsxReference.Qualify(Worksheet.Name, _area.AbsoluteReference);

        /// <summary>
        /// Returns the cells of the range row by row, creating those that do not exist.
        /// </summary>
        public IEnumerable<XlsxCell> Cells
        {
            get
            {
                for (var row = _area.FirstRow; row <= _area.LastRow; row++)
                {
                    for (var column = _area.FirstColumn; column <= _area.LastColumn; column++)
                    {
                        yield return Worksheet.Cell(row, column);
                    }
                }
            }
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="worksheet">The worksheet.</param>
        /// <param name="area">The rectangle.</param>
        internal XlsxRange(XlsxWorksheet worksheet, XlsxArea area)
        {
            Worksheet = worksheet;
            _area = area;
        }

        /// <summary>
        /// Gives every cell of the range the same value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxRange SetValue(object value)
        {
            var normalized = XlsxCell.Normalize(value);

            foreach (var cell in Cells)
            {
                cell.Value = normalized;
            }

            return this;
        }

        /// <summary>
        /// Gives every cell of the range the same formula. Relative references are not moved;
        /// write a formula per cell where they should.
        /// </summary>
        /// <param name="formula">The formula.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxRange SetFormula(string formula)
        {
            foreach (var cell in Cells)
            {
                cell.Formula = formula;
            }

            return this;
        }

        /// <summary>
        /// Gives every cell of the range the same format.
        /// </summary>
        /// <param name="style">The format.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxRange SetStyle(XlsxStyle style)
        {
            foreach (var cell in Cells)
            {
                cell.Style = style;
            }

            return this;
        }

        /// <summary>
        /// Changes the format of every cell of the range, keeping what the change leaves alone,
        /// for example <c>range.UpdateStyle(s =&gt; s.WithBold())</c>.
        /// </summary>
        /// <param name="update">The change, which receives the current format.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxRange UpdateStyle(Func<XlsxStyle, XlsxStyle> update)
        {
            ArgumentNullException.ThrowIfNull(update);

            foreach (var cell in Cells)
            {
                cell.Style = update(cell.Style ?? XlsxStyle.Default);
            }

            return this;
        }

        /// <summary>
        /// Draws a line around the range, keeping the inner borders of its cells.
        /// </summary>
        /// <param name="style">The line style.</param>
        /// <param name="color">The line color, or null for automatic.</param>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxRange SetOutline(XlsxBorderStyle style, XlsxColor? color = null)
        {
            var edge = new XlsxBorderEdge(style, color);

            foreach (var cell in Cells)
            {
                var current = cell.Style ?? XlsxStyle.Default;
                var border = current.Border;

                border = border with
                {
                    Top = cell.Row == _area.FirstRow ? edge : border.Top,
                    Bottom = cell.Row == _area.LastRow ? edge : border.Bottom,
                    Left = cell.Column == _area.FirstColumn ? edge : border.Left,
                    Right = cell.Column == _area.LastColumn ? edge : border.Right
                };

                if (border != current.Border)
                {
                    cell.Style = current with { Border = border };
                }
            }

            return this;
        }

        /// <summary>
        /// Merges the range into one cell, which shows the value of the top-left cell.
        /// </summary>
        /// <returns>The current instance for method chaining.</returns>
        public XlsxRange Merge()
        {
            Worksheet.Merge(Reference);

            return this;
        }

        /// <summary>
        /// Returns the reference.
        /// </summary>
        /// <returns>The reference.</returns>
        public override string ToString() => Reference;
    }
}
