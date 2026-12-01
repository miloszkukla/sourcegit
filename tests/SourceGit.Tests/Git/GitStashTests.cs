using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GitStashTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public async Task Stash_PushAndApply_RestoresFilesAndHonorsIndexOption(bool restoreIndex)
        {
            using var repo = new GitRepository();
            repo.WriteFile("tracked.txt", "HEAD bytes\n");
            var head = await repo.CommitAsync("Stash base");
            repo.WriteFile("tracked.txt", "index bytes\n");
            await repo.GitAsync("add", "--", "tracked.txt");
            repo.WriteFile("tracked.txt", "worktree bytes\n");
            repo.WriteFile("new café.txt", "untracked bytes\n");
            var command = new Commands.Stash(repo.Path).ForTest();

            Assert.That(await command.PushAsync("stash café\nbody", true, false), Is.True);
            Assert.That(await repo.GitAsync("status", "--porcelain"), Is.Empty);
            Assert.That(repo.ReadFile("tracked.txt"), Is.EqualTo("HEAD bytes\n"));
            Assert.That(File.Exists(Path.Combine(repo.Path, "new café.txt")), Is.False);
            var stash = (await new Commands.QueryStashes(repo.Path).GetResultAsync()).Single();
            Assert.That(stash.Name, Is.EqualTo("stash@{0}"));
            Assert.That(stash.SHA, Is.EqualTo(await repo.RevParseAsync("refs/stash")));
            Assert.That(stash.Parents, Has.Count.EqualTo(3));
            Assert.That(stash.Parents[0], Is.EqualTo(head));
            Assert.That(stash.Time, Is.EqualTo(GitTestEnvironment.Timestamp));
            Assert.That(stash.Message.TrimEnd('\r', '\n'), Is.EqualTo("On main: stash café\nbody"));
            Assert.That(await repo.GitAsync("show", $"{stash.Parents[1]}:tracked.txt"), Is.EqualTo("index bytes\n"));
            Assert.That(await repo.GitAsync("show", $"{stash.Parents[2]}:new café.txt"), Is.EqualTo("untracked bytes\n"));

            Assert.That(await command.ApplyAsync(stash.Name, restoreIndex), Is.True);

            Assert.That(repo.ReadFile("tracked.txt"), Is.EqualTo("worktree bytes\n"));
            Assert.That(repo.ReadFile("new café.txt"), Is.EqualTo("untracked bytes\n"));
            Assert.That(await repo.GitAsync("show", ":tracked.txt"), Is.EqualTo(restoreIndex ? "index bytes\n" : "HEAD bytes\n"));
            var changes = await new Commands.QueryLocalChanges(repo.Path).GetResultAsync();
            var tracked = changes.Single(c => c.Path == "tracked.txt");
            Assert.That(tracked.Index, Is.EqualTo(restoreIndex ? Models.ChangeState.Modified : Models.ChangeState.None));
            Assert.That(tracked.WorkTree, Is.EqualTo(Models.ChangeState.Modified));
            Assert.That((await new Commands.QueryStashes(repo.Path).GetResultAsync()).Select(s => s.SHA), Is.EqualTo(new[] { stash.SHA }));
        }

        [Test]
        public async Task Stash_ExcludeUntracked_LeavesUntrackedFilesOutsideStash()
        {
            using var repo = new GitRepository();
            repo.WriteFile("tracked.txt", "base\n");
            await repo.CommitAsync("Base");
            repo.WriteFile("tracked.txt", "changed\n");
            repo.WriteFile("untracked.txt", "leave here\n");
            var command = new Commands.Stash(repo.Path).ForTest();

            Assert.That(await command.PushAsync("tracked only", includeUntracked: false), Is.True);

            Assert.That(repo.ReadFile("tracked.txt"), Is.EqualTo("base\n"));
            Assert.That(repo.ReadFile("untracked.txt"), Is.EqualTo("leave here\n"));
            var stash = (await new Commands.QueryStashes(repo.Path).GetResultAsync()).Single();
            Assert.That(stash.Parents, Has.Count.EqualTo(2));
            Assert.That((await repo.RunAsync("cat-file", "-e", $"{stash.SHA}:untracked.txt")).ExitCode, Is.Not.Zero);
        }

        [Test]
        public async Task Stash_KeepIndex_PreservesStagedChangesAndRemovesUnstagedChanges()
        {
            using var repo = new GitRepository();
            repo.WriteFile("stage.txt", "stage base\n");
            repo.WriteFile("work.txt", "work base\n");
            await repo.CommitAsync("Base");
            repo.WriteFile("stage.txt", "staged bytes\n");
            await repo.GitAsync("add", "--", "stage.txt");
            repo.WriteFile("work.txt", "unstaged bytes\n");

            Assert.That(await new Commands.Stash(repo.Path).ForTest().PushAsync("keep index", false, true), Is.True);

            Assert.That(repo.ReadFile("stage.txt"), Is.EqualTo("staged bytes\n"));
            Assert.That(await repo.GitAsync("show", ":stage.txt"), Is.EqualTo("staged bytes\n"));
            Assert.That(repo.ReadFile("work.txt"), Is.EqualTo("work base\n"));
            var changes = await new Commands.QueryLocalChanges(repo.Path).GetResultAsync();
            Assert.That(changes.Select(c => (c.Path, c.Index, c.WorkTree)), Is.EqualTo(new[]
            {
                ("stage.txt", Models.ChangeState.Modified, Models.ChangeState.None),
            }));
        }

        [TestCase(false, TestName = "Stash_SelectedChanges_LeaveUnselectedEdits")]
        [TestCase(true, TestName = "Stash_PathspecFile_LeavesUnselectedEdits")]
        public async Task Stash_SelectedPaths_PreserveUnstashedChanges(bool usePathspec)
        {
            using var repo = new GitRepository();
            repo.WriteFile("selected.txt", "selected base\n");
            repo.WriteFile("other.txt", "other base\n");
            await repo.CommitAsync("Base");
            repo.WriteFile("selected.txt", "selected edit\n");
            repo.WriteFile("other.txt", "unselected edit\n");
            repo.WriteFile("selected new.txt", "selected untracked\n");
            var command = new Commands.Stash(repo.Path).ForTest();
            var success = usePathspec
                ? await command.PushAsync("selected", repo.CreatePathspec("selected.txt", "selected new.txt"), false)
                : await command.PushAsync("selected", new List<Models.Change>
                {
                    new() { Path = "selected.txt" }, new() { Path = "selected new.txt" },
                }, false);

            Assert.That(success, Is.True);
            Assert.That(repo.ReadFile("selected.txt"), Is.EqualTo("selected base\n"));
            Assert.That(File.Exists(Path.Combine(repo.Path, "selected new.txt")), Is.False);
            Assert.That(repo.ReadFile("other.txt"), Is.EqualTo("unselected edit\n"));
            Assert.That(await command.ApplyAsync("stash@{0}", false), Is.True);
            Assert.That(repo.ReadFile("selected.txt"), Is.EqualTo("selected edit\n"));
            Assert.That(repo.ReadFile("selected new.txt"), Is.EqualTo("selected untracked\n"));
            Assert.That(repo.ReadFile("other.txt"), Is.EqualTo("unselected edit\n"));
        }

        [Test]
        public async Task Stash_OnlyStaged_LeavesUnstagedChangesAndRestoresIndex()
        {
            using var repo = new GitRepository();
            repo.WriteFile("stage.txt", "stage base\n");
            repo.WriteFile("work.txt", "work base\n");
            await repo.CommitAsync("Base");
            repo.WriteFile("stage.txt", "staged bytes\n");
            await repo.GitAsync("add", "--", "stage.txt");
            repo.WriteFile("work.txt", "unstaged bytes\n");
            var command = new Commands.Stash(repo.Path).ForTest();

            Assert.That(await command.PushOnlyStagedAsync("staged only", false), Is.True);

            Assert.That(repo.ReadFile("stage.txt"), Is.EqualTo("stage base\n"));
            Assert.That(repo.ReadFile("work.txt"), Is.EqualTo("unstaged bytes\n"));
            Assert.That(await repo.GitAsync("diff", "--cached", "--name-only"), Is.Empty);
            Assert.That(await command.ApplyAsync("stash@{0}", true), Is.True);
            Assert.That(await repo.GitAsync("show", ":stage.txt"), Is.EqualTo("staged bytes\n"));
            Assert.That(repo.ReadFile("work.txt"), Is.EqualTo("unstaged bytes\n"));
        }

        [Test]
        public async Task Stash_PopDropAndClear_ManageEntriesWithoutUnexpectedRestores()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "base\n");
            await repo.CommitAsync("Base");
            var command = new Commands.Stash(repo.Path).ForTest();
            repo.WriteFile("file.txt", "first stash\n");
            Assert.That(await command.PushAsync("first"), Is.True);
            repo.WriteFile("file.txt", "second stash\n");
            Assert.That(await command.PushAsync("second"), Is.True);

            var beforeDrop = await new Commands.QueryStashes(repo.Path).GetResultAsync();
            Assert.That(beforeDrop.Select(s => s.Name), Is.EqualTo(new[] { "stash@{0}", "stash@{1}" }));
            Assert.That(await command.DropAsync("stash@{1}"), Is.True);
            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("base\n"));
            Assert.That((await new Commands.QueryStashes(repo.Path).GetResultAsync()).Select(s => s.SHA), Is.EqualTo(new[] { beforeDrop[0].SHA }));
            Assert.That(await command.PopAsync("stash@{0}"), Is.True);
            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("second stash\n"));
            Assert.That(await new Commands.QueryStashes(repo.Path).GetResultAsync(), Is.Empty);

            await repo.GitAsync("reset", "--hard", "HEAD");
            repo.WriteFile("file.txt", "third stash\n");
            Assert.That(await command.PushAsync("third"), Is.True);
            repo.WriteFile("file.txt", "fourth stash\n");
            Assert.That(await command.PushAsync("fourth"), Is.True);
            Assert.That(await command.ClearAsync(), Is.True);
            Assert.That(await new Commands.QueryStashes(repo.Path).GetResultAsync(), Is.Empty);
            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("base\n"));
            Assert.That(await command.PopAsync("stash@{0}"), Is.False);
            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("base\n"));
        }

        [Test]
        public async Task Stash_CheckoutBranch_RestoresChangesAtOriginalBase()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "base\n");
            var original = await repo.CommitAsync("Original base");
            repo.WriteFile("file.txt", "stashed bytes\n");
            var command = new Commands.Stash(repo.Path).ForTest();
            Assert.That(await command.PushAsync("branch work"), Is.True);
            await repo.CommitAsync("Later main commit");

            Assert.That(await command.CheckoutBranchAsync("stash@{0}", "from-stash"), Is.True);

            Assert.That(await new Commands.QueryCurrentBranch(repo.Path).GetResultAsync(), Is.EqualTo("from-stash"));
            Assert.That(await repo.HeadAsync(), Is.EqualTo(original));
            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("stashed bytes\n"));
            Assert.That(await new Commands.QueryStashes(repo.Path).GetResultAsync(), Is.Empty);
        }

        [Test]
        public async Task Stash_NoChanges_DoesNotCreateAnEntry()
        {
            using var repo = new GitRepository();
            await repo.CommitAsync("Clean base");

            Assert.That(await new Commands.Stash(repo.Path).ForTest().PushAsync("nothing to store"), Is.True);
            Assert.That(await new Commands.QueryStashes(repo.Path).GetResultAsync(), Is.Empty);
        }
    }
}
