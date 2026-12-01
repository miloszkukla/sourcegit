using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GitCommitAndRefsTests
    {
        [Test]
        public async Task Commit_MultilineMessageAndSignoff_PersistExactMetadata()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "base\n");
            var parent = await repo.CommitAsync("Base");
            repo.WriteFile("file.txt", "committed bytes\n");
            await repo.GitAsync("add", "--", "file.txt");
            var command = new Commands.Commit(repo.Path, "Résumé subject\n\nBody with \"quotes\".\n", true, false, false, false).ForTest();

            Assert.That(await command.RunAsync(), Is.True);

            var head = await repo.HeadAsync();
            var commit = await new Commands.QuerySingleCommit(repo.Path, head).GetResultAsync();
            Assert.That(commit.SHA, Is.Not.EqualTo(parent));
            Assert.That(commit.Parents, Is.EqualTo(new[] { parent }));
            Assert.That(commit.Subject, Is.EqualTo("Résumé subject"));
            Assert.That(commit.Author.Name, Is.EqualTo(GitTestEnvironment.UserName));
            Assert.That(commit.Author.Email, Is.EqualTo(GitTestEnvironment.UserEmail));
            Assert.That(commit.AuthorTime, Is.EqualTo(GitTestEnvironment.Timestamp));
            Assert.That(commit.CommitterTime, Is.EqualTo(GitTestEnvironment.Timestamp));
            Assert.That(new Commands.QueryCommitFullMessage(repo.Path, head).GetResult(), Is.EqualTo(
                "Résumé subject\n\nBody with \"quotes\".\n\nSigned-off-by: Fixture User <fixture@example.invalid>"));
            Assert.That(await repo.GitAsync("show", "HEAD:file.txt"), Is.EqualTo("committed bytes\n"));
            Assert.That(await repo.GitAsync("status", "--porcelain"), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Commit_Amend_ReplacesHeadAndHonorsAuthorSelection(bool resetAuthor)
        {
            using var repo = new GitRepository();
            var parent = await repo.CommitAsync("Root");
            repo.WriteFile("amend.txt", "before amend\n");
            var previous = await repo.CommitAsync("Previous message", "Original Author", "original@example.invalid");
            repo.WriteFile("amend.txt", "after amend\n");
            await repo.GitAsync("add", "--", "amend.txt");

            Assert.That(await new Commands.Commit(repo.Path, "Amended message", false, true, true, resetAuthor).ForTest().RunAsync(), Is.True);

            var commit = await new Commands.QuerySingleCommit(repo.Path, "HEAD").GetResultAsync();
            Assert.That(commit.SHA, Is.Not.EqualTo(previous));
            Assert.That(commit.Parents, Is.EqualTo(new[] { parent }));
            Assert.That(commit.Subject, Is.EqualTo("Amended message"));
            Assert.That(commit.Author.Name, Is.EqualTo(resetAuthor ? GitTestEnvironment.UserName : "Original Author"));
            Assert.That(commit.Author.Email, Is.EqualTo(resetAuthor ? GitTestEnvironment.UserEmail : "original@example.invalid"));
            Assert.That(commit.AuthorTime, Is.EqualTo(resetAuthor ? GitTestEnvironment.Timestamp : GitTestEnvironment.Timestamp + 2));
            Assert.That(await repo.GitAsync("show", "HEAD:amend.txt"), Is.EqualTo("after amend\n"));
        }

        [Test]
        public async Task Commit_EmptyIndex_CreatesAllowedEmptyChild()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "same tree\n");
            var parent = await repo.CommitAsync("Parent");
            var originalTree = await repo.RevParseAsync("HEAD^{tree}");

            Assert.That(await new Commands.Commit(repo.Path, "Empty child", false, false, false, false).ForTest().RunAsync(), Is.True);

            var head = await repo.HeadAsync();
            Assert.That(head, Is.Not.EqualTo(parent));
            Assert.That(await repo.RevParseAsync("HEAD^"), Is.EqualTo(parent));
            Assert.That(await repo.RevParseAsync("HEAD^{tree}"), Is.EqualTo(originalTree));
            Assert.That(new Commands.QueryCommitFullMessage(repo.Path, head).GetResult(), Is.EqualTo("Empty child"));
        }

        [Test]
        public async Task QueryStagedChangesWithAmend_RootCommit_UsesEmptyTreeBase()
        {
            using var repo = new GitRepository();
            repo.WriteFile("root.txt", "root bytes\n");
            await repo.CommitAsync("Root file");

            var changes = new Commands.QueryStagedChangesWithAmend(repo.Path).GetResult();

            Assert.That(changes, Has.Count.EqualTo(1));
            Assert.That(changes[0].Path, Is.EqualTo("root.txt"));
            Assert.That(changes[0].Index, Is.EqualTo(Models.ChangeState.Added));
            Assert.That(changes[0].DataForAmend.ParentSHA, Is.EqualTo("4b825dc642cb6eb9a060e54bf8d69288fbee4904"));
            Assert.That(changes[0].DataForAmend.FileMode, Is.EqualTo("100644"));
            Assert.That(changes[0].DataForAmend.ObjectHash, Is.EqualTo(new string('0', 40)));
        }

        [Test]
        public async Task UpdateIndexInfo_AmendChanges_RestoresParentIndexWithoutChangingWorktree()
        {
            using var repo = new GitRepository();
            repo.WriteFile("modified.txt", "parent modified\n");
            repo.WriteFile("deleted.txt", "parent deleted\n");
            repo.WriteFile("old name.txt", "parent renamed\n");
            repo.WriteFile("untouched.txt", "unchanged\n");
            var parent = await repo.CommitAsync("Parent tree");
            repo.WriteFile("modified.txt", "child modified\n");
            File.Delete(Path.Combine(repo.Path, "deleted.txt"));
            await repo.GitAsync("mv", "old name.txt", "new name.txt");
            repo.WriteFile("added.txt", "child added\n");
            var child = await repo.CommitAsync("Child tree");

            var changes = new Commands.QueryStagedChangesWithAmend(repo.Path).GetResult();
            Assert.That(changes.Select(c => (c.Path, c.Index)), Is.EquivalentTo(new[]
            {
                ("modified.txt", Models.ChangeState.Modified), ("deleted.txt", Models.ChangeState.Deleted),
                ("new name.txt", Models.ChangeState.Renamed), ("added.txt", Models.ChangeState.Added),
            }));
            Assert.That(changes.All(c => c.DataForAmend.ParentSHA == parent), Is.True);
            Assert.That(changes.Single(c => c.Path == "modified.txt").DataForAmend.ObjectHash,
                Is.EqualTo(await repo.RevParseAsync($"{parent}:modified.txt")));
            Assert.That(await new Commands.UpdateIndexInfo(repo.Path, changes).ExecAsync(), Is.True);

            Assert.That((await repo.GitAsync("write-tree")).Trim(), Is.EqualTo(await repo.RevParseAsync($"{parent}^{{tree}}")));
            Assert.That(await repo.HeadAsync(), Is.EqualTo(child));
            Assert.That(repo.ReadFile("modified.txt"), Is.EqualTo("child modified\n"));
            Assert.That(repo.ReadFile("added.txt"), Is.EqualTo("child added\n"));
            Assert.That(repo.ReadFile("new name.txt"), Is.EqualTo("parent renamed\n"));
            Assert.That(File.Exists(Path.Combine(repo.Path, "old name.txt")), Is.False);
            Assert.That(File.Exists(Path.Combine(repo.Path, "deleted.txt")), Is.False);
        }

        [Test]
        public async Task Branches_CreateRenameCheckoutAndDelete_ManageRefs()
        {
            using var repo = new GitRepository();
            var first = await repo.CommitAsync("First");
            var second = await repo.CommitAsync("Second");
            var branch = new Commands.Branch(repo.Path, "topic").ForTest();

            Assert.That(await branch.CreateAsync(first, false), Is.True);
            Assert.That(await repo.RevParseAsync("topic"), Is.EqualTo(first));
            Assert.That(await branch.CreateAsync(second, false), Is.False);
            Assert.That(await repo.RevParseAsync("topic"), Is.EqualTo(first));
            Assert.That(await branch.CreateAsync(second, true), Is.True);
            Assert.That(await repo.RevParseAsync("topic"), Is.EqualTo(second));
            Assert.That(await branch.RenameAsync("feature/renamed"), Is.True);
            Assert.That((await repo.RunAsync("show-ref", "--verify", "refs/heads/topic")).ExitCode, Is.Not.Zero);
            Assert.That(await new Commands.Checkout(repo.Path).ForTest().BranchAsync("feature/renamed", false), Is.True);

            var branches = await new Commands.QueryBranches(repo.Path).GetResultAsync();
            Assert.That(branches.Select(b => (b.Name, b.IsCurrent, b.IsLocal)), Is.EquivalentTo(new[]
            {
                ("main", false, true), ("feature/renamed", true, true),
            }));
            Assert.That(branches.Select(b => (b.Head, b.CommitterDate)), Is.EqualTo(new[]
            {
                (second, GitTestEnvironment.Timestamp + 2), (second, GitTestEnvironment.Timestamp + 2),
            }));
            Assert.That(await new Commands.QueryCurrentBranch(repo.Path).GetResultAsync(), Is.EqualTo("feature/renamed"));
            var renamed = new Commands.Branch(repo.Path, "feature/renamed").ForTest();
            Assert.That(await renamed.DeleteLocalAsync(false), Is.False, "Git must preserve the checked-out branch.");
            Assert.That(await new Commands.Checkout(repo.Path).ForTest().BranchAsync("main", false), Is.True);
            Assert.That(await renamed.DeleteLocalAsync(false), Is.True);
            Assert.That((await new Commands.QueryBranches(repo.Path).GetResultAsync()).Select(b => b.Name), Is.EqualTo(new[] { "main" }));
        }

        [Test]
        public async Task Branches_UnmergedDeletion_RequiresForce()
        {
            using var repo = new GitRepository();
            var root = await repo.CommitAsync("Root");
            await repo.GitAsync("checkout", "-b", "unmerged", root);
            repo.WriteFile("topic.txt", "topic only\n");
            var side = await repo.CommitAsync("Unmerged work");
            await repo.GitAsync("checkout", "main");
            var branch = new Commands.Branch(repo.Path, "unmerged").ForTest();

            Assert.That(await branch.DeleteLocalAsync(false), Is.False);
            Assert.That(await repo.RevParseAsync("unmerged"), Is.EqualTo(side));
            Assert.That(await branch.DeleteLocalAsync(true), Is.True);
            Assert.That((await repo.RunAsync("show-ref", "--verify", "refs/heads/unmerged")).ExitCode, Is.Not.Zero);
        }

        [Test]
        public async Task Checkout_DetachedCommit_UpdatesStatusAndRefClassification()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "first version\n");
            var first = await repo.CommitAsync("First");
            repo.WriteFile("file.txt", "second version\n");
            await repo.CommitAsync("Second");

            Assert.That(await new Commands.Checkout(repo.Path).ForTest().CommitAsync(first, false), Is.True);

            Assert.That(await new Commands.QueryCurrentBranch(repo.Path).GetResultAsync(), Is.Empty);
            Assert.That((await new Commands.QueryRepositoryStatus(repo.Path).GetResultAsync()).CurrentBranch, Is.EqualTo($"({first[..10]})"));
            var current = (await new Commands.QueryBranches(repo.Path).GetResultAsync()).Single(b => b.IsCurrent);
            Assert.That(current.IsDetachedHead, Is.True);
            Assert.That(current.Head, Is.EqualTo(first));
            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("first version\n"));
        }

        [Test]
        public async Task Tags_LightweightAndAnnotated_PreserveTargetsAndMessages()
        {
            using var repo = new GitRepository();
            var first = await repo.CommitAsync("Root subject");
            Assert.That(await new Commands.Tag(repo.Path, "v1").ForTest().AddAsync(first), Is.True);
            Assert.That(await new Commands.Tag(repo.Path, "v2").ForTest().AddAsync(first, "Release café\n\nBody with = punctuation.", false), Is.True);
            Assert.That(await new Commands.Tag(repo.Path, "v3").ForTest().AddAsync(first, string.Empty, false), Is.True);
            var second = await repo.CommitAsync("Later subject");

            Assert.That(await new Commands.Tag(repo.Path, "v1").ForTest().AddAsync(second), Is.False);
            var tags = await new Commands.QueryTags(repo.Path).GetResultAsync();
            Assert.That(tags.Select(t => (t.Name, t.SHA, t.IsAnnotated)), Is.EqualTo(new[]
            {
                ("v1", first, false), ("v2", first, true), ("v3", first, true),
            }));
            Assert.That(tags[1].Message, Is.EqualTo("Release café\n\nBody with = punctuation."));
            Assert.That(tags[1].Creator.Name, Is.EqualTo(GitTestEnvironment.UserName));
            Assert.That(tags[1].CreatorDate, Is.EqualTo(GitTestEnvironment.Timestamp));
            Assert.That(tags[2].Message, Is.Null);
            var refs = await new Commands.QueryRefsContainsCommit(repo.Path, first).GetResultAsync();
            Assert.That(refs.Select(d => (d.Type, d.Name)), Is.EquivalentTo(new[]
            {
                (Models.DecoratorType.LocalBranchHead, "main"), (Models.DecoratorType.Tag, "v1"),
                (Models.DecoratorType.Tag, "v2"), (Models.DecoratorType.Tag, "v3"),
            }));

            Assert.That(await new Commands.Tag(repo.Path, "v2").ForTest().DeleteAsync(), Is.True);
            Assert.That((await new Commands.QueryTags(repo.Path).GetResultAsync()).Select(t => t.Name), Is.EqualTo(new[] { "v1", "v3" }));
        }
    }
}
