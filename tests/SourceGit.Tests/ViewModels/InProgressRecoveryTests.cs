using System.Collections.Concurrent;

using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class InProgressRecoveryTests
    {
        [AvaloniaTheory]
        [InlineData("--apply", "rebase-apply")]
        [InlineData("--merge", "rebase-merge")]
        public async Task WorkingCopy_RebaseConflict_RefreshPreservesRecoveryState(string backend, string stateDirectory)
        {
            using var git = new GitRepository();
            var (original, onto) = await CreateRebaseConflict(git, backend);
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var workingCopy = new ViewModels.WorkingCopy(repository);
            var statePath = Path.Combine(repository.GitDir, stateDirectory);
            var before = Directory.GetFiles(statePath).ToDictionary(path => Path.GetFileName(path)!, File.ReadAllBytes);

            workingCopy.SetData(await new Commands.QueryLocalChanges(git.Path).GetResultAsync());

            var context = Assert.IsType<ViewModels.RebaseInProgress>(workingCopy.InProgressContext);
            Assert.Equal("main", context.HeadName);
            Assert.Equal(original, context.StoppedAt.SHA);
            Assert.Equal(onto, context.Onto.SHA);
            Assert.Contains("Our change", workingCopy.CommitMessage);
            foreach (var (name, contents) in before)
                Assert.Equal(contents, File.ReadAllBytes(Path.Combine(statePath, name!)));

            Assert.True(await context.AbortAsync(repository.CreateLog("Abort fixture rebase")));
            Assert.Equal(original, await git.HeadAsync());
            Assert.Equal("ours\n", git.ReadFile("conflict.txt"));
            Assert.False(Directory.Exists(statePath));
            Assert.Empty(await git.GitAsync("status", "--porcelain"));
        }

        [AvaloniaFact]
        public async Task WorkingCopy_UnrecognizedApplyState_RefreshDoesNotDeleteMetadata()
        {
            using var git = new GitRepository();
            await git.CommitAsync("Root");
            var metadata = git.WriteFile(".git/rebase-apply/next", "1\n");
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var workingCopy = new ViewModels.WorkingCopy(repository);

            workingCopy.SetData([]);

            Assert.Null(workingCopy.InProgressContext);
            Assert.Equal("1\n", File.ReadAllText(metadata));
        }

        [AvaloniaFact]
        public async Task RebaseAbort_IndexLockFailure_PreservesStateAndCanRetry()
        {
            using var git = new GitRepository();
            var (original, _) = await CreateRebaseConflict(git, "--merge");
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var workingCopy = new ViewModels.WorkingCopy(repository);
            workingCopy.SetData(await new Commands.QueryLocalChanges(git.Path).GetResultAsync());
            workingCopy.CommitMessage = "Keep this edited message";
            var job = git.WriteFile(".git/sourcegit.interactive_rebase", "owned job\n");
            var indexLock = git.WriteFile(".git/index.lock", string.Empty);
            var errors = new ConcurrentQueue<Models.Notification>();
            void OnNotification(Models.Notification message) => errors.Enqueue(message);
            Models.Notification.Raised += OnNotification;
            try
            {
                await workingCopy.AbortMergeAsync();

                Assert.True(Directory.Exists(Path.Combine(repository.GitDir, "rebase-merge")));
                Assert.Equal("owned job\n", File.ReadAllText(job));
                Assert.Equal("Keep this edited message", workingCopy.CommitMessage);
                Assert.Contains(errors, message => message.IsError && message.Message.Contains("index.lock", StringComparison.Ordinal));
                Assert.False(workingCopy.IsCommitting);

                File.Delete(indexLock);
                await workingCopy.AbortMergeAsync();

                Assert.Equal(original, await git.HeadAsync());
                Assert.False(Directory.Exists(Path.Combine(repository.GitDir, "rebase-merge")));
                Assert.False(File.Exists(job));
                Assert.Empty(workingCopy.CommitMessage);
                Assert.Empty(await git.GitAsync("status", "--porcelain"));
            }
            finally
            {
                Models.Notification.Raised -= OnNotification;
            }
        }

        private static async Task<(string Original, string Onto)> CreateRebaseConflict(GitRepository git, string backend)
        {
            git.WriteFile("conflict.txt", "base\n");
            var root = await git.CommitAsync("Base");
            await git.GitAsync("checkout", "-b", "topic", root);
            git.WriteFile("conflict.txt", "theirs\n");
            var onto = await git.CommitAsync("Their change");
            await git.GitAsync("checkout", "main");
            git.WriteFile("conflict.txt", "ours\n");
            var original = await git.CommitAsync("Our change");
            Assert.NotEqual(0, (await git.RunAsync("rebase", backend, "topic")).ExitCode);
            Assert.NotEmpty(await git.GitAsync("ls-files", "--unmerged"));
            return (original, onto);
        }
    }
}
