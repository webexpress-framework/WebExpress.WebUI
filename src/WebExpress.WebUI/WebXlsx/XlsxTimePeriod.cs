namespace WebExpress.WebUI.WebXlsx
{
    /// <summary>
    /// Names a period relative to today, for a conditional format on dates.
    /// </summary>
    public enum XlsxTimePeriod
    {
        /// <summary>
        /// Today.
        /// </summary>
        Today,

        /// <summary>
        /// Yesterday.
        /// </summary>
        Yesterday,

        /// <summary>
        /// Tomorrow.
        /// </summary>
        Tomorrow,

        /// <summary>
        /// The last seven days, today included.
        /// </summary>
        Last7Days,

        /// <summary>
        /// The current week.
        /// </summary>
        ThisWeek,

        /// <summary>
        /// The previous week.
        /// </summary>
        LastWeek,

        /// <summary>
        /// The following week.
        /// </summary>
        NextWeek,

        /// <summary>
        /// The current month.
        /// </summary>
        ThisMonth,

        /// <summary>
        /// The previous month.
        /// </summary>
        LastMonth,

        /// <summary>
        /// The following month.
        /// </summary>
        NextMonth
    }
}
