using SourceGit.Models;

using Xunit;

namespace SourceGit.Tests
{
    [TestCulture("en-US")]
    [Trait("Category", "Unit")]
    public class StatisticsCalendarRegressionTests
    {
        [Theory]
        [InlineData("America/Los_Angeles")]
        [InlineData("UTC")]
        [InlineData("Pacific/Kiritimati")]
        public void MonthlyStatistics_UsesLocalCalendarBucketsAndVisitsEveryMonth(string timezone)
        {
            var previousTimezone = Environment.GetEnvironmentVariable("TZ");
            try
            {
                Environment.SetEnvironmentVariable("TZ", timezone);
                TimeZoneInfo.ClearCachedData();
                var statistics = new Statistics();
                AddLocalCommit(statistics, new DateTime(2025, 12, 31, 23, 30, 0, DateTimeKind.Local));
                AddLocalCommit(statistics, new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Local));
                AddLocalCommit(statistics, new DateTime(2026, 1, 31, 23, 30, 0, DateTimeKind.Local));
                AddLocalCommit(statistics, new DateTime(2026, 3, 1, 0, 30, 0, DateTimeKind.Local));
                statistics.Complete();

                var samples = statistics.All.GetSamples(statistics.All.Authors.Single());
                var dates = new List<DateTime>();
                var displayed = new List<(string, int, int)>();
                var time = samples.EndTime;
                for (var i = 0; i < samples.Count; i++)
                {
                    dates.Add(time);
                    displayed.Add(samples.GetSample(time));
                    time = samples.NextSampleTime(time);
                }

                Assert.Multiple(
                    () => Assert.Equal(4, statistics.All.Total),
                    () => Assert.Equal(new DateTime(2025, 12, 1), samples.StartTime),
                    () => Assert.Equal(new DateTime(2026, 3, 1), samples.EndTime),
                    () => Assert.Equal(new[]
                    {
                        new DateTime(2026, 3, 1), new DateTime(2026, 2, 1),
                        new DateTime(2026, 1, 1), new DateTime(2025, 12, 1),
                    }, dates),
                    () => Assert.Equal(new[]
                    {
                        ("2026/03", 1, 1), ("2026/02", 0, 0), ("2026/01", 2, 2), ("2025/12", 1, 1),
                    }, displayed));
            }
            finally
            {
                Environment.SetEnvironmentVariable("TZ", previousTimezone);
                TimeZoneInfo.ClearCachedData();
            }
        }

        private static void AddLocalCommit(Statistics statistics, DateTime time)
        {
            statistics.AddCommit("Fixture Author±calendar@example.invalid", new DateTimeOffset(time).ToUnixTimeSeconds());
        }
    }
}
