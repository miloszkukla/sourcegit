using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

using AvaloniaEdit.Rendering;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class MergePanelAlignmentRegressionTests
    {
        [AvaloniaTheory]
        [InlineData(false, TestDisplayName = "MergeEditor_BaseSections_KeepAllPanelsAndLaterConflictAligned_Diff3", Label = "")]
        [InlineData(true, TestDisplayName = "MergeEditor_BaseSections_KeepAllPanelsAndLaterConflictAligned_Zdiff3", Label = "")]
        public void MergeEditor_BaseSections_KeepAllPanelsAndLaterConflictAligned(bool zdiff3)
        {
            using var directory = new TestDirectory();
            var source = new List<string> { "prefix" };
            if (zdiff3)
                source.Add("shared-start");
            source.Add("<<<<<<< ours");
            if (!zdiff3)
                source.Add("shared-start");
            source.AddRange(["ours-one", "||||||| base", "base-start", "base-one", "======="]);
            if (!zdiff3)
                source.Add("shared-start");
            source.AddRange(["theirs-one", ">>>>>>> theirs", "between", "<<<<<<< ours-second", "ours-two", "||||||| base-second", "base-two", "=======", "theirs-two", ">>>>>>> theirs-second", "suffix"]);
            directory.WriteFile("conflict.txt", string.Join('\n', source));
            var repository = new ViewModels.Repository(false, directory.Path, directory.CreateDirectory(".git"));
            var editor = new ViewModels.MergeConflictEditor(repository, new Models.Commit { SHA = new string('1', 40) }, "conflict.txt");
            var window = new Views.MergeConflictEditor { DataContext = editor, Width = 1200, Height = 900 };
            try
            {
                ControlTestHost.Show(window);
                Assert.Equal(source.Count, editor.OursLines.Count);
                Assert.Equal(source.Count, editor.TheirsLines.Count);
                Assert.Equal(source.Count, editor.ResultLines.Count);
                Assert.Equal(new[] { "prefix", "shared-start", "ours-one", "between", "ours-two", "suffix" },
                    Content(editor.OursLines));
                Assert.Equal(new[] { "prefix", "shared-start", "theirs-one", "between", "theirs-two", "suffix" },
                    Content(editor.TheirsLines));

                foreach (var common in new[] { "prefix", "between", "suffix" })
                {
                    var index = source.IndexOf(common);
                    Assert.Equal(common, editor.OursLines[index].Content);
                    Assert.Equal(common, editor.TheirsLines[index].Content);
                    Assert.Equal(common, editor.ResultLines[index].Content);
                    Assert.Equal(Models.ConflictLineState.Normal, editor.GetLineState(index));
                }

                var secondStart = source.IndexOf("<<<<<<< ours-second");
                var secondEnd = source.IndexOf(">>>>>>> theirs-second");
                Assert.Equal((secondStart, secondEnd), (editor.ConflictRegions[1].StartLineInOriginal, editor.ConflictRegions[1].EndLineInOriginal));
                Assert.Equal(Models.ConflictLineState.ConflictBlockStart, editor.GetLineState(secondStart));
                Assert.Equal(Models.ConflictLineState.ConflictBlockEnd, editor.GetLineState(secondEnd));
                var presenters = window.GetVisualDescendants().OfType<Views.MergeConflictTextPresenter>().ToArray();
                Assert.Equal(3, presenters.Length);
                foreach (var presenter in presenters)
                {
                    var line = presenter.TextArea.TextView.GetVisualLine(secondStart + 2);
                    Assert.NotNull(line);
                    var y = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.LineMiddle);
                    var point = presenter.TextArea.TextView.TranslatePoint(new Point(40, y), window);
                    Assert.NotNull(point);
                    window.MouseMove(point.Value);
                    var chunk = Assert.IsType<Models.ConflictSelectedChunk>(editor.SelectedChunk);
                    Assert.Equal(1, chunk.ConflictIndex);
                    Assert.Equal(presenter.PanelType, chunk.Panel);
                }

                editor.Resolve(Models.ConflictResolution.UseTheirs);
                editor.SelectedChunk = new Models.ConflictSelectedChunk(0, 60, 0, Models.ConflictPanelType.Result, false);
                editor.Resolve(Models.ConflictResolution.UseOurs);
                Assert.Equal(new[] { "prefix", "shared-start", "ours-one", "between", "theirs-two", "suffix" }, Content(editor.ResultLines));
                Assert.Equal(source.Count, editor.ResultLines.Count);
                Assert.Equal(0, editor.UnsolvedCount);
                Assert.Equal(Models.ConflictLineState.ResolvedBlockEnd, editor.GetLineState(secondEnd));

                editor.SelectedChunk = new Models.ConflictSelectedChunk(0, 60, 1, Models.ConflictPanelType.Result, true);
                editor.Resolve(Models.ConflictResolution.None);
                Assert.Equal(source.Count, editor.ResultLines.Count);
                Assert.Equal("<<<<<<< ours-second", editor.ResultLines[secondStart].Content);
                Assert.Equal(">>>>>>> theirs-second", editor.ResultLines[secondEnd].Content);
                Assert.Equal("suffix", editor.ResultLines[^1].Content);
                Assert.Equal(1, editor.UnsolvedCount);
            }
            finally
            {
                window.Close();
            }
        }

        private static IEnumerable<string> Content(IEnumerable<Models.ConflictLine> lines) =>
            lines.Where(line => line.Type != Models.ConflictLineType.None).Select(line => line.Content);
    }
}
