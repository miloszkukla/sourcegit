using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit.Rendering;
using SkiaSharp;
using SourceGit.Models;
using SourceGit.ViewModels;
using Xunit;

namespace SourceGit.Tests;

[Trait("Category", "Headless")]
public class WorkingCopyPresentationTests
{
    [AvaloniaFact]
    public async Task UntrackedFilter_TooltipExplainsNextActionInEachState()
    {
        Preferences.Instance.Layout = new LayoutInfo();
        using var fixture = new GitRepositoryFixture();
        var model = fixture.Open().WorkingCopy;
        var view = new Views.WorkingCopy { DataContext = model };
        var window = Show(view);
        var toggle = view.GetVisualDescendants().OfType<ToggleButton>().Single(x => x.Classes.Contains("untracked_filter"));

        model.IncludeUntracked = false;
        await WaitForAsync(() => !model.IsLoading);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("INCLUDE UNTRACKED FILES", ToolTip.GetTip(toggle));
        Click(window, toggle);
        Assert.True(model.IncludeUntracked);
        Assert.Equal("EXCLUDE UNTRACKED FILES", ToolTip.GetTip(toggle));
        await WaitForAsync(() => !model.IsLoading);
        Click(window, toggle);
        Assert.False(model.IncludeUntracked);
        Assert.Equal("INCLUDE UNTRACKED FILES", ToolTip.GetTip(toggle));
        await WaitForAsync(() => !model.IsLoading);
        window.Close();
    }

    [AvaloniaFact]
    public async Task UntrackedFilter_RefreshesRealGitChangesAndLoadingIndicator()
    {
        Preferences.Instance.Layout = new LayoutInfo();
        using var fixture = new GitRepositoryFixture();
        File.WriteAllText(Path.Combine(fixture.Path, "untracked.txt"), "untracked content");
        var repo = fixture.Open();
        var model = repo.WorkingCopy;
        var view = new Views.WorkingCopy { DataContext = model };
        var window = Show(view);
        var toggle = view.GetVisualDescendants().OfType<ToggleButton>().Single(x => x.Classes.Contains("untracked_filter"));
        var loading = view.GetVisualDescendants().OfType<Views.LoadingIcon>().Single(x => x.Width == 48 && x.Height == 48);

        model.IncludeUntracked = true;
        repo.RefreshWorkingCopyChanges();
        Assert.True(model.IsLoading);
        Assert.True(loading.IsVisible);
        await WaitForAsync(() => !model.IsLoading && model.Unstaged.Any(change => change.Path == "untracked.txt"));
        Assert.False(loading.IsVisible);
        Assert.Contains(model.Unstaged, change => change.Path == "untracked.txt");

        Click(window, toggle);
        Assert.False(model.IncludeUntracked);
        Assert.True(model.IsLoading);
        await WaitForAsync(() => !model.IsLoading && model.Unstaged.All(change => change.Path != "untracked.txt"));
        Assert.DoesNotContain(model.Unstaged, change => change.Path == "untracked.txt");
        Assert.False(loading.IsVisible);

        Click(window, toggle);
        Assert.True(model.IncludeUntracked);
        await WaitForAsync(() => !model.IsLoading && model.Unstaged.Any(change => change.Path == "untracked.txt"));
        Assert.Contains(model.Unstaged, change => change.Path == "untracked.txt");
        Assert.False(loading.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void DiffGutter_PreferenceChangesRenderedAddedAndDeletedBackgrounds()
    {
        Preferences.Instance.ColorDiffLineNumbers = false;
        var change = new Change { Path = "example.txt" };
        var option = new DiffOption(change, true);
        var diff = new TextDiff
        {
            Lines =
            [
                new TextDiffLine(TextDiffLineType.Normal, "same", [], 1, 1),
                new TextDiffLine(TextDiffLineType.Deleted, "old", [], 2, 0),
                new TextDiffLine(TextDiffLineType.Added, "new", [], 0, 2),
            ],
            MaxLineNumber = 2,
        };
        var view = new Views.TextDiffView { DataContext = new CombinedTextDiff(option, diff) };
        var window = Show(view);
        var presenter = view.GetVisualDescendants().OfType<Views.CombinedTextDiffPresenter>().Single();
        presenter.AddedContentBackground = Brushes.Lime;
        presenter.DeletedContentBackground = Brushes.Red;
        Dispatcher.UIThread.RunJobs();
        Assert.False(presenter.ColorLineNumbers);
        var before = CaptureLineColors(window, presenter);

        Preferences.Instance.ColorDiffLineNumbers = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(presenter.ColorLineNumbers);
        var after = CaptureLineColors(window, presenter);
        Assert.Equal(before[0], after[0]);
        Assert.NotEqual(before[1], after[1]);
        Assert.NotEqual(before[2], after[2]);
        Assert.Equal(new SKColor(255, 0, 0), after[1]);
        Assert.Equal(new SKColor(0, 255, 0), after[2]);

        Preferences.Instance.ColorDiffLineNumbers = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(before, CaptureLineColors(window, presenter));
        window.Close();
    }

    [AvaloniaFact]
    public void GutterColorPreference_UpdatesBothSideBySideEditorsAndIsSaved()
    {
        var preferences = Preferences.Instance;
        preferences.ColorDiffLineNumbers = false;
        var option = new DiffOption(new Change { Path = "example.txt" }, true);
        var diff = new TextDiff
        {
            Lines =
            [
                new TextDiffLine(TextDiffLineType.Deleted, "old", [], 1, 0),
                new TextDiffLine(TextDiffLineType.Added, "new", [], 0, 1),
            ],
            MaxLineNumber = 1,
        };
        var diffView = new Views.TextDiffView { DataContext = new TwoSideTextDiff(option, diff) };
        var diffWindow = Show(diffView);
        var presenters = diffView.GetVisualDescendants().OfType<Views.SingleSideTextDiffPresenter>().ToArray();
        Assert.Equal(2, presenters.Length);
        Assert.All(presenters, presenter => Assert.False(presenter.ColorLineNumbers));

        var settingsWindow = new Views.Preferences();
        settingsWindow.Show();
        Dispatcher.UIThread.RunJobs();
        var tabs = settingsWindow.GetVisualDescendants().OfType<TabControl>().First();
        tabs.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        var label = App.Text("Preferences.Appearance.ColorDiffLineNumbers");
        var checkbox = settingsWindow.GetVisualDescendants().OfType<CheckBox>().Single(box => Equals(box.Content, label));
        Click(settingsWindow, checkbox);
        Assert.True(preferences.ColorDiffLineNumbers);
        Assert.All(presenters, presenter => Assert.True(presenter.ColorLineNumbers));
        preferences.SetCanModify();
        preferences.Save();
        using var saved = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(TestApplication.DataDirectory, "preference.json")));
        Assert.True(saved.RootElement.GetProperty("ColorDiffLineNumbers").GetBoolean());
        Click(settingsWindow, checkbox);
        Assert.False(preferences.ColorDiffLineNumbers);
        Assert.All(presenters, presenter => Assert.False(presenter.ColorLineNumbers));
        settingsWindow.Close();
        diffWindow.Close();
    }

    private static SKColor[] CaptureLineColors(Window window, Views.CombinedTextDiffPresenter presenter)
    {
        var margin = presenter.TextArea.LeftMargins.OfType<Views.ThemedTextDiffPresenter.LineNumberMargin>().First();
        var view = presenter.TextArea.TextView;
        Assert.True(view.VisualLinesValid);
        var x = margin.TranslatePoint(new Point(2, 0), window)!.Value.X;
        using var frame = window.CaptureRenderedFrame()!;
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var bitmap = SKBitmap.Decode(stream)!;
        return view.VisualLines.Take(3).Select(line =>
        {
            var y = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.LineMiddle) - view.VerticalOffset;
            var point = view.TranslatePoint(new Point(0, y), window)!.Value;
            return bitmap.GetPixel((int)(x * window.RenderScaling), (int)(point.Y * window.RenderScaling));
        }).ToArray();
    }

    private static async Task WaitForAsync(Func<bool> predicate)
    {
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (!predicate() && timeout.Elapsed < TimeSpan.FromSeconds(15))
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(predicate(), "Timed out waiting for the Git refresh to complete.");
    }

    private static Window Show(Control content)
    {
        var window = new Window { Width = 900, Height = 600, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseMove(new Point(0, 0));
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
