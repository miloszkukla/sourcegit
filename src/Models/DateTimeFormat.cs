using System;
using System.Collections.Generic;
using System.Globalization;

namespace SourceGit.Models
{
    public class DateTimeFormat
    {
        public static readonly List<DateTimeFormat> Supported = new List<DateTimeFormat>
        {
            new("yyyy/MM/dd"),
            new("yyyy.MM.dd"),
            new("yyyy-MM-dd"),
            new("MM/dd/yyyy"),
            new("MM.dd.yyyy"),
            new("MM-dd-yyyy"),
            new("dd/MM/yyyy"),
            new("dd.MM.yyyy"),
            new("dd-MM-yyyy"),
            new("MMM d yyyy"),
            new("d MMM yyyy"),
        };

        public static int ActiveIndex
        {
            get;
            set;
        } = 0;

        public static bool Use24Hours
        {
            get;
            set;
        } = true;

        public string DateFormat
        {
            get;
        }

        public string Example
        {
            get => DateTime.Now.ToString(DateFormat, _culture);
        }

        private static readonly CultureInfo _culture = CreateCulture();

        private static CultureInfo CreateCulture()
        {
            var culture = (CultureInfo)CultureInfo.CurrentCulture.Clone();
            culture.DateTimeFormat.DateSeparator = "/";
            culture.DateTimeFormat.TimeSeparator = ":";
            return culture;
        }

        public DateTimeFormat(string date)
        {
            DateFormat = date;
        }

        public static string Format(ulong timestamp, bool dateOnly = false)
        {
            var localTime = DateTime.UnixEpoch.AddSeconds(timestamp).ToLocalTime();
            return Format(localTime, dateOnly);
        }

        public static string FormatRelative(ulong timestamp)
        {
            var now = DateTime.Now;
            var localTime = DateTime.UnixEpoch.AddSeconds(timestamp).ToLocalTime();
            var span = now - localTime;
            if (span.TotalMinutes < 1)
                return App.Text("Period.JustNow");

            if (span.TotalHours < 1)
                return App.Text("Period.MinutesAgo", (int)span.TotalMinutes);

            if (span.TotalDays < 1)
            {
                var hours = (int)span.TotalHours;
                return hours == 1 ? App.Text("Period.HourAgo") : App.Text("Period.HoursAgo", hours);
            }

            var lastDay = now.AddDays(-1).Date;
            if (localTime >= lastDay)
                return App.Text("Period.Yesterday");

            if ((localTime.Year == now.Year && localTime.Month == now.Month) || span.TotalDays < 28)
            {
                var diffDay = now.Date - localTime.Date;
                return App.Text("Period.DaysAgo", (int)diffDay.TotalDays);
            }

            var lastMonth = now.AddMonths(-1).Date;
            if (localTime.Year == lastMonth.Year && localTime.Month == lastMonth.Month)
                return App.Text("Period.LastMonth");

            if (localTime.Year == now.Year || localTime > now.AddMonths(-11))
            {
                var diffMonth = (12 + now.Month - localTime.Month) % 12;
                return App.Text("Period.MonthsAgo", diffMonth);
            }

            var diffYear = now.Year - localTime.Year;
            if (diffYear == 1)
                return App.Text("Period.LastYear");

            return App.Text("Period.YearsAgo", diffYear);
        }

        public static string Format(DateTime localTime, bool dateOnly = false)
        {
            var actived = Supported[ActiveIndex];
            if (dateOnly)
                return localTime.ToString(actived.DateFormat, _culture);

            var format = Use24Hours ? $"{actived.DateFormat} HH:mm:ss" : $"{actived.DateFormat} hh:mm:ss tt";
            return localTime.ToString(format, _culture);
        }
    }
}
