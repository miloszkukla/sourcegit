using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GitRemotesAndWorktreesTests
    {
        [Test]
        public async Task Remotes_LocalConfiguration_RoundTripsSortedMetadata()
        {
            using var repo = new GitRepository();
            using var firstRemote = new GitRepository(bare: true);
            using var secondRemote = new GitRepository(bare: true);
            var command = new Commands.Remote(repo.Path).ForTest();

            Assert.That(await command.AddAsync("zeta", firstRemote.Path), Is.True);
            Assert.That(await command.AddAsync("alpha", secondRemote.Path), Is.True);
            Assert.That(await command.AddAsync("alpha", firstRemote.Path), Is.False);
            Assert.That(await command.SetURLAsync("alpha", firstRemote.Path, false, true), Is.True);
            await repo.GitAsync("config", "remote.alpha.sshkey", "inert-test-key");
            await repo.GitAsync("config", "remote.alpha.disableautofetch", "true");
            var remotes = await new Commands.QueryRemotes(repo.Path).GetResultAsync();

            Assert.That(remotes.Select(r => r.Name), Is.EqualTo(new[] { "alpha", "zeta" }));
            Assert.That(remotes[0].URL, Is.EqualTo(secondRemote.Path));
            Assert.That(remotes[0].PushURL, Is.EqualTo(firstRemote.Path));
            Assert.That(remotes[0].PrivateSSHKey, Is.EqualTo("inert-test-key"));
            Assert.That(remotes[0].DisableAutoFetch, Is.True);
            Assert.That(remotes[1].URL, Is.EqualTo(firstRemote.Path));
            Assert.That(remotes[1].PushURL, Is.Null);
            Assert.That(remotes[1].DisableAutoFetch, Is.False);

            Assert.That(await command.RenameAsync("alpha", "beta"), Is.True);
            Assert.That(await command.SetURLAsync("beta", firstRemote.Path, true, true), Is.True);
            Assert.That(await command.DeleteAsync("zeta"), Is.True);
            var remaining = (await new Commands.QueryRemotes(repo.Path).GetResultAsync()).Single();
            Assert.That(remaining.Name, Is.EqualTo("beta"));
            Assert.That(remaining.URL, Is.EqualTo(secondRemote.Path));
            Assert.That(remaining.PushURL, Is.Null);
            Assert.That(remaining.DisableAutoFetch, Is.True);
        }

        [Test]
        public async Task FetchAndPush_LocalBareRemote_UpdateTrackingStateAndTagSelection()
        {
            using var remote = new GitRepository(bare: true);
            using var local = new GitRepository();
            using var peer = new GitRepository();
            local.WriteFile("common.txt", "base\n");
            var original = await local.CommitAsync("Shared base");
            await local.GitAsync("remote", "add", "origin", remote.Path);
            var remoteModel = new Models.Remote { Name = "origin", URL = remote.Path };
            var localBranch = new Models.Branch { Name = "main", FullName = "refs/heads/main", Head = original, IsLocal = true };
            var remoteBranch = new Models.Branch { Name = "main", FullName = "refs/remotes/origin/main", Remote = "origin" };

            Assert.That(await new Commands.Push(local.Path, localBranch, remoteModel, remoteBranch, false, false, true, false, true).ForTest().ExecAsync(), Is.True);
            Assert.That(await remote.RevParseAsync("refs/heads/main"), Is.EqualTo(original));
            Assert.That(await new Commands.QueryUpstreamOfCurrentBranch(local.Path).GetResultAsync(), Is.EqualTo("refs/remotes/origin/main"));
            await AttachPeer(peer, remote);
            peer.WriteFile("remote.txt", "remote work\n");
            var remoteHead = await peer.CommitAsync("Remote advance");
            await peer.GitAsync("tag", "remote-tag");
            await peer.GitAsync("push", "origin", "main", "--tags");
            local.WriteFile("local.txt", "local work\n");
            var localHead = await local.CommitAsync("Local advance");

            Assert.That(await new Commands.Fetch(local.Path, remoteModel, noTags: true, force: false).ForTest().ExecAsync(), Is.True);
            Assert.That(await new Commands.QueryTags(local.Path).GetResultAsync(), Is.Empty);
            var branches = await new Commands.QueryBranches(local.Path).GetResultAsync();
            var current = branches.Single(b => b.IsLocal && b.Name == "main");
            Assert.That(current.Head, Is.EqualTo(localHead));
            Assert.That(current.Ahead, Is.EqualTo(new[] { localHead }));
            Assert.That(current.Behind, Is.EqualTo(new[] { remoteHead }));
            Assert.That(current.IsUpstreamGone, Is.False);
            Assert.That(branches.Single(b => !b.IsLocal).Head, Is.EqualTo(remoteHead));
            var status = await new Commands.QueryRepositoryStatus(local.Path).GetResultAsync();
            Assert.That((status.Ahead, status.Behind, status.HasLocalChanges), Is.EqualTo((1, 1, false)));
            Assert.That(await new Commands.DoesBranchExistOnRemote(local.Path, remoteModel, remoteBranch).GetResultAsync(), Is.True);
            Assert.That(await new Commands.DoesBranchExistOnRemote(local.Path, remoteModel, new Models.Branch { Name = "missing-test-branch" }).GetResultAsync(), Is.False);
            Assert.That(await new Commands.Fetch(local.Path, remoteModel, noTags: false, force: false).ForTest().ExecAsync(), Is.True);
            Assert.That((await new Commands.QueryTags(local.Path).GetResultAsync()).Select(t => (t.Name, t.SHA)),
                Is.EqualTo(new[] { ("remote-tag", remoteHead) }));

            var branchCommand = new Commands.Branch(local.Path, "main").ForTest();
            Assert.That(await branchCommand.SetUpstreamAsync(null), Is.True);
            Assert.That(await new Commands.QueryUpstreamOfCurrentBranch(local.Path).GetResultAsync(), Is.Empty);
            Assert.That(await branchCommand.SetUpstreamAsync(remoteBranch), Is.True);
            Assert.That(await new Commands.QueryUpstreamOfCurrentBranch(local.Path).GetResultAsync(), Is.EqualTo("refs/remotes/origin/main"));
            await local.GitAsync("update-ref", "-d", "refs/remotes/origin/main");
            Assert.That((await new Commands.QueryBranches(local.Path).GetResultAsync()).Single(b => b.IsLocal).IsUpstreamGone, Is.True);
        }

        [Test]
        public async Task Push_StaleLease_ProtectsRemoteAdvanceUntilFetched()
        {
            using var remote = new GitRepository(bare: true);
            using var local = new GitRepository();
            using var peer = new GitRepository();
            await PublishBase(local, remote);
            await AttachPeer(peer, remote);
            local.WriteFile("local.txt", "local work\n");
            var localHead = await local.CommitAsync("Local work");
            peer.WriteFile("peer.txt", "peer work\n");
            var peerHead = await peer.CommitAsync("Peer work");
            await peer.GitAsync("push", "origin", "main");
            var remoteModel = new Models.Remote { Name = "origin", URL = remote.Path };
            var localBranch = new Models.Branch { Name = "main", IsLocal = true };
            var remoteBranch = new Models.Branch { Name = "main", Remote = "origin" };
            var push = new Commands.Push(local.Path, localBranch, remoteModel, remoteBranch, false, false, false, true, true).ForTest();

            Assert.That(await push.ExecAsync(), Is.False);
            Assert.That(await remote.RevParseAsync("refs/heads/main"), Is.EqualTo(peerHead));
            Assert.That(await local.HeadAsync(), Is.EqualTo(localHead));

            Assert.That(await new Commands.Fetch(local.Path, remoteModel).ForTest().ExecAsync(), Is.True);
            Assert.That(await push.ExecAsync(), Is.True);
            Assert.That(await remote.RevParseAsync("refs/heads/main"), Is.EqualTo(localHead));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Pull_LocalDivergence_HonorsMergeOrRebaseChoice(bool useRebase)
        {
            using var remote = new GitRepository(bare: true);
            using var local = new GitRepository();
            using var peer = new GitRepository();
            await PublishBase(local, remote);
            await AttachPeer(peer, remote);
            local.WriteFile("local.txt", "local work\n");
            var previous = await local.CommitAsync("Local work");
            peer.WriteFile("remote.txt", "remote work\n");
            var upstream = await peer.CommitAsync("Upstream work");
            await peer.GitAsync("push", "origin", "main");
            var remoteModel = new Models.Remote { Name = "origin", URL = remote.Path };
            var remoteBranch = new Models.Branch { Name = "main", Remote = "origin" };

            Assert.That(await new Commands.Pull(local.Path, remoteModel, remoteBranch, useRebase).ForTest().ExecAsync(), Is.True);

            var head = await new Commands.QuerySingleCommit(local.Path, "HEAD").GetResultAsync();
            Assert.That(head.SHA, Is.Not.EqualTo(previous));
            Assert.That(head.Parents, Is.EqualTo(useRebase ? new[] { upstream } : new[] { previous, upstream }));
            Assert.That(local.ReadFile("local.txt"), Is.EqualTo("local work\n"));
            Assert.That(local.ReadFile("remote.txt"), Is.EqualTo("remote work\n"));
            Assert.That(await local.GitAsync("status", "--porcelain"), Is.Empty);
        }

        [Test]
        public async Task Clone_LocalBareRemote_PreservesContentInSpacedDestination()
        {
            using var remote = new GitRepository(bare: true);
            using var local = new GitRepository();
            await PublishBase(local, remote);
            var expected = await local.HeadAsync();
            var destination = local.SiblingPath("cloned café folder");

            Assert.That(await new Commands.Clone(local.Path, local.RootPath, remote.Path, "cloned café folder", string.Empty, string.Empty).ForTest().ExecAsync(), Is.True);

            var head = await GitRepository.RunAtAsync(destination, ["rev-parse", "HEAD"]);
            Assert.That(head.ExitCode, Is.Zero);
            Assert.That(head.StdOut.Trim(), Is.EqualTo(expected));
            Assert.That(await File.ReadAllTextAsync(Path.Combine(destination, "common.txt")), Is.EqualTo("base\n"));
            Assert.That((await new Commands.QueryRemotes(destination).GetResultAsync()).Single().URL, Is.EqualTo(remote.Path));
            Assert.That((await new Commands.QueryBranches(destination).GetResultAsync()).Select(b => (b.Name, b.IsLocal)),
                Is.EquivalentTo(new[] { ("main", true), ("main", false) }));
        }

        [Test]
        public async Task Worktrees_AddLockRemove_ShareObjectsAndRespectDirtyRemoval()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "base\n");
            var head = await repo.CommitAsync("Worktree base");
            var linked = repo.SiblingPath("linked worktree");
            var command = new Commands.Worktree(repo.Path).ForTest();

            Assert.That(await command.AddAsync(linked, "worktree-branch"), Is.True);

            var worktrees = await command.ReadAllAsync();
            Assert.That(worktrees, Has.Count.EqualTo(2));
            var added = worktrees.Single(w => GitTestCommands.NormalizePath(w.FullPath) == linked);
            Assert.That(added.Head, Is.EqualTo(head));
            Assert.That(added.Branch, Is.EqualTo("refs/heads/worktree-branch"));
            Assert.That((added.IsBare, added.IsDetached, added.IsLocked), Is.EqualTo((false, false, false)));
            Assert.That(GitTestCommands.NormalizePath((await new Commands.QueryRepositoryRootPath(linked).GetResultAsync()).StdOut), Is.EqualTo(linked));
            var rawGitDir = await GitRepository.RunAtAsync(linked, ["rev-parse", "--absolute-git-dir"]);
            Assert.That(rawGitDir.ExitCode, Is.Zero);
            var gitDir = new Commands.QueryGitDir(linked).GetResult();
            Assert.That(GitTestCommands.NormalizePath(gitDir), Is.EqualTo(GitTestCommands.NormalizePath(rawGitDir.StdOut)));
            Assert.That(Directory.Exists(gitDir), Is.True);
            Assert.That(gitDir, Is.Not.EqualTo(Path.Combine(repo.Path, ".git")));
            Assert.That(await new Commands.QueryGitCommonDir(linked).GetResultAsync(), Is.EqualTo(Path.Combine(repo.Path, ".git")));
            var branch = (await new Commands.QueryBranches(repo.Path).GetResultAsync()).Single(b => b.Name == "worktree-branch");
            Assert.That(GitTestCommands.NormalizePath(branch.WorktreePath), Is.EqualTo(linked));
            Assert.That(branch.HasWorktree, Is.True);

            Assert.That(await command.LockAsync(linked), Is.True);
            Assert.That((await command.ReadAllAsync()).Single(w => GitTestCommands.NormalizePath(w.FullPath) == linked).IsLocked, Is.True);
            Assert.That(await command.UnlockAsync(linked), Is.True);
            Assert.That((await command.ReadAllAsync()).Single(w => GitTestCommands.NormalizePath(w.FullPath) == linked).IsLocked, Is.False);
            await File.WriteAllTextAsync(Path.Combine(linked, "file.txt"), "dirty linked worktree\n");
            Assert.That(await command.RemoveAsync(linked, false), Is.False);
            Assert.That(await File.ReadAllTextAsync(Path.Combine(linked, "file.txt")), Is.EqualTo("dirty linked worktree\n"));
            Assert.That(await command.RemoveAsync(linked, true), Is.True);
            Assert.That(Directory.Exists(linked), Is.False);
            Assert.That((await command.ReadAllAsync()).Select(w => GitTestCommands.NormalizePath(w.FullPath)), Is.EqualTo(new[] { repo.Path }));
            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("base\n"));
        }

        [Test]
        public async Task Worktrees_ExistingBranch_CannotBeCheckedOutTwice()
        {
            using var repo = new GitRepository();
            var head = await repo.CommitAsync("Root");
            await repo.GitAsync("branch", "topic", head);
            var command = new Commands.Worktree(repo.Path).ForTest();
            var first = repo.SiblingPath("first-linked");
            var second = repo.SiblingPath("second-linked");

            Assert.That(await command.AddWithLocalBranchAsync(first, "topic"), Is.True);
            Assert.That(await command.AddWithLocalBranchAsync(second, "topic"), Is.False);

            var worktrees = await command.ReadAllAsync();
            Assert.That(worktrees, Has.Count.EqualTo(2));
            Assert.That(worktrees.Single(w => w.Branch == "refs/heads/topic").Head, Is.EqualTo(head));
            Assert.That(worktrees.Any(w => GitTestCommands.NormalizePath(w.FullPath) == second), Is.False);
        }

        [Test]
        public async Task Worktrees_ReadAll_ParsesBareAndDetachedEntries()
        {
            using var bare = new GitRepository(bare: true);
            var bareEntry = (await new Commands.Worktree(bare.Path).ReadAllAsync()).Single();
            Assert.That(bareEntry.IsBare, Is.True);
            Assert.That(bareEntry.Branch, Is.Empty);
            Assert.That(bareEntry.Head, Is.Empty);

            using var repo = new GitRepository();
            var head = await repo.CommitAsync("Root");
            var detachedPath = repo.SiblingPath("detached-linked");
            await repo.GitAsync("worktree", "add", "--detach", detachedPath, head);

            var detached = (await new Commands.Worktree(repo.Path).ReadAllAsync()).Single(w => w.IsDetached);
            Assert.That(detached.Head, Is.EqualTo(head));
            Assert.That(detached.Branch, Is.Empty);
            Assert.That(detached.IsBare, Is.False);
            Assert.That(GitTestCommands.NormalizePath(detached.FullPath), Is.EqualTo(detachedPath));
        }

        private static async Task PublishBase(GitRepository local, GitRepository remote)
        {
            local.WriteFile("common.txt", "base\n");
            await local.CommitAsync("Shared base");
            await local.GitAsync("remote", "add", "origin", remote.Path);
            await local.GitAsync("push", "--set-upstream", "origin", "main");
        }

        private static async Task AttachPeer(GitRepository peer, GitRepository remote)
        {
            await peer.GitAsync("remote", "add", "origin", remote.Path);
            await peer.GitAsync("fetch", "origin");
            await peer.GitAsync("checkout", "-B", "main", "origin/main");
        }
    }
}
