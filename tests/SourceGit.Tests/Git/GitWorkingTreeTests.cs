using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GitWorkingTreeTests
    {
        [Test]
        public async Task QueryLocalChanges_MixedStates_PreservesIndexWorktreeAndPaths()
        {
            using var repo = new GitRepository();
            foreach (var name in new[] { "modified.txt", "both.txt", "deleted.txt", "old name.txt", "unchanged.txt" })
                repo.WriteFile(name, $"original {name}\n");
            await repo.CommitAsync("Seed working tree states");

            repo.WriteFile("modified.txt", "modified worktree\n");
            repo.WriteFile("both.txt", "staged version\n");
            repo.WriteFile("added.txt", "new staged file\n");
            await repo.GitAsync("add", "--", "both.txt", "added.txt");
            repo.WriteFile("both.txt", "later working version\n");
            File.Delete(Path.Combine(repo.Path, "deleted.txt"));
            await repo.GitAsync("mv", "old name.txt", "café new name.txt");
            repo.WriteFile("new café file.txt", "untracked content\n");

            var changes = await new Commands.QueryLocalChanges(repo.Path).GetResultAsync();
            Assert.That(changes.Select(c => (c.Path, c.OriginalPath, c.Index, c.WorkTree)), Is.EquivalentTo(new[]
            {
                ("modified.txt", "", Models.ChangeState.None, Models.ChangeState.Modified),
                ("both.txt", "", Models.ChangeState.Modified, Models.ChangeState.Modified),
                ("deleted.txt", "", Models.ChangeState.None, Models.ChangeState.Deleted),
                ("café new name.txt", "old name.txt", Models.ChangeState.Renamed, Models.ChangeState.None),
                ("added.txt", "", Models.ChangeState.Added, Models.ChangeState.None),
                ("new café file.txt", "", Models.ChangeState.None, Models.ChangeState.Untracked),
            }));
            var tracked = await new Commands.QueryLocalChanges(repo.Path, includeUntracked: false, noOptionalLocks: false).GetResultAsync();
            Assert.That(tracked.Select(c => c.Path), Is.EquivalentTo(new[]
            {
                "modified.txt", "both.txt", "deleted.txt", "café new name.txt", "added.txt",
            }));
            Assert.That(await new Commands.CountLocalChanges(repo.Path, true).GetResultAsync(), Is.EqualTo(6));
            Assert.That(await new Commands.CountLocalChanges(repo.Path, false).GetResultAsync(), Is.EqualTo(5));
            Assert.That((await new Commands.QueryRepositoryStatus(repo.Path).GetResultAsync()).HasLocalChanges, Is.True);
        }

        [Test]
        public async Task AddAndReset_PathspecFile_ChangeOnlySelectedIndexEntries()
        {
            using var repo = new GitRepository();
            repo.WriteFile(".gitignore", "ignored.txt\n");
            repo.WriteFile("space café.txt", "base\n");
            repo.WriteFile("other staged.txt", "other base\n");
            await repo.CommitAsync("Seed selected paths");
            repo.WriteFile("other staged.txt", "unrelated index edit\n");
            await repo.GitAsync("add", "--", "other staged.txt");
            repo.WriteFile("space café.txt", "selected change\n");
            repo.WriteFile("ignored.txt", "explicitly selected ignored file\n");
            repo.WriteFile("unrelated.txt", "leave this untracked\n");
            var pathspec = repo.CreatePathspec("space café.txt", "ignored.txt");

            Assert.That(await new Commands.Add(repo.Path, pathspec).ForTest().ExecAsync(), Is.True);
            Assert.That(await repo.GitAsync("show", ":space café.txt"), Is.EqualTo("selected change\n"));
            Assert.That(await repo.GitAsync("show", ":ignored.txt"), Is.EqualTo("explicitly selected ignored file\n"));
            Assert.That((await repo.RunAsync("ls-files", "--error-unmatch", "--", "unrelated.txt")).ExitCode, Is.Not.Zero);

            Assert.That(await new Commands.Reset(repo.Path, pathspec).ForTest().ExecAsync(), Is.True);
            Assert.That((await repo.GitAsync("diff", "--cached", "--name-only")).Trim(), Is.EqualTo("other staged.txt"));
            Assert.That(await repo.GitAsync("show", ":other staged.txt"), Is.EqualTo("unrelated index edit\n"));
            Assert.That(repo.ReadFile("space café.txt"), Is.EqualTo("selected change\n"));
            Assert.That(repo.ReadFile("ignored.txt"), Is.EqualTo("explicitly selected ignored file\n"));
            Assert.That(repo.ReadFile("unrelated.txt"), Is.EqualTo("leave this untracked\n"));
        }

        [Test]
        public async Task DiscardSelected_RestoresIndexVersionAndPreservesUnselectedChanges()
        {
            using var repo = new GitRepository();
            repo.WriteFile("selected.txt", "HEAD version\n");
            repo.WriteFile("untouched.txt", "original\n");
            await repo.CommitAsync("Seed discard");
            repo.WriteFile("selected.txt", "index version\n");
            await repo.GitAsync("add", "--", "selected.txt");
            repo.WriteFile("selected.txt", "worktree version\n");
            repo.WriteFile("untouched.txt", "unselected edit\n");
            repo.WriteFile("untracked.txt", "selected untracked\n");
            var selected = (await new Commands.QueryLocalChanges(repo.Path).GetResultAsync())
                .Where(c => c.Path is "selected.txt" or "untracked.txt").ToList();

            await Commands.Discard.ChangesAsync(repo.Path, selected, null);

            Assert.That(repo.ReadFile("selected.txt"), Is.EqualTo("index version\n"));
            Assert.That(await repo.GitAsync("show", ":selected.txt"), Is.EqualTo("index version\n"));
            Assert.That(await repo.GitAsync("show", "HEAD:selected.txt"), Is.EqualTo("HEAD version\n"));
            Assert.That(repo.ReadFile("untouched.txt"), Is.EqualTo("unselected edit\n"));
            Assert.That(File.Exists(Path.Combine(repo.Path, "untracked.txt")), Is.False);
        }

        [TestCase(true, false, false, TestName = "DiscardAll_ModifiedOnly_PreservesUntrackedAndIgnored")]
        [TestCase(false, true, false, TestName = "DiscardAll_UntrackedOnly_PreservesModifiedAndIgnored")]
        [TestCase(false, false, true, TestName = "DiscardAll_IgnoredOnly_PreservesModifiedAndUntracked")]
        [TestCase(false, true, true, TestName = "DiscardAll_UntrackedAndIgnored_PreservesModified")]
        [TestCase(true, true, true, TestName = "DiscardAll_AllCategories_RestoresCleanTree")]
        [TestCase(false, false, false, TestName = "DiscardAll_NoCategories_PreservesAllChanges")]
        public async Task DiscardAll_SelectionFlags_RespectFileCategories(bool modified, bool untracked, bool ignored)
        {
            using var repo = new GitRepository();
            repo.WriteFile(".gitignore", "ignored.txt\n");
            repo.WriteFile("tracked.txt", "base\n");
            await repo.CommitAsync("Seed discard categories");
            repo.WriteFile("tracked.txt", "index change\n");
            await repo.GitAsync("add", "--", "tracked.txt");
            repo.WriteFile("tracked.txt", "changed\n");
            repo.WriteFile("untracked.txt", "untracked\n");
            repo.WriteFile("ignored.txt", "ignored\n");

            await Commands.Discard.AllAsync(repo.Path, modified, untracked, ignored, null);

            Assert.That(repo.ReadFile("tracked.txt"), Is.EqualTo(modified ? "base\n" : "changed\n"));
            Assert.That(await repo.GitAsync("show", ":tracked.txt"), Is.EqualTo(modified ? "base\n" : "index change\n"));
            Assert.That(File.Exists(Path.Combine(repo.Path, "untracked.txt")), Is.EqualTo(!untracked));
            Assert.That(File.Exists(Path.Combine(repo.Path, "ignored.txt")), Is.EqualTo(!ignored));
            Assert.That(repo.ReadFile(".gitignore"), Is.EqualTo("ignored.txt\n"));
        }

        [Test]
        public async Task MoveAndRemove_QuotedPaths_UpdateIndexAndWorkingTree()
        {
            using var repo = new GitRepository();
            repo.WriteFile("old café name.txt", "renamed bytes\n");
            repo.WriteFile("remove me.txt", "deleted bytes\n");
            repo.WriteFile("untouched.txt", "kept bytes\n");
            await repo.CommitAsync("Seed paths");

            Assert.That(await new Commands.Move(repo.Path, "old café name.txt", "new café name.txt", false).ForTest().ExecAsync(), Is.True);
            Assert.That(await new Commands.Remove(repo.Path, ["remove me.txt"]).ForTest().ExecAsync(), Is.True);

            Assert.That(File.Exists(Path.Combine(repo.Path, "old café name.txt")), Is.False);
            Assert.That(File.Exists(Path.Combine(repo.Path, "remove me.txt")), Is.False);
            Assert.That(repo.ReadFile("new café name.txt"), Is.EqualTo("renamed bytes\n"));
            Assert.That(repo.ReadFile("untouched.txt"), Is.EqualTo("kept bytes\n"));
            var changes = await new Commands.QueryLocalChanges(repo.Path).GetResultAsync();
            Assert.That(changes.Select(c => (c.Path, c.OriginalPath, c.Index)), Is.EquivalentTo(new[]
            {
                ("new café name.txt", "old café name.txt", Models.ChangeState.Renamed),
                ("remove me.txt", "", Models.ChangeState.Deleted),
            }));
        }

        [Test]
        public async Task Move_ExistingDestination_RequiresForceToOverwrite()
        {
            using var repo = new GitRepository();
            repo.WriteFile("source.txt", "source\n");
            repo.WriteFile("destination.txt", "destination\n");
            await repo.CommitAsync("Seed overwrite");

            Assert.That(await new Commands.Move(repo.Path, "source.txt", "destination.txt", false).ForTest().ExecAsync(), Is.False);
            Assert.That(repo.ReadFile("source.txt"), Is.EqualTo("source\n"));
            Assert.That(repo.ReadFile("destination.txt"), Is.EqualTo("destination\n"));

            Assert.That(await new Commands.Move(repo.Path, "source.txt", "destination.txt", true).ForTest().ExecAsync(), Is.True);
            Assert.That(File.Exists(Path.Combine(repo.Path, "source.txt")), Is.False);
            Assert.That(repo.ReadFile("destination.txt"), Is.EqualTo("source\n"));
            Assert.That(await repo.GitAsync("show", ":destination.txt"), Is.EqualTo("source\n"));
        }

        [Test]
        public async Task AssumeUnchanged_Toggle_UpdatesListAndChangeVisibility()
        {
            using var repo = new GitRepository();
            repo.WriteFile("tracked.txt", "base\n");
            await repo.CommitAsync("Seed assume unchanged");
            repo.WriteFile("tracked.txt", "modified\n");

            Assert.That(await new Commands.AssumeUnchanged(repo.Path, "tracked.txt", true).ForTest().ExecAsync(), Is.True);
            Assert.That(await new Commands.QueryAssumeUnchangedFiles(repo.Path).GetResultAsync(), Is.EqualTo(new[] { "tracked.txt" }));
            Assert.That(await new Commands.QueryLocalChanges(repo.Path).GetResultAsync(), Is.Empty);

            Assert.That(await new Commands.AssumeUnchanged(repo.Path, "tracked.txt", false).ForTest().ExecAsync(), Is.True);
            Assert.That(await new Commands.QueryAssumeUnchangedFiles(repo.Path).GetResultAsync(), Is.Empty);
            var changes = await new Commands.QueryLocalChanges(repo.Path).GetResultAsync();
            Assert.That(changes.Select(c => (c.Path, c.WorkTree)), Is.EqualTo(new[] { ("tracked.txt", Models.ChangeState.Modified) }));
        }
    }
}
