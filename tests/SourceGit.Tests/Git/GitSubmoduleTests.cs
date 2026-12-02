using System.Diagnostics;

using Avalonia.Headless.XUnit;
using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class GitSubmoduleTests
    {
        [AvaloniaFact]
        public async Task DeinitSubmodule_DirtyWorktree_RequiresForce()
        {
            using var source = new GitRepository();
            source.WriteFile("tracked.txt", "original\n");
            await source.CommitAsync("Seed submodule");
            using var repo = new GitRepository();
            await repo.GitAsync("-c", "protocol.file.allow=always", "submodule", "add", "--", source.Path, "module");
            await repo.CommitAsync("Add submodule");
            repo.WriteFile("module/tracked.txt", "local change\n");

            var repository = new ViewModels.Repository(false, repo.Path, Path.Combine(repo.Path, ".git"));
            var popup = new ViewModels.DeinitSubmodule(repository, "module");
            Assert.False(popup.Force);
            var refreshed = WaitForSubmoduleRefresh(repository);
            var withoutForce = await popup.Sure();
            await refreshed;
            Assert.False(withoutForce);
            Assert.Equal("local change\n", repo.ReadFile("module/tracked.txt"));

            popup.Force = true;
            refreshed = WaitForSubmoduleRefresh(repository);
            var withForce = await popup.Sure();
            await refreshed;
            Assert.True(withForce);
            Assert.False(File.Exists(Path.Combine(repo.Path, "module", "tracked.txt")));
            Assert.NotEqual(0, (await repo.RunAsync("config", "--get", "submodule.module.url")).ExitCode);
        }

        [AvaloniaFact]
        public async Task AutoUpdateSubmodules_WithoutModules_SkipsGit_AndUpdatesExistingModule()
        {
            using var source = new GitRepository();
            source.WriteFile("tracked.txt", "first\n");
            var first = await source.CommitAsync("First submodule revision");
            using var repo = new GitRepository();
            var repository = new ViewModels.Repository(false, repo.Path, Path.Combine(repo.Path, ".git"));
            repository.Settings.AskBeforeAutoUpdatingSubmodules = false;
            var trace = repo.SiblingPath("git-trace.log");
            var oldTrace = Environment.GetEnvironmentVariable("GIT_TRACE");
            try
            {
                Environment.SetEnvironmentVariable("GIT_TRACE", trace);
                await repo.GitAsync("--version");
                Assert.True(File.Exists(trace), "The Git trace must be active before checking for a skipped process.");
                File.Delete(trace);
                await repository.AutoUpdateSubmodulesAsync(null!);
                Assert.False(File.Exists(trace), "A repository without .gitmodules should not start Git.");
            }
            finally
            {
                Environment.SetEnvironmentVariable("GIT_TRACE", oldTrace);
            }

            await repo.GitAsync("-c", "protocol.file.allow=always", "submodule", "add", "--", source.Path, "module");
            await repo.CommitAsync("Add submodule");
            source.WriteFile("tracked.txt", "second\n");
            var second = await source.CommitAsync("Second submodule revision");
            var fetch = await GitRepository.RunAtAsync(Path.Combine(repo.Path, "module"), ["fetch", "origin"]);
            Assert.Equal(0, fetch.ExitCode);
            var checkout = await GitRepository.RunAtAsync(Path.Combine(repo.Path, "module"), ["checkout", "--detach", second]);
            Assert.Equal(0, checkout.ExitCode);
            await repo.GitAsync("add", "module");
            await repo.CommitAsync("Update submodule pointer");
            var reset = await GitRepository.RunAtAsync(Path.Combine(repo.Path, "module"), ["checkout", "--detach", first]);
            Assert.Equal(0, reset.ExitCode);

            await repository.AutoUpdateSubmodulesAsync(null!);

            var head = await GitRepository.RunAtAsync(Path.Combine(repo.Path, "module"), ["rev-parse", "HEAD"]);
            Assert.Equal(0, head.ExitCode);
            Assert.Equal(second, head.StdOut.Trim());
            Assert.Equal("second\n", repo.ReadFile("module/tracked.txt"));
        }

        [Fact]
        public void TerminateProcess_UnassociatedProcess_DoesNotThrowOnWindows()
        {
            if (!OperatingSystem.IsWindows())
                return;

            using var process = new Process();
            Native.OS.TerminateProcess(process);
        }

        private static async Task WaitForSubmoduleRefresh(ViewModels.Repository repository)
        {
            var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(repository.Submodules))
                    completed.TrySetResult();
            }

            repository.PropertyChanged += OnPropertyChanged;
            try
            {
                await completed.Task.WaitAsync(TimeSpan.FromSeconds(90));
            }
            finally
            {
                repository.PropertyChanged -= OnPropertyChanged;
            }
        }
    }
}
