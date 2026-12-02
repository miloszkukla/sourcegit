using System.Reflection;
using System.Text;

using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;

using AvaloniaEdit.Editing;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class DiffSelectionRegressionTests
    {
        [AvaloniaTheory]
        [InlineData("combined", false, 1, TestDisplayName = "TextDiff_SelectionAndCopyPatch_RespectExclusiveEndpoint_CombinedForward", Label = "")]
        [InlineData("combined", true, 1, TestDisplayName = "TextDiff_SelectionAndCopyPatch_RespectExclusiveEndpoint_CombinedReversed", Label = "")]
        [InlineData("old", false, 1, TestDisplayName = "TextDiff_SelectionAndCopyPatch_RespectExclusiveEndpoint_OldForward", Label = "")]
        [InlineData("old", true, 1, TestDisplayName = "TextDiff_SelectionAndCopyPatch_RespectExclusiveEndpoint_OldReversed", Label = "")]
        [InlineData("new", false, 1, TestDisplayName = "TextDiff_SelectionAndCopyPatch_RespectExclusiveEndpoint_NewForward", Label = "")]
        [InlineData("new", true, 1, TestDisplayName = "TextDiff_SelectionAndCopyPatch_RespectExclusiveEndpoint_NewReversed", Label = "")]
        [InlineData("combined", false, 2, TestDisplayName = "TextDiff_SelectionAndCopyPatch_RespectExclusiveEndpoint_CombinedPartialLastLine", Label = "")]
        [InlineData("new", true, 2, TestDisplayName = "TextDiff_SelectionAndCopyPatch_RespectExclusiveEndpoint_NewPartialLastLineReversed", Label = "")]
        public async Task TextDiff_SelectionAndCopyPatch_RespectExclusiveEndpoint(string mode, bool reversed, int upperColumn)
        {
            var oldSide = mode == "old";
            var diff = new Models.TextDiff
            {
                MaxLineNumber = 4,
                Lines =
                [
                    new() { Type = Models.TextDiffLineType.Indicator, Content = oldSide ? "@@ -1,4 +1,2 @@" : "@@ -1,2 +1,4 @@" },
                    new() { Type = Models.TextDiffLineType.Normal, Content = "before", OldLineNumber = 1, NewLineNumber = 1 },
                    new() { Type = oldSide ? Models.TextDiffLineType.Deleted : Models.TextDiffLineType.Added, Content = "first", OldLineNumber = oldSide ? 2 : 0, NewLineNumber = oldSide ? 0 : 2 },
                    new() { Type = oldSide ? Models.TextDiffLineType.Deleted : Models.TextDiffLineType.Added, Content = "second", OldLineNumber = oldSide ? 3 : 0, NewLineNumber = oldSide ? 0 : 3 },
                    new() { Type = Models.TextDiffLineType.Normal, Content = "after", OldLineNumber = oldSide ? 4 : 2, NewLineNumber = oldSide ? 2 : 4 },
                ],
            };
            foreach (var line in diff.Lines)
                line.RawContent = Encoding.UTF8.GetBytes(line.Content);

            var option = new Models.DiffOption(new Models.Change { Path = "example.txt" }, true);
            ViewModels.TextDiffContext context = mode == "combined"
                ? new ViewModels.CombinedTextDiff(option, diff)
                : new ViewModels.TwoSideTextDiff(option, diff);
            var view = new Views.TextDiffView { DataContext = context };
            var window = ControlTestHost.Create(view);
            try
            {
                ControlTestHost.Show(window);
                var presenter = view.GetVisualDescendants().OfType<Views.ThemedTextDiffPresenter>()
                    .Single(item => mode == "combined" || item.IsOld == oldSide);
                var start = presenter.Document.GetOffset(3, 1);
                var end = presenter.Document.GetOffset(4, upperColumn);
                presenter.TextArea.Selection = Selection.Create(presenter.TextArea, reversed ? end : start, reversed ? start : end);
                var point = presenter.TextArea.TextView.TranslatePoint(new Point(30, 30), window);
                Assert.NotNull(point);
                window.MouseMove(point.Value);
                ControlTestHost.Layout(window);
                var chunk = Assert.IsType<ViewModels.TextDiffSelectedChunk>(presenter.SelectedChunk);

                // Invoke the same awaited action used by the Copy as Patch context-menu item.
                var copy = typeof(Views.ThemedTextDiffPresenter)
                    .GetMethod("CopyAsPatchAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
                await Assert.IsAssignableFrom<Task>(copy.Invoke(presenter, null));
                var patch = await window.Clipboard!.TryGetTextAsync();
                Assert.NotNull(patch);
                var prefix = oldSide ? "-" : "+";
                var changes = patch.Split('\n').Where(line => line == prefix + "first" || line == prefix + "second").ToArray();
                var expectedChanges = upperColumn == 1 ? new[] { prefix + "first" } : new[] { prefix + "first", prefix + "second" };

                Assert.Multiple(
                    () => Assert.Equal((2, upperColumn == 1 ? 2 : 3), (chunk.StartIdx, chunk.EndIdx)),
                    () => Assert.Equal(expectedChanges, changes));
            }
            finally
            {
                try
                {
                    if (window.Clipboard is { } clipboard)
                        await clipboard.ClearAsync();
                }
                finally
                {
                    window.Close();
                }
            }
        }
    }
}
