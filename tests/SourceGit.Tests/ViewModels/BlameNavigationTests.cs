using System.ComponentModel;

using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class BlameNavigationTests
    {
        [AvaloniaFact]
        public async Task Blame_IgnoreWhitespaceAfterNavigation_ReloadsActiveRevisionAndPreservesHistory()
        {
            using var git = new GitRepository();
            git.WriteFile("old.txt", "original line\n");
            var first = await git.CommitAsync("First");
            git.WriteFile("old.txt", "  original line\n");
            var whitespace = await git.CommitAsync("Whitespace");
            await git.GitAsync("mv", "old.txt", "new.txt");
            git.WriteFile("new.txt", "new revision\n");
            var latest = await git.CommitAsync("Latest");
            var blame = new ViewModels.Blame(git.Path, "new.txt", new Models.Commit { SHA = latest });
            await WaitForData(blame, () => blame.Data != null && blame.Revision?.SHA == latest);
            blame.NavigateToCommit("old.txt", whitespace, true);
            await WaitForData(blame, () => blame.Revision?.SHA == whitespace && blame.Data.Content == "  original line");
            var previousData = blame.Data;

            blame.IgnoreWhitespace = true;
            await WaitForData(blame, () => !ReferenceEquals(blame.Data, previousData));

            Assert.Equal("old.txt", blame.File);
            Assert.Equal(whitespace, blame.Revision.SHA);
            Assert.Equal("  original line", blame.Data.Content);
            Assert.StartsWith(Assert.Single(blame.Data.LineInfos).CommitSHA, first);
            Assert.True(blame.CanBack);
            Assert.False(blame.CanForward);
            blame.Back();
            await WaitForData(blame, () => blame.Revision?.SHA == latest && blame.Data.Content == "new revision");
            Assert.Equal("new.txt", blame.File);
            Assert.False(blame.CanBack);
            Assert.True(blame.CanForward);
            blame.Forward();
            await WaitForData(blame, () => blame.Revision?.SHA == whitespace && blame.Data.Content == "  original line");
            Assert.Equal("old.txt", blame.File);
        }

        private static async Task WaitForData(ViewModels.Blame blame, Func<bool> ready)
        {
            if (ready())
                return;
            var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnChanged(object? sender, PropertyChangedEventArgs args)
            {
                if (ready())
                    loaded.TrySetResult();
            }
            blame.PropertyChanged += OnChanged;
            try
            {
                await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15));
            }
            finally
            {
                blame.PropertyChanged -= OnChanged;
            }
        }
    }
}
