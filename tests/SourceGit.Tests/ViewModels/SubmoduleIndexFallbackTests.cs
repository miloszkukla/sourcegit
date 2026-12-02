using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class SubmoduleIndexFallbackTests
    {
        [AvaloniaFact]
        public async Task AutoUpdateSubmodules_MissingWorkingGitmodules_UsesIndexedConfiguration()
        {
            using var source = new GitRepository();
            source.WriteFile("tracked.txt", "first\n");
            var first = await source.CommitAsync("First");
            using var git = new GitRepository();
            await git.GitAsync("submodule", "add", "--", source.Path, "module");
            await git.CommitAsync("Add module");
            source.WriteFile("tracked.txt", "second\n");
            var second = await source.CommitAsync("Second");
            var module = Path.Combine(git.Path, "module");
            Assert.Equal(0, (await GitRepository.RunAtAsync(module, ["fetch", "origin"])).ExitCode);
            await git.GitAsync("checkout", "-b", "updated");
            Assert.Equal(0, (await GitRepository.RunAtAsync(module, ["checkout", "--detach", second])).ExitCode);
            await git.CommitAsync("Advance submodule");
            await git.GitAsync("checkout", "main");
            Assert.Equal(0, (await GitRepository.RunAtAsync(module, ["checkout", "--detach", first])).ExitCode);
            File.Delete(Path.Combine(git.Path, ".gitmodules"));
            await git.GitAsync("checkout", "updated");
            var repository = new ViewModels.Repository(false, git.Path, Path.Combine(git.Path, ".git"));
            repository.Settings.AskBeforeAutoUpdatingSubmodules = false;
            Assert.False(repository.MayHaveSubmodules());
            Assert.NotEmpty(await git.GitAsync("show", ":.gitmodules"));
            Assert.Equal(new[] { "module" }, await new Commands.QueryUpdatableSubmodules(git.Path, false).GetResultAsync());

            await repository.AutoUpdateSubmodulesAsync(null!);

            var head = await GitRepository.RunAtAsync(module, ["rev-parse", "HEAD"]);
            Assert.Equal(0, head.ExitCode);
            Assert.Equal(second, head.StdOut.Trim());
            Assert.Equal("second\n", git.ReadFile("module/tracked.txt"));
            Assert.False(File.Exists(Path.Combine(git.Path, ".gitmodules")));
            Assert.Equal(" D .gitmodules", (await git.GitAsync("status", "--porcelain")).TrimEnd());
        }
    }
}
