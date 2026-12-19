using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Describes the background of a cell: a pattern in up to two colors or a gradient between
    /// two colors.
    /// </summary>
    public sealed record XlsxFill
    {
        /// <summary>
        /// Returns the empty fill.
        /// </summary>
        public static XlsxFill None { get; } = new();

        /// <summary>
        /// Gets the pattern. Ignored when <see cref="GradientStart"/> and
        /// <see cref="GradientEnd"/> describe a gradient.
        /// </summary>
        public XlsxFillPattern Pattern { get; init; }

        /// <summary>
        /// Gets the color of the pattern; for <see cref="XlsxFillPattern.Solid"/> the color of
        /// the whole cell.
        /// </summary>
        public XlsxColor? Foreground { get; init; }

        /// <summary>
        /// Gets the color behind the pattern.
        /// </summary>
        public XlsxColor? Background { get; init; }

        /// <summary>
        /// Gets the shape of the gradient.
        /// </summary>
        public XlsxGradientType GradientType { get; init; }

        /// <summary>
        /// Gets the angle of a linear gradient in degrees, clockwise from left to right.
        /// </summary>
        public double GradientDegree { get; init; }

        /// <summary>
        /// Gets the color the gradient starts with, or null for no gradient.
        /// </summary>
        public XlsxColor? GradientStart { get; init; }

        /// <summary>
        /// Gets the color the gradient ends with, or null for no gradient.
        /// </summary>
        public XlsxColor? GradientEnd { get; init; }

        /// <summary>
        /// Returns a value indicating whether the fill is a gradient.
        /// </summary>
        public bool IsGradient => GradientStart is not null && GradientEnd is not null;

        /// <summary>
        /// Creates a fill painting the whole cell in one color.
        /// </summary>
        /// <param name="color">The color.</param>
        /// <returns>The fill.</returns>
        public static XlsxFill Solid(XlsxColor color)
        {
            return new XlsxFill { Pattern = XlsxFillPattern.Solid, Foreground = color };
        }

        /// <summary>
        /// Creates a patterned fill.
        /// </summary>
        /// <param name="pattern">The pattern.</param>
        /// <param name="foreground">The color of the pattern.</param>
        /// <param name="background">The color behind the pattern, or null for white.</param>
        /// <returns>The fill.</returns>
        public static XlsxFill Patterned(XlsxFillPattern pattern, XlsxColor foreground, XlsxColor? background = null)
        {
            return new XlsxFill { Pattern = pattern, Foreground = foreground, Background = background };
        }

        /// <summary>
        /// Creates a linear gradient.
        /// </summary>
        /// <param name="start">The first color.</param>
        /// <param name="end">The last color.</param>
        /// <param name="degree">The angle in degrees; 0 runs from left to right, 90 from top to bottom.</param>
        /// <returns>The fill.</returns>
        public static XlsxFill Gradient(XlsxColor start, XlsxColor end, double degree = 0)
        {
            if (double.IsNaN(degree) || double.IsInfinity(degree))
            {
                throw new ArgumentOutOfRangeException(nameof(degree));
            }

            return new XlsxFill { GradientType = XlsxGradientType.Linear, GradientDegree = degree, GradientStart = start, GradientEnd = end };
        }

        /// <summary>
        /// Creates a gradient spreading from the center of the cell.
        /// </summary>
        /// <param name="center">The color at the center.</param>
        /// <param name="edge">The color at the edges.</param>
        /// <returns>The fill.</returns>
        public static XlsxFill RadialGradient(XlsxColor center, XlsxColor edge)
        {
            return new XlsxFill { GradientType = XlsxGradientType.Path, GradientStart = center, GradientEnd = edge };
        }
    }
}
