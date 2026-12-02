using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class GitAmendIndexFixTests
    {
        [Theory]
        [InlineData("sha1", false)]
        [InlineData("sha1", true)]
        [InlineData("sha256", false)]
        [InlineData("sha256", true)]
        public async Task AmendUnstage_NulRecordsAndObjectFormat_RestoreExactlyTheParentIndex(string objectFormat, bool unusualPaths)
        {
            using var repo = new GitRepository(objectFormat: objectFormat);
            var suffix = unusualPaths ? "\tline\ncarriage\r\".txt" : ".txt";
            var addedPath = "added" + suffix;
            var modifiedPath = "modified" + suffix;
            var deletedPath = "deleted" + suffix;
            var oldPath = "old" + suffix;
            var newPath = "new" + suffix;
            var parent = await GitObjectFixture.WriteRevisionAsync(repo, null,
                (modifiedPath, "parent modified\n"), (deletedPath, "parent deleted\n"), (oldPath, "unchanged renamed bytes\n"), ("untouched.txt", "keep\n"));
            var child = await GitObjectFixture.WriteRevisionAsync(repo, parent,
                (modifiedPath, "child modified\n"), (addedPath, "child added\n"), (newPath, "unchanged renamed bytes\n"), ("untouched.txt", "keep\n"));
            await repo.GitAsync("update-ref", "HEAD", child);
            await repo.GitAsync("read-tree", child);
            repo.WriteFile("unsaved.txt", "worktree remains unchanged\n");
            var changes = new Commands.QueryStagedChangesWithAmend(repo.Path).GetResult();
            Assert.Equal(new[] { Models.ChangeState.Added, Models.ChangeState.Deleted, Models.ChangeState.Modified, Models.ChangeState.Renamed }.Order(), changes.Select(c => c.Index).Order());
            Assert.All(changes, c => Assert.Equal(objectFormat == "sha256" ? 64 : 40, c.DataForAmend.ObjectHash.Length));

            Assert.True(await new Commands.UpdateIndexInfo(repo.Path, changes).ExecAsync());

            Assert.Equal(await repo.RevParseAsync(parent + "^{tree}"), (await repo.GitAsync("write-tree")).Trim());
            Assert.Equal(child, await repo.HeadAsync());
            Assert.Equal("worktree remains unchanged\n", repo.ReadFile("unsaved.txt"));
        }
    }
}
