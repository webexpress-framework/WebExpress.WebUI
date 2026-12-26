using System;
using System.Globalization;
using System.Text;

namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// Writes the numbers of lists, pages and notes the way an office file asks for.
    /// </summary>
    internal static class OfficeNumber
    {
        /// <summary>
        /// The values of the Roman numerals.
        /// </summary>
        private static readonly (int Value, string Text)[] _roman = [(1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")];

        /// <summary>
        /// Writes a number.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <param name="format">The name of the format, such as "decimal" or "lowerRoman".</param>
        /// <returns>The text.</returns>
        public static string Format(int number, string format)
        {
            return format switch
            {
                "none" => string.Empty,
                "lowerLetter" => Letters(number).ToLowerInvariant(),
                "upperLetter" => Letters(number),
                "lowerRoman" => Roman(number).ToLowerInvariant(),
                "upperRoman" => Roman(number),
                "decimalZero" => number.ToString("00", CultureInfo.InvariantCulture),
                "ordinal" => number.ToString(CultureInfo.InvariantCulture) + ".",
                _ => number.ToString(CultureInfo.InvariantCulture)
            };
        }

        /// <summary>
        /// Writes a number as letters: A to Z, then AA to ZZ.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <returns>The letters.</returns>
        private static string Letters(int number)
        {
            return number < 1 ? string.Empty : new string((char)('A' + (number - 1) % 26), Math.Min((number - 1) / 26 + 1, 20));
        }

        /// <summary>
        /// Writes a number as a Roman numeral.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <returns>The numeral; digits where there is none.</returns>
        private static string Roman(int number)
        {
            if (number is < 1 or > 3999)
            {
                return number.ToString(CultureInfo.InvariantCulture);
            }

            var text = new StringBuilder();

            foreach (var (value, sign) in _roman)
            {
                for (; number >= value; number -= value)
                {
                    text.Append(sign);
                }
            }

            return text.ToString();
        }
    }
}
