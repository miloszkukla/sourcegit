using System.ComponentModel;

using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class RevisionCompareRecoveryTests
    {
        [AvaloniaTheory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public async Task RevisionCompare_WorktreeReset_IsDisabledAndPreservesEdits(bool worktreeOnLeft, bool multiple)
        {
            using var git = new GitRepository();
            git.WriteFile("file.txt", "committed\n");
            var sha = await git.CommitAsync("Root");
            git.WriteFile("file.txt", "staged\n");
            await git.GitAsync("add", "file.txt");
            git.WriteFile("file.txt", "uncommitted work\n");
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var commit = new Models.Commit { SHA = sha };
            var compare = worktreeOnLeft
                ? new ViewModels.RevisionCompare(repository, null!, commit)
                : new ViewModels.RevisionCompare(repository, commit, null!);
            await WaitForLoad(compare);

            Assert.Equal(!worktreeOnLeft, compare.CanResetToLeft);
            Assert.Equal(worktreeOnLeft, compare.CanResetToRight);
            var change = new Models.Change { Path = "file.txt", Index = Models.ChangeState.Modified };
            if (worktreeOnLeft)
            {
                if (multiple)
                    await compare.ResetMultipleToLeftAsync([change]);
                else
                    await compare.ResetToLeftAsync(change);
            }
            else if (multiple)
                await compare.ResetMultipleToRightAsync([change]);
            else
                await compare.ResetToRightAsync(change);

            Assert.Equal("uncommitted work\n", git.ReadFile("file.txt"));
            Assert.Equal("staged\n", await git.GitAsync("show", ":file.txt"));
            Assert.Empty(repository.Logs);
        }

        [AvaloniaFact]
        public async Task RevisionCompare_SetTargets_NotifiesDisplayedRevisionsAndResetAvailability()
        {
            using var git = new GitRepository();
            var first = new Models.Commit { SHA = await git.CommitAsync("First") };
            var second = new Models.Commit { SHA = await git.CommitAsync("Second") };
            var third = new Models.Commit { SHA = await git.CommitAsync("Third") };
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var compare = new ViewModels.RevisionCompare(repository, first, second);
            await WaitForLoad(compare);
            var notifications = new List<string?>();
            compare.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);

            compare.SetTargets(second, third);

            Assert.Same(second, compare.StartPoint);
            Assert.Same(third, compare.EndPoint);
            Assert.Equal(second.GetFriendlyName(), compare.LeftSideDesc);
            Assert.Equal(third.GetFriendlyName(), compare.RightSideDesc);
            foreach (var name in new[] { "StartPoint", "EndPoint", "LeftSideDesc", "RightSideDesc", "CanResetToLeft", "CanResetToRight" })
                Assert.Contains(name, notifications);
            Assert.True(compare.CanResetToLeft);
            Assert.True(compare.CanResetToRight);
            await WaitForLoad(compare);
        }

        [AvaloniaFact]
        public async Task RevisionCompare_Swap_MovesWorktreeResetAvailabilityWithHeader()
        {
            using var git = new GitRepository();
            var commit = new Models.Commit { SHA = await git.CommitAsync("Root") };
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var compare = new ViewModels.RevisionCompare(repository, commit, null!);
            await WaitForLoad(compare);
            var notifications = new List<string?>();
            compare.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);

            compare.Swap();
            await WaitForLoad(compare);

            Assert.False(compare.CanResetToLeft);
            Assert.True(compare.CanResetToRight);
            Assert.Same(Models.Null.Instance, compare.StartPoint);
            Assert.Same(commit, compare.EndPoint);
            Assert.Contains("CanResetToLeft", notifications);
            Assert.Contains("CanResetToRight", notifications);
        }

        private static async Task WaitForLoad(ViewModels.RevisionCompare compare)
        {
            if (!compare.IsLoading)
                return;
            var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnChanged(object? sender, PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(compare.IsLoading) && !compare.IsLoading)
                    loaded.TrySetResult();
            }
            compare.PropertyChanged += OnChanged;
            try
            {
                await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15));
            }
            finally
            {
                compare.PropertyChanged -= OnChanged;
            }
        }
    }
}
