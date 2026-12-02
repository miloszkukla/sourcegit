using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SourceGit.Models;
using SourceGit.ViewModels;
using Xunit;

namespace SourceGit.Tests;

[Trait("Category", "Headless")]
public class HistoryFilterTests
{
    [AvaloniaFact]
    public async Task HideMergeCommits_FiltersRealGitHistory_InBothHistoryModes()
    {
        using var fixture = new GitRepositoryFixture();
        fixture.RunGit("switch", "-c", "feature");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--allow-empty", "-m", "feature commit");
        fixture.RunGit("switch", "-");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--allow-empty", "-m", "main commit");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "merge", "--no-ff", "feature", "-m", "merge commit");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--allow-empty", "-m", "after merge");
        fixture.RunGit("tag", "feature-tag", "feature");
        var repo = fixture.Open();
        var histories = repo.Histories;
        await WaitForHistoryAsync(histories, () => histories.Commits.Any(c => c.Subject == "merge commit"));
        var mergeSha = histories.Commits.Single(c => c.Subject == "merge commit").SHA;
        var initialQuery = Assert.IsType<HistoryQuery>(histories.LatestQuery);
        Assert.Equal(repo.FullPath, initialQuery.WorkingDirectory);
        Assert.DoesNotContain("--no-merges", initialQuery.Arguments);
        Assert.NotNull(histories.Graph);

        histories.ToggleShowFlag(HistoryShowFlags.HideMergeCommits);
        await WaitForHistoryAsync(histories, () => histories.Commits.All(c => c.Subject != "merge commit"));
        Assert.Contains(histories.Commits, c => c.Subject == "main commit");
        Assert.Contains(histories.Commits, c => c.Subject == "feature commit");
        Assert.Contains(histories.Commits, c => c.Subject == "after merge");
        var filteredQuery = Assert.IsType<HistoryQuery>(histories.LatestQuery);
        Assert.Contains("--no-merges", filteredQuery.Arguments);
        var queryWindow = new Views.HistoryQuery { DataContext = filteredQuery };
        queryWindow.Show();
        Dispatcher.UIThread.RunJobs();
        var directoryBox = queryWindow.FindControl<TextBox>("DirectoryBox")!;
        var queryBox = queryWindow.FindControl<TextBox>("QueryBox")!;
        Assert.True(directoryBox.IsReadOnly);
        Assert.True(queryBox.IsReadOnly);
        Assert.Equal(repo.FullPath, directoryBox.Text);
        Assert.Equal(filteredQuery.Command, queryBox.Text);
        queryWindow.Close();
        Assert.NotNull(histories.Graph);
        Assert.Equal(histories.Commits.Count, histories.Graph.Dots.Count);
        var after = histories.Commits.Single(c => c.Subject == "after merge");
        var main = histories.Commits.Single(c => c.Subject == "main commit");
        var feature = histories.Commits.Single(c => c.Subject == "feature commit");
        Assert.Equal(new[] { mergeSha }, after.Parents);
        var graphParents = await new Commands.QueryGraphParents(fixture.Path).GetResultAsync(histories.Commits, false, CancellationToken.None);
        Assert.Equal(new[] { main.SHA, feature.SHA }, graphParents[after.SHA]);
        var afterDot = histories.Graph.Dots[histories.Commits.IndexOf(after)];
        Assert.Equal(2, histories.Graph.Paths.Count(path => path.Points[0] == afterDot.Center));
        histories.SubjectFilter = "after merge";
        Assert.NotNull(histories.Graph);
        Assert.Single(histories.Graph.Dots);
        Assert.Same(filteredQuery, histories.LatestQuery);
        histories.SubjectFilter = string.Empty;
        Assert.NotNull(histories.Graph);

        repo.SetTagFilterMode(new Tag { Name = "feature-tag" }, FilterMode.Included);
        await WaitForHistoryAsync(histories, () => histories.Commits.Any(c => c.Subject == "feature commit") && histories.Commits.All(c => c.Subject != "main commit"));
        Assert.Contains("refs/tags/feature-tag", histories.LatestQuery.Arguments);
        histories.FocusOnCurrentBranch = true;
        Assert.True(repo.FocusOnCurrentBranch);
        Assert.Empty(repo.UIStates.HistoryFilters);
        histories.ToggleShowFlag(HistoryShowFlags.FirstParentOnly);
        await WaitForHistoryAsync(histories, () => histories.Commits.All(c => c.Subject != "feature commit"));
        Assert.Contains("HEAD", histories.LatestQuery.Arguments);
        Assert.DoesNotContain("refs/tags/feature-tag", histories.LatestQuery.Arguments);
        Assert.DoesNotContain(histories.Commits, c => c.Subject == "merge commit");
        Assert.Contains(histories.Commits, c => c.Subject == "main commit");
        Assert.NotNull(histories.Graph);
        graphParents = await new Commands.QueryGraphParents(fixture.Path).GetResultAsync(histories.Commits, true, CancellationToken.None);
        Assert.Equal(new[] { main.SHA }, graphParents[after.SHA]);

        histories.ToggleShowFlag(HistoryShowFlags.HideMergeCommits);
        await WaitForHistoryAsync(histories, () => histories.Commits.Any(c => c.Subject == "merge commit"));
        Assert.NotNull(histories.Graph);

        repo.SetTagFilterMode(new Tag { Name = "feature-tag" }, FilterMode.Included);
        Assert.False(histories.FocusOnCurrentBranch);
        await WaitForHistoryAsync(histories, () => histories.Commits.Any(c => c.Subject == "feature commit") && histories.Commits.All(c => c.Subject != "main commit"));
    }

    [AvaloniaFact]
    public async Task GraphParents_ResolveNestedHiddenMerges_AndPreserveRealParents()
    {
        using var fixture = new GitRepositoryFixture();
        fixture.RunGit("switch", "-c", "first-feature");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--allow-empty", "-m", "first feature");
        fixture.RunGit("switch", "-");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--allow-empty", "-m", "main commit");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "merge", "--no-ff", "first-feature", "-m", "first merge");
        fixture.RunGit("switch", "-c", "second-feature");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--allow-empty", "-m", "second feature");
        fixture.RunGit("switch", "-");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "merge", "--no-ff", "second-feature", "-m", "second merge");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--allow-empty", "-m", "after merges");
        var repo = fixture.Open();
        var histories = repo.Histories;
        await WaitForHistoryAsync(histories, () => histories.Commits.Any(c => c.Subject == "second merge"));
        var secondMerge = histories.Commits.Single(c => c.Subject == "second merge").SHA;

        histories.ToggleShowFlag(HistoryShowFlags.HideMergeCommits);
        await WaitForHistoryAsync(histories, () => histories.Commits.All(c => c.Subject != "second merge"));
        var after = histories.Commits.Single(c => c.Subject == "after merges");
        var main = histories.Commits.Single(c => c.Subject == "main commit");
        var first = histories.Commits.Single(c => c.Subject == "first feature");
        var second = histories.Commits.Single(c => c.Subject == "second feature");
        var parents = await new Commands.QueryGraphParents(fixture.Path).GetResultAsync(histories.Commits, false, CancellationToken.None);
        Assert.Equal(new[] { main.SHA, first.SHA, second.SHA }, parents[after.SHA]);
        var firstParents = await new Commands.QueryGraphParents(fixture.Path).GetResultAsync([after, after], true, CancellationToken.None);
        Assert.Equal(new[] { main.SHA }, firstParents[after.SHA]);
        var missingParent = new string('0', 40);
        var boundary = new Commit { SHA = new string('1', 40), Parents = [missingParent] };
        var boundaryParents = await new Commands.QueryGraphParents(fixture.Path).GetResultAsync([boundary], false, CancellationToken.None);
        Assert.Equal(new[] { missingParent }, boundaryParents[boundary.SHA]);
        Assert.Equal(new[] { secondMerge }, after.Parents);
        Assert.NotNull(histories.Graph);
        var afterDot = histories.Graph.Dots[histories.Commits.IndexOf(after)];
        Assert.Equal(3, histories.Graph.Paths.Count(path => path.Points[0] == afterDot.Center));
    }

    [AvaloniaFact]
    public void FilterRow_CombinesColumns_ShowsGraph_AndRestoresHistory()
    {
        var root = Path.Combine(TestApplication.DataDirectory, "repository");
        Directory.CreateDirectory(root);
        var model = new Histories(new Repository(false, root, Path.Combine(root, ".git")));
        var first = new Commit { SHA = new string('a', 40), Subject = "First fix", Author = new User("Alice±alice@example.com"), AuthorTime = 1735689600, CommitterTime = 1735689600 };
        var second = new Commit { SHA = new string('b', 40), Subject = "Second fix", Author = new User("Bob±bob@example.com"), AuthorTime = 1704067200, CommitterTime = 1704067200 };
        model.Commits = [first, second];
        Assert.NotNull(model.Graph);
        model.IsAuthorColumnVisible = true;
        model.IsSHAColumnVisible = true;
        model.IsAuthorTimeColumnVisible = true;
        model.IsCommitTimeColumnVisible = true;
        var view = new Views.Histories { DataContext = model };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var toggle = view.GetVisualDescendants().OfType<ToggleButton>().Single(x => AutomationProperties.GetName(x) == "Filter");
        Click(window, toggle);
        var boxes = view.GetVisualDescendants().OfType<TextBox>().Where(x => x.IsVisible && AutomationProperties.GetName(x) is not null).ToArray();
        Assert.Equal(5, boxes.Length);
        var subject = boxes.Single(x => AutomationProperties.GetName(x) == "GRAPH & SUBJECT");
        var author = boxes.Single(x => AutomationProperties.GetName(x) == "AUTHOR");
        subject.Focus();
        window.KeyTextInput("FIX");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("FIX", model.SubjectFilter);
        Assert.Equal(2, model.Commits.Count);
        Assert.NotNull(model.Graph);
        Assert.Equal(2, model.Graph.Dots.Count);
        author.Focus();
        window.KeyTextInput("alice");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("alice", model.AuthorFilter);
        Assert.Equal(new[] { first }, model.Commits);
        model.IsAuthorColumnVisible = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(model.AuthorFilter);
        Assert.Equal(2, model.Commits.Count);
        Assert.NotNull(model.Graph);
        Assert.Equal(2, model.Graph.Dots.Count);
        Click(window, toggle);
        Assert.Empty(model.SubjectFilter);
        Assert.Empty(model.AuthorFilter);
        Assert.Equal(2, model.Commits.Count);
        Assert.NotNull(model.Graph);
        window.Close();
    }

    [AvaloniaFact]
    public void ColumnFilter_GraphConnectsVisibleCommitsThroughHiddenMerge()
    {
        var rootPath = Path.Combine(TestApplication.DataDirectory, "column-graph-repository");
        Directory.CreateDirectory(rootPath);
        var repo = new Repository(false, rootPath, Path.Combine(rootPath, ".git"));
        var model = new Histories(repo);
        var root = new Commit { SHA = "root", Subject = "keep root" };
        var left = new Commit { SHA = "left", Subject = "keep left", Parents = [root.SHA] };
        var right = new Commit { SHA = "right", Subject = "keep right", Parents = [root.SHA] };
        var merge = new Commit { SHA = "merge", Subject = "hidden merge", Parents = [left.SHA, right.SHA] };
        var after = new Commit { SHA = "after", Subject = "keep after", Parents = [merge.SHA] };
        model.Commits = [after, merge, left, right, root];

        model.SubjectFilter = "keep";

        Assert.Equal(new[] { after, left, right, root }, model.Commits);
        Assert.NotNull(model.Graph);
        Assert.Equal(4, model.Graph.Dots.Count);
        var afterDot = model.Graph.Dots[model.Commits.IndexOf(after)];
        Assert.Equal(2, model.Graph.Paths.Count(path => path.Points[0] == afterDot.Center));
        Assert.Equal(new[] { merge.SHA }, after.Parents);

        repo.UIStates.HistoryShowFlags = HistoryShowFlags.FirstParentOnly;
        model.SubjectFilter = string.Empty;
        model.SubjectFilter = "keep";
        Assert.NotNull(model.Graph);
        afterDot = model.Graph.Dots[model.Commits.IndexOf(after)];
        Assert.Single(model.Graph.Paths, path => path.Points[0] == afterDot.Center);

        repo.UIStates.HistoryShowFlags = HistoryShowFlags.HideMergeCommits;
        left.Subject = "hidden left";
        right.Subject = "hidden right";
        var mergeParents = new Dictionary<string, List<string>> { [after.SHA] = [left.SHA, right.SHA] };
        model.SetCommits([after, left, right, root], mergeParents, false, new HistoryQuery(rootPath, "log"));
        Assert.Equal(new[] { after, root }, model.Commits);
        Assert.NotNull(model.Graph);
        Assert.Equal(2, model.Graph.Dots.Count);
        afterDot = model.Graph.Dots[model.Commits.IndexOf(after)];
        Assert.Single(model.Graph.Paths, path => path.Points[0] == afterDot.Center);
        Assert.Equal(new[] { merge.SHA }, after.Parents);
    }

    [AvaloniaFact]
    public void HistoryGrid_ShowsCommitsLoadedAfterViewOpens_AndUpdatesWhenFiltered()
    {
        var root = Path.Combine(TestApplication.DataDirectory, "repository");
        Directory.CreateDirectory(root);
        var model = new Histories(new Repository(false, root, Path.Combine(root, ".git")));
        var view = new Views.Histories { DataContext = model };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var first = new Commit { SHA = new string('a', 40), Subject = "Loaded alpha" };
        var second = new Commit { SHA = new string('b', 40), Subject = "Loaded beta" };
        model.Commits = [first, second];
        Dispatcher.UIThread.RunJobs();
        var grid = view.FindControl<Views.HistoriesCommitList>("CommitListContainer")!;
        Assert.Equal(2, grid.ItemsSource!.Cast<Commit>().Count());
        Assert.Contains(view.GetVisualDescendants().OfType<Views.CommitSubjectPresenter>(), x => x.Subject == "Loaded alpha");
        Assert.Contains(view.GetVisualDescendants().OfType<Views.CommitSubjectPresenter>(), x => x.Subject == "Loaded beta");
        model.SubjectFilter = "alpha";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new[] { first }, grid.ItemsSource!.Cast<Commit>());
        Assert.Contains(view.GetVisualDescendants().OfType<Views.CommitSubjectPresenter>(), x => x.IsVisible && x.Subject == "Loaded alpha");
        model.SubjectFilter = "";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, grid.ItemsSource!.Cast<Commit>().Count());
        Assert.Contains(view.GetVisualDescendants().OfType<Views.CommitSubjectPresenter>(), x => x.IsVisible && x.Subject == "Loaded beta");
        window.Close();
    }

    [AvaloniaFact]
    public void FilterColumns_ApplyShaAndBothDisplayedDates_AndRefreshSource()
    {
        var root = Path.Combine(TestApplication.DataDirectory, "repository");
        Directory.CreateDirectory(root);
        var model = new Histories(new Repository(false, root, Path.Combine(root, ".git")));
        var first = new Commit { SHA = new string('a', 40), Subject = "First", Author = new User("Alice±alice@example.com"), AuthorTime = 1735689600, CommitterTime = 1704067200 };
        var second = new Commit { SHA = new string('b', 40), Subject = "Second", Author = new User("Bob±bob@example.com"), AuthorTime = 1704067200, CommitterTime = 1735689600 };
        model.Commits = [first, second];
        model.SHAFilter = "AAA";
        Assert.Equal(new[] { first }, model.Commits);
        model.SHAFilter = "";
        model.AuthorTimeFilter = DateTimeFormat.Format(first.AuthorTime)[..4];
        model.CommitTimeFilter = DateTimeFormat.Format(first.CommitterTime)[..4];
        Assert.Equal(new[] { first }, model.Commits);
        model.Commits = [second];
        Assert.Empty(model.Commits);
        model.AuthorTimeFilter = "";
        model.CommitTimeFilter = "";
        Assert.Equal(new[] { second }, model.Commits);
    }

    [AvaloniaFact]
    public void HistoryFilters_MatchBranchLabelsAndRelativeDates_AndRequireAllColumns()
    {
        Preferences.Instance.DisplayTimeAsPeriodInHistories = true;
        var root = Path.Combine(TestApplication.DataDirectory, "history-filter-partitions");
        Directory.CreateDirectory(root);
        var model = new Histories(new Repository(false, root, Path.Combine(root, ".git")));
        var lastYear = (ulong)DateTimeOffset.Now.AddYears(-1).ToUnixTimeSeconds();
        var old = (ulong)DateTimeOffset.Now.AddYears(-3).ToUnixTimeSeconds();
        var first = new Commit { SHA = new string('a', 40), Subject = "Refactor", Author = new User("Alice±alice@example.com"), AuthorTime = lastYear };
        first.Decorators.Add(new SourceGit.Models.Decorator { Type = DecoratorType.LocalBranchHead, Name = "feature/payment" });
        var second = new Commit { SHA = new string('b', 40), Subject = "Other", Author = new User("Bob±bob@example.com"), AuthorTime = old };
        model.Commits = [first, second];

        model.SubjectFilter = "  FEATURE/PAY  ";
        Assert.Equal(new[] { first }, model.Commits);
        model.AuthorFilter = "bob";
        Assert.Empty(model.Commits);
        model.AuthorFilter = "ALICE";
        Assert.Equal(new[] { first }, model.Commits);
        model.SubjectFilter = "";
        model.AuthorFilter = "";
        model.AuthorTimeFilter = App.Text("Period.LastYear").ToUpperInvariant();
        Assert.Equal(new[] { first }, model.Commits);
        model.AuthorTimeFilter = "";
        Assert.Equal(2, model.Commits.Count);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void HistoryDetails_MaximizeAndRestore_PreservesSplit(bool useColumns)
    {
        Preferences.Instance.UseTwoColumnsLayoutInHistories = useColumns;
        var root = Path.Combine(TestApplication.DataDirectory, "repository");
        Directory.CreateDirectory(root);
        var model = new Histories(new Repository(false, root, Path.Combine(root, ".git")))
        {
            TopArea = new GridLength(300), BottomArea = new GridLength(250),
            LeftArea = new GridLength(350), RightArea = new GridLength(450),
        };
        var view = new Views.Histories { DataContext = model, IsDetailsPanelExpanded = true };
        var window = new Window { Width = 1200, Height = 800, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var layout = view.GetVisualDescendants().OfType<Views.HistoriesLayout>().Single();
        var top = layout.Children[0];
        var splitter = layout.Children[1];
        var detail = layout.Children[2];
        var beforeFirst = useColumns ? layout.ColumnDefinitions[0].Width : layout.RowDefinitions[0].Height;
        var beforeLast = useColumns ? layout.ColumnDefinitions[2].Width : layout.RowDefinitions[2].Height;
        var toggle = view.GetVisualDescendants().OfType<ToggleButton>().Single(x => AutomationProperties.GetName(x) == "Maximize details");
        var icons = toggle.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().ToArray();
        Assert.Equal(2, icons.Length);
        Assert.True(icons[0].IsVisible);
        Assert.NotNull(icons[0].Data);
        Assert.False(icons[1].IsVisible);
        Assert.NotNull(icons[1].Data);
        Click(window, toggle);
        Assert.True(model.IsMaximizeDetails);
        Assert.False(top.IsVisible);
        Assert.False(splitter.IsVisible);
        Assert.Equal("Restore details", ToolTip.GetTip(toggle));
        Assert.Equal("Restore details", AutomationProperties.GetName(toggle));
        Assert.False(icons[0].IsVisible);
        Assert.True(icons[1].IsVisible);
        Assert.InRange(useColumns ? detail.Bounds.Width : detail.Bounds.Height,
                       (useColumns ? layout.Bounds.Width : layout.Bounds.Height) - 1,
                       (useColumns ? layout.Bounds.Width : layout.Bounds.Height) + 1);
        Click(window, toggle);
        Assert.False(model.IsMaximizeDetails);
        Assert.True(top.IsVisible);
        Assert.True(splitter.IsVisible);
        Assert.Equal(beforeFirst, useColumns ? layout.ColumnDefinitions[0].Width : layout.RowDefinitions[0].Height);
        Assert.Equal(beforeLast, useColumns ? layout.ColumnDefinitions[2].Width : layout.RowDefinitions[2].Height);
        Assert.Equal("Maximize details", ToolTip.GetTip(toggle));
        window.Close();
    }

    [AvaloniaFact]
    public void HistoryDetails_MaximizeFromCollapsedAndCollapseFromMaximized()
    {
        Preferences.Instance.UseTwoColumnsLayoutInHistories = false;
        var root = Path.Combine(TestApplication.DataDirectory, "repository");
        Directory.CreateDirectory(root);
        var model = new Histories(new Repository(false, root, Path.Combine(root, ".git")));
        model.IsCollapseDetails = true;
        model.IsMaximizeDetails = true;
        Assert.True(model.IsMaximizeDetails);
        Assert.False(model.IsCollapseDetails);
        model.IsCollapseDetails = true;
        Assert.True(model.IsCollapseDetails);
        Assert.False(model.IsMaximizeDetails);
        Preferences.Instance.UseTwoColumnsLayoutInHistories = true;
        model.IsMaximizeDetails = true;
        Assert.False(model.IsCollapseDetails);
        Preferences.Instance.UseTwoColumnsLayoutInHistories = false;
        Assert.True(model.IsMaximizeDetails);
    }

    private static async Task WaitForHistoryAsync(Histories histories, Func<bool> predicate)
    {
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while ((histories.IsLoading || !predicate()) && timeout.Elapsed < TimeSpan.FromSeconds(15))
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.False(histories.IsLoading);
        Assert.True(predicate(), "Timed out waiting for the Git history to refresh.");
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
