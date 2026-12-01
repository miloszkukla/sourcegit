using System.Text;

using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class PatchGeneratorTests
    {
        private const string Header = "diff --git \"a/file.txt\" \"b/file.txt\"\n--- a/file.txt\n+++ b/file.txt\n";

        [Test]
        public void Generate_CombinedReplacement_WritesCompletePatchWithContext()
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var generator = new PatchGenerator(Option(), ReplacementDiff(), 2, 3, true, false);

            generator.Generate(path, false);

            Assert.Multiple(() =>
            {
                Assert.That(generator.IsValid, Is.True);
                Assert.That(File.ReadAllText(path), Is.EqualTo(Header + "@@ -1,3 +1,3 @@\n alpha\n-old\n+new\n omega\n"));
            });
        }

        [TestCaseSource(nameof(SingleSideCases))]
        public void Generate_SingleSideSelection_UsesOnlyThatSidesChanges(bool oldSide, bool revert, string hunkAndBody)
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var generator = new PatchGenerator(Option(), ReplacementDiff(), 2, 3, false, oldSide);

            generator.Generate(path, revert);

            Assert.That(File.ReadAllText(path), Is.EqualTo(Header + hunkAndBody));
        }

        [TestCaseSource(nameof(CombinedAdditionCases))]
        public void Generate_CombinedAdditionOnly_SelectsContextForForwardOrReverseApplication(bool revert, string hunkAndBody)
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var generator = new PatchGenerator(Option(), ReplacementDiff(), 3, 3, true, false);

            generator.Generate(path, revert);

            Assert.That(File.ReadAllText(path), Is.EqualTo(Header + hunkAndBody));
        }

        [TestCase(false, "omega")]
        [TestCase(true, "new")]
        public void Generate_CombinedDeletionOnly_SelectsTailFromTheApplicationSide(bool revert, string tail)
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var generator = new PatchGenerator(Option(), ReplacementDiff(), 2, 2, true, false);

            generator.Generate(path, revert);

            Assert.That(File.ReadAllText(path), Is.EqualTo(Header + "@@ -1,3 +1,2 @@\n alpha\n-old\n " + tail + "\n"));
        }

        [TestCase(2, false, TestName = "Generate_SelectionAcrossHunks_WritesOnlySelectedNonemptyHunks_FirstHunk")]
        [TestCase(3, false, TestName = "Generate_SelectionAcrossHunks_WritesOnlySelectedNonemptyHunks_TrailingIndicator")]
        [TestCase(5, true, TestName = "Generate_SelectionAcrossHunks_WritesOnlySelectedNonemptyHunks_BothHunks")]
        public void Generate_SelectionAcrossHunks_WritesOnlySelectedNonemptyHunks(int lastLine, bool includesSecondHunk)
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var diff = new TextDiff
            {
                OldMode = 100644,
                NewMode = 100644,
                Lines =
                [
                    Line(TextDiffLineType.Indicator, "@@ -1,1 +1,2 @@"),
                    Line(TextDiffLineType.Normal, "a"),
                    Line(TextDiffLineType.Added, "first"),
                    Line(TextDiffLineType.Indicator, "@@ -5,1 +6,2 @@"),
                    Line(TextDiffLineType.Normal, "b"),
                    Line(TextDiffLineType.Added, "second"),
                ],
            };

            new PatchGenerator(Option(), diff, 0, lastLine, true, false).Generate(path, false);

            var expected = Header + "@@ -1,1 +1,2 @@\n a\n+first\n";
            if (includesSecondHunk)
                expected += "@@ -5,1 +6,2 @@\n b\n+second\n";
            Assert.That(File.ReadAllText(path), Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(SingleSideMultiHunkCases))]
        public void Generate_SingleSideAcrossHunks_AdjustsForChangesOmittedFromEarlierHunk(bool oldSide, bool revert, string hunkAndBody)
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var diff = new TextDiff
            {
                OldMode = 100644,
                NewMode = 100644,
                Lines =
                [
                    Line(TextDiffLineType.Indicator, "@@ -1,1 +1,1 @@"),
                    Line(TextDiffLineType.Deleted, "old-a"),
                    Line(TextDiffLineType.Added, "new-a"),
                    Line(TextDiffLineType.Indicator, "@@ -5,1 +5,1 @@"),
                    Line(TextDiffLineType.Deleted, "old-b"),
                    Line(TextDiffLineType.Added, "new-b"),
                ],
            };

            new PatchGenerator(Option(), diff, 0, 5, false, oldSide).Generate(path, revert);

            Assert.That(File.ReadAllText(path), Is.EqualTo(Header + hunkAndBody));
        }

        [TestCase(TextDiffLineType.Added, "@@ -1,1 +1,2 @@", "@@ -5,1 +6,2 @@", "@@ -5,1 +5,2 @@")]
        [TestCase(TextDiffLineType.Deleted, "@@ -1,2 +1,1 @@", "@@ -6,1 +5,2 @@", "@@ -6,1 +6,2 @@")]
        public void Generate_LaterHunk_AdjustsNewStartForIgnoredChanges(TextDiffLineType earlierChange, string firstIndicator, string nextIndicator, string expectedIndicator)
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var diff = new TextDiff
            {
                OldMode = 100644,
                NewMode = 100644,
                Lines =
                [
                    Line(TextDiffLineType.Indicator, firstIndicator),
                    Line(TextDiffLineType.Normal, "a"),
                    Line(earlierChange, "first"),
                    Line(TextDiffLineType.Indicator, nextIndicator),
                    Line(TextDiffLineType.Normal, "b"),
                    Line(TextDiffLineType.Added, "second"),
                ],
            };
            var generator = new PatchGenerator(Option(), diff, 3, 5, true, false);

            generator.Generate(path, false);

            Assert.That(File.ReadAllText(path), Is.EqualTo(Header + expectedIndicator + "\n b\n+second\n"));
        }

        [TestCaseSource(nameof(FileModeCases))]
        public void Generate_FileModes_EmitsExactHeaderAndNoNewlineMarker(int oldMode, int newMode, bool revert, string expected)
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var deleting = newMode == 0 && oldMode != 0;
            var content = Line(deleting ? TextDiffLineType.Deleted : TextDiffLineType.Added, "content");
            content.NoNewLineEndOfFile = true;
            var diff = new TextDiff
            {
                OldMode = oldMode,
                NewMode = newMode,
                OldHash = "aaaa",
                NewHash = "bbbb",
                Lines =
                [
                    Line(TextDiffLineType.Indicator, deleting ? "@@ -1,1 +0,0 @@" : "@@ -0,0 +1,1 @@"),
                    content,
                ],
            };

            new PatchGenerator(Option(), diff, 0, 1, true, false).Generate(path, revert);

            Assert.That(File.ReadAllText(path), Is.EqualTo(expected));
        }

        [Test]
        public void Generate_RawContent_PreservesBytesInsteadOfDisplayText()
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var diff = new TextDiff
            {
                OldMode = 100644,
                NewMode = 100644,
                Lines =
                [
                    Line(TextDiffLineType.Indicator, "@@ -0,0 +1,1 @@"),
                    new TextDiffLine { Type = TextDiffLineType.Added, Content = "display", RawContent = [0xe9] },
                ],
            };

            new PatchGenerator(Option(), diff, 0, 1, true, false).Generate(path, false);

            var expected = Encoding.UTF8.GetBytes(Header + "@@ -0,0 +1,1 @@\n+").Concat(new byte[] { 0xe9, 0x0a }).ToArray();
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(expected));
        }

        [TestCase(1, true, false, TestName = "Generate_SelectionWithoutApplicableChanges_DoesNotCreateFile_NormalContext")]
        [TestCase(3, false, true, TestName = "Generate_SelectionWithoutApplicableChanges_DoesNotCreateFile_AdditionOnOldSide")]
        [TestCase(2, false, false, TestName = "Generate_SelectionWithoutApplicableChanges_DoesNotCreateFile_DeletionOnNewSide")]
        public void Generate_SelectionWithoutApplicableChanges_DoesNotCreateFile(int selectedLine, bool combined, bool oldSide)
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "selection.patch");
            var generator = new PatchGenerator(Option(), ReplacementDiff(), selectedLine, selectedLine, combined, oldSide);

            generator.Generate(path, false);

            Assert.Multiple(() =>
            {
                Assert.That(generator.IsValid, Is.False);
                Assert.That(File.Exists(path), Is.False);
            });
        }

        private static IEnumerable<TestCaseData> SingleSideCases()
        {
            yield return new TestCaseData(true, false, "@@ -1,3 +1,2 @@\n alpha\n-old\n omega\n")
                .SetName("Generate_SingleSideSelection_UsesOnlyThatSidesChanges_OldSideForward");
            yield return new TestCaseData(false, false, "@@ -1,3 +1,4 @@\n alpha\n old\n+new\n omega\n")
                .SetName("Generate_SingleSideSelection_UsesOnlyThatSidesChanges_NewSideForward");
            yield return new TestCaseData(true, true, "@@ -1,4 +1,3 @@\n alpha\n-old\n new\n omega\n")
                .SetName("Generate_SingleSideSelection_UsesOnlyThatSidesChanges_OldSideReverse");
            yield return new TestCaseData(false, true, "@@ -1,2 +1,3 @@\n alpha\n+new\n omega\n")
                .SetName("Generate_SingleSideSelection_UsesOnlyThatSidesChanges_NewSideReverse");
        }

        private static IEnumerable<TestCaseData> CombinedAdditionCases()
        {
            yield return new TestCaseData(false, "@@ -1,3 +1,4 @@\n alpha\n old\n+new\n omega\n")
                .SetName("Generate_CombinedAdditionOnly_SelectsContextForForwardOrReverseApplication_Forward");
            yield return new TestCaseData(true, "@@ -1,2 +1,3 @@\n alpha\n+new\n omega\n")
                .SetName("Generate_CombinedAdditionOnly_SelectsContextForForwardOrReverseApplication_Reverse");
        }

        private static IEnumerable<TestCaseData> SingleSideMultiHunkCases()
        {
            yield return new TestCaseData(true, false, "@@ -1,1 +1,0 @@\n-old-a\n@@ -5,1 +4,0 @@\n-old-b\n")
                .SetName("Generate_SingleSideAcrossHunks_AdjustsForChangesOmittedFromEarlierHunk_OldSideForward");
            yield return new TestCaseData(false, true, "@@ -1,0 +1,1 @@\n+new-a\n@@ -5,0 +6,1 @@\n+new-b\n")
                .SetName("Generate_SingleSideAcrossHunks_AdjustsForChangesOmittedFromEarlierHunk_NewSideReverse");
        }

        private static IEnumerable<TestCaseData> FileModeCases()
        {
            const string opening = "diff --git \"a/file.txt\" \"b/file.txt\"\n";
            const string add = "+++ b/file.txt\n@@ -0,0 +1,1 @@\n+content\n\\ No newline at end of file\n";
            yield return new TestCaseData(0, 100644, false, opening + "new file mode 100644\n--- /dev/null\n" + add)
                .SetName("Generate_FileModes_EmitsExactHeaderAndNoNewlineMarker_NewFile");
            yield return new TestCaseData(0, 100644, true, opening + "index aaaa..bbbb\n--- a/file.txt\n" + add)
                .SetName("Generate_FileModes_EmitsExactHeaderAndNoNewlineMarker_RevertingNewFile");
            yield return new TestCaseData(0, 0, false, opening + "index aaaa..bbbb\n--- a/file.txt\n" + add)
                .SetName("Generate_FileModes_EmitsExactHeaderAndNoNewlineMarker_UnknownModes");
            yield return new TestCaseData(100644, 0, false, opening + "index aaaa..bbbb 100644\n--- a/file.txt\n+++ b/file.txt\n@@ -1,1 +0,0 @@\n-content\n\\ No newline at end of file\n")
                .SetName("Generate_FileModes_EmitsExactHeaderAndNoNewlineMarker_DeletedFile");
        }

        private static DiffOption Option() => new(new Change { Path = "file.txt", WorkTree = ChangeState.Modified }, true);

        private static TextDiff ReplacementDiff() => new()
        {
            OldMode = 100644,
            NewMode = 100644,
            Lines =
            [
                Line(TextDiffLineType.Indicator, "@@ -1,3 +1,3 @@"),
                Line(TextDiffLineType.Normal, "alpha"),
                Line(TextDiffLineType.Deleted, "old"),
                Line(TextDiffLineType.Added, "new"),
                Line(TextDiffLineType.Normal, "omega"),
            ],
        };

        private static TextDiffLine Line(TextDiffLineType type, string text) =>
            new() { Type = type, Content = text, RawContent = Encoding.UTF8.GetBytes(text) };
    }
}
