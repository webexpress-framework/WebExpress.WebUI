using System;
using System.Collections.Generic;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// A link on a cell or range: to an address outside the workbook or to a place inside it.
    /// </summary>
    public sealed class XlsxHyperlink
    {
        /// <summary>
        /// The schemes an external link may use.
        /// </summary>
        /// <remarks>
        /// The file is handed to people who did not write it. A <c>file:</c> link would open
        /// whatever share it names - which leaks the reader's credentials to a foreign host on
        /// Windows - and script schemes have no business in a spreadsheet; such links are
        /// refused instead of passed on.
        /// </remarks>
        private static readonly HashSet<string> _schemes = new(StringComparer.OrdinalIgnoreCase)
        {
            "http", "https", "mailto", "ftp", "ftps", "tel"
        };

        /// <summary>
        /// The largest number of characters of an address Excel follows.
        /// </summary>
        public const int MaxAddressLength = 2079;

        /// <summary>
        /// Returns the cell or range the link sits on.
        /// </summary>
        public string Reference { get; }

        /// <summary>
        /// Returns the external address, or null for a link inside the workbook.
        /// </summary>
        public string Address { get; }

        /// <summary>
        /// Returns the place inside the workbook, such as <c>'Summary'!A1</c> or a defined name,
        /// or null for an external link.
        /// </summary>
        public string Location { get; }

        /// <summary>
        /// Gets or sets the text shown when the pointer rests on the link, or null.
        /// </summary>
        public string Tooltip { get; set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="reference">The cell or range.</param>
        /// <param name="address">The external address.</param>
        /// <param name="location">The place inside the workbook.</param>
        private XlsxHyperlink(string reference, string address, string location)
        {
            Reference = XlsxReference.ParseArea(reference, nameof(reference)).Reference;
            Address = address;
            Location = location;
        }

        /// <summary>
        /// Creates a link to an address outside the workbook.
        /// </summary>
        /// <param name="reference">The cell or range.</param>
        /// <param name="address">The absolute address, with the scheme http, https, mailto, ftp, ftps or tel.</param>
        /// <returns>The link.</returns>
        /// <exception cref="ArgumentException">The address is not absolute or uses another scheme.</exception>
        public static XlsxHyperlink External(string reference, string address)
        {
            if (!IsAllowedAddress(address))
            {
                throw new ArgumentException($"'{address}' is not an absolute address with an allowed scheme.", nameof(address));
            }

            return new XlsxHyperlink(reference, address, null);
        }

        /// <summary>
        /// Creates a link to a place inside the workbook.
        /// </summary>
        /// <param name="reference">The cell or range.</param>
        /// <param name="location">The place, such as <c>'Summary'!A1</c> or a defined name.</param>
        /// <returns>The link.</returns>
        public static XlsxHyperlink Internal(string reference, string location)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(location);

            return new XlsxHyperlink(reference, null, location.Trim());
        }

        /// <summary>
        /// Determines whether an address may become an external link.
        /// </summary>
        /// <param name="address">The address.</param>
        /// <returns>True for an absolute address of an allowed scheme.</returns>
        public static bool IsAllowedAddress(string address)
        {
            return !string.IsNullOrWhiteSpace(address)
                && address.Length <= MaxAddressLength
                && Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri)
                && _schemes.Contains(uri.Scheme)
                && !address.AsSpan().ContainsAny('\r', '\n');
        }
    }
}
