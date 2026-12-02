using System.Text.Json;

using Avalonia;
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
public class WorkingCopyViewTests
{
    [AvaloniaFact]
    public void CommitPanel_SavePreferences_PersistsCollapsedStateAndExpandedHeight()
    {
        var preferences = Preferences.Instance;
        preferences.Layout = new LayoutInfo { WorkingCopyCommitHeight = new GridLength(223) };
        preferences.Layout.IsWorkingCopyCommitPaneCollapsed = true;
        preferences.Layout.VisibleWorkingCopyCommitHeight = new GridLength(0);
        preferences.SetCanModify();

        preferences.Save();

        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestApplication.DataDirectory, "preference.json")));
        var layout = document.RootElement.GetProperty("Layout");
        Assert.True(layout.GetProperty("IsWorkingCopyCommitPaneCollapsed").GetBoolean());
        Assert.Equal(223, layout.GetProperty("WorkingCopyCommitHeight").GetDouble());
        Assert.False(layout.TryGetProperty("VisibleWorkingCopyCommitHeight", out _));

        var options = new JsonSerializerOptions();
        options.Converters.Add(new GridLengthConverter());
        var restored = JsonSerializer.Deserialize<LayoutInfo>(layout.GetRawText(), options)!;
        Assert.True(restored.IsWorkingCopyCommitPaneCollapsed);
        restored.IsWorkingCopyCommitPaneCollapsed = false;
        Assert.Equal(223, restored.VisibleWorkingCopyCommitHeight.Value);
    }

    [AvaloniaFact]
    public void CommitPanel_CollapseAndExpand_PreservesMessageAndHeight()
    {
        var preferences = Preferences.Instance;
        preferences.Layout = new LayoutInfo { WorkingCopyCommitHeight = new GridLength(220) };
        var model = CreateWorkingCopy();
        model.CommitMessage = "Subject\n\nBody";
        var view = new Views.WorkingCopy { DataContext = model };
        var window = Show(view);
        var panel = view.GetVisualDescendants().OfType<Views.CommitMessageToolBox>().Single();
        var toggle = view.GetVisualDescendants().OfType<ToggleButton>().Single(button => button.Classes.Contains("commit_pane_toggle"));
        var splitter = view.GetVisualDescendants().OfType<GridSplitter>().Single(control => Grid.GetRow(control) == 1);

        Assert.True(panel.IsVisible);
        Assert.Equal("Subject\n\nBody", panel.CommitMessage);
        DragUp(window, splitter, 50);
        var resizedHeight = preferences.Layout.WorkingCopyCommitHeight.Value;
        Assert.InRange(resizedHeight, 265, 275);
        Click(window, toggle);

        Assert.True(preferences.Layout.IsWorkingCopyCommitPaneCollapsed);
        Assert.False(panel.IsVisible);
        Assert.Equal("Subject\n\nBody", model.CommitMessage);
        Assert.Equal(0, preferences.Layout.VisibleWorkingCopyCommitHeight.Value);

        Click(window, toggle);

        Assert.False(preferences.Layout.IsWorkingCopyCommitPaneCollapsed);
        Assert.True(panel.IsVisible);
        Assert.Equal("Subject\n\nBody", panel.CommitMessage);
        Assert.Equal(resizedHeight, preferences.Layout.VisibleWorkingCopyCommitHeight.Value);
        window.Close();
    }

    [AvaloniaFact]
    public void ChangePanels_FoldIndependentlyAndRestoreTheSplitter()
    {
        Preferences.Instance.Layout = new LayoutInfo();
        var view = new Views.WorkingCopy { DataContext = CreateWorkingCopy() };
        var window = Show(view);
        var unstaged = view.FindControl<ToggleButton>("UnstagedExpander")!;
        var staged = view.FindControl<ToggleButton>("StagedExpander")!;
        var grid = view.FindControl<Grid>("ChangesPanelGrid")!;
        var splitter = view.FindControl<GridSplitter>("ChangesPanelSplitter")!;
        var unstagedList = view.FindControl<Views.ChangeCollectionView>("UnstagedChangesView")!;
        var stagedList = view.FindControl<Views.ChangeCollectionView>("StagedChangesView")!;
        var initialHeight = grid.RowDefinitions[1].ActualHeight;
        DragUp(window, splitter, 50);
        Assert.InRange(grid.RowDefinitions[1].ActualHeight, initialHeight - 55, initialHeight - 45);
        var unstagedHeight = grid.RowDefinitions[1].Height;
        var stagedHeight = grid.RowDefinitions[3].Height;

        Click(window, unstaged);
        Assert.False(unstaged.IsChecked);
        Assert.True(staged.IsChecked);
        Assert.Equal(28, grid.RowDefinitions[1].Height.Value);
        Assert.False(splitter.IsVisible);
        Assert.False(unstagedList.IsVisible);
        Assert.True(stagedList.IsVisible);

        Click(window, staged);
        Assert.False(staged.IsChecked);
        Assert.Equal(27, grid.RowDefinitions[3].Height.Value);
        Assert.False(splitter.IsVisible);
        Assert.False(stagedList.IsVisible);

        Click(window, unstaged);
        Assert.True(unstaged.IsChecked);
        Assert.False(staged.IsChecked);
        Assert.False(splitter.IsVisible);

        Click(window, staged);
        Assert.True(staged.IsChecked);
        Assert.True(splitter.IsVisible);
        Assert.True(unstagedList.IsVisible);
        Assert.True(stagedList.IsVisible);
        Assert.Equal(unstagedHeight, grid.RowDefinitions[1].Height);
        Assert.Equal(stagedHeight, grid.RowDefinitions[3].Height);
        window.Close();
    }

    [AvaloniaFact]
    public void StashPanels_FoldIndependentlyAndRestoreTheSplitter()
    {
        Preferences.Instance.Layout = new LayoutInfo();
        var model = new ViewModels.StashesPage(CreateWorkingCopy().Repository);
        var view = new Views.StashesPage { DataContext = model };
        var window = Show(view);
        var stashes = view.FindControl<ToggleButton>("StashesExpander")!;
        var changes = view.FindControl<ToggleButton>("ChangesExpander")!;
        var grid = view.FindControl<Grid>("StashesPanelGrid")!;
        var splitter = view.FindControl<GridSplitter>("PanelSplitter")!;
        var initialHeight = grid.RowDefinitions[2].ActualHeight;
        DragUp(window, splitter, 50);
        Assert.InRange(grid.RowDefinitions[2].ActualHeight, initialHeight - 55, initialHeight - 45);
        var stashesHeight = grid.RowDefinitions[2].Height;
        var changesHeight = grid.RowDefinitions[4].Height;

        Click(window, stashes);
        Assert.False(stashes.IsChecked);
        Assert.True(changes.IsChecked);
        Assert.Equal(0, grid.RowDefinitions[1].Height.Value);
        Assert.Equal(0, grid.RowDefinitions[2].Height.Value);
        Assert.False(splitter.IsVisible);

        Click(window, changes);
        Assert.False(changes.IsChecked);
        Assert.Equal(0, grid.RowDefinitions[4].Height.Value);
        Assert.False(splitter.IsVisible);

        Click(window, stashes);
        Assert.True(stashes.IsChecked);
        Assert.False(changes.IsChecked);
        Assert.False(splitter.IsVisible);

        Click(window, changes);
        Assert.True(changes.IsChecked);
        Assert.Equal(36, grid.RowDefinitions[1].Height.Value);
        Assert.Equal(stashesHeight, grid.RowDefinitions[2].Height);
        Assert.Equal(changesHeight, grid.RowDefinitions[4].Height);
        Assert.True(splitter.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void CommitMessageGuide_FollowsPreferenceWhileEditorIsOpen()
    {
        var preferences = Preferences.Instance;
        preferences.ShowCommitMessageBodyGuide = true;
        var toolbox = new Views.CommitMessageToolBox();
        var window = Show(toolbox);
        var editor = toolbox.FindControl<Views.CommitMessageTextBox>("Editor")!;

        Assert.True(editor.ShowBodyGuide);
        preferences.ShowCommitMessageBodyGuide = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(editor.ShowBodyGuide);
        preferences.ShowCommitMessageBodyGuide = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(editor.ShowBodyGuide);
        window.Close();
    }

    [AvaloniaFact]
    public void PreferencesGuideCheckbox_UpdatesTheCommitEditor()
    {
        var preferences = Preferences.Instance;
        preferences.ShowCommitMessageBodyGuide = true;
        var toolbox = new Views.CommitMessageToolBox();
        var editorWindow = Show(toolbox);
        var editor = toolbox.FindControl<Views.CommitMessageTextBox>("Editor")!;
        var preferencesWindow = new Views.Preferences();
        preferencesWindow.Show();
        Dispatcher.UIThread.RunJobs();
        var label = App.Text("Preferences.General.ShowCommitMessageBodyGuide");
        var checkbox = preferencesWindow.GetVisualDescendants().OfType<CheckBox>().Single(box => Equals(box.Content, label));

        Assert.True(checkbox.IsChecked);
        Assert.True(editor.ShowBodyGuide);
        Click(preferencesWindow, checkbox);

        Assert.False(preferences.ShowCommitMessageBodyGuide);
        Assert.False(editor.ShowBodyGuide);
        Click(preferencesWindow, checkbox);
        Assert.True(preferences.ShowCommitMessageBodyGuide);
        Assert.True(editor.ShowBodyGuide);

        preferencesWindow.Close();
        editorWindow.Close();
    }

    [AvaloniaFact]
    public void ChangesLoadingIndicator_FollowsWorkingCopyLoadingState()
    {
        Preferences.Instance.Layout = new LayoutInfo();
        var model = CreateWorkingCopy();
        var view = new Views.WorkingCopy { DataContext = model };
        var window = Show(view);
        var indicator = view.GetVisualDescendants().OfType<Views.LoadingIcon>().Single(icon => icon.Width == 48 && icon.Height == 48);

        Assert.False(indicator.IsVisible);
        model.IsLoading = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(indicator.IsVisible);
        model.IsLoading = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(indicator.IsVisible);
        window.Close();
    }

    private static WorkingCopy CreateWorkingCopy()
    {
        var root = Path.Combine(TestApplication.DataDirectory, "repository");
        Directory.CreateDirectory(root);
        return new WorkingCopy(new Repository(false, root, Path.Combine(root, ".git")));
    }

    private static Window Show(Control content)
    {
        var window = new Window { Width = 1200, Height = 800, Content = content };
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

    private static void DragUp(Window window, Control control, double distance)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseMove(new Point(point.X, point.Y - distance));
        window.MouseUp(new Point(point.X, point.Y - distance), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
