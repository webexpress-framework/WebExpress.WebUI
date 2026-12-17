using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Hashes protection passwords the way Excel 2013 and later verify them (ISO/IEC 29500,
    /// "agile" hashing): SHA-512 over a random salt and the UTF-16 password, iterated.
    /// </summary>
    internal static class XlsxPassword
    {
        /// <summary>
        /// The name of the hash algorithm as the file records it.
        /// </summary>
        public const string Algorithm = "SHA-512";

        /// <summary>
        /// The number of iterations; Excel's own value, so that opening the file stays as fast
        /// as for a file Excel protected.
        /// </summary>
        public const int SpinCount = 100000;

        /// <summary>
        /// The largest number of characters Excel accepts in a protection password.
        /// </summary>
        public const int MaxLength = 255;

        /// <summary>
        /// Hashes a password with a fresh salt.
        /// </summary>
        /// <param name="password">The password.</param>
        /// <returns>The hash and the salt, base64 encoded.</returns>
        public static (string Hash, string Salt) Hash(string password)
        {
            if (password.Length > MaxLength)
            {
                throw new InvalidOperationException($"A protection password holds at most {MaxLength} characters.");
            }

            var salt = RandomNumberGenerator.GetBytes(16);
            var secret = Encoding.Unicode.GetBytes(password);
            var hash = SHA512.HashData([.. salt, .. secret]);
            var buffer = new byte[hash.Length + sizeof(int)];

            for (var i = 0; i < SpinCount; i++)
            {
                hash.CopyTo(buffer, 0);
                BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(hash.Length), i);
                SHA512.HashData(buffer, hash);
            }

            return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
        }
    }
}
