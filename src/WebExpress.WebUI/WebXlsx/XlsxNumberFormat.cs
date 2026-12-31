using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Provides the number format codes Excel ships with, and maps them to the ids it reserves
    /// for them.
    /// <para>
    /// A built-in format is written by id only. Some of them - <see cref="ShortDate"/> above
    /// all - are rendered in the regional format of the reader instead of their code, which is
    /// why a date should use them rather than a code of its own when the reader's locale is
    /// unknown.
    /// </para>
    /// </summary>
    public static class XlsxNumberFormat
    {
        /// <summary>
        /// The first id free for a format of the workbook's own.
        /// </summary>
        internal const int FirstCustomId = 164;

        private static readonly Dictionary<string, int> _builtIn = new(StringComparer.Ordinal)
        {
            ["General"] = 0,
            ["0"] = 1,
            ["0.00"] = 2,
            ["#,##0"] = 3,
            ["#,##0.00"] = 4,
            ["0%"] = 9,
            ["0.00%"] = 10,
            ["0.00E+00"] = 11,
            ["# ?/?"] = 12,
            ["# ??/??"] = 13,
            ["mm-dd-yy"] = 14,
            ["d-mmm-yy"] = 15,
            ["d-mmm"] = 16,
            ["mmm-yy"] = 17,
            ["h:mm AM/PM"] = 18,
            ["h:mm:ss AM/PM"] = 19,
            ["h:mm"] = 20,
            ["h:mm:ss"] = 21,
            ["m/d/yy h:mm"] = 22,
            ["#,##0 ;(#,##0)"] = 37,
            ["#,##0 ;[Red](#,##0)"] = 38,
            ["#,##0.00;(#,##0.00)"] = 39,
            ["#,##0.00;[Red](#,##0.00)"] = 40,
            ["mm:ss"] = 45,
            ["[h]:mm:ss"] = 46,
            ["mmss.0"] = 47,
            ["##0.0E+0"] = 48,
            ["@"] = 49
        };

        /// <summary>
        /// The general format, which shows a number as compactly as it fits.
        /// </summary>
        public const string General = "General";

        /// <summary>
        /// A whole number.
        /// </summary>
        public const string Integer = "0";

        /// <summary>
        /// A number with two decimals.
        /// </summary>
        public const string Decimal2 = "0.00";

        /// <summary>
        /// A whole number with thousands separators.
        /// </summary>
        public const string Thousands = "#,##0";

        /// <summary>
        /// A number with thousands separators and two decimals.
        /// </summary>
        public const string Thousands2 = "#,##0.00";

        /// <summary>
        /// A whole percentage.
        /// </summary>
        public const string Percent = "0%";

        /// <summary>
        /// A percentage with two decimals.
        /// </summary>
        public const string Percent2 = "0.00%";

        /// <summary>
        /// A number in scientific notation.
        /// </summary>
        public const string Scientific = "0.00E+00";

        /// <summary>
        /// A fraction with one digit.
        /// </summary>
        public const string Fraction = "# ?/?";

        /// <summary>
        /// The short date of the reader's locale.
        /// </summary>
        public const string ShortDate = "mm-dd-yy";

        /// <summary>
        /// The date and time of the reader's locale.
        /// </summary>
        public const string DateTime = "m/d/yy h:mm";

        /// <summary>
        /// A time of day with seconds.
        /// </summary>
        public const string Time = "h:mm:ss";

        /// <summary>
        /// A time of day without seconds.
        /// </summary>
        public const string ShortTime = "h:mm";

        /// <summary>
        /// A duration in hours, minutes and seconds that does not wrap after 24 hours.
        /// </summary>
        public const string Duration = "[h]:mm:ss";

        /// <summary>
        /// An ISO 8601 date, independent of the reader's locale.
        /// </summary>
        public const string IsoDate = "yyyy-mm-dd";

        /// <summary>
        /// An ISO 8601 date and time, independent of the reader's locale.
        /// </summary>
        public const string IsoDateTime = "yyyy-mm-dd hh:mm:ss";

        /// <summary>
        /// Text: the value is shown as typed, without being read as a number.
        /// </summary>
        public const string Text = "@";

        /// <summary>
        /// Creates a currency format that puts the symbol in front of the amount, for example
        /// <c>"$"</c>, or behind it, for example <c>" €"</c>.
        /// </summary>
        /// <param name="symbol">The currency symbol.</param>
        /// <param name="decimals">The number of decimals.</param>
        /// <param name="symbolFirst">Whether the symbol precedes the amount.</param>
        /// <param name="negativeRed">Whether negative amounts are shown in red.</param>
        /// <returns>The format code.</returns>
        public static string Currency(string symbol, int decimals = 2, bool symbolFirst = false, bool negativeRed = false)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(decimals);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(decimals, 30);

            // the symbol is quoted so that letters of a currency code are not read as date codes
            var quoted = "\"" + (symbol ?? "").Replace("\"", "") + "\"";
            var number = decimals > 0 ? "#,##0." + new string('0', decimals) : "#,##0";
            var positive = symbolFirst ? quoted + number : number + quoted;
            var negative = "-" + positive;

            return negativeRed ? $"{positive};[Red]{negative}" : $"{positive};{negative}";
        }

        /// <summary>
        /// Returns the id Excel reserves for a format code.
        /// </summary>
        /// <param name="code">The format code.</param>
        /// <param name="id">The id of the built-in format.</param>
        /// <returns>True when the code is built in.</returns>
        public static bool TryGetBuiltInId(string code, out int id)
        {
            id = 0;

            return code is not null && _builtIn.TryGetValue(code, out id);
        }

        /// <summary>
        /// Returns the format code of the short date of a culture.
        /// </summary>
        /// <param name="culture">The culture, or null.</param>
        /// <returns>The code, or null without a culture or for a pattern that holds more than
        /// day, month, year and separators.</returns>
        internal static string RegionalDate(CultureInfo culture)
        {
            var pattern = culture is null || culture.Equals(CultureInfo.InvariantCulture)
                ? null
                : culture.DateTimeFormat.ShortDatePattern.ToLowerInvariant();

            return pattern is not null && pattern.All(x => x is 'd' or 'm' or 'y' or '.' or '/' or '-' or ' ') ? pattern : null;
        }

        /// <summary>
        /// Returns the code a built-in id stands for when a workbook is read. The ids Excel
        /// renders in the reader's regional format - short dates, currencies, East Asian dates -
        /// have no code of their own, so they are read as a neutral equivalent rather than as
        /// the US form that would misrepresent them.
        /// </summary>
        /// <param name="id">The id.</param>
        /// <param name="code">The format code.</param>
        /// <returns>True when the id is reserved for a built-in format.</returns>
        internal static bool TryGetBuiltInCode(int id, out string code)
        {
            code = id switch
            {
                14 or (>= 27 and <= 31) or (>= 34 and <= 36) or (>= 50 and <= 58) => IsoDate,
                22 => "yyyy-mm-dd hh:mm",
                32 or 33 => "h:mm",
                5 => "#,##0 ;-#,##0",
                6 => "#,##0 ;[Red]-#,##0",
                7 => "#,##0.00 ;-#,##0.00",
                8 => "#,##0.00 ;[Red]-#,##0.00",
                41 => "_(* #,##0_);_(* \\(#,##0\\);_(* \"-\"_);_(@_)",
                42 => "_(* #,##0_);_(* \\(#,##0\\);_(* \"-\"_);_(@_)",
                43 => "_(* #,##0.00_);_(* \\(#,##0.00\\);_(* \"-\"??_);_(@_)",
                44 => "_(* #,##0.00_);_(* \\(#,##0.00\\);_(* \"-\"??_);_(@_)",
                _ => null
            };

            if (code is null)
            {
                foreach (var (builtIn, builtInId) in _builtIn)
                {
                    if (builtInId == id)
                    {
                        code = builtIn;
                        break;
                    }
                }
            }

            return code is not null;
        }

        /// <summary>
        /// Determines whether a format shows a number as a date or a time, which tells a reader
        /// that the number is a date serial.
        /// </summary>
        /// <param name="code">The format code.</param>
        /// <returns>True when a section of the code holds a date or time placeholder.</returns>
        internal static bool IsDateFormat(string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return false;
            }

            for (var i = 0; i < code.Length; i++)
            {
                var ch = code[i];

                switch (ch)
                {
                    case '"':
                        // literal text may contain any letter
                        i = code.IndexOf('"', i + 1) is var end and >= 0 ? end : code.Length;
                        break;
                    case '\\' or '_' or '*':
                        // the next character is a literal, a padding width or a fill character
                        i++;
                        break;
                    case '[':
                        var close = code.IndexOf(']', i + 1);
                        var bracket = close > i ? code[(i + 1)..close].ToLowerInvariant() : "";

                        // elapsed time such as [h] counts; colors, conditions and locales do not
                        if (bracket.Length > 0 && bracket.Trim('h', 'm', 's').Length == 0)
                        {
                            return true;
                        }

                        i = close > i ? close : code.Length;
                        break;
                    default:
                        if ("dDmMyYhHsS".Contains(ch))
                        {
                            return true;
                        }

                        break;
                }
            }

            return false;
        }

        /// <summary>
        /// Determines whether a format shows a number as a day of the calendar, with or without
        /// its time, rather than as a time or a duration alone. Only a day depends on the date
        /// system of a workbook: a duration such as [h]:mm of 0.5 is twelve hours in either.
        /// </summary>
        /// <param name="code">The format code.</param>
        /// <returns>True when the code holds a day, a month or a year.</returns>
        internal static bool IsCalendarFormat(string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return false;
            }

            var time = false;
            var shortM = false;

            for (var i = 0; i < code.Length; i++)
            {
                var ch = char.ToLowerInvariant(code[i]);

                switch (ch)
                {
                    case '"':
                        i = code.IndexOf('"', i + 1) is var end and >= 0 ? end : code.Length;
                        break;
                    case '\\' or '_' or '*':
                        i++;
                        break;
                    case '[':
                        // elapsed time is a time; colors, conditions and locales name nothing
                        var close = code.IndexOf(']', i + 1);
                        var bracket = close > i ? code[(i + 1)..close].ToLowerInvariant() : "";
                        time |= bracket.Length > 0 && bracket.Trim('h', 'm', 's').Length == 0;
                        i = close > i ? close : code.Length;
                        break;
                    case 'a' when string.Compare(code, i, "AM/PM", 0, 5, StringComparison.OrdinalIgnoreCase) == 0:
                        i += 4;
                        break;
                    case 'a' when string.Compare(code, i, "A/P", 0, 3, StringComparison.OrdinalIgnoreCase) == 0:
                        i += 2;
                        break;
                    case 'd' or 'y':
                        return true;
                    case 'h' or 's':
                        time = true;
                        break;
                    case 'm':
                        var run = 1;

                        while (i + run < code.Length && char.ToLowerInvariant(code[i + run]) == 'm')
                        {
                            run++;
                        }

                        // three letters and more spell the month
                        if (run >= 3)
                        {
                            return true;
                        }

                        shortM = true;
                        i += run - 1;
                        break;
                }
            }

            // one or two letters are the minutes beside an hour or a second, else the month
            return shortM && !time;
        }
    }
}
