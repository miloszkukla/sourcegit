using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class MergeConflictEditorTests
    {
        [Test]
        public void MergeEditor_ParsesStandardConflictsAndRetainsCommonLines()
        {
            using var directory = new TestDirectory();
            var content = string.Join('\n', new[]
            {
                "prefix", "<<<<<<< ours", "ours-one", "ours-two", "=======", "theirs-one", ">>>>>>> theirs",
                "between", "<<<<<<< ours-second", "ours-last", "=======", "theirs-last", ">>>>>>> theirs-second", "suffix",
            });
            var editor = CreateEditor(directory, content);

            Assert.That(editor.ConflictRegions.Select(x => (x.StartLineInOriginal, x.EndLineInOriginal)), Is.EqualTo(new[] { (1, 6), (8, 12) }));
            Assert.That(editor.ConflictRegions[0].OursContent, Is.EqualTo(new[] { "ours-one", "ours-two" }));
            Assert.That(editor.ConflictRegions[0].TheirsContent, Is.EqualTo(new[] { "theirs-one" }));
            Assert.That(editor.ConflictRegions[1].OursContent, Is.EqualTo(new[] { "ours-last" }));
            Assert.That(editor.ConflictRegions[1].TheirsContent, Is.EqualTo(new[] { "theirs-last" }));
            Assert.That(editor.ConflictRegions.Select(x => (x.StartMarker, x.EndMarker)), Is.EqualTo(new[]
            {
                ("<<<<<<< ours", ">>>>>>> theirs"), ("<<<<<<< ours-second", ">>>>>>> theirs-second"),
            }));
            Assert.That(editor.ResultLines.Select(x => x.Content), Is.EqualTo(content.Split('\n')));
            Assert.That(editor.OursLines.Where(x => x.Type != Models.ConflictLineType.None).Select(x => (x.Content, x.LineNumber)), Is.EqualTo(new[]
            {
                ("prefix", "1"), ("ours-one", "2"), ("ours-two", "3"), ("between", "4"), ("ours-last", "5"), ("suffix", "6"),
            }));
            Assert.That(editor.TheirsLines.Where(x => x.Type != Models.ConflictLineType.None).Select(x => (x.Content, x.LineNumber)), Is.EqualTo(new[]
            {
                ("prefix", "1"), ("theirs-one", "2"), ("between", "3"), ("theirs-last", "4"), ("suffix", "5"),
            }));
            Assert.That(editor.UnsolvedCount, Is.EqualTo(2));
            Assert.That(editor.MaxLineNumber, Is.EqualTo(7));
            Assert.That(new[] { 0, 7, 13, -1, 14 }.Select(editor.GetLineState), Is.All.EqualTo(Models.ConflictLineState.Normal));
            Assert.That(new[] { 1, 8 }.Select(editor.GetLineState), Is.All.EqualTo(Models.ConflictLineState.ConflictBlockStart));
            Assert.That(new[] { 6, 12 }.Select(editor.GetLineState), Is.All.EqualTo(Models.ConflictLineState.ConflictBlockEnd));
            Assert.That(new[] { 2, 3, 4, 5, 9, 10, 11 }.Select(editor.GetLineState), Is.All.EqualTo(Models.ConflictLineState.ConflictBlock));
        }

        [TestCase(Models.ConflictResolution.UseOurs, TestName = "MergeEditor_ResolveUsesRequestedOrderAndUndoRestoresMarkers_Ours")]
        [TestCase(Models.ConflictResolution.UseTheirs, TestName = "MergeEditor_ResolveUsesRequestedOrderAndUndoRestoresMarkers_Theirs")]
        [TestCase(Models.ConflictResolution.UseBothMineFirst, TestName = "MergeEditor_ResolveUsesRequestedOrderAndUndoRestoresMarkers_OursFirst")]
        [TestCase(Models.ConflictResolution.UseBothTheirsFirst, TestName = "MergeEditor_ResolveUsesRequestedOrderAndUndoRestoresMarkers_TheirsFirst")]
        public void MergeEditor_ResolveUsesRequestedOrderAndUndoRestoresMarkers(Models.ConflictResolution resolution)
        {
            using var directory = new TestDirectory();
            var editor = CreateEditor(directory, StandardConflict);
            SelectFirst(editor);

            editor.Resolve(resolution);

            var expected = resolution switch
            {
                Models.ConflictResolution.UseOurs => new[] { "prefix", "ours1", "ours2", "suffix" },
                Models.ConflictResolution.UseTheirs => new[] { "prefix", "theirs", "suffix" },
                Models.ConflictResolution.UseBothMineFirst => new[] { "prefix", "ours1", "ours2", "theirs", "suffix" },
                _ => new[] { "prefix", "theirs", "ours1", "ours2", "suffix" },
            };
            Assert.That(editor.ResultLines.Where(x => x.Type != Models.ConflictLineType.None).Select(x => x.Content), Is.EqualTo(expected));
            Assert.That(editor.ResultLines.Where(x => x.Type != Models.ConflictLineType.None).Select(x => x.LineNumber),
                Is.EqualTo(Enumerable.Range(1, expected.Length).Select(x => x.ToString())));
            Assert.That(editor.ResultLines.Count, Is.EqualTo(8), "Resolution preserves aligned panel height through padding.");
            Assert.That(editor.UnsolvedCount, Is.Zero);
            Assert.That(editor.ConflictRegions[0].IsResolved, Is.True);
            Assert.That(editor.ConflictRegions[0].ResolutionType, Is.EqualTo(resolution));
            Assert.That(editor.SelectedChunk, Is.Null);
            Assert.That(editor.GetLineState(1), Is.EqualTo(Models.ConflictLineState.ResolvedBlockStart));
            Assert.That(editor.GetLineState(6), Is.EqualTo(Models.ConflictLineState.ResolvedBlockEnd));
            Assert.That(editor.GetLineState(7), Is.EqualTo(Models.ConflictLineState.Normal));

            SelectFirst(editor);
            editor.Resolve(Models.ConflictResolution.None);
            Assert.That(editor.ResultLines.Select(x => x.Content), Is.EqualTo(StandardConflict.Split('\n')));
            Assert.That(editor.UnsolvedCount, Is.EqualTo(1));
            Assert.That(editor.ConflictRegions[0].IsResolved, Is.False);
            Assert.That(editor.ConflictRegions[0].ResolutionType, Is.EqualTo(Models.ConflictResolution.None));
            Assert.That(editor.GetLineState(1), Is.EqualTo(Models.ConflictLineState.ConflictBlockStart));
            Assert.That(editor.GetLineState(6), Is.EqualTo(Models.ConflictLineState.ConflictBlockEnd));
            Assert.That(editor.SelectedChunk, Is.Null);
        }

        [Test]
        public void MergeEditor_InvalidOrRepeatedResolutionLeavesContentUnchanged()
        {
            using var directory = new TestDirectory();
            var editor = CreateEditor(directory, StandardConflict);
            editor.Resolve(Models.ConflictResolution.UseOurs);
            Assert.That(editor.ResultLines.Select(x => x.Content), Is.EqualTo(StandardConflict.Split('\n')));
            SelectFirst(editor);
            editor.Resolve("not a resolution");
            editor.Resolve(Models.ConflictResolution.None);
            Assert.That(editor.UnsolvedCount, Is.EqualTo(1));
            Assert.That(editor.ResultLines.Select(x => x.Content), Is.EqualTo(StandardConflict.Split('\n')));

            editor.Resolve(Models.ConflictResolution.UseOurs);
            SelectFirst(editor);
            editor.Resolve(Models.ConflictResolution.UseTheirs);
            Assert.That(editor.ConflictRegions[0].ResolutionType, Is.EqualTo(Models.ConflictResolution.UseOurs));
            Assert.That(editor.ResultLines.Where(x => x.Type != Models.ConflictLineType.None).Select(x => x.Content),
                Is.EqualTo(new[] { "prefix", "ours1", "ours2", "suffix" }));
            Assert.That(editor.UnsolvedCount, Is.Zero);
        }

        [Test]
        public async Task MergeEditor_UnresolvedSaveReportsErrorWithoutChangingFile()
        {
            using var directory = new TestDirectory();
            var editor = CreateEditor(directory, StandardConflict);
            var file = System.IO.Path.Combine(directory.Path, "conflict.txt");
            var before = File.ReadAllBytes(file);

            Assert.That(await editor.SaveAndStageAsync(), Is.False);

            Assert.That(editor.Error, Is.EqualTo("Cannot save: there are still unresolved conflicts."));
            Assert.That(File.ReadAllBytes(file), Is.EqualTo(before));
            Assert.That(editor.UnsolvedCount, Is.EqualTo(1));
            editor.ClearErrorMessage();
            Assert.That(editor.Error, Is.Empty);
        }

        [Test]
        public void MergeEditor_BinaryInputReportsUnsupported()
        {
            using var directory = new TestDirectory();
            var editor = CreateEditor(directory, "before\0after");

            Assert.That(editor.Error, Is.EqualTo("Binary file is not supported."));
            Assert.That(editor.ConflictRegions, Is.Empty);
            Assert.That(editor.OursLines, Is.Empty);
            Assert.That(editor.TheirsLines, Is.Empty);
            Assert.That(editor.ResultLines, Is.Empty);
        }

        [Test]
        public async Task MergeEditor_MissingFileHasNoConflictsAndSaveCompletesWithoutWriting()
        {
            using var directory = new TestDirectory();
            var repo = new ViewModels.Repository(false, directory.Path, directory.CreateDirectory(".git"));
            var editor = new ViewModels.MergeConflictEditor(repo, new Models.Commit { SHA = new string('1', 40) }, "missing.txt");

            Assert.That(editor.ConflictRegions, Is.Empty);
            Assert.That(editor.ResultLines, Is.Empty);
            Assert.That(editor.UnsolvedCount, Is.Zero);
            Assert.That(editor.Error, Is.Empty);
            Assert.That(await editor.SaveAndStageAsync(), Is.True);
            Assert.That(File.Exists(System.IO.Path.Combine(directory.Path, "missing.txt")), Is.False);
        }

        private static ViewModels.MergeConflictEditor CreateEditor(TestDirectory directory, string content)
        {
            directory.WriteFile("conflict.txt", content);
            var repo = new ViewModels.Repository(false, directory.Path, directory.CreateDirectory(".git"));
            return new ViewModels.MergeConflictEditor(repo, new Models.Commit { SHA = new string('1', 40) }, "conflict.txt");
        }

        private static void SelectFirst(ViewModels.MergeConflictEditor editor) =>
            editor.SelectedChunk = new Models.ConflictSelectedChunk(0, 60, 0, Models.ConflictPanelType.Result, editor.ConflictRegions[0].IsResolved);

        private const string StandardConflict = "prefix\n<<<<<<< ours\nours1\nours2\n=======\ntheirs\n>>>>>>> theirs\nsuffix";
    }
}
