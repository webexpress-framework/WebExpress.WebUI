using System;
using System.Buffers.Binary;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A picture placed on a worksheet, anchored to a cell so that it moves with it.
    /// <para>
    /// The encoding is recognized from the bytes, not from a file name, and only encodings
    /// Excel displays are accepted; other data is refused instead of producing a file Excel
    /// has to repair.
    /// </para>
    /// </summary>
    public sealed class XlsxImage
    {
        private int _width;
        private int _height;

        /// <summary>
        /// Returns the encoded picture.
        /// </summary>
        public ReadOnlyMemory<byte> Data { get; }

        /// <summary>
        /// Returns the encoding.
        /// </summary>
        public XlsxImageFormat Format { get; }

        /// <summary>
        /// Returns the zero-based row of the anchor cell.
        /// </summary>
        public int Row { get; }

        /// <summary>
        /// Returns the zero-based column of the anchor cell.
        /// </summary>
        public int Column { get; }

        /// <summary>
        /// Gets or sets the distance from the left edge of the anchor cell in pixels.
        /// </summary>
        public int OffsetX { get; set; }

        /// <summary>
        /// Gets or sets the distance from the top edge of the anchor cell in pixels.
        /// </summary>
        public int OffsetY { get; set; }

        /// <summary>
        /// Gets or sets the displayed width in pixels; the natural width by default.
        /// </summary>
        public int Width
        {
            get => _width;
            set => _width = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Gets or sets the displayed height in pixels; the natural height by default.
        /// </summary>
        public int Height
        {
            get => _height;
            set => _height = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>
        /// Gets or sets the name shown in Excel's selection pane, or null.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets the alternative text read by screen readers, or null.
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Returns the extension of the part the picture is stored in.
        /// </summary>
        internal string Extension => Format switch
        {
            XlsxImageFormat.Jpeg => "jpeg",
            XlsxImageFormat.Gif => "gif",
            XlsxImageFormat.Bmp => "bmp",
            _ => "png"
        };

        /// <summary>
        /// Returns the media type of the picture.
        /// </summary>
        internal string ContentType => "image/" + Extension;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="data">The encoded picture (PNG, JPEG, GIF or BMP).</param>
        /// <param name="cell">The anchor cell, such as "B2".</param>
        /// <exception cref="ArgumentException">The data is not a picture of a supported encoding.</exception>
        public XlsxImage(byte[] data, string cell)
        {
            ArgumentNullException.ThrowIfNull(data);

            if (!TryReadHeader(data, out var format, out var width, out var height))
            {
                throw new ArgumentException("The data is no PNG, JPEG, GIF or BMP picture.", nameof(data));
            }

            var area = XlsxReference.ParseArea(cell, nameof(cell));

            // a copy, so a buffer the caller reuses cannot change the picture after it was checked
            Data = data.AsSpan().ToArray();
            Format = format;
            Row = area.FirstRow;
            Column = area.FirstColumn;
            _width = width;
            _height = height;
        }

        /// <summary>
        /// Recognizes the encoding of a picture and reads its natural size.
        /// </summary>
        /// <param name="data">The encoded picture.</param>
        /// <param name="format">Receives the encoding.</param>
        /// <param name="width">Receives the width in pixels.</param>
        /// <param name="height">Receives the height in pixels.</param>
        /// <returns>True when the data is a picture of a supported encoding.</returns>
        internal static bool TryReadHeader(ReadOnlySpan<byte> data, out XlsxImageFormat format, out int width, out int height)
        {
            format = default;
            width = height = 0;

            if (data.Length >= 24 && data[..8].SequenceEqual((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            {
                format = XlsxImageFormat.Png;
                width = BinaryPrimitives.ReadInt32BigEndian(data[16..]);
                height = BinaryPrimitives.ReadInt32BigEndian(data[20..]);
            }
            else if (data.Length >= 10 && data[0] == 'G' && data[1] == 'I' && data[2] == 'F' && data[3] == '8')
            {
                format = XlsxImageFormat.Gif;
                width = BinaryPrimitives.ReadUInt16LittleEndian(data[6..]);
                height = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]);
            }
            else if (data.Length >= 26 && data[0] == 'B' && data[1] == 'M')
            {
                format = XlsxImageFormat.Bmp;
                width = BinaryPrimitives.ReadInt32LittleEndian(data[18..]);
                height = Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(data[22..]));
            }
            else if (data.Length >= 4 && data[0] == 0xFF && data[1] == 0xD8)
            {
                format = XlsxImageFormat.Jpeg;

                if (!TryReadJpegSize(data, out width, out height))
                {
                    return false;
                }
            }
            else
            {
                return false;
            }

            return width > 0 && height > 0;
        }

        /// <summary>
        /// Walks the segments of a JPEG file up to the frame header, which carries the size.
        /// </summary>
        /// <param name="data">The encoded picture.</param>
        /// <param name="width">Receives the width in pixels.</param>
        /// <param name="height">Receives the height in pixels.</param>
        /// <returns>True when a frame header was found.</returns>
        private static bool TryReadJpegSize(ReadOnlySpan<byte> data, out int width, out int height)
        {
            width = height = 0;
            var position = 2;

            while (position + 9 < data.Length)
            {
                if (data[position] != 0xFF)
                {
                    return false;
                }

                var marker = data[position + 1];

                // fill bytes may pad a marker
                if (marker == 0xFF)
                {
                    position++;
                    continue;
                }

                var length = BinaryPrimitives.ReadUInt16BigEndian(data[(position + 2)..]);

                // SOF0..SOF15, except DHT (C4), JPG (C8) and DAC (CC), carry the frame size
                if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                {
                    height = BinaryPrimitives.ReadUInt16BigEndian(data[(position + 5)..]);
                    width = BinaryPrimitives.ReadUInt16BigEndian(data[(position + 7)..]);

                    return true;
                }

                if (length < 2)
                {
                    return false;
                }

                position += 2 + length;
            }

            return false;
        }
    }
}
