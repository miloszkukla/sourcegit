using System.ComponentModel;
using System.Reflection;

using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class WorkingCopySelectionTests
    {
        [AvaloniaTheory]
        [InlineData(Models.ChangeViewMode.Tree, true)]
        [InlineData(Models.ChangeViewMode.Grid, true)]
        [InlineData(Models.ChangeViewMode.List, true)]
        [InlineData(Models.ChangeViewMode.Tree, false)]
        public async Task StageChanges_ConflictCandidate_SelectsAChangeThatActuallyRemains(Models.ChangeViewMode mode, bool resolved)
        {
            using var git = new GitRepository();
            foreach (var path in new[] { "a", "b", "c" })
                git.WriteFile(path, "base\n");
            await git.CommitAsync("Root");
            await git.GitAsync("checkout", "-b", "topic");
            git.WriteFile("b", "theirs\n");
            await git.CommitAsync("Theirs");
            await git.GitAsync("checkout", "main");
            git.WriteFile("b", "ours\n");
            await git.CommitAsync("Ours");
            Assert.NotEqual(0, (await git.RunAsync("merge", "topic")).ExitCode);
            git.WriteFile("a", "changed a\n");
            git.WriteFile("c", "changed c\n");
            if (resolved)
                git.WriteFile("b", "resolved b\n");
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var workingCopy = CreateWorkingCopy(repository);
            workingCopy.SetData(await new Commands.QueryLocalChanges(git.Path).GetResultAsync());
            var selected = workingCopy.Unstaged.Where(change => change.Path is "b" or "c").ToList();
            workingCopy.SelectedUnstaged = new(selected);
            var view = new Views.ChangeCollectionView { ViewMode = mode, Changes = workingCopy.VisibleUnstaged, Selection = workingCopy.SelectedUnstaged };

            var refreshed = WaitForRefresh(repository);
            await workingCopy.StageChangesAsync(selected, view.GetNextChangeWithoutSelection());
            await refreshed;

            Assert.Equal(resolved ? new[] { "a" } : new[] { "a", "b" }, workingCopy.VisibleUnstaged.Select(change => change.Path));
            Assert.Equal(resolved ? "a" : "b", Assert.Single(workingCopy.SelectedUnstaged.Changes).Path);
            if (resolved)
            {
                Assert.IsType<ViewModels.DiffContext>(workingCopy.DetailContext);
                Assert.Empty(await git.GitAsync("ls-files", "--unmerged"));
                Assert.Equal("resolved b\n", await git.GitAsync("show", ":b"));
            }
            else
            {
                Assert.IsType<ViewModels.Conflict>(workingCopy.DetailContext);
                Assert.NotEmpty(await git.GitAsync("ls-files", "--unmerged"));
            }
            Assert.Equal("changed c\n", await git.GitAsync("show", ":c"));
        }

        [AvaloniaTheory]
        [InlineData(Models.ChangeViewMode.Tree)]
        [InlineData(Models.ChangeViewMode.Grid)]
        [InlineData(Models.ChangeViewMode.List)]
        public async Task StageChanges_FileReplacedByDirectory_SelectsSurvivingFile(Models.ChangeViewMode mode)
        {
            using var git = new GitRepository();
            git.WriteFile("a/file", "base a\n");
            git.WriteFile("z", "tracked file\n");
            await git.CommitAsync("Root");
            File.Delete(Path.Combine(git.Path, "z"));
            git.WriteFile("z/child", "replacement child\n");
            git.WriteFile("a/file", "changed a\n");
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var workingCopy = CreateWorkingCopy(repository);
            workingCopy.SetData(await new Commands.QueryLocalChanges(git.Path).GetResultAsync());
            var selected = workingCopy.Unstaged.Where(change => change.Path == "z").ToList();
            workingCopy.SelectedUnstaged = new(selected);
            var view = new Views.ChangeCollectionView { ViewMode = mode, Changes = workingCopy.VisibleUnstaged, Selection = workingCopy.SelectedUnstaged };

            var refreshed = WaitForRefresh(repository);
            await workingCopy.StageChangesAsync(selected, view.GetNextChangeWithoutSelection());
            await refreshed;

            Assert.Equal("a/file", Assert.Single(workingCopy.VisibleUnstaged).Path);
            Assert.Equal("a/file", Assert.Single(workingCopy.SelectedUnstaged.Changes).Path);
            Assert.IsType<ViewModels.DiffContext>(workingCopy.DetailContext);
            Assert.Equal("replacement child\n", await git.GitAsync("show", ":z/child"));
            Assert.NotEqual(0, (await git.RunAsync("cat-file", "-e", ":z")).ExitCode);
        }

        [AvaloniaFact]
        public async Task StageChanges_SelectionChangedBeforeRefresh_PreservesUserChoice()
        {
            using var git = new GitRepository();
            foreach (var path in new[] { "a", "b", "c" })
                git.WriteFile(path, "base\n");
            await git.CommitAsync("Root");
            foreach (var path in new[] { "a", "b", "c" })
                git.WriteFile(path, "changed\n");
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var workingCopy = CreateWorkingCopy(repository);
            workingCopy.SetData(await new Commands.QueryLocalChanges(git.Path).GetResultAsync());
            var refreshed = WaitForRefresh(repository);
            await workingCopy.StageChangesAsync([workingCopy.Unstaged[1]], workingCopy.Unstaged[2]);
            workingCopy.SelectedUnstaged = new(new[] { workingCopy.Unstaged[0] });

            await refreshed;

            Assert.Equal("a", Assert.Single(workingCopy.SelectedUnstaged.Changes).Path);
        }

        private static ViewModels.WorkingCopy CreateWorkingCopy(ViewModels.Repository repository)
        {
            var workingCopy = new ViewModels.WorkingCopy(repository);
            // Attach the view model without starting unrelated repository timers.
            typeof(ViewModels.Repository).GetField("_workingCopy", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(repository, workingCopy);
            return workingCopy;
        }

        private static async Task WaitForRefresh(ViewModels.Repository repository)
        {
            var refreshed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnChanged(object? sender, PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(repository.InProgressContext))
                    refreshed.TrySetResult();
            }
            repository.PropertyChanged += OnChanged;
            try
            {
                await refreshed.Task.WaitAsync(TimeSpan.FromSeconds(15));
            }
            finally
            {
                repository.PropertyChanged -= OnChanged;
            }
        }
    }
}
