using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    [SetCulture("en-US")]
    public class StatisticsTests
    {
        [Test]
        public void StatisticsReport_WeeklyCommits_AggregatesAuthorsAndDailySamples()
        {
            var start = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Local);
            var alice = new User("Alice±alice@example.org");
            var bob = new User("Bob±bob@example.org");
            var report = new StatisticsReport(StatisticsMode.ThisWeek, start);

            report.AddCommit(start.AddHours(9), alice);
            report.AddCommit(start.AddHours(10), alice);
            report.AddCommit(start.AddHours(11), bob);
            report.AddCommit(start.AddDays(1).AddHours(9), alice);
            report.Complete();
            var samples = report.GetSamples(new StatisticsAuthor(alice, 3));
            var allAuthors = report.GetSamples(null!);

            Assert.Multiple(() =>
            {
                Assert.That(report.Total, Is.EqualTo(4));
                Assert.That(report.Authors.Select(author => (author.User, author.Count)), Is.EqualTo(new[] { (alice, 3), (bob, 1) }));
                Assert.That(samples.Count, Is.EqualTo(7));
                Assert.That(samples.StartTime, Is.EqualTo(start));
                Assert.That(samples.EndTime, Is.EqualTo(start.AddDays(6)));
                Assert.That(samples.MaxValue, Is.EqualTo(8));
                Assert.That(samples.GetSample(start), Is.EqualTo(("MON", 3, 2)));
                Assert.That(samples.GetSample(start.AddDays(1)), Is.EqualTo(("TUE", 1, 1)));
                Assert.That(samples.GetSample(start.AddDays(2)), Is.EqualTo(("WED", 0, 0)));
                Assert.That(allAuthors.GetSample(start), Is.EqualTo(("MON", 3, 0)));
                Assert.That(samples.HasSpecialUser, Is.True);
                Assert.That(allAuthors.HasSpecialUser, Is.False);
            });
        }

        [Test]
        public void StatisticsReport_EmptyWeek_HasNoAuthorsOrDisplayedSamples()
        {
            var start = new DateTime(2024, 1, 1);
            var report = new StatisticsReport(StatisticsMode.ThisWeek, start);

            report.Complete();
            var samples = report.GetSamples(null!);

            Assert.Multiple(() =>
            {
                Assert.That(report.Total, Is.Zero);
                Assert.That(report.Authors, Is.Empty);
                Assert.That(samples.Count, Is.Zero);
                Assert.That(samples.MaxValue, Is.EqualTo(8));
                Assert.That(samples.GetSample(start), Is.EqualTo(("MON", 0, 0)));
            });
        }

        [TestCase(0, 8, 0)]
        [TestCase(7, 8, 4)]
        [TestCase(8, 16, 4)]
        [TestCase(9, 16, 4)]
        [TestCase(15, 16, 4)]
        [TestCase(16, 24, 4)]
        [TestCase(17, 24, 4)]
        [TestCase(23, 24, 4)]
        [TestCase(24, 32, 4)]
        [TestCase(25, 32, 4)]
        [TestCase(29, 32, 4)]
        [TestCase(30, 40, 4)]
        public void StatisticsSamples_ScaleBoundaries_RoundsToDisplayBuckets(int maximum, int expectedScale, int expectedCount)
        {
            var start = new DateTime(2024, 11, 1);
            var end = new DateTime(2025, 2, 1);
            var samples = new StatisticsSamples(StatisticsMode.All, start, end, new Dictionary<DateTime, int> { [start] = maximum }, maximum);

            Assert.Multiple(() =>
            {
                Assert.That(samples.MaxValue, Is.EqualTo(expectedScale));
                Assert.That(samples.Count, Is.EqualTo(expectedCount));
                Assert.That(samples.GetSample(new DateTime(2024, 12, 1)), Is.EqualTo(("2024/12", 0, 0)));
            });
        }

        [TestCase(StatisticsMode.All, "2024/01")]
        [TestCase(StatisticsMode.ThisMonth, "01/01")]
        [TestCase(StatisticsMode.ThisWeek, "MON")]
        public void StatisticsSamples_SelectedUser_UsesModeLabelAndUserSubset(StatisticsMode mode, string expectedLabel)
        {
            var day = new DateTime(2024, 1, 1);
            var samples = new StatisticsSamples(mode, day, day, new Dictionary<DateTime, int> { [day] = 5 }, 5);

            Assert.That(samples.GetSample(day), Is.EqualTo((expectedLabel, 5, 0)));
            samples.WithUser(new Dictionary<DateTime, int> { [day] = 2 });

            Assert.Multiple(() =>
            {
                Assert.That(samples.GetSample(day), Is.EqualTo((expectedLabel, 5, 2)));
                Assert.That(samples.Count, Is.EqualTo(1));
            });
        }

        [Test]
        public void StatisticsSamples_NextTime_RollsAcrossYearAndDayBoundaries()
        {
            var january = new DateTime(2024, 1, 1);
            var monthly = new StatisticsSamples(StatisticsMode.All, january, january, [], 0);
            var daily = new StatisticsSamples(StatisticsMode.ThisWeek, january, january, [], 0);
            // Monthly buckets are stored as UTC month boundaries converted to local dates.
            var precedingDecember = new DateTimeOffset(2023, 12, 1, 0, 0, 0, TimeSpan.Zero).ToLocalTime().Date;
            var precedingFebruary = new DateTimeOffset(2024, 2, 1, 0, 0, 0, TimeSpan.Zero).ToLocalTime().Date;

            Assert.Multiple(() =>
            {
                Assert.That(monthly.NextSampleTime(january), Is.EqualTo(precedingDecember));
                Assert.That(monthly.NextSampleTime(new DateTime(2024, 3, 1)), Is.EqualTo(precedingFebruary));
                Assert.That(daily.NextSampleTime(january), Is.EqualTo(new DateTime(2023, 12, 31)));
                Assert.That(daily.NextSampleTime(new DateTime(2024, 3, 1)), Is.EqualTo(new DateTime(2024, 2, 29)));
            });
        }
    }
}
