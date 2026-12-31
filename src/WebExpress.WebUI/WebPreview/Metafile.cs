using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// Converts the vector pictures of Windows (WMF and EMF), which no browser shows, to SVG.
    /// Office files keep formulas, diagrams and pasted drawings in them.
    /// </summary>
    /// <remarks>
    /// The records of lines, areas, curves, texts and bitmaps are drawn; clipping, raster
    /// operations and the extension EMF+ are not, whose pictures nearly always carry the plain
    /// records as well.
    /// </remarks>
    internal sealed class Metafile
    {
        /// <summary>
        /// The most records that are read.
        /// </summary>
        private const int MaxRecords = 200_000;

        /// <summary>
        /// The code pages of the character sets of a font.
        /// </summary>
        private static readonly Dictionary<int, int> _codePages = new()
        {
            [128] = 932, [129] = 949, [134] = 936, [136] = 950, [161] = 1253, [162] = 1254, [163] = 1258, [177] = 1255, [178] = 1256, [186] = 1257, [204] = 1251, [222] = 874, [238] = 1250
        };

        /// <summary>
        /// The left pieces of tall brackets in the font Symbol, as points of a line or curve in
        /// shares of the font size: parenthesis, square bracket and brace, each from the top.
        /// </summary>
        private static readonly Dictionary<int, (bool Curved, (double X, double Y)[] Points)> _brackets = new()
        {
            [0xE6] = (true, [(0.066, -0.1), (0.066, 0.3), (0.16, 0.7), (0.38, 0.92)]),
            [0xE7] = (false, [(0.066, -0.1), (0.066, 0.925)]),
            [0xE8] = (true, [(0.066, 0.925), (0.066, 0.45), (0.16, 0.05), (0.38, -0.22)]),
            [0xE9] = (false, [(0.34, 0.9), (0.06, 0.9), (0.06, -0.1)]),
            [0xEA] = (false, [(0.06, -0.1), (0.06, 0.925)]),
            [0xEB] = (false, [(0.06, 0.925), (0.06, -0.055), (0.34, -0.055)]),
            [0xEC] = (true, [(0.445, 0.9), (0.2, 0.9), (0.237, 0.5), (0.237, -0.1)]),
            [0xED] = (true, [(0.237, 0.935), (0.237, 0.5), (0.2, 0.44), (0.03, 0.425), (0.2, 0.41), (0.237, 0.35), (0.237, -0.1)]),
            [0xEE] = (true, [(0.237, 0.935), (0.237, 0.35), (0.2, -0.05), (0.445, -0.05)]),
            [0xEF] = (false, [(0.237, -0.1), (0.237, 0.935)])
        };

        /// <summary>
        /// A pen; a width of null draws nothing.
        /// </summary>
        /// <param name="Color">The colour.</param>
        /// <param name="Width">The width in logical units, or null.</param>
        /// <param name="Dash">The dash style, 0 for a solid line.</param>
        private sealed record Pen(string Color, double? Width, int Dash = 0);

        /// <summary>
        /// A brush; a colour of null fills nothing.
        /// </summary>
        /// <param name="Color">The colour, or null.</param>
        private sealed record Brush(string Color);

        /// <summary>
        /// A font.
        /// </summary>
        /// <param name="Name">The name.</param>
        /// <param name="Height">The height in logical units, negative for the em height.</param>
        /// <param name="Weight">The weight.</param>
        /// <param name="Italic">Whether it is slanted.</param>
        /// <param name="Underline">Whether it is underlined.</param>
        /// <param name="Strike">Whether it is struck through.</param>
        /// <param name="Charset">The character set.</param>
        /// <param name="Escapement">The angle of the text in tenths of a degree.</param>
        private sealed record Font(string Name, double Height, int Weight, bool Italic, bool Underline, bool Strike, int Charset, double Escapement);

        /// <summary>
        /// What a file saves and restores as one.
        /// </summary>
        private sealed record State
        {
            /// <summary>The pen.</summary>
            public Pen Pen { get; init; } = new("#000000", 0);

            /// <summary>The brush.</summary>
            public Brush Brush { get; init; } = new("#ffffff");

            /// <summary>The font.</summary>
            public Font Font { get; init; } = new("Arial", -12, 400, false, false, false, 0, 0);

            /// <summary>The colour of texts.</summary>
            public string TextColor { get; init; } = "#000000";

            /// <summary>The alignment of texts.</summary>
            public int Align { get; init; }

            /// <summary>Whether areas are filled by winding instead of alternating.</summary>
            public bool Winding { get; init; }

            /// <summary>The origin of the logical coordinates.</summary>
            public (double X, double Y) WindowOrigin { get; init; }

            /// <summary>The extent of the logical coordinates.</summary>
            public (double X, double Y) WindowExtent { get; init; } = (1, 1);

            /// <summary>The origin on the device.</summary>
            public (double X, double Y) ViewOrigin { get; init; }

            /// <summary>The extent on the device.</summary>
            public (double X, double Y) ViewExtent { get; init; } = (1, 1);

            /// <summary>The transformation before the window: m11, m12, m21, m22, dx, dy.</summary>
            public double[] World { get; init; } = [1, 0, 0, 1, 0, 0];
        }

        /// <summary>
        /// The file.
        /// </summary>
        private readonly byte[] _data;

        /// <summary>
        /// The elements drawn so far.
        /// </summary>
        private readonly List<XElement> _drawn = [];

        /// <summary>
        /// The pens, brushes and fonts by their number.
        /// </summary>
        private readonly Dictionary<int, object> _objects = [];

        /// <summary>
        /// The saved states.
        /// </summary>
        private readonly List<State> _saved = [];

        /// <summary>
        /// The current state.
        /// </summary>
        private State _state = new();

        /// <summary>
        /// The current position in logical units.
        /// </summary>
        private (double X, double Y) _position;

        /// <summary>
        /// The path being recorded, or null.
        /// </summary>
        private StringBuilder _path;

        /// <summary>
        /// The recorded path, or null.
        /// </summary>
        private string _recorded;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="data">The file.</param>
        private Metafile(byte[] data)
        {
            _data = data;
        }

        /// <summary>
        /// Converts a file.
        /// </summary>
        /// <param name="data">The WMF or EMF file.</param>
        /// <returns>The SVG document, or <see langword="null"/> when nothing of it can be drawn.</returns>
        public static string ToSvg(byte[] data)
        {
            var file = new Metafile(data);

            try
            {
                return data.Length > 44 && file.Int32(0) == 1 && file.Int32(40) == 0x464D4520 ? file.Enhanced() : file.Windows();
            }
            catch (Exception exception) when (exception is ArgumentException or IndexOutOfRangeException or OverflowException)
            {
                // a record that claims more than the file holds; the rest of the document counts
                return null;
            }
        }

        /// <summary>
        /// Reads a WMF file.
        /// </summary>
        /// <returns>The SVG document, or <see langword="null"/>.</returns>
        private string Windows()
        {
            var placeable = _data.Length > 40 && (uint)Int32(0) == 0x9AC6CDD7;
            var position = placeable ? 40 : 18;
            (double X, double Y)? extent = placeable ? (Math.Abs(Int16(10) - Int16(6)), Math.Abs(Int16(12) - Int16(8))) : null;

            if (extent is { X: > 0, Y: > 0 } box)
            {
                _state = _state with { WindowOrigin = (Int16(6), Int16(8)), WindowExtent = box, ViewExtent = box };
            }
            else
            {
                extent = null;
            }

            for (var count = 0; position + 6 <= _data.Length && count < MaxRecords; count++)
            {
                var size = Int32(position) * 2L;
                var function = UInt16(position + 4);

                if (size < 6 || function == 0 || position + size > _data.Length)
                {
                    break;
                }

                var p = position + 6;
                short S(int index) => Int16(p + index * 2);
                var words = (int)(size - 6) / 2;

                switch (function)
                {
                    case 0x001E:
                        _saved.Add(_state);
                        break;
                    case 0x0127:
                        Restore(S(0));
                        break;
                    case 0x0106:
                        _state = _state with { Winding = S(0) == 2 };
                        break;
                    case 0x012E:
                        _state = _state with { Align = UInt16(p) };
                        break;
                    case 0x0209:
                        _state = _state with { TextColor = Color(p) };
                        break;
                    case 0x020B:
                        _state = _state with { WindowOrigin = (S(1), S(0)) };
                        break;
                    case 0x020C:
                        if (S(1) != 0 && S(0) != 0)
                        {
                            // without a frame of its own the first window is the picture
                            extent ??= (Math.Abs(S(1)), Math.Abs(S(0)));
                            _state = _state with { WindowExtent = (S(1), S(0)), ViewExtent = extent.Value };
                        }

                        break;
                    case 0x02FA:
                        Create((S(0) & 0xF) == 5 ? new Pen("none", null) : new Pen(Color(p + 6), Math.Abs(S(1)), S(0) & 0xF));
                        break;
                    case 0x02FC:
                        Create(new Brush(S(0) == 1 ? null : Color(p + 2)));
                        break;
                    case 0x02FB:
                        Create(new Font(Text(p + 18, Math.Min(32, words * 2 - 18), 0, true), S(0), S(4), _data[p + 10] != 0, _data[p + 11] != 0, _data[p + 12] != 0, _data[p + 13], S(2)));
                        break;
                    case 0x00F7 or 0x01F9 or 0x0142 or 0x06FF or 0x00F8:
                        // a palette, pattern or region is not drawn, but it takes a number
                        Create(function is 0x01F9 or 0x0142 ? new Brush("#c0c0c0") : new object());
                        break;
                    case 0x012D:
                        Select(UInt16(p));
                        break;
                    case 0x01F0:
                        _objects.Remove(UInt16(p));
                        break;
                    case 0x0214:
                        _position = (S(1), S(0));
                        break;
                    case 0x0213:
                        Line([_position, (S(1), S(0))]);
                        _position = (S(1), S(0));
                        break;
                    case 0x0324 or 0x0325:
                        Area([Points16(p + 2, S(0))], function == 0x0324);
                        break;
                    case 0x0538:
                        {
                            var counts = Enumerable.Range(0, UInt16(p)).Select(x => (int)UInt16(p + 2 + x * 2)).ToList();
                            Area(Split(counts, p + 2 + counts.Count * 2, 4), true);
                            break;
                        }

                    case 0x041B:
                        Box(S(3), S(2), S(1), S(0), 0, 0);
                        break;
                    case 0x061C:
                        Box(S(5), S(4), S(3), S(2), S(1), S(0));
                        break;
                    case 0x0418:
                        Oval(S(3), S(2), S(1), S(0));
                        break;
                    case 0x0817 or 0x081A or 0x0830:
                        Arc(S(7), S(6), S(5), S(4), (S(3), S(2)), (S(1), S(0)), function == 0x0817 ? 0 : function == 0x081A ? 1 : 2);
                        break;
                    case 0x0521:
                        {
                            var length = UInt16(p);
                            var after = (length + 1) / 2 + 1;
                            Write(Text(p + 2, length, _state.Font.Charset), S(after + 1), S(after), null);
                            break;
                        }

                    case 0x0A32:
                        {
                            var length = UInt16(p + 4);
                            var start = p + 8 + ((S(3) & 6) != 0 ? 8 : 0);
                            var widths = start + (length + 1) / 2 * 2;
                            var distances = widths + length * 2 <= position + size ? Enumerable.Range(0, length).Select(x => (double)Int16(widths + x * 2)).ToList() : null;
                            Write(Text(start, length, _state.Font.Charset), S(1), S(0), distances);
                            break;
                        }

                    case 0x0F43:
                        Bitmap(p + 22, (int)(position + size), S(10), S(9), S(8), S(7));
                        break;
                    case 0x0B41 when words > 20:
                        Bitmap(p + 20, (int)(position + size), S(9), S(8), S(7), S(6));
                        break;
                    case 0x0940 when words > 20:
                        Bitmap(p + 16, (int)(position + size), S(7), S(6), S(5), S(4));
                        break;
                }

                position += (int)size;
            }

            return extent is { } full ? Document(0, 0, full.X, full.Y) : null;
        }

        /// <summary>
        /// Reads an EMF file.
        /// </summary>
        /// <returns>The SVG document, or <see langword="null"/>.</returns>
        private string Enhanced()
        {
            var (left, top, right, bottom) = (Int32(8), Int32(12), Int32(16), Int32(20));
            var position = 0;

            for (var count = 0; position + 8 <= _data.Length && count < MaxRecords; count++)
            {
                var type = Int32(position);
                var size = Int32(position + 4);

                if (size < 8 || type == 14 || (long)position + size > _data.Length)
                {
                    break;
                }

                var p = position + 8;
                int I(int index) => Int32(p + index * 4);
                float F(int index) => BinaryPrimitives.ReadSingleLittleEndian(_data.AsSpan(p + index * 4));

                switch (type)
                {
                    case 2 or 3 or 4 or 5 or 6:
                        Curve(type, Points32(p + 20, I(4)));
                        break;
                    case 85 or 86 or 87 or 88 or 89:
                        Curve(type - 83, Points16(p + 20, I(4)));
                        break;
                    case 7 or 8 or 90 or 91:
                        {
                            var counts = Enumerable.Range(0, Math.Clamp(I(4), 0, size / 4)).Select(x => I(6 + x)).ToList();
                            Area(Split(counts, p + 24 + counts.Count * 4, type > 8 ? 4 : 8), type is 8 or 91);
                            break;
                        }

                    case 9:
                        _state = _state with { WindowExtent = (I(0) == 0 ? 1 : I(0), I(1) == 0 ? 1 : I(1)) };
                        break;
                    case 10:
                        _state = _state with { WindowOrigin = (I(0), I(1)) };
                        break;
                    case 11:
                        _state = _state with { ViewExtent = (I(0), I(1)) };
                        break;
                    case 12:
                        _state = _state with { ViewOrigin = (I(0), I(1)) };
                        break;
                    case 19:
                        _state = _state with { Winding = I(0) == 2 };
                        break;
                    case 22:
                        _state = _state with { Align = I(0) };
                        break;
                    case 24:
                        _state = _state with { TextColor = Color(p) };
                        break;
                    case 27:
                        _position = (I(0), I(1));
                        _path?.Append('M').Append(Point(_position));
                        break;
                    case 33:
                        _saved.Add(_state);
                        break;
                    case 34:
                        Restore(I(0));
                        break;
                    case 35:
                        _state = _state with { World = [F(0), F(1), F(2), F(3), F(4), F(5)] };
                        break;
                    case 36:
                        {
                            double[] change = [F(0), F(1), F(2), F(3), F(4), F(5)];
                            _state = _state with { World = I(6) switch { 1 => [1, 0, 0, 1, 0, 0], 2 => Multiply(change, _state.World), 3 => Multiply(_state.World, change), _ => change } };
                            break;
                        }

                    case 37:
                        Select(I(0));
                        break;
                    case 38:
                        _objects[I(0)] = (I(1) & 0xF) == 5 ? new Pen("none", null) : new Pen(Color(p + 16), Math.Abs(I(2)), I(1) & 0xF);
                        break;
                    case 95:
                        _objects[I(0)] = (I(5) & 0xF) == 5 ? new Pen("none", null) : new Pen(Color(p + 32), Math.Abs(I(6)), I(5) & 0xF);
                        break;
                    case 39:
                        _objects[I(0)] = new Brush(I(1) == 1 ? null : Color(p + 8));
                        break;
                    case 93 or 94:
                        _objects[I(0)] = new Brush("#c0c0c0");
                        break;
                    case 82:
                        _objects[I(0)] = new Font(Encoding.Unicode.GetString(_data, p + 32, 64).Split('\0')[0], I(1), I(5), _data[p + 24] != 0, _data[p + 25] != 0, _data[p + 26] != 0, _data[p + 27], I(3));
                        break;
                    case 40:
                        _objects.Remove(I(0));
                        break;
                    case 42:
                        Oval(I(0), I(1), I(2), I(3));
                        break;
                    case 43:
                        Box(I(0), I(1), I(2), I(3), 0, 0);
                        break;
                    case 44:
                        Box(I(0), I(1), I(2), I(3), I(4), I(5));
                        break;
                    case 45 or 46 or 47:
                        Arc(I(0), I(1), I(2), I(3), (I(4), I(5)), (I(6), I(7)), type == 45 ? 0 : type == 47 ? 1 : 2);
                        break;
                    case 54:
                        Line([_position, (I(0), I(1))]);
                        _position = (I(0), I(1));
                        break;
                    case 59:
                        _path = new StringBuilder("M").Append(Point(_position));
                        break;
                    case 61:
                        _path?.Append('Z');
                        break;
                    case 60:
                        (_recorded, _path) = (_path?.ToString(), null);
                        break;
                    case 62 or 63 or 64:
                        if (_recorded is not null)
                        {
                            Path(_recorded, type != 64, type != 62);
                            _recorded = null;
                        }

                        break;
                    case 67 or 68:
                        _recorded = null;
                        break;
                    case 83 or 84:
                        {
                            var length = Math.Clamp(I(9), 0, size);
                            var start = position + I(10);
                            var text = type == 84 ? Encoding.Unicode.GetString(_data, start, length * 2) : Text(start, length, _state.Font.Charset);
                            var widths = position + I(16);
                            var pair = (I(11) & 0x2000) != 0 ? 8 : 4;
                            var distances = I(16) > 0 && widths + length * pair <= position + size ? Enumerable.Range(0, length).Select(x => (double)Int32(widths + x * pair)).ToList() : null;

                            // a text given as numbers of glyphs cannot be read without the font
                            if ((I(11) & 0x10) == 0)
                            {
                                Write(text, I(7), I(8), distances);
                            }

                            break;
                        }

                    case 81:
                        Bitmap(position + I(10), position + size, I(4), I(5), I(16), I(17));
                        break;
                    case 76 or 77:
                        if (I(20) > 0)
                        {
                            Bitmap(position + I(19), position + size, I(4), I(5), I(6), I(7));
                        }

                        break;
                }

                position += size;
            }

            return right > left && bottom > top ? Document(left, top, right - left, bottom - top) : null;
        }

        /// <summary>
        /// Writes the drawing.
        /// </summary>
        /// <param name="x">The left edge.</param>
        /// <param name="y">The upper edge.</param>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <returns>The SVG document, or <see langword="null"/> when nothing was drawn.</returns>
        private string Document(double x, double y, double width, double height)
        {
            if (_drawn.Count == 0)
            {
                return null;
            }

            var root = OfficeMarkup.Draw("svg", ("viewBox", $"{N(x)} {N(y)} {N(width)} {N(height)}"), ("width", N(width)), ("height", N(height)), ("preserveAspectRatio", "none"));
            root.Add(_drawn);

            return root.ToString(SaveOptions.DisableFormatting);
        }

        /// <summary>
        /// Stores an object under the lowest free number, as Windows does.
        /// </summary>
        /// <param name="item">The object.</param>
        private void Create(object item)
        {
            var index = 0;

            while (_objects.ContainsKey(index))
            {
                index++;
            }

            _objects[index] = item;
        }

        /// <summary>
        /// Selects an object.
        /// </summary>
        /// <param name="index">Its number; with the highest bit set one that always exists.</param>
        private void Select(int index)
        {
            var item = index < 0
                ? (index & 0xFF) switch
                {
                    0 => new Brush("#ffffff"),
                    1 => new Brush("#c0c0c0"),
                    2 => new Brush("#808080"),
                    3 => new Brush("#404040"),
                    4 => new Brush("#000000"),
                    5 => new Brush(null),
                    6 => new Pen("#ffffff", 0),
                    7 => new Pen("#000000", 0),
                    8 => new Pen("none", null),
                    _ => (object)null
                }
                : _objects.GetValueOrDefault(index);

            _state = item switch
            {
                Pen pen => _state with { Pen = pen },
                Brush brush => _state with { Brush = brush },
                Font font => _state with { Font = font },
                _ => _state
            };
        }

        /// <summary>
        /// Restores a saved state.
        /// </summary>
        /// <param name="index">The number of the state, negative counted from the latest.</param>
        private void Restore(int index)
        {
            var target = index < 0 ? _saved.Count + index : index - 1;

            if (target >= 0 && target < _saved.Count)
            {
                _state = _saved[target];
                _saved.RemoveRange(target, _saved.Count - target);
            }
        }

        /// <summary>
        /// Combines two transformations.
        /// </summary>
        /// <param name="a">The one applied first.</param>
        /// <param name="b">The one applied second.</param>
        /// <returns>The combination.</returns>
        private static double[] Multiply(double[] a, double[] b)
        {
            return [a[0] * b[0] + a[1] * b[2], a[0] * b[1] + a[1] * b[3], a[2] * b[0] + a[3] * b[2], a[2] * b[1] + a[3] * b[3], a[4] * b[0] + a[5] * b[2] + b[4], a[4] * b[1] + a[5] * b[3] + b[5]];
        }

        /// <summary>
        /// Converts a logical point to the drawing.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns>The point of the drawing.</returns>
        private (double X, double Y) Map((double X, double Y) point)
        {
            var w = _state.World;
            var (x, y) = (point.X * w[0] + point.Y * w[2] + w[4], point.X * w[1] + point.Y * w[3] + w[5]);

            return ((x - _state.WindowOrigin.X) * _state.ViewExtent.X / _state.WindowExtent.X + _state.ViewOrigin.X,
                (y - _state.WindowOrigin.Y) * _state.ViewExtent.Y / _state.WindowExtent.Y + _state.ViewOrigin.Y);
        }

        /// <summary>
        /// Gets how much larger the drawing is than the logical units.
        /// </summary>
        private double Scale
        {
            get
            {
                var w = _state.World;

                return Math.Sqrt(Math.Abs(w[0] * w[3] - w[1] * w[2])) * Math.Abs(_state.ViewExtent.Y / _state.WindowExtent.Y);
            }
        }

        /// <summary>
        /// Writes a logical point as path data.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns>The text.</returns>
        private string Point((double X, double Y) point)
        {
            var (x, y) = Map(point);

            return $"{N(x)} {N(y)} ";
        }

        /// <summary>
        /// Draws one of the point records of an EMF file.
        /// </summary>
        /// <param name="type">2 for curves, 3 for a polygon, 4 for lines, 5 and 6 for curves and
        /// lines from the current position on.</param>
        /// <param name="points">The points.</param>
        private void Curve(int type, List<(double X, double Y)> points)
        {
            if (points.Count == 0)
            {
                return;
            }

            if (type is 5 or 6)
            {
                points.Insert(0, _position);
            }

            if (type is 2 or 5)
            {
                Path((_path is null || type == 2 ? "M" + Point(points[0]) : string.Empty) + "C" + string.Concat(points.Skip(1).Take((points.Count - 1) / 3 * 3).Select(Point)), false, true);
            }
            else if (type == 3)
            {
                Area([points], true);
            }
            else if (_path is not null && type == 6)
            {
                Path("L" + string.Concat(points.Skip(1).Select(Point)), false, true);
            }
            else
            {
                Line(points);
            }

            if (type is 5 or 6)
            {
                _position = points[^1];
            }
        }

        /// <summary>
        /// Draws a line.
        /// </summary>
        /// <param name="points">The points.</param>
        private void Line(List<(double X, double Y)> points)
        {
            // within a path the line goes on from where the path stands
            Path((_path is null ? "M" + Point(points[0]) : string.Empty) + "L" + string.Concat(points.Skip(1).Select(Point)), false, true);
        }

        /// <summary>
        /// Draws polygons as one area, or lines.
        /// </summary>
        /// <param name="polygons">The points of each.</param>
        /// <param name="closed">Whether they are areas.</param>
        private void Area(IEnumerable<List<(double X, double Y)>> polygons, bool closed)
        {
            var data = string.Concat(polygons.Where(x => x.Count > 0).Select(x => "M" + Point(x[0]) + "L" + string.Concat(x.Skip(1).DefaultIfEmpty(x[0]).Select(Point)) + (closed ? "Z" : string.Empty)));

            Path(data, closed, true);
        }

        /// <summary>
        /// Draws a rectangle.
        /// </summary>
        /// <param name="left">The left edge.</param>
        /// <param name="top">The upper edge.</param>
        /// <param name="right">The right edge.</param>
        /// <param name="bottom">The lower edge.</param>
        /// <param name="rx">The width of the ellipse that rounds the corners, or 0.</param>
        /// <param name="ry">The height of the ellipse that rounds the corners, or 0.</param>
        private void Box(double left, double top, double right, double bottom, double rx, double ry)
        {
            if (rx == 0 || ry == 0)
            {
                Area([[(left, top), (right, top), (right, bottom), (left, bottom)]], true);

                return;
            }

            (rx, ry) = (Math.Min(Math.Abs(rx), Math.Abs(right - left)) / 2, Math.Min(Math.Abs(ry), Math.Abs(bottom - top)) / 2);
            Path($"M{Point((left + rx, top))}L{Point((right - rx, top))}Q{Point((right, top))}{Point((right, top + ry))}L{Point((right, bottom - ry))}Q{Point((right, bottom))}{Point((right - rx, bottom))}L{Point((left + rx, bottom))}Q{Point((left, bottom))}{Point((left, bottom - ry))}L{Point((left, top + ry))}Q{Point((left, top))}{Point((left + rx, top))}Z", true, true);
        }

        /// <summary>
        /// Draws an ellipse.
        /// </summary>
        /// <param name="left">The left edge.</param>
        /// <param name="top">The upper edge.</param>
        /// <param name="right">The right edge.</param>
        /// <param name="bottom">The lower edge.</param>
        private void Oval(double left, double top, double right, double bottom)
        {
            Arc(left, top, right, bottom, (right, (top + bottom) / 2), (right, (top + bottom) / 2), 2);
        }

        /// <summary>
        /// Draws a part of an ellipse, counterclockwise from one ray to another.
        /// </summary>
        /// <param name="left">The left edge.</param>
        /// <param name="top">The upper edge.</param>
        /// <param name="right">The right edge.</param>
        /// <param name="bottom">The lower edge.</param>
        /// <param name="from">A point on the first ray.</param>
        /// <param name="to">A point on the second ray.</param>
        /// <param name="kind">0 for an arc, 1 for a pie, 2 for a chord.</param>
        private void Arc(double left, double top, double right, double bottom, (double X, double Y) from, (double X, double Y) to, int kind)
        {
            var (cx, cy, rx, ry) = ((left + right) / 2, (top + bottom) / 2, Math.Abs(right - left) / 2, Math.Abs(bottom - top) / 2);

            if (rx == 0 || ry == 0)
            {
                return;
            }

            var start = Math.Atan2((from.Y - cy) / ry, (from.X - cx) / rx);
            var sweep = Math.Atan2((to.Y - cy) / ry, (to.X - cx) / rx) - start;
            sweep = sweep >= -1e-9 ? sweep - 2 * Math.PI : sweep;

            // sampled as short lines, which any transformation leaves right
            var points = Enumerable.Range(0, 49).Select(x => start + sweep * x / 48).Select(x => (cx + rx * Math.Cos(x), cy + ry * Math.Sin(x))).ToList();

            if (kind == 1)
            {
                points.Add((cx, cy));
            }

            Area([points], kind > 0);
        }

        /// <summary>
        /// Draws a path, or adds it to the one being recorded.
        /// </summary>
        /// <param name="data">The path data.</param>
        /// <param name="fill">Whether the area is filled.</param>
        /// <param name="stroke">Whether the line is drawn.</param>
        private void Path(string data, bool fill, bool stroke)
        {
            if (_path is not null)
            {
                _path.Append(data);

                return;
            }

            var pen = _state.Pen;
            var line = stroke && pen.Width is not null;
            var color = fill ? _state.Brush.Color : null;

            if (!line && color is null)
            {
                return;
            }

            var width = (pen.Width ?? 0) * Scale;
            var unit = Math.Max(width, 1);
            _drawn.Add(OfficeMarkup.Draw("path", ("d", data), ("fill", color ?? "none"),
                ("fill-rule", color is not null && !_state.Winding ? "evenodd" : null),
                ("stroke", line ? pen.Color : null),
                ("stroke-width", line ? N(width > 0 ? width : 1) : null),
                ("vector-effect", line && width <= 0 ? "non-scaling-stroke" : null),
                ("stroke-dasharray", line ? pen.Dash switch { 1 => $"{N(unit * 3)} {N(unit)}", 2 => $"{N(unit)} {N(unit)}", 3 or 4 => $"{N(unit * 3)} {N(unit)} {N(unit)} {N(unit)}", _ => null } : null)));
        }

        /// <summary>
        /// Draws a text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="x">The logical position.</param>
        /// <param name="y">The logical position.</param>
        /// <param name="distances">The distance from each character to the next, or null.</param>
        private void Write(string text, double x, double y, List<double> distances)
        {
            text = new string([.. text.Select(c => char.IsControl(c) || char.IsSurrogate(c) || c >= '\uFFFE' ? ' ' : c)]);

            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var font = _state.Font;

            if ((_state.Align & 1) != 0)
            {
                (x, y) = _position;
            }

            // a positive height is that of the line, a negative one that of the letters
            var size = Math.Abs(font.Height == 0 ? 12 : font.Height) * (font.Height > 0 ? 0.87 : 1);
            var align = _state.Align & 6;
            var vertical = _state.Align & 24;
            var total = distances?.Sum() ?? 0;
            var start = distances is null ? x : align == 6 ? x - total / 2 : align == 2 ? x - total : x;
            var baseline = vertical == 24 ? y : vertical == 8 ? y - size * 0.22 : y + size * 0.9;
            var (px, py) = Map((start, baseline));
            var turn = -font.Escapement / 10 * Math.Sign(_state.ViewExtent.Y / _state.WindowExtent.Y);
            var positions = N(px);

            if (distances is not null && turn == 0)
            {
                var offset = start;
                positions = string.Join(' ', distances.Select(d =>
                {
                    var (at, _) = Map((offset, baseline));
                    offset += d;

                    return N(at);
                }));
            }

            if (font.Name.Equals("Symbol", StringComparison.OrdinalIgnoreCase) && turn == 0)
            {
                text = Brackets(text, start, baseline, size, distances);

                if (string.IsNullOrWhiteSpace(text))
                {
                    return;
                }
            }

            var symbols = font.Charset == 2 || font.Name.Equals("MT Extra", StringComparison.OrdinalIgnoreCase);
            var element = OfficeMarkup.Draw("text", ("x", positions), ("y", N(py)), ("font-size", N(size * Scale)),
                ("font-family", (symbols ? "'Cambria Math','Times New Roman',serif" : null) ?? OfficeMarkup.FontFamily(font.Name) ?? "sans-serif"),
                ("font-weight", font.Weight >= 600 ? "bold" : null),
                ("font-style", font.Italic ? "italic" : null),
                ("text-decoration", font.Underline ? "underline" : font.Strike ? "line-through" : null),
                ("text-anchor", distances is not null ? null : align == 6 ? "middle" : align == 2 ? "end" : null),
                ("transform", turn == 0 ? null : $"rotate({N(turn)} {N(px)} {N(py)})"),
                ("fill", _state.TextColor));
            element.SetAttributeValue(XNamespace.Xml + "space", "preserve");
            element.Add(symbols ? OfficeMarkup.Symbols(font.Name, text) : text);
            _drawn.Add(element);
        }

        /// <summary>
        /// Draws the pieces a tall bracket is built of. They must meet, which those of other
        /// fonts than Symbol do not, so they are drawn as lines.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="x">The logical start.</param>
        /// <param name="y">The logical baseline.</param>
        /// <param name="size">The logical font size.</param>
        /// <param name="distances">The distance from each character to the next, or null.</param>
        /// <returns>The text with spaces for the pieces.</returns>
        private string Brackets(string text, double x, double y, double size, List<double> distances)
        {
            var rest = text.ToCharArray();

            for (var index = 0; index < rest.Length; index++)
            {
                var code = rest[index] & 0xFF;

                if (_brackets.TryGetValue(code >= 0xF6 ? code - 0x10 : code, out var piece))
                {
                    // the pieces of the right side are those of the left one, mirrored
                    var advance = code is >= 0xFC or >= 0xEC and <= 0xEF ? 0.494 : 0.384;
                    var points = piece.Points.Select(p => Point((x + (code >= 0xF6 ? advance - p.X : p.X) * size, y - p.Y * size))).ToList();
                    _drawn.Add(OfficeMarkup.Draw("path", ("d", "M" + points[0] + (piece.Curved ? "C" : "L") + string.Concat(points.Skip(1))), ("fill", "none"), ("stroke", _state.TextColor), ("stroke-width", N(size * Scale * 0.05))));
                    rest[index] = ' ';
                }

                x += distances is null ? size * 0.384 : distances[index];
            }

            return new string(rest);
        }

        /// <summary>
        /// Draws a bitmap.
        /// </summary>
        /// <param name="start">Where the bitmap starts in the file.</param>
        /// <param name="end">Where the record ends.</param>
        /// <param name="x">The logical position.</param>
        /// <param name="y">The logical position.</param>
        /// <param name="width">The logical width.</param>
        /// <param name="height">The logical height.</param>
        private void Bitmap(int start, int end, double x, double y, double width, double height)
        {
            if (start < 0 || end - start < 40 || Int32(start) < 40 || Int32(start) > 200)
            {
                return;
            }

            var bits = UInt16(start + 14);
            var used = Int32(start + 32);
            var palette = bits <= 8 ? (used is > 0 and <= 256 ? used : 1 << bits) * 4 : Int32(start + 16) == 3 && Int32(start) == 40 ? 12 : 0;
            var file = new byte[14 + end - start];
            file[0] = (byte)'B';
            file[1] = (byte)'M';
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), 14 + Int32(start) + palette);
            _data.AsSpan(start, end - start).CopyTo(file.AsSpan(14));

            var (left, top) = Map((x, y));
            var (right, bottom) = Map((x + width, y + height));
            _drawn.Add(OfficeMarkup.Draw("image", ("x", N(Math.Min(left, right))), ("y", N(Math.Min(top, bottom))), ("width", N(Math.Abs(right - left))), ("height", N(Math.Abs(bottom - top))),
                ("preserveAspectRatio", "none"), ("href", "data:image/bmp;base64," + Convert.ToBase64String(file))));
        }

        /// <summary>
        /// Splits a list of points into polygons.
        /// </summary>
        /// <param name="counts">The number of points of each.</param>
        /// <param name="start">Where the points start.</param>
        /// <param name="size">The bytes of a point.</param>
        /// <returns>The polygons.</returns>
        private List<List<(double X, double Y)>> Split(List<int> counts, int start, int size)
        {
            var polygons = new List<List<(double X, double Y)>>();

            foreach (var count in counts)
            {
                polygons.Add(size == 4 ? Points16(start, count) : Points32(start, count));
                start += count * size;
            }

            return polygons;
        }

        /// <summary>
        /// Reads points of two short numbers.
        /// </summary>
        /// <param name="start">Where they start.</param>
        /// <param name="count">Their number.</param>
        /// <returns>The points.</returns>
        private List<(double X, double Y)> Points16(int start, int count)
        {
            return [.. Enumerable.Range(0, Math.Clamp(count, 0, (_data.Length - start) / 4)).Select(x => ((double)Int16(start + x * 4), (double)Int16(start + x * 4 + 2)))];
        }

        /// <summary>
        /// Reads points of two long numbers.
        /// </summary>
        /// <param name="start">Where they start.</param>
        /// <param name="count">Their number.</param>
        /// <returns>The points.</returns>
        private List<(double X, double Y)> Points32(int start, int count)
        {
            return [.. Enumerable.Range(0, Math.Clamp(count, 0, (_data.Length - start) / 8)).Select(x => ((double)Int32(start + x * 8), (double)Int32(start + x * 8 + 4)))];
        }

        /// <summary>
        /// Reads a text of single bytes.
        /// </summary>
        /// <param name="start">Where it starts.</param>
        /// <param name="length">Its bytes.</param>
        /// <param name="charset">The character set.</param>
        /// <param name="terminated">Whether it ends at the first zero.</param>
        /// <returns>The text.</returns>
        private string Text(int start, int length, int charset, bool terminated = false)
        {
            var text = charset == 2
                ? Encoding.Latin1.GetString(_data, start, length)
                : CodePagesEncodingProvider.Instance.GetEncoding(_codePages.GetValueOrDefault(charset, 1252)).GetString(_data, start, length);

            return terminated ? text.Split('\0')[0] : text;
        }

        /// <summary>
        /// Reads a colour.
        /// </summary>
        /// <param name="start">Where it starts.</param>
        /// <returns>The colour.</returns>
        private string Color(int start) => new OfficeColor(_data[start], _data[start + 1], _data[start + 2]).ToCss();

        /// <summary>
        /// Reads a short number.
        /// </summary>
        /// <param name="start">Where it starts.</param>
        /// <returns>The number.</returns>
        private short Int16(int start) => BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(start));

        /// <summary>
        /// Reads a short number without a sign.
        /// </summary>
        /// <param name="start">Where it starts.</param>
        /// <returns>The number.</returns>
        private ushort UInt16(int start) => BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(start));

        /// <summary>
        /// Reads a long number.
        /// </summary>
        /// <param name="start">Where it starts.</param>
        /// <returns>The number.</returns>
        private int Int32(int start) => BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan(start));

        /// <summary>
        /// Writes a number of the drawing.
        /// </summary>
        /// <param name="value">The number.</param>
        /// <returns>The text.</returns>
        private static string N(double value) => OfficeMarkup.Number(value);
    }
}
