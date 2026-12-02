using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class GitDiscardSubmoduleFixTests
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task DiscardUntracked_StagedSubmodule_PreservesIndexAndUnsavedContent(bool renamed)
        {
            using var module = new GitRepository();
            module.WriteFile("tracked.txt", "module base\n");
            await module.CommitAsync("Module");
            using var repo = new GitRepository();
            await repo.CommitAsync("Parent");
            await repo.GitAsync("-c", "protocol.file.allow=always", "submodule", "add", "--", module.Path, "module");
            var path = "module";
            if (renamed)
            {
                await repo.CommitAsync("Track module");
                await repo.GitAsync("mv", "module", "renamed-module");
                path = "renamed-module";
            }
            repo.WriteFile(path + "/unsaved.txt", "unsaved module bytes\n");
            repo.WriteFile("ordinary-untracked.txt", "remove me\n");
            var index = await repo.GitAsync("write-tree");

            await Commands.Discard.AllAsync(repo.Path, false, true, false, null);

            Assert.Equal(index, await repo.GitAsync("write-tree"));
            Assert.Equal("unsaved module bytes\n", repo.ReadFile(path + "/unsaved.txt"));
            Assert.Equal("module base\n", repo.ReadFile(path + "/tracked.txt"));
            Assert.False(File.Exists(Path.Combine(repo.Path, "ordinary-untracked.txt")));
        }

        [Fact]
        public async Task DiscardUntracked_DetachedSubmodule_RemovesUntrackedDirectory()
        {
            using var module = new GitRepository();
            module.WriteFile("tracked.txt", "module base\n");
            await module.CommitAsync("Module");
            using var repo = new GitRepository();
            await repo.CommitAsync("Parent");
            await repo.GitAsync("-c", "protocol.file.allow=always", "submodule", "add", "--", module.Path, "module");
            await repo.GitAsync("reset", "HEAD");
            repo.WriteFile("module/unsaved.txt", "selected untracked module\n");

            await Commands.Discard.AllAsync(repo.Path, false, true, false, null);

            Assert.False(Directory.Exists(Path.Combine(repo.Path, "module")));
        }
    }
}
