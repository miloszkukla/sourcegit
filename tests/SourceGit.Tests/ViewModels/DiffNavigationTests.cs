using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    public class DiffNavigationTests
    {
        [Test]
        public void TwoSideDiff_PadsUnequalChangesAtEachContextBoundary()
        {
            var diff = SplitFixture();
            var context = new ViewModels.TwoSideTextDiff(Option(), diff);

            Assert.That(context.Old.Select(x => (x.Type, x.Content)), Is.EqualTo(new[]
            {
                (Models.TextDiffLineType.Indicator, "@@"), (Models.TextDiffLineType.Normal, "before1"),
                (Models.TextDiffLineType.Normal, "before2"), (Models.TextDiffLineType.Deleted, "old1"),
                (Models.TextDiffLineType.Deleted, "old2"), (Models.TextDiffLineType.Normal, "between1"),
                (Models.TextDiffLineType.Normal, "between2"), (Models.TextDiffLineType.None, ""),
                (Models.TextDiffLineType.None, ""), (Models.TextDiffLineType.Normal, "after"),
                (Models.TextDiffLineType.Deleted, "tail1"),
            }));
            Assert.That(context.New.Select(x => (x.Type, x.Content)), Is.EqualTo(new[]
            {
                (Models.TextDiffLineType.Indicator, "@@"), (Models.TextDiffLineType.Normal, "before1"),
                (Models.TextDiffLineType.Normal, "before2"), (Models.TextDiffLineType.Added, "new1"),
                (Models.TextDiffLineType.None, ""), (Models.TextDiffLineType.Normal, "between1"),
                (Models.TextDiffLineType.Normal, "between2"), (Models.TextDiffLineType.Added, "insert1"),
                (Models.TextDiffLineType.Added, "insert2"), (Models.TextDiffLineType.Normal, "after"),
                (Models.TextDiffLineType.None, ""),
            }));
            Assert.That(context.Old[3], Is.SameAs(diff.Lines[3]));
            Assert.That(context.New[3], Is.SameAs(diff.Lines[5]));
            Assert.That(new ViewModels.TwoSideTextDiff(Option(), new Models.TextDiff()).Old, Is.Empty);
        }

        [TestCase(true, 3, 4, 3, 4, TestName = "TwoSideDiff_MapsSingleSideSelectionToCombinedIndices_OldChanges")]
        [TestCase(false, 3, 4, 5, 5, TestName = "TwoSideDiff_MapsSingleSideSelectionToCombinedIndices_TrailingPadding")]
        [TestCase(true, 7, 9, 10, 10, TestName = "TwoSideDiff_MapsSingleSideSelectionToCombinedIndices_LeadingPadding")]
        [TestCase(true, 7, 8, 7, 8, TestName = "TwoSideDiff_MapsSingleSideSelectionToCombinedIndices_AllPadding")]
        [TestCase(false, 7, 9, 8, 10, TestName = "TwoSideDiff_MapsSingleSideSelectionToCombinedIndices_NewChanges")]
        public void TwoSideDiff_MapsSingleSideSelectionToCombinedIndices(bool oldSide, int start, int end, int expectedStart, int expectedEnd)
        {
            var context = new ViewModels.TwoSideTextDiff(Option(), SplitFixture());

            context.GetCombinedRangeForSingleSide(ref start, ref end, oldSide);

            Assert.That((start, end), Is.EqualTo((expectedStart, expectedEnd)));
        }

        [TestCase(true, 3, 0, 8, TestName = "TwoSideDiff_MapsHunksFromChangedOrPaddingRowsToCombinedRange_OldChange")]
        [TestCase(false, 3, 0, 8, TestName = "TwoSideDiff_MapsHunksFromChangedOrPaddingRowsToCombinedRange_NewChange")]
        [TestCase(true, 8, 9, 13, TestName = "TwoSideDiff_MapsHunksFromChangedOrPaddingRowsToCombinedRange_OldPadding")]
        [TestCase(false, 8, 9, 13, TestName = "TwoSideDiff_MapsHunksFromChangedOrPaddingRowsToCombinedRange_NewInsertion")]
        public void TwoSideDiff_MapsHunksFromChangedOrPaddingRowsToCombinedRange(bool oldSide, int selected, int expectedStart, int expectedEnd)
        {
            // The first replacement shifts later side indices by three rows; using a
            // side index directly in the combined diff would select unchanged context.
            var context = new ViewModels.TwoSideTextDiff(Option(), new Models.TextDiff { Lines = Lines("IDDDAAANNNNANN") });
            var start = selected;
            var end = selected;

            context.GetCombinedRangeForBothSides(ref start, ref end, oldSide);

            Assert.That((start, end), Is.EqualTo((expectedStart, expectedEnd)));
        }

        [TestCase("INNDANNI", 3, 1, 6, TestName = "TextDiff_FindRangeStopsAtIndicatorsOrTwoContextLines_TwoContextLines")]
        [TestCase("IDANI", 1, 0, 4, TestName = "TextDiff_FindRangeStopsAtIndicatorsOrTwoContextLines_Indicators")]
        [TestCase("INND", 3, 1, 3, TestName = "TextDiff_FindRangeStopsAtIndicatorsOrTwoContextLines_EndOfFile")]
        [TestCase("INDNANN", 2, 0, 6, TestName = "TextDiff_FindRangeStopsAtIndicatorsOrTwoContextLines_SingleContextBridge")]
        [TestCase("INNNI", 2, -1, -1, TestName = "TextDiff_FindRangeStopsAtIndicatorsOrTwoContextLines_UnchangedContext")]
        public void TextDiff_FindRangeStopsAtIndicatorsOrTwoContextLines(string kinds, int index, int expectedStart, int expectedEnd)
        {
            var lines = Lines(kinds);
            var context = new ViewModels.CombinedTextDiff(Option(), new Models.TextDiff { Lines = lines });

            Assert.That(context.FindRangeByIndex(lines, index), Is.EqualTo((expectedStart, expectedEnd)));
        }

        [Test]
        public void TextDiff_SwitchModeKeepsBlockOnlyForMatchingDiffIdentity()
        {
            var diff = new Models.TextDiff { Lines = Lines("NDANANNDD") };
            var combined = new ViewModels.CombinedTextDiff(Option(), diff);
            combined.BlockNavigation.Goto(ViewModels.BlockNavigationDirection.Next);

            var split = combined.SwitchMode();
            var restored = split.SwitchMode();

            Assert.That(split, Is.TypeOf<ViewModels.TwoSideTextDiff>());
            Assert.That(split.IsSideBySide(), Is.True);
            Assert.That(split.BlockNavigation.GetCurrentBlockIndex(), Is.EqualTo(1));
            Assert.That(restored, Is.TypeOf<ViewModels.CombinedTextDiff>());
            Assert.That(restored.IsSideBySide(), Is.False);
            Assert.That(restored.BlockNavigation.GetCurrentBlockIndex(), Is.EqualTo(1));
            Assert.That(restored.Option, Is.SameAs(combined.Option));
            Assert.That(restored.Data, Is.SameAs(diff));

            foreach (var changed in new[] { Option(path: "other.txt"), Option(originalPath: "other-old.txt"), Option(unstaged: false) })
            {
                var next = new ViewModels.CombinedTextDiff(changed, diff, combined);
                Assert.That(next.BlockNavigation.GetCurrentBlockIndex(), Is.Zero);
            }
        }

        [Test]
        public void TextDiff_ChangedRevisionResetsBlockNavigation()
        {
            var diff = new Models.TextDiff { Lines = Lines("NDANANNDD") };
            var original = new ViewModels.CombinedTextDiff(new Models.DiffOption("base", "tip", new Models.Change { Path = "file.txt" }), diff);
            original.BlockNavigation.Goto(ViewModels.BlockNavigationDirection.Last);
            var same = new ViewModels.CombinedTextDiff(new Models.DiffOption("base", "tip", new Models.Change { Path = "file.txt" }), diff, original);
            var changed = new ViewModels.CombinedTextDiff(new Models.DiffOption("base", "other", new Models.Change { Path = "file.txt" }), diff, original);
            var local = new ViewModels.CombinedTextDiff(new Models.DiffOption(new Models.Change { Path = "file.txt" }, false), diff, original);

            Assert.That(same.BlockNavigation.GetCurrentBlockIndex(), Is.EqualTo(2));
            Assert.That(changed.BlockNavigation.GetCurrentBlockIndex(), Is.Zero);
            Assert.That(local.BlockNavigation.GetCurrentBlockIndex(), Is.Zero);
        }

        [Test]
        public void BlockNavigation_TracksCaretAndClampsNavigationAcrossChangedBlocks()
        {
            var navigation = new ViewModels.BlockNavigation(Lines("NDANANNDD"), 0);
            Assert.That(navigation.GetCurrentBlock(), Is.EqualTo(new ViewModels.BlockNavigation.Block(2, 3)));
            Assert.That(navigation.Indicator, Is.EqualTo("1/3"));
            Assert.That(navigation.Goto(ViewModels.BlockNavigationDirection.Prev), Is.EqualTo(new ViewModels.BlockNavigation.Block(2, 3)));
            Assert.That(navigation.Goto(ViewModels.BlockNavigationDirection.Next), Is.EqualTo(new ViewModels.BlockNavigation.Block(5, 5)));
            Assert.That(navigation.Goto(ViewModels.BlockNavigationDirection.Next), Is.EqualTo(new ViewModels.BlockNavigation.Block(8, 9)));
            Assert.That(navigation.Goto(ViewModels.BlockNavigationDirection.Next), Is.EqualTo(new ViewModels.BlockNavigation.Block(8, 9)));
            Assert.That(navigation.Indicator, Is.EqualTo("3/3"));
            Assert.That(navigation.Goto(ViewModels.BlockNavigationDirection.First), Is.EqualTo(new ViewModels.BlockNavigation.Block(2, 3)));
            Assert.That(navigation.Goto(ViewModels.BlockNavigationDirection.Last), Is.EqualTo(new ViewModels.BlockNavigation.Block(8, 9)));

            foreach (var (line, index) in new[] { (0, -1), (1, -1), (2, 0), (3, 0), (4, 0), (5, 1), (7, 1), (8, 2), (9, 2), (10, 2) })
            {
                navigation.UpdateByCaretPosition(line);
                Assert.That(navigation.GetCurrentBlockIndex(), Is.EqualTo(index), $"caret line {line}");
                Assert.That(navigation.Indicator, Is.EqualTo(index < 0 ? "-/3" : $"{index + 1}/3"));
            }

            var padded = new ViewModels.BlockNavigation(Lines("NXAN"), 20);
            Assert.That(padded.GetCurrentBlock(), Is.EqualTo(new ViewModels.BlockNavigation.Block(2, 3)));
            foreach (var unchanged in new[] { "", "INNN" })
            {
                var empty = new ViewModels.BlockNavigation(Lines(unchanged), 0);
                Assert.That(empty.GetCurrentBlock(), Is.Null);
                Assert.That(empty.Goto(ViewModels.BlockNavigationDirection.Next), Is.Null);
                Assert.That(empty.Indicator, Is.EqualTo("-/-"));
            }
        }

        [TestCase(1, 2, 0, TestName = "BlockNavigation_AppliedChunkChoosesTheNextRemainingChange_FirstBlock")]
        [TestCase(1, 4, 0, TestName = "BlockNavigation_AppliedChunkChoosesTheNextRemainingChange_TwoBlocks")]
        [TestCase(7, 8, 1, TestName = "BlockNavigation_AppliedChunkChoosesTheNextRemainingChange_WholeLastBlock")]
        [TestCase(8, 8, 2, TestName = "BlockNavigation_AppliedChunkChoosesTheNextRemainingChange_PartialLastBlock")]
        [TestCase(9, 9, -1, TestName = "BlockNavigation_AppliedChunkChoosesTheNextRemainingChange_AfterChanges")]
        public void BlockNavigation_AppliedChunkChoosesTheNextRemainingChange(int start, int end, int expectedIndex)
        {
            var navigation = new ViewModels.BlockNavigation(Lines("NDANANNDD"), 0);

            navigation.UpdateByChunk(new ViewModels.TextDiffSelectedChunk(0, 20, start, end, true, false));

            Assert.That(navigation.GetCurrentBlockIndex(), Is.EqualTo(expectedIndex));
            Assert.That(navigation.Indicator, Is.EqualTo(expectedIndex < 0 ? "-/3" : $"{expectedIndex + 1}/3"));
        }

        private static Models.DiffOption Option(string path = "file.txt", string originalPath = "old.txt", bool unstaged = true) =>
            new(new Models.Change { Path = path, OriginalPath = originalPath }, unstaged);

        private static Models.TextDiff SplitFixture() => new()
        {
            Lines =
            [
                new() { Type = Models.TextDiffLineType.Indicator, Content = "@@" },
                new() { Type = Models.TextDiffLineType.Normal, Content = "before1" },
                new() { Type = Models.TextDiffLineType.Normal, Content = "before2" },
                new() { Type = Models.TextDiffLineType.Deleted, Content = "old1" },
                new() { Type = Models.TextDiffLineType.Deleted, Content = "old2" },
                new() { Type = Models.TextDiffLineType.Added, Content = "new1" },
                new() { Type = Models.TextDiffLineType.Normal, Content = "between1" },
                new() { Type = Models.TextDiffLineType.Normal, Content = "between2" },
                new() { Type = Models.TextDiffLineType.Added, Content = "insert1" },
                new() { Type = Models.TextDiffLineType.Added, Content = "insert2" },
                new() { Type = Models.TextDiffLineType.Normal, Content = "after" },
                new() { Type = Models.TextDiffLineType.Deleted, Content = "tail1" },
            ],
        };

        private static List<Models.TextDiffLine> Lines(string kinds) => kinds.Select((kind, index) => new Models.TextDiffLine
        {
            Type = kind switch
            {
                'I' => Models.TextDiffLineType.Indicator,
                'N' => Models.TextDiffLineType.Normal,
                'D' => Models.TextDiffLineType.Deleted,
                'A' => Models.TextDiffLineType.Added,
                _ => Models.TextDiffLineType.None,
            },
            Content = $"line{index + 1}",
        }).ToList();
    }
}
