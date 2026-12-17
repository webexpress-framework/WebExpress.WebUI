using System;

namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Converts dates to the serial numbers a workbook stores them as.
    /// </summary>
    internal static class XlsxDate
    {
        private static readonly DateTime _epoch1900 = new(1899, 12, 30);
        private static readonly DateTime _epoch1904 = new(1904, 1, 1);
        private static readonly DateTime _first1900 = new(1900, 1, 1);
        private static readonly DateTime _leapBug = new(1900, 3, 1);

        /// <summary>
        /// Returns the serial number of a date.
        /// </summary>
        /// <param name="date">The date; its kind is ignored, the clock time is stored as it is.</param>
        /// <param name="date1904">Whether the workbook counts from 1904.</param>
        /// <returns>The serial number, or null for a date before the start of the date system.</returns>
        public static double? ToSerial(DateTime date, bool date1904)
        {
            date = DateTime.SpecifyKind(date, DateTimeKind.Unspecified);

            if (date1904)
            {
                return date < _epoch1904 ? null : (date - _epoch1904).TotalDays;
            }

            if (date < _first1900)
            {
                return null;
            }

            var serial = (date - _epoch1900).TotalDays;

            // Excel counts a 29 February 1900 that never existed (a Lotus 1-2-3 compatibility
            // bug), so only from March on does the count from 30 December 1899 match
            return date < _leapBug ? serial - 1 : serial;
        }
    }
}
