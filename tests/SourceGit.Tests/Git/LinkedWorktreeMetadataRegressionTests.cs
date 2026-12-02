using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using SourceGit.Models;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class LinkedWorktreeMetadataRegressionTests
    {
        [AvaloniaTheory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AddToIgnore_LocalExclusionUsesThePathReadByGit(bool linkedWorktree)
        {
            using var repo = new GitRepository();
            repo.WriteFile("tracked.txt", "committed\n");
            await repo.CommitAsync("Initial");
            var path = repo.Path;
            if (linkedWorktree)
            {
                path = repo.SiblingPath("linked worktree");
                await repo.GitAsync("worktree", "add", "--quiet", "-b", "linked", path);
            }

            var gitDir = await GitAtAsync(path, "rev-parse", "--absolute-git-dir");
            var expectedExclusion = await GitAtAsync(path, "rev-parse", "--path-format=absolute", "--git-path", "info/exclude");
            var repository = new ViewModels.Repository(false, path, gitDir);
            var popup = new ViewModels.AddToIgnore(repository, "local-note.txt");
            popup.SelectedStorageFile = popup.StorageFiles.Single(file => file.IsLocalOnly);

            Assert.Equal(Path.GetFullPath(expectedExclusion), Path.GetFullPath(popup.SelectedStorageFile.FullPath));
            repository.Open();
            try
            {
                File.WriteAllText(Path.Combine(path, "local-note.txt"), "local only\n");
                Assert.True(await popup.Sure());

                Assert.Multiple(
                    () => Assert.Contains("local-note.txt", File.ReadAllLines(expectedExclusion)),
                    () => Assert.False(File.Exists(Path.Combine(path, ".gitignore"))));
                Assert.Equal("local-note.txt", await GitAtAsync(path, "check-ignore", "--", "local-note.txt"));
            }
            finally
            {
                repository.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task IndexChange_RefreshesCurrentWorktreeAndIgnoresOtherWorktrees(bool linkedWorktree)
        {
            using var repo = new GitRepository();
            repo.WriteFile("tracked.txt", "committed\n");
            await repo.CommitAsync("Initial");
            var currentPath = repo.Path;
            if (linkedWorktree)
            {
                currentPath = repo.SiblingPath("current linked worktree");
                await repo.GitAsync("worktree", "add", "--quiet", "-b", "current", currentPath);
            }

            var otherPath = repo.SiblingPath("other linked worktree");
            await repo.GitAsync("worktree", "add", "--quiet", "-b", "other", otherPath);
            File.WriteAllText(Path.Combine(currentPath, "tracked.txt"), "current staged change\n");
            File.WriteAllText(Path.Combine(otherPath, "tracked.txt"), "other staged change\n");
            await GitAtAsync(currentPath, "add", "--", "tracked.txt");
            await GitAtAsync(otherPath, "add", "--", "tracked.txt");

            var commonDir = await repo.RevParseAsync("--absolute-git-dir");
            var currentGitDir = await GitAtAsync(currentPath, "rev-parse", "--absolute-git-dir");
            var observed = new RefreshObserver();
            using var watcher = new Watcher(observed, currentPath, commonDir, currentGitDir);

            // A real working-copy event is the readiness handshake for the asynchronously started watcher.
            var ready = false;
            for (var attempt = 0; attempt < 5 && !ready; attempt++)
            {
                File.AppendAllText(Path.Combine(currentPath, "watcher-ready.txt"), "ready\n");
                ready = await observed.HasRefreshAsync(TimeSpan.FromSeconds(2));
            }
            Assert.True(ready, "The watcher did not start receiving working-copy events.");

            await GitAtAsync(otherPath, "reset", "HEAD", "--", "tracked.txt");
            Assert.False(await observed.HasRefreshAsync(TimeSpan.FromSeconds(2)), "Another worktree's index must not refresh this working copy.");

            await GitAtAsync(currentPath, "reset", "HEAD", "--", "tracked.txt");
            await observed.NextRefreshAsync();
            Assert.Equal(" M tracked.txt", (await GitRepository.RunAtAsync(currentPath, ["status", "--porcelain", "--", "tracked.txt"])).StdOut.TrimEnd());
        }

        private static async Task<string> GitAtAsync(string path, params string[] arguments)
        {
            var result = await GitRepository.RunAtAsync(path, arguments);
            Assert.True(result.ExitCode == 0, result.StdErr);
            return result.StdOut.Trim();
        }

        private sealed class RefreshObserver : IRepository
        {
            public bool MayHaveSubmodules() => false;
            public void RefreshBranches() { }
            public void RefreshWorktrees() { }
            public void RefreshTags() { }
            public void RefreshCommits() { }
            public void RefreshSubmodules() { }
            public void RefreshStashes() { }
            public void RefreshWorkingCopyChanges() => _workingCopyRefreshes.Release();

            public async Task NextRefreshAsync()
            {
                Assert.True(await _workingCopyRefreshes.WaitAsync(TimeSpan.FromSeconds(10)), "The current worktree change did not refresh its working copy.");
            }

            public Task<bool> HasRefreshAsync(TimeSpan timeout) => _workingCopyRefreshes.WaitAsync(timeout);

            private readonly SemaphoreSlim _workingCopyRefreshes = new(0);
        }
    }
}
