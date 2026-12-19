using System;
using System.IO;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A read-only view of an unpacked part that reports every byte read, so that the reader
    /// can stop a small archive that unpacks into more than it may hold. The sizes the archive
    /// declares are not trusted, because whoever built the file chose them.
    /// </summary>
    /// <param name="inner">The unpacking stream, which this view owns.</param>
    /// <param name="consume">Receives the number of bytes read and throws when the budget is spent.</param>
    internal sealed class XlsxLimitedStream(Stream inner, Action<int> consume) : Stream
    {
        /// <summary>
        /// Gets whether the stream can be read, which it always can.
        /// </summary>
        public override bool CanRead => true;

        /// <summary>
        /// Gets whether the stream can seek, which an unpacking stream cannot.
        /// </summary>
        public override bool CanSeek => false;

        /// <summary>
        /// Gets whether the stream can be written, which a part being read cannot.
        /// </summary>
        public override bool CanWrite => false;

        /// <summary>
        /// Not supported, because the unpacked length is only known once read.
        /// </summary>
        public override long Length => throw new NotSupportedException();

        /// <summary>
        /// Not supported, because the stream cannot seek.
        /// </summary>
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>
        /// Reads bytes and charges them to the budget.
        /// </summary>
        /// <param name="buffer">The buffer.</param>
        /// <param name="offset">The offset in the buffer.</param>
        /// <param name="count">The most bytes to read.</param>
        /// <returns>The number of bytes read.</returns>
        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, count);
            consume(read);

            return read;
        }

        /// <summary>
        /// Reads bytes and charges them to the budget.
        /// </summary>
        /// <param name="buffer">The buffer.</param>
        /// <returns>The number of bytes read.</returns>
        public override int Read(Span<byte> buffer)
        {
            var read = inner.Read(buffer);
            consume(read);

            return read;
        }

        /// <summary>
        /// Does nothing, as nothing is written.
        /// </summary>
        public override void Flush()
        {
        }

        /// <summary>
        /// Not supported, because the stream cannot seek.
        /// </summary>
        /// <param name="offset">The offset.</param>
        /// <param name="origin">The origin.</param>
        /// <returns>Never returns.</returns>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <summary>
        /// Not supported, because the stream cannot seek.
        /// </summary>
        /// <param name="value">The length.</param>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <summary>
        /// Not supported, because a part being read is never written.
        /// </summary>
        /// <param name="buffer">The buffer.</param>
        /// <param name="offset">The offset.</param>
        /// <param name="count">The count.</param>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <summary>
        /// Releases the unpacking stream.
        /// </summary>
        /// <param name="disposing">Whether managed resources are released.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
