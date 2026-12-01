using Avalonia.Headless.NUnit;
using NUnit.Framework;
using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture, NonParallelizable]
    public class CommitGraphTests
    {
        [AvaloniaTest]
        public void Generate_EmptyHistoryHasNoGeometry()
        {
            var graph = CommitGraph.Generate([], false, CommitGraphHighlighting.All, []);

            Assert.Multiple(() =>
            {
                Assert.That(graph.Paths, Is.Empty);
                Assert.That(graph.Links, Is.Empty);
                Assert.That(graph.Dots, Is.Empty);
            });
        }

        [AvaloniaTest]
        public void Generate_MergeAndHeadDotsFollowCommitOrderAndUseSeparateParentLanes()
        {
            var commits = MergeHistory();
            commits[1].Decorators.Add(new Decorator { Type = DecoratorType.CurrentBranchHead, Name = "main" });

            var graph = CommitGraph.Generate(commits, false, CommitGraphHighlighting.All, []);

            Assert.Multiple(() =>
            {
                Assert.That(graph.Dots.Select(dot => dot.Type), Is.EqualTo(new[]
                {
                    CommitGraph.DotType.Merge, CommitGraph.DotType.Head, CommitGraph.DotType.Default,
                    CommitGraph.DotType.Default, CommitGraph.DotType.Default,
                }));
                Assert.That(graph.Dots.Select(dot => dot.Center.Y), Is.EqualTo(new[] { 0.5, 1.5, 2.5, 3.5, 4.5 }));
                Assert.That(graph.Paths, Has.Count.EqualTo(2));
                Assert.That(graph.Dots[1].Center.X, Is.LessThan(graph.Dots[2].Center.X));
                Assert.That(commits.Select(commit => commit.Color), Is.EqualTo(graph.Dots.Select(dot => dot.Color)));
                Assert.That(commits.Select((commit, i) => commit.LeftMargin > graph.Dots[i].Center.X), Is.All.True);
            });
        }

        [AvaloniaTest]
        [TestCaseSource(nameof(HighlightCases))]
        public void Generate_HighlightsOnlyTheRequestedBranchesAndAncestors(CommitGraphHighlighting mode, string selected, bool[] expected)
        {
            var commits = MergeHistory();
            commits[0].IsMerged = true;
            var selectedSet = string.IsNullOrEmpty(selected) ? new HashSet<string>() : [selected];

            var graph = CommitGraph.Generate(commits, false, mode, selectedSet);

            Assert.Multiple(() =>
            {
                Assert.That(commits.Select(commit => commit.IsHighlightedInGraph), Is.EqualTo(expected));
                Assert.That(graph.Dots.Select(dot => dot.IsHighlighted), Is.EqualTo(expected));
            });
        }

        [AvaloniaTest]
        public void Generate_SelectedFirstParentKeepsTheSecondaryPathVisibleButUnhighlighted()
        {
            var allParents = CommitGraph.Generate(MergeHistory(), false, CommitGraphHighlighting.SelectedCommitsOnly, ["merge"]);
            var firstParent = CommitGraph.Generate(MergeHistory(), false, CommitGraphHighlighting.SelectedCommitsOnlyFirstParent, ["merge"]);

            Assert.Multiple(() =>
            {
                Assert.That(allParents.Paths.Select(path => path.IsHighlighted), Is.EqualTo(new[] { true, true }));
                Assert.That(firstParent.Paths.Select(path => path.IsHighlighted), Is.EqualTo(new[] { true, false }));
                Assert.That(firstParent.Paths[1].Points, Is.EqualTo(allParents.Paths[1].Points));
            });
        }

        [AvaloniaTest]
        public void Generate_FirstParentModeOmitsTheSecondaryParentPath()
        {
            List<Commit> CreateHistory() =>
            [
                new() { SHA = "merge", Parents = ["root", "outside-visible-history"] },
                new() { SHA = "root" },
            ];
            var allParents = CommitGraph.Generate(CreateHistory(), false, CommitGraphHighlighting.All, []);
            var firstParent = CommitGraph.Generate(CreateHistory(), true, CommitGraphHighlighting.All, []);

            Assert.Multiple(() =>
            {
                Assert.That(allParents.Paths, Has.Count.EqualTo(2));
                Assert.That(firstParent.Paths, Has.Count.EqualTo(1));
                Assert.That(firstParent.Dots.Select(dot => dot.Center), Is.EqualTo(allParents.Dots.Select(dot => dot.Center)));
                Assert.That(firstParent.Paths[0].Points.First(), Is.EqualTo(firstParent.Dots[0].Center));
                Assert.That(firstParent.Paths[0].Points.Last(), Is.EqualTo(firstParent.Dots[1].Center));
            });
        }

        private static List<Commit> MergeHistory() =>
        [
            new() { SHA = "merge", Parents = ["left", "right"] },
            new() { SHA = "left", Parents = ["root"] },
            new() { SHA = "right", Parents = ["root"] },
            new() { SHA = "root" },
            new() { SHA = "unrelated" },
        ];

        private static IEnumerable<TestCaseData> HighlightCases()
        {
            yield return new TestCaseData(CommitGraphHighlighting.All, "", new[] { true, true, true, true, true }).SetName("Generate_HighlightAllIncludesEveryCommit");
            yield return new TestCaseData(CommitGraphHighlighting.CurrentBranchOnly, "", new[] { true, true, true, true, false }).SetName("Generate_CurrentBranchExcludesUnrelatedHistory");
            yield return new TestCaseData(CommitGraphHighlighting.SelectedCommitsOnly, "left", new[] { false, true, false, true, false }).SetName("Generate_SelectedBranchHighlightsItsAncestors");
            yield return new TestCaseData(CommitGraphHighlighting.SelectedCommitsOnly, "merge", new[] { true, true, true, true, false }).SetName("Generate_SelectedMergeHighlightsBothParents");
            yield return new TestCaseData(CommitGraphHighlighting.SelectedCommitsOnlyFirstParent, "merge", new[] { true, true, false, true, false }).SetName("Generate_SelectedFirstParentExcludesTheMergedBranch");
            yield return new TestCaseData(CommitGraphHighlighting.CurrentBranchAndSelectedCommits, "unrelated", new[] { true, true, true, true, true }).SetName("Generate_CurrentAndSelectedCombinesBothSets");
            yield return new TestCaseData(CommitGraphHighlighting.SelectedCommitsOnly, "", new[] { false, false, false, false, false }).SetName("Generate_EmptySelectionHighlightsNothing");
        }
    }
}
