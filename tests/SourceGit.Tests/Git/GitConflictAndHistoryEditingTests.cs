using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GitConflictAndHistoryEditingTests
    {
        [TestCase(Models.ConflictReason.BothModified)]
        [TestCase(Models.ConflictReason.BothAdded)]
        [TestCase(Models.ConflictReason.DeletedByThem)]
        [TestCase(Models.ConflictReason.DeletedByUs)]
        public async Task MergeConflict_LocalChanges_ReportsSpecificConflictReason(Models.ConflictReason reason)
        {
            using var repo = new GitRepository();
            await CreateConflict(repo, reason);

            var change = (await new Commands.QueryLocalChanges(repo.Path).GetResultAsync()).Single();

            Assert.That(change.Path, Is.EqualTo("conflict.txt"));
            Assert.That(change.ConflictReason, Is.EqualTo(reason));
            Assert.That(change.Index, Is.EqualTo(Models.ChangeState.None));
            Assert.That(change.WorkTree, Is.EqualTo(Models.ChangeState.Conflicted));
            Assert.That(change.IsConflicted, Is.True);
            Assert.That(await repo.GitAsync("ls-files", "--unmerged"), Is.Not.Empty);
        }

        [TestCase(false, TestName = "Checkout_UseMine_ResolvesContentBeforeIndex")]
        [TestCase(true, TestName = "Checkout_UseTheirs_ResolvesContentBeforeIndex")]
        public async Task MergeConflict_ChooseSide_ResolvesTextBeforeStaging(bool useTheirs)
        {
            using var repo = new GitRepository();
            await CreateConflict(repo, Models.ConflictReason.BothModified);
            var change = (await new Commands.QueryLocalChanges(repo.Path).GetResultAsync()).Single();
            Assert.That(await new Commands.QueryConflictFileState(repo.Path, change).GetResultAsync(), Is.EqualTo(Models.ConflictFileState.UnmergedText));
            var checkout = new Commands.Checkout(repo.Path).ForTest();

            Assert.That(useTheirs ? await checkout.UseTheirsAsync(["conflict.txt"]) : await checkout.UseMineAsync(["conflict.txt"]), Is.True);

            Assert.That(repo.ReadFile("conflict.txt"), Is.EqualTo(useTheirs ? "theirs\n" : "ours\n"));
            Assert.That(await new Commands.QueryConflictFileState(repo.Path, change).GetResultAsync(), Is.EqualTo(Models.ConflictFileState.Resolved));
            Assert.That((await new Commands.QueryLocalChanges(repo.Path).GetResultAsync()).Single().IsConflicted, Is.True);
            Assert.That(await new Commands.Add(repo.Path, repo.CreatePathspec("conflict.txt")).ForTest().ExecAsync(), Is.True);
            Assert.That(await repo.GitAsync("ls-files", "--unmerged"), Is.Empty);
            Assert.That(await repo.GitAsync("show", ":conflict.txt"), Is.EqualTo(useTheirs ? "theirs\n" : "ours\n"));
        }

        [Test]
        public async Task MergeConflict_BinaryFile_ReportsUnmergedBinary()
        {
            using var repo = new GitRepository();
            repo.WriteBytes("conflict.bin", [0, 1, 2]);
            var root = await repo.CommitAsync("Binary root");
            await repo.GitAsync("checkout", "-b", "topic", root);
            repo.WriteBytes("conflict.bin", [0, 3, 4]);
            await repo.CommitAsync("Their binary");
            await repo.GitAsync("checkout", "main");
            repo.WriteBytes("conflict.bin", [0, 5, 6]);
            await repo.CommitAsync("Our binary");

            Assert.That(await new Commands.Merge(repo.Path, "topic", string.Empty, false).ForTest().ExecAsync(), Is.False);
            var change = (await new Commands.QueryLocalChanges(repo.Path).GetResultAsync()).Single();

            Assert.That(change.ConflictReason, Is.EqualTo(Models.ConflictReason.BothModified));
            Assert.That(await new Commands.QueryConflictFileState(repo.Path, change).GetResultAsync(), Is.EqualTo(Models.ConflictFileState.UnmergedBinary));
        }

        [Test]
        public async Task Merge_FastForwardOnly_AdvancesToTarget()
        {
            using var repo = new GitRepository();
            var root = await repo.CommitAsync("Root");
            await repo.GitAsync("checkout", "-b", "topic", root);
            repo.WriteFile("topic.txt", "topic content\n");
            var topic = await repo.CommitAsync("Topic");
            await repo.GitAsync("checkout", "main");

            Assert.That(await new Commands.Merge(repo.Path, "topic", "--ff-only", false).ForTest().ExecAsync(), Is.True);

            Assert.That(await repo.HeadAsync(), Is.EqualTo(topic));
            Assert.That(await new Commands.QueryCurrentBranch(repo.Path).GetResultAsync(), Is.EqualTo("main"));
            Assert.That(repo.ReadFile("topic.txt"), Is.EqualTo("topic content\n"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Merge_DivergedIndependentChanges_HonorsAutoCommit(bool autoCommit)
        {
            using var repo = new GitRepository();
            var root = await repo.CommitAsync("Root");
            repo.WriteFile("main.txt", "main content\n");
            var main = await repo.CommitAsync("Main work");
            await repo.GitAsync("checkout", "-b", "topic", root);
            repo.WriteFile("topic.txt", "topic content\n");
            var topic = await repo.CommitAsync("Topic work");
            await repo.GitAsync("checkout", "main");

            Assert.That(await new Commands.Merge(repo.Path, new List<string> { "topic" }, autoCommit, "ort").ForTest().ExecAsync(), Is.True);

            Assert.That(repo.ReadFile("main.txt"), Is.EqualTo("main content\n"));
            Assert.That(repo.ReadFile("topic.txt"), Is.EqualTo("topic content\n"));
            var head = await new Commands.QuerySingleCommit(repo.Path, "HEAD").GetResultAsync();
            if (autoCommit)
            {
                Assert.That(head.SHA, Is.Not.EqualTo(main));
                Assert.That(head.Parents, Is.EqualTo(new[] { main, topic }));
                Assert.That(await repo.GitAsync("status", "--porcelain"), Is.Empty);
            }
            else
            {
                Assert.That(head.SHA, Is.EqualTo(main));
                Assert.That(await repo.RevParseAsync("MERGE_HEAD"), Is.EqualTo(topic));
                Assert.That(await repo.GitAsync("show", ":topic.txt"), Is.EqualTo("topic content\n"));
            }
        }

        [Test]
        public async Task CherryPick_NoCommit_StagesChangesWithoutMovingHead()
        {
            using var repo = new GitRepository();
            var (main, topic) = await CreatePickableCommit(repo);

            Assert.That(await new Commands.CherryPick(repo.Path, topic, true, false, string.Empty).ForTest().ExecAsync(), Is.True);

            Assert.That(await repo.HeadAsync(), Is.EqualTo(main));
            Assert.That(await repo.GitAsync("show", ":picked.txt"), Is.EqualTo("picked content\n"));
            Assert.That(repo.ReadFile("picked.txt"), Is.EqualTo("picked content\n"));
            Assert.That((await repo.GitAsync("diff", "--cached", "--name-only")).Trim(), Is.EqualTo("picked.txt"));
        }

        [Test]
        public async Task CherryPick_AutoCommit_AppendsSourceReference()
        {
            using var repo = new GitRepository();
            var (main, topic) = await CreatePickableCommit(repo);

            Assert.That(await new Commands.CherryPick(repo.Path, topic, false, true, string.Empty).ForTest().ExecAsync(), Is.True);

            var head = await new Commands.QuerySingleCommit(repo.Path, "HEAD").GetResultAsync();
            Assert.That(head.Parents, Is.EqualTo(new[] { main }));
            Assert.That(head.SHA, Is.Not.EqualTo(topic));
            Assert.That(new Commands.QueryCommitFullMessage(repo.Path, head.SHA).GetResult(),
                Is.EqualTo($"Picked subject\n\n(cherry picked from commit {topic})"));
            Assert.That(await repo.GitAsync("status", "--porcelain"), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Revert_CommitOptions_RestoreOriginalContent(bool autoCommit)
        {
            using var repo = new GitRepository();
            repo.WriteFile("kept.txt", "base\n");
            var root = await repo.CommitAsync("Root");
            repo.WriteFile("added.txt", "to revert\n");
            var changed = await repo.CommitAsync("Add file");

            Assert.That(await new Commands.Revert(repo.Path, changed, autoCommit).ForTest().ExecAsync(), Is.True);

            Assert.That(File.Exists(Path.Combine(repo.Path, "added.txt")), Is.False);
            Assert.That(repo.ReadFile("kept.txt"), Is.EqualTo("base\n"));
            Assert.That((await repo.GitAsync("write-tree")).Trim(), Is.EqualTo(await repo.RevParseAsync($"{root}^{{tree}}")));
            var head = await new Commands.QuerySingleCommit(repo.Path, "HEAD").GetResultAsync();
            if (autoCommit)
            {
                Assert.That(head.SHA, Is.Not.EqualTo(changed));
                Assert.That(head.Parents, Is.EqualTo(new[] { changed }));
                Assert.That(await repo.GitAsync("status", "--porcelain"), Is.Empty);
            }
            else
            {
                Assert.That(head.SHA, Is.EqualTo(changed));
                Assert.That((await repo.GitAsync("diff", "--cached", "--name-status")).Trim(), Is.EqualTo("D\tadded.txt"));
            }
        }

        [Test]
        public async Task AncestryAndPickableCommits_RespectDivergenceAndPatchEquivalence()
        {
            using var repo = new GitRepository();
            var (main, topic) = await CreatePickableCommit(repo);
            var root = await repo.RevParseAsync($"{main}^");

            Assert.That(await new Commands.MergeBase(repo.Path, main, topic).GetResultAsync(), Is.EqualTo(root));
            Assert.That(await new Commands.IsAncestor(repo.Path, root, main).GetResultAsync(), Is.True);
            Assert.That(await new Commands.IsAncestor(repo.Path, main, main).GetResultAsync(), Is.True);
            Assert.That(await new Commands.IsAncestor(repo.Path, main, root).GetResultAsync(), Is.False);
            Assert.That(await new Commands.IsAncestor(repo.Path, main, topic).GetResultAsync(), Is.False);
            Assert.That(await new Commands.MergeBase(repo.Path, main, "missing-test-ref").GetResultAsync(), Is.Empty);
            Assert.That((await new Commands.QueryPickableCommits(repo.Path, main, topic).GetResultAsync()).Select(c => c.SHA), Is.EqualTo(new[] { topic }));

            await repo.GitAsync("cherry-pick", topic);
            Assert.That(await repo.HeadAsync(), Is.Not.EqualTo(topic));
            Assert.That(await new Commands.QueryPickableCommits(repo.Path, "HEAD", topic).GetResultAsync(), Is.Empty);
        }

        [Test]
        public async Task Rebase_AutoStash_ReappliesWorkingEditsOntoNewParent()
        {
            using var repo = new GitRepository();
            repo.WriteFile("working.txt", "base\n");
            var root = await repo.CommitAsync("Root");
            repo.WriteFile("main.txt", "local commit\n");
            var previous = await repo.CommitAsync("Local work");
            await repo.GitAsync("checkout", "-b", "topic", root);
            repo.WriteFile("topic.txt", "remote commit\n");
            var topic = await repo.CommitAsync("Topic work");
            await repo.GitAsync("checkout", "main");
            repo.WriteFile("working.txt", "uncommitted edit\n");

            Assert.That(await new Commands.Rebase(repo.Path, "topic", true, true).ForTest().ExecAsync(), Is.True);

            Assert.That(await repo.HeadAsync(), Is.Not.EqualTo(previous));
            Assert.That(await repo.RevParseAsync("HEAD^"), Is.EqualTo(topic));
            Assert.That(repo.ReadFile("main.txt"), Is.EqualTo("local commit\n"));
            Assert.That(repo.ReadFile("topic.txt"), Is.EqualTo("remote commit\n"));
            Assert.That(repo.ReadFile("working.txt"), Is.EqualTo("uncommitted edit\n"));
            Assert.That(await repo.GitAsync("show", ":working.txt"), Is.EqualTo("base\n"));
        }

        [Test]
        public async Task QueryCommitsForInteractiveRebase_PreservesMultilineMessages()
        {
            using var repo = new GitRepository();
            var root = await repo.CommitAsync("Root");
            var second = await repo.CommitAsync("Second\n\nSecond body");
            var third = await repo.CommitAsync("Third\n\nThird body\n\nTrailer: value");

            var commits = await new Commands.QueryCommitsForInteractiveRebase(repo.Path, root).GetResultAsync();

            Assert.That(commits.Select(c => c.Commit.SHA), Is.EqualTo(new[] { third, second }));
            Assert.That(commits.Select(c => c.Message.TrimEnd('\r', '\n')), Is.EqualTo(new[]
            {
                "Third\n\nThird body\n\nTrailer: value", "Second\n\nSecond body",
            }));
            Assert.That(commits[0].Commit.Parents, Is.EqualTo(new[] { second }));
            Assert.That(commits[1].Commit.Author.Name, Is.EqualTo(GitTestEnvironment.UserName));
        }

        private static async Task CreateConflict(GitRepository repo, Models.ConflictReason reason)
        {
            repo.WriteFile("anchor.txt", "anchor\n");
            if (reason != Models.ConflictReason.BothAdded)
                repo.WriteFile("conflict.txt", "base\n");
            var root = await repo.CommitAsync("Conflict base");
            await repo.GitAsync("checkout", "-b", "topic", root);
            if (reason == Models.ConflictReason.DeletedByThem)
                File.Delete(Path.Combine(repo.Path, "conflict.txt"));
            else
                repo.WriteFile("conflict.txt", "theirs\n");
            await repo.CommitAsync("Their change");
            await repo.GitAsync("checkout", "main");
            if (reason == Models.ConflictReason.DeletedByUs)
                File.Delete(Path.Combine(repo.Path, "conflict.txt"));
            else
                repo.WriteFile("conflict.txt", "ours\n");
            await repo.CommitAsync("Our change");
            Assert.That(await new Commands.Merge(repo.Path, "topic", string.Empty, false).ForTest().ExecAsync(), Is.False);
        }

        private static async Task<(string Main, string Topic)> CreatePickableCommit(GitRepository repo)
        {
            var root = await repo.CommitAsync("Root");
            repo.WriteFile("main.txt", "main content\n");
            var main = await repo.CommitAsync("Main work");
            await repo.GitAsync("checkout", "-b", "topic", root);
            repo.WriteFile("picked.txt", "picked content\n");
            var topic = await repo.CommitAsync("Picked subject");
            await repo.GitAsync("checkout", "main");
            return (main, topic);
        }
    }
}
