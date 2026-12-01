using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    public class IssueTrackerTests
    {
        [Test]
        public void Matches_CaptureGroupsAndMultipleOccurrences_ProducesExactLinksAndOffsets()
        {
            var tracker = new IssueTracker { RegexString = @"([A-Z]+)-(\d+)", URLTemplate = "https://issues.example/$1/$2" };
            var collector = new InlineElementCollector();

            tracker.Matches(collector, "Fix APP-12 and LIB-34");

            Assert.That(Elements(collector), Is.EqualTo(new[]
            {
                (InlineElementType.Link, 4, 6, "https://issues.example/APP/12"),
                (InlineElementType.Link, 15, 6, "https://issues.example/LIB/34"),
            }));
        }

        [Test]
        public void Matches_ExistingInlineOverlap_SkipsOnlyIntersectingRanges()
        {
            var tracker = new IssueTracker { RegexString = @"#(\d+)", URLTemplate = "https://issues.example/$1" };
            var collector = new InlineElementCollector();
            collector.Add(new InlineElement(InlineElementType.Code, 4, 3, ""));
            collector.Add(new InlineElement(InlineElementType.Keyword, 15, 1, ""));

            tracker.Matches(collector, "Fix #12 and #34!");
            collector.Sort();

            Assert.That(Elements(collector), Is.EqualTo(new[]
            {
                (InlineElementType.Code, 4, 3, ""),
                (InlineElementType.Link, 12, 3, "https://issues.example/34"),
                (InlineElementType.Keyword, 15, 1, ""),
            }));

            collector.Clear();
            Assert.Multiple(() =>
            {
                Assert.That(collector.Count, Is.Zero);
                Assert.That(collector.Intersect(4, 3), Is.Null);
            });
        }

        [TestCase(2, 3, false)]
        [TestCase(2, 4, true)]
        [TestCase(5, 1, true)]
        [TestCase(7, 2, true)]
        [TestCase(8, 1, false)]
        public void IsIntersecting_RangeBoundaries_UsesExclusiveEnd(int start, int length, bool expected)
        {
            var element = new InlineElement(InlineElementType.Link, 5, 3, "https://example.org");

            Assert.That(element.IsIntersecting(start, length), Is.EqualTo(expected));
        }

        [Test]
        public void Matches_InvalidRegexThenRecovery_StopsAndRestoresLinkMatching()
        {
            var tracker = new IssueTracker { RegexString = @"#(\d+)", URLTemplate = "https://issues.example/$1" };
            var collector = new InlineElementCollector();

            tracker.Matches(collector, "#12");
            Assert.That(Elements(collector), Is.EqualTo(new[] { (InlineElementType.Link, 0, 3, "https://issues.example/12") }));

            tracker.RegexString = "[";
            collector.Clear();
            tracker.Matches(collector, "#34");
            Assert.Multiple(() =>
            {
                Assert.That(tracker.IsRegexValid, Is.False);
                Assert.That(collector.Count, Is.Zero);
            });

            tracker.RegexString = @"#(\d+)";
            tracker.Matches(collector, "#34");
            Assert.Multiple(() =>
            {
                Assert.That(tracker.IsRegexValid, Is.True);
                Assert.That(Elements(collector), Is.EqualTo(new[] { (InlineElementType.Link, 0, 3, "https://issues.example/34") }));
            });
        }

        [Test]
        public void Matches_AbsentUrlAndUnmatchedOptionalGroup_UsesOnlyConfiguredCaptures()
        {
            var tracker = new IssueTracker { RegexString = @"#(\d+)(?:-([A-Z]+))?", URLTemplate = "" };
            var collector = new InlineElementCollector();

            tracker.Matches(collector, "#12");
            Assert.That(collector.Count, Is.Zero);

            tracker.URLTemplate = "https://issues.example/$1/$2";
            tracker.Matches(collector, "#12");
            Assert.That(Elements(collector), Is.EqualTo(new[] { (InlineElementType.Link, 0, 3, "https://issues.example/12/$2") }));
        }

        private static (InlineElementType, int, int, string)[] Elements(InlineElementCollector collector) =>
            Enumerable.Range(0, collector.Count)
                .Select(index => (collector[index].Type, collector[index].Start, collector[index].Length, collector[index].Link))
                .ToArray();
    }
}
