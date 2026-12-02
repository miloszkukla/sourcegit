using System.ComponentModel;

using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class StashCheckoutTests
    {
        [AvaloniaFact]
        public async Task StashCheckout_AddedFileWithLaterEdits_RestoresDisplayedWorktreeVersion()
        {
            using var git = new GitRepository();
            await git.CommitAsync("Root");
            git.WriteFile("added.txt", "staged version\n");
            await git.GitAsync("add", "added.txt");
            git.WriteFile("added.txt", "staged version\nadditional unstaged work\n");
            git.WriteFile("untracked.txt", "untracked version\n");
            await git.GitAsync("stash", "push", "--include-untracked", "-m", "Saved work");
            var stash = Assert.Single(await new Commands.QueryStashes(git.Path).GetResultAsync());
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            var page = new ViewModels.StashesPage(repository);
            var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnChanged(object? sender, PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(page.Changes) && page.Changes != null)
                    loaded.TrySetResult();
            }
            page.PropertyChanged += OnChanged;
            try
            {
                page.SelectedStash = stash;
                await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15));
            }
            finally
            {
                page.PropertyChanged -= OnChanged;
            }
            Assert.Equal(new[] { "added.txt", "untracked.txt" }, page.Changes.Select(change => change.Path));
            Assert.Equal("staged version\n", await git.GitAsync("show", $"{stash.Parents[1]}:added.txt"));

            await page.CheckoutFilesAsync(page.Changes);

            Assert.Equal("staged version\nadditional unstaged work\n", git.ReadFile("added.txt"));
            Assert.Equal("staged version\nadditional unstaged work\n", await git.GitAsync("show", ":added.txt"));
            Assert.Equal("untracked version\n", git.ReadFile("untracked.txt"));
            Assert.Equal(stash.SHA, await git.RevParseAsync("refs/stash"));
        }
    }
}
