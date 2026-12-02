using System.Diagnostics;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SourceGit.Models;
using Xunit;

namespace SourceGit.Tests;

[Trait("Category", "Headless")]
public class GitProcessMonitorTests
{
    [AvaloniaFact]
    public async Task RecordsDirectGitLaunches_AndShowsOriginAndCommand()
    {
        using var fixture = new GitRepositoryFixture();
        File.WriteAllText(Path.Combine(fixture.Path, "tracked.txt"), "example content");
        fixture.RunGit("add", "tracked.txt");
        fixture.RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "-m", "add file");
        GitProcessMonitor.Clear();

        var query = new Commands.QueryCommits(fixture.Path, "-1 HEAD") { Purpose = GitCommandPurpose.History };
        var commits = await query.GetResultAsync();
        Assert.Single(commits);
        using var content = await Commands.QueryFileContent.RunAsync(fixture.Path, "HEAD", "tracked.txt");
        using var reader = new StreamReader(content, Encoding.UTF8);
        Assert.Equal("example content", await reader.ReadToEndAsync());

        var entries = GitProcessMonitor.Snapshot();
        var history = Assert.Single(entries, x => x.Origin == typeof(Commands.QueryCommits) && x.WorkingDirectory == fixture.Path);
        Assert.Equal(GitCommandPurpose.History, history.Purpose);
        Assert.True(history.ProcessId > 0);
        Assert.Contains("-1 HEAD", history.Arguments);
        Assert.Single(entries, x => x.Origin == typeof(Commands.QueryFileContent) && x.WorkingDirectory == fixture.Path);

        var window = new Views.GitActivity();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var list = window.FindControl<ListBox>("ProcessList")!;
        var selected = list.ItemsSource!.Cast<GitProcessEntry>().Single(x => x.Sequence == history.Sequence);
        list.SelectedItem = selected;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(history.WorkingDirectory, window.FindControl<TextBox>("DirectoryBox")!.Text);
        Assert.Equal(history.Command, window.FindControl<TextBox>("CommandBox")!.Text);

        Assert.NotNull(await new Commands.QuerySingleCommit(fixture.Path, "HEAD").GetResultAsync());
        var timeout = Stopwatch.StartNew();
        while (!list.ItemsSource!.Cast<GitProcessEntry>().Any(x => x.Origin == typeof(Commands.QuerySingleCommit)) && timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }
        Assert.Contains(list.ItemsSource!.Cast<GitProcessEntry>(), x => x.Origin == typeof(Commands.QuerySingleCommit));
        Assert.Equal(history.Sequence, Assert.IsType<GitProcessEntry>(list.SelectedItem).Sequence);
        window.FindControl<Button>("ClearButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.DoesNotContain(GitProcessMonitor.Snapshot(), x => x.Sequence == history.Sequence);
        window.Close();
    }

    [AvaloniaFact]
    public void FailedStart_IsNotRecordedAsALaunchedProcess()
    {
        GitProcessMonitor.Clear();
        var start = new ProcessStartInfo { FileName = Path.Combine(TestApplication.DataDirectory, "missing-git-executable"), UseShellExecute = false };

        Assert.ThrowsAny<Exception>(() => GitProcessMonitor.Start(start, typeof(GitProcessMonitorTests)));
        Assert.DoesNotContain(GitProcessMonitor.Snapshot(), x => x.Origin == typeof(GitProcessMonitorTests));
    }
}
