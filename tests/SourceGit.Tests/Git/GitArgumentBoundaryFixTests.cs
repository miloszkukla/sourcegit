using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class GitArgumentBoundaryFixTests
    {
        [Fact]
        public async Task DeleteBranch_QuotedName_RemovesOnlyTheSelectedReference()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "Quoted loose reference filenames require a Unix filesystem.");
            using var repo = new GitRepository();
            var head = await repo.CommitAsync("Root");
            await repo.GitAsync("branch", "topic");
            await repo.GitAsync("branch", "to\"pic");

            Assert.True(await new Commands.Branch(repo.Path, "to\"pic").ForTest().DeleteLocalAsync(true));

            Assert.Equal(head, await repo.RevParseAsync("refs/heads/topic"));
            Assert.NotEqual(0, (await repo.RunAsync("show-ref", "--verify", "refs/heads/to\"pic")).ExitCode);
        }

        [Fact]
        public async Task BranchLifecycle_QuotedNames_CreateRenameCheckoutAndTrackExactReferences()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "Quoted loose reference filenames require a Unix filesystem.");
            using var repo = new GitRepository();
            var head = await repo.CommitAsync("Root");
            Assert.True(await new Commands.Branch(repo.Path, "new\"branch").ForTest().CreateAsync("main", false));
            Assert.Equal(head, await new Commands.QueryRevisionByRefName(repo.Path, "new\"branch").GetResultAsync());
            Assert.True(await new Commands.Branch(repo.Path, "new\"branch").ForTest().RenameAsync("renamed\"branch"));
            Assert.True(await new Commands.Checkout(repo.Path).ForTest().BranchAsync("renamed\"branch", false));
            Assert.Equal("renamed\"branch", (await repo.GitAsync("branch", "--show-current")).Trim());
            Assert.True(await new Commands.Checkout(repo.Path).ForTest().BranchAsync("created\"branch", "renamed\"branch", false, false));
            Assert.Equal("created\"branch", (await repo.GitAsync("branch", "--show-current")).Trim());
            var branch = new Commands.Branch(repo.Path, "created\"branch").ForTest();
            Assert.True(await branch.SetUpstreamAsync(new() { Name = "renamed\"branch", IsLocal = true }));
            Assert.Equal("refs/heads/renamed\"branch", (await repo.GitAsync("rev-parse", "--symbolic-full-name", "@{upstream}")).Trim());
            Assert.True(await branch.SetUpstreamAsync(null));
            Assert.NotEqual(0, (await repo.RunAsync("rev-parse", "@{upstream}")).ExitCode);
        }

        [Fact]
        public async Task TagsAndRemoteRefs_QuotedNames_PreservePushFetchAndDeleteTargets()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "Quoted loose reference filenames require a Unix filesystem.");
            using var remote = new GitRepository(bare: true);
            using var local = new GitRepository();
            var head = await local.CommitAsync("Root");
            const string branchName = "to\"pic";
            const string remoteName = "\"origin\"";
            var target = new Models.Remote { Name = remoteName, URL = remote.Path };
            var branch = new Models.Branch { Name = branchName, IsLocal = true };
            Assert.True(await new Commands.Branch(local.Path, branchName).ForTest().CreateAsync("main", false));
            Assert.True(await new Commands.Remote(local.Path).ForTest().AddAsync(remoteName, remote.Path));
            Assert.True(await new Commands.Push(local.Path, branch, target, branch, false, false, false, false, false).ForTest().ExecAsync());
            Assert.Equal(head, await remote.RevParseAsync("refs/heads/" + branchName));
            Assert.True(await new Commands.Fetch(local.Path, target, false, false).ForTest().ExecAsync());
            Assert.Equal(head, await local.RevParseAsync("refs/remotes/" + remoteName + "/" + branchName));
            Assert.True(await new Commands.DoesBranchExistOnRemote(local.Path, target, branch).GetResultAsync());
            Assert.Equal(remoteName, Assert.Single(await new Commands.QueryRemotes(local.Path).GetResultAsync()).Name);
            var tag = new Commands.Tag(local.Path, "v\"one").ForTest();
            Assert.True(await tag.AddAsync(branchName));
            Assert.Equal(head, await local.RevParseAsync("refs/tags/v\"one"));
            Assert.True(await new Commands.Push(local.Path, target, "refs/tags/v\"one", false).ForTest().ExecAsync());
            Assert.Equal(head, await remote.RevParseAsync("refs/tags/v\"one"));
            Assert.True(await new Commands.Push(local.Path, target, "refs/tags/v\"one", true).ForTest().ExecAsync());
            Assert.NotEqual(0, (await remote.RunAsync("show-ref", "--verify", "refs/tags/v\"one")).ExitCode);
            Assert.True(await tag.DeleteAsync());
            var annotated = new Commands.Tag(local.Path, "v\"two").ForTest();
            Assert.True(await annotated.AddAsync(branchName, "", false));
            Assert.Equal(head, await local.RevParseAsync("refs/tags/v\"two^{}"));
            Assert.True(await new Commands.Branch(local.Path, branchName).ForTest().DeleteRemoteAsync(remoteName, true));
            Assert.NotEqual(0, (await local.RunAsync("show-ref", "--verify", "refs/remotes/" + remoteName + "/" + branchName)).ExitCode);
            Assert.Equal(head, await remote.RevParseAsync("refs/heads/" + branchName));
        }

        [Fact]
        public async Task MergeResetAndWorktree_QuotedRevision_UseTheSelectedBranch()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "Quoted loose reference filenames require a Unix filesystem.");
            using var repo = new GitRepository();
            var root = await repo.CommitAsync("Root");
            await repo.GitAsync("checkout", "-b", "to\"pic");
            repo.WriteFile("topic.txt", "selected branch bytes\n");
            var topic = await repo.CommitAsync("Topic");
            await repo.GitAsync("checkout", "main");
            Assert.True(await new Commands.Merge(repo.Path, "to\"pic", "--ff-only", false).ForTest().ExecAsync());
            Assert.Equal(topic, await repo.HeadAsync());
            Assert.True(await new Commands.Reset(repo.Path, root, "--hard").ForTest().ExecAsync());
            Assert.True(await new Commands.Rebase(repo.Path, "to\"pic", false, false).ForTest().ExecAsync());
            Assert.Equal(topic, await repo.HeadAsync());
            var worktree = repo.SiblingPath("quoted branch worktree");
            Assert.True(await new Commands.Worktree(repo.Path).ForTest().AddWithLocalBranchAsync(worktree, "to\"pic"));
            var worktreeBranch = await GitRepository.RunAtAsync(worktree, ["branch", "--show-current"]);
            Assert.Equal(0, worktreeBranch.ExitCode);
            Assert.Equal("to\"pic", worktreeBranch.StdOut.Trim());
        }

        [Fact]
        public async Task HistoryAndDiff_QuotedReference_KeepRevisionBoundariesAndSearchPatterns()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "Quoted loose reference filenames require a Unix filesystem.");
            using var repo = new GitRepository();
            repo.WriteFile("selected.txt", "base\n");
            var parent = await repo.CommitAsync("Root");
            await repo.GitAsync("checkout", "-b", "feature\"branch/topic");
            repo.WriteFile("selected.txt", "topic edit\n");
            var child = await repo.CommitAsync("Topic");
            await repo.GitAsync("checkout", "main");
            var state = new Models.RepositoryUIStates
            {
                HistoryFilters = [new("refs/heads/feature\"branch", Models.FilterType.LocalBranchFolder, Models.FilterMode.Included)],
            };
            var history = await new Commands.QueryCommits(repo.Path, state.BuildHistoryParams_NormalMode(Path.Combine(repo.Path, ".git")), false).GetResultAsync();
            Assert.Equal(new[] { child, parent }, history.Select(c => c.SHA));
            state.HistoryFilters = [new("refs/heads/feature\"branch", Models.FilterType.LocalBranchFolder, Models.FilterMode.Excluded)];
            history = await new Commands.QueryCommits(repo.Path, state.BuildHistoryParams_NormalMode(Path.Combine(repo.Path, ".git")), false).GetResultAsync();
            Assert.Equal(new[] { parent }, history.Select(c => c.SHA));
            var option = new Models.DiffOption("main", "feature\"branch/topic", new Models.Change { Path = "selected.txt" });
            var diff = await new Commands.Diff(repo.Path, option, 4, false, false).ReadAsync();
            Assert.NotNull(diff.TextDiff);
            Assert.Equal("topic edit", Assert.Single(diff.TextDiff.Lines, l => l.Type == Models.TextDiffLineType.Added).Content);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task RevisionComparison_EmptyWorktreeEndpoint_PreservesOptionalArgument(bool worktreeFirst)
        {
            using var repo = new GitRepository();
            repo.WriteFile("selected.txt", "base\n");
            var head = await repo.CommitAsync("Root");
            repo.WriteFile("selected.txt", "worktree\n");
            var start = worktreeFirst ? "" : head;
            var end = worktreeFirst ? head : "";
            var changes = await new Commands.CompareRevisions(repo.Path, start, end).ReadAsync();
            Assert.Equal("selected.txt", Assert.Single(changes).Path);
            var filtered = await new Commands.CompareRevisions(repo.Path, start, end, "selected.txt").ReadAsync();
            Assert.Equal("selected.txt", Assert.Single(filtered).Path);
            var option = new Models.DiffOption(start, end, new Models.Change { Path = "selected.txt" });
            var diff = await new Commands.Diff(repo.Path, option, 4, false, false).ReadAsync();
            Assert.NotNull(diff.TextDiff);
            Assert.Equal(worktreeFirst ? "base" : "worktree", Assert.Single(diff.TextDiff.Lines, l => l.Type == Models.TextDiffLineType.Added).Content);
        }

        [Theory]
        [InlineData("empty")]
        [InlineData("quote")]
        [InlineData("backslash-before-quote")]
        [InlineData("trailing-backslash")]
        [InlineData("multiple-backslashes")]
        public async Task QuotedArgument_ProcessRoundTrip_PreservesExactValue(string valueCase)
        {
            var value = valueCase switch
            {
                "empty" => "",
                "quote" => "text \"quoted\" text",
                "backslash-before-quote" => "before\\\"after",
                "trailing-backslash" => "path with space\\",
                _ => "before\\\\\"after\\\\",
            };
            using var repo = new GitRepository();
            Assert.True(await new Commands.Config(repo.Path).ForTest().SetAsync("test.argument", value, true));
            Assert.Equal(value, (await repo.GitAsync("config", "--get", "test.argument")).TrimEnd('\n'));
        }

        [Fact]
        public async Task RemoteUrls_LocalDirectoriesWithSpaces_AddAndEditAsSingleArgument()
        {
            using var repo = new GitRepository();
            var first = repo.SiblingPath("First Remote.git");
            var second = repo.SiblingPath("Second Remote.git");
            await repo.GitAsync("init", "--bare", first);
            await repo.GitAsync("init", "--bare", second);
            var command = new Commands.Remote(repo.Path).ForTest();

            Assert.True(await command.AddAsync("origin", first));
            Assert.Equal(first, (await repo.GitAsync("remote", "get-url", "origin")).Trim());
            Assert.True(await command.SetURLAsync("origin", second, false, false));
            Assert.Equal(second, (await repo.GitAsync("remote", "get-url", "origin")).Trim());
            Assert.True(await command.SetURLAsync("origin", first, false, true));
            Assert.Equal(first, (await repo.GitAsync("remote", "get-url", "--push", "origin")).Trim());
        }

        [Fact]
        public async Task ConfigKeys_QuotedSubsection_PreservesBranchAndRemoteIdentity()
        {
            using var repo = new GitRepository();
            var config = new Commands.Config(repo.Path).ForTest();
            const string key = "branch.to\"pic.description";
            Assert.True(await config.SetAsync(key, "selected branch"));
            Assert.Equal("selected branch", await config.GetAsync(key));
            Assert.Equal("selected branch", config.Get(key));
            Assert.NotEqual(0, (await repo.RunAsync("config", "--get", "branch.topic.description")).ExitCode);
            Assert.True(await config.SetAsync(key, ""));
            Assert.NotEqual(0, (await repo.RunAsync("config", "--get", key)).ExitCode);
        }
    }
}
