using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SourceGit.ViewModels;
using Xunit;

namespace SourceGit.Tests;

[Trait("Category", "Headless")]
public class SidebarToolbarTests
{
    [AvaloniaFact]
    public void Toolbar_ControlsOuterAndViewSpecificPanes_AcrossAllViews()
    {
        var layout = new LayoutInfo { RepositorySidebarWidth = 250, WorkingCopyLeftWidth = new GridLength(340), StashesLeftWidth = new GridLength(330) };
        Preferences.Instance.Layout = layout;
        Preferences.Instance.UseTwoColumnsLayoutInHistories = true;
        using var fixture = new GitRepositoryFixture();
        var repo = fixture.Open();
        repo.SelectedViewIndex = 0;
        var page = new LauncherPage(new RepositoryNode(), repo);
        var view = new Views.LauncherPage { DataContext = page };
        var window = new Window { Width = 1400, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var repositoryView = view.GetVisualDescendants().OfType<Views.Repository>().Single();
        var toolbar = view.GetVisualDescendants().OfType<Views.RepositoryToolbar>().Single();
        var historySidebar = FindToggle(toolbar, "Hide Sidebar");
        Assert.True(repositoryView.IsNormalSidebarVisible);
        var history = FindToggle(toolbar, "Hide commit list");
        Assert.True(history.IsEnabled);
        var historyIcon = history.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single();
        Assert.Same(Application.Current!.FindResource("Icons.SplitSidebar.Expanded"), historyIcon.Data);
        Click(window, history);
        Assert.True(repo.Histories.IsMaximizeDetails);
        Assert.Same(Application.Current!.FindResource("Icons.SplitSidebar.Collapsed"), historyIcon.Data);
        Assert.Equal("Show commit list", AutomationProperties.GetName(history));
        Click(window, history);
        Assert.False(repo.Histories.IsMaximizeDetails);
        Preferences.Instance.UseTwoColumnsLayoutInHistories = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(history.IsEnabled);
        Assert.Equal(0.35, historyIcon.Opacity);
        Preferences.Instance.UseTwoColumnsLayoutInHistories = true;
        Click(window, historySidebar);
        Assert.True(layout.IsSidebarCollapsedInHistories);
        Assert.False(repositoryView.IsNormalSidebarVisible);
        repo.SelectedViewIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.True(repositoryView.IsNormalSidebarVisible);
        var changesSidebar = FindToggle(toolbar, "Hide Sidebar");
        Click(window, changesSidebar);
        Assert.True(layout.IsSidebarCollapsedInLocalChanges);
        Assert.False(repositoryView.IsNormalSidebarVisible);
        var changes = FindToggle(toolbar, "Hide staged and unstaged changes");
        var changesView = view.GetVisualDescendants().OfType<Views.WorkingCopy>().Single();
        var changesPane = changesView.FindControl<Grid>("ChangesPanelGrid")!;
        var initialChangesWidth = layout.WorkingCopyLeftWidth;
        Assert.True(changesPane.IsVisible);
        Click(window, changes);
        Assert.False(changesPane.IsVisible);
        Assert.True(layout.IsWorkingCopyPaneCollapsed);
        Assert.Equal(initialChangesWidth, layout.WorkingCopyLeftWidth);
        Assert.Equal("Show staged and unstaged changes", AutomationProperties.GetName(changes));
        repo.SelectedViewIndex = 2;
        Dispatcher.UIThread.RunJobs();
        Assert.True(repositoryView.IsNormalSidebarVisible);
        var stashesSidebar = FindToggle(toolbar, "Hide Sidebar");
        Click(window, stashesSidebar);
        Assert.True(layout.IsSidebarCollapsedInStashes);
        Assert.False(repositoryView.IsNormalSidebarVisible);
        var stashes = FindToggle(toolbar, "Hide stashes and changes");
        var stashesView = view.GetVisualDescendants().OfType<Views.StashesPage>().Single();
        var stashPane = stashesView.FindControl<Grid>("StashesPanelGrid")!;
        var initialStashWidth = layout.StashesLeftWidth;
        Assert.True(stashPane.IsVisible);
        Click(window, stashes);
        Assert.False(stashPane.IsVisible);
        Assert.True(layout.IsStashesPaneCollapsed);
        Assert.Equal(initialStashWidth, layout.StashesLeftWidth);
        Click(window, stashes);
        Assert.True(stashPane.IsVisible);
        Assert.Equal(initialStashWidth, layout.StashesLeftWidth);
        repo.SelectedViewIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.True(layout.IsWorkingCopyPaneCollapsed);
        Assert.True(layout.IsSidebarCollapsedInLocalChanges);
        Assert.False(repositoryView.IsNormalSidebarVisible);
        Click(window, changes);
        Assert.True(changesPane.IsVisible);
        Assert.Equal(initialChangesWidth, layout.WorkingCopyLeftWidth);
        Click(window, changesSidebar);
        Assert.True(repositoryView.IsNormalSidebarVisible);
        repo.SelectedViewIndex = 0;
        Dispatcher.UIThread.RunJobs();
        Assert.False(repositoryView.IsNormalSidebarVisible);
        repo.Histories.IsSearchingCommits = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(repositoryView.IsCommitSearchPanelVisible);
        Assert.False(repositoryView.IsNormalSidebarVisible);
        Assert.True(repositoryView.SidebarWidth.Value > 0);
        Assert.False(historySidebar.IsEnabled);
        Assert.Equal(0.35, historySidebar.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single().Opacity);
        Click(window, historySidebar);
        Assert.True(layout.IsSidebarCollapsedInHistories);
        repo.Histories.IsSearchingCommits = false;
        Dispatcher.UIThread.RunJobs();
        Assert.True(historySidebar.IsEnabled);
        Assert.False(repositoryView.IsNormalSidebarVisible);
        Assert.Equal(0, repositoryView.SidebarWidth.Value);
        Click(window, historySidebar);
        Assert.True(repositoryView.IsNormalSidebarVisible);
        repo.Histories.IsSearchingCommits = true;
        Dispatcher.UIThread.RunJobs();
        Assert.False(historySidebar.IsEnabled);
        Click(window, historySidebar);
        Assert.False(layout.IsSidebarCollapsedInHistories);
        repo.Histories.IsSearchingCommits = false;
        Dispatcher.UIThread.RunJobs();
        Assert.True(historySidebar.IsEnabled);
        Assert.True(repositoryView.IsNormalSidebarVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void BranchSidebar_ResizingEachViewAndSearch_PreservesIndependentWidths()
    {
        var layout = new LayoutInfo { RepositorySidebarWidth = 250, RepositorySearchCommitWidth = 260 };
        Preferences.Instance.Layout = layout;
        using var fixture = new GitRepositoryFixture();
        var repo = fixture.Open();
        repo.SelectedViewIndex = 0;
        var page = new LauncherPage(new RepositoryNode(), repo);
        var view = new Views.LauncherPage { DataContext = page };
        var window = new Window { Width = 1500, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var repositoryView = view.GetVisualDescendants().OfType<Views.Repository>().Single();
        var splitter = repositoryView.FindControl<GridSplitter>("RepositorySidebarSplitter")!;
        Drag(window, splitter, 40);
        var historyWidth = layout.RepositorySidebarWidth;
        Assert.InRange(historyWidth, 288, 292);
        repo.SelectedViewIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.InRange(repositoryView.SidebarWidth.Value, historyWidth - 1, historyWidth + 1);
        Drag(window, splitter, -30);
        var changesWidth = layout.RepositoryWorkingCopySidebarWidth!.Value;
        Assert.InRange(changesWidth, 258, 262);
        Assert.Equal(historyWidth, layout.RepositorySidebarWidth);
        repo.SelectedViewIndex = 2;
        Dispatcher.UIThread.RunJobs();
        Assert.InRange(repositoryView.SidebarWidth.Value, historyWidth - 1, historyWidth + 1);
        Drag(window, splitter, 35);
        var stashesWidth = layout.RepositoryStashesSidebarWidth!.Value;
        Assert.InRange(stashesWidth, 323, 327);
        Assert.Equal(historyWidth, layout.RepositorySidebarWidth);
        Assert.Equal(changesWidth, layout.RepositoryWorkingCopySidebarWidth);
        repo.SelectedViewIndex = 0;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(historyWidth, repositoryView.SidebarWidth.Value);
        repo.Histories.IsSearchingCommits = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(260, repositoryView.SidebarWidth.Value);
        Drag(window, splitter, 20);
        Assert.InRange(layout.RepositorySearchCommitWidth, 278, 282);
        repo.Histories.IsSearchingCommits = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(historyWidth, repositoryView.SidebarWidth.Value);
        repo.SelectedViewIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(changesWidth, repositoryView.SidebarWidth.Value);
        repo.SelectedViewIndex = 2;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(stashesWidth, repositoryView.SidebarWidth.Value);
        repo.SelectedViewIndex = 0;
        Dispatcher.UIThread.RunJobs();
        var toolbar = view.GetVisualDescendants().OfType<Views.RepositoryToolbar>().Single();
        var historySidebar = FindToggle(toolbar, "Hide Sidebar");
        Click(window, historySidebar);
        Assert.Equal(0, repositoryView.SidebarWidth.Value);
        repo.SelectedViewIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(changesWidth, repositoryView.SidebarWidth.Value);
        repo.SelectedViewIndex = 0;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, repositoryView.SidebarWidth.Value);
        Click(window, historySidebar);
        Assert.Equal(historyWidth, repositoryView.SidebarWidth.Value);
        var options = new JsonSerializerOptions();
        options.Converters.Add(new GridLengthConverter());
        var restored = JsonSerializer.Deserialize<LayoutInfo>(JsonSerializer.Serialize(layout, options), options)!;
        Assert.Equal(historyWidth, restored.RepositorySidebarWidth);
        Assert.Equal(changesWidth, restored.RepositoryWorkingCopySidebarWidth);
        Assert.Equal(stashesWidth, restored.RepositoryStashesSidebarWidth);
        window.Close();
    }

    [AvaloniaFact]
    public void GitFixture_CreatesRealRepositoryAndRemovesItsOwnFiles()
    {
        string path;
        using (var fixture = new GitRepositoryFixture())
        {
            path = fixture.Path;
            Assert.True(Directory.Exists(Path.Combine(path, ".git")));
            File.WriteAllText(Path.Combine(path, "changed.txt"), "fixture change");
            var repo = fixture.Open();
            Assert.Equal(path.Replace('\\', '/'), repo.FullPath);
        }

        Assert.False(Directory.Exists(path));
    }

    [AvaloniaFact]
    public void SidebarSettings_DeserializeExistingPreferenceAndPersistPaneStates()
    {
        var saved = JsonSerializer.Deserialize<LayoutInfo>("{\"IsSidebarCollapsedInLocalChanges\":true,\"IsWorkingCopyPaneCollapsed\":true,\"IsStashesPaneCollapsed\":true}")!;
        Assert.True(saved.IsSidebarCollapsedInLocalChanges);
        Assert.False(saved.IsSidebarCollapsedInHistories);
        Assert.False(saved.IsSidebarCollapsedInStashes);
        Assert.True(saved.IsWorkingCopyPaneCollapsed);
        Assert.True(saved.IsStashesPaneCollapsed);
        var options = new JsonSerializerOptions();
        options.Converters.Add(new GridLengthConverter());
        var restored = JsonSerializer.Deserialize<LayoutInfo>(JsonSerializer.Serialize(saved, options), options)!;
        Assert.True(restored.IsSidebarCollapsedInLocalChanges);
        Assert.False(restored.IsSidebarCollapsedInHistories);
        Assert.False(restored.IsSidebarCollapsedInStashes);
        Assert.True(restored.IsWorkingCopyPaneCollapsed);
        Assert.True(restored.IsStashesPaneCollapsed);
    }

    [AvaloniaFact]
    public void SidebarSettings_SaveActualPreferencesWithIndependentVisibilityAndWidths()
    {
        var preferences = Preferences.Instance;
        preferences.Layout = new LayoutInfo
        {
            IsSidebarCollapsedInHistories = true,
            IsSidebarCollapsedInLocalChanges = false,
            IsSidebarCollapsedInStashes = true,
            IsWorkingCopyPaneCollapsed = true,
            IsStashesPaneCollapsed = false,
            RepositorySidebarWidth = 234,
            RepositoryWorkingCopySidebarWidth = 345,
            RepositoryStashesSidebarWidth = 456,
        };
        preferences.SetCanModify();
        preferences.Save();
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestApplication.DataDirectory, "preference.json")));
        var layout = document.RootElement.GetProperty("Layout");
        Assert.True(layout.GetProperty("IsSidebarCollapsedInHistories").GetBoolean());
        Assert.False(layout.GetProperty("IsSidebarCollapsedInLocalChanges").GetBoolean());
        Assert.True(layout.GetProperty("IsSidebarCollapsedInStashes").GetBoolean());
        Assert.True(layout.GetProperty("IsWorkingCopyPaneCollapsed").GetBoolean());
        Assert.False(layout.GetProperty("IsStashesPaneCollapsed").GetBoolean());
        Assert.Equal(234, layout.GetProperty("RepositorySidebarWidth").GetDouble());
        Assert.Equal(345, layout.GetProperty("RepositoryWorkingCopySidebarWidth").GetDouble());
        Assert.Equal(456, layout.GetProperty("RepositoryStashesSidebarWidth").GetDouble());
        var options = new JsonSerializerOptions();
        options.Converters.Add(new GridLengthConverter());
        var restored = JsonSerializer.Deserialize<LayoutInfo>(layout.GetRawText(), options)!;
        Assert.True(restored.IsSidebarCollapsedInHistories);
        Assert.False(restored.IsSidebarCollapsedInLocalChanges);
        Assert.True(restored.IsSidebarCollapsedInStashes);
        Assert.Equal(234, restored.RepositorySidebarWidth);
        Assert.Equal(345, restored.RepositoryWorkingCopySidebarWidth);
        Assert.Equal(456, restored.RepositoryStashesSidebarWidth);
    }

    private static ToggleButton FindToggle(Control view, string name) => view.GetVisualDescendants().OfType<ToggleButton>().Single(x => x.IsVisible && AutomationProperties.GetName(x) == name);

    private static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseMove(new Point(0, 0));
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Drag(Window window, Control control, double delta)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseMove(new Point(point.X + delta, point.Y));
        window.MouseUp(new Point(point.X + delta, point.Y), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

}
