using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class GitLiteralSelectionFixTests
    {
        public static IEnumerable<object[]> Selections()
        {
            foreach (var operation in new[] { "stage", "unstage", "discard", "checkout-single", "checkout-many", "remove", "stash-list", "stash-file" })
                foreach (var nameCase in new[] { "brackets", "magic", "controls" })
                    yield return [operation, nameCase];
        }

        [Theory]
        [MemberData(nameof(Selections))]
        public async Task SelectedOperations_LiteralNames_PreserveUnselectedFiles(string operation, string nameCase)
        {
            Assert.SkipWhen(OperatingSystem.IsWindows() && nameCase != "brackets", "These filenames cannot be created on Windows.");
            var selected = nameCase switch
            {
                "magic" => ":(glob)*.txt",
                "controls" => "\" leading\tline\nname\r.txt",
                _ => "a[1].txt",
            };
            var other = nameCase == "brackets" ? "a1.txt" : "other.txt";
            using var repo = new GitRepository();
            repo.WriteFile(selected, "selected base\n");
            repo.WriteFile(other, "other base\n");
            await repo.CommitAsync("Selection base");
            repo.WriteFile(selected, "selected edit\n");
            repo.WriteFile(other, "other edit\n");
            var pathspec = repo.CreatePathspec(selected);
            if (operation == "unstage")
                await repo.GitAsync("add", "--all");

            switch (operation)
            {
                case "stage":
                    Assert.True(await new Commands.Add(repo.Path, pathspec).ForTest().ExecAsync());
                    break;
                case "unstage":
                    Assert.True(await new Commands.Reset(repo.Path, pathspec).ForTest().ExecAsync());
                    break;
                case "discard":
                    await Commands.Discard.ChangesAsync(repo.Path, [new() { Path = selected, WorkTree = Models.ChangeState.Modified }], null);
                    break;
                case "checkout-single":
                    Assert.True(await new Commands.Checkout(repo.Path).ForTest().FileWithRevisionAsync(selected, "HEAD"));
                    break;
                case "checkout-many":
                    Assert.True(await new Commands.Checkout(repo.Path).ForTest().MultipleFilesWithRevisionAsync([selected], "HEAD"));
                    break;
                case "remove":
                    Assert.True(await new Commands.Remove(repo.Path, [selected]).ForTest().ExecAsync());
                    break;
                case "stash-list":
                    Assert.True(await new Commands.Stash(repo.Path).ForTest().PushAsync("Selected", [new() { Path = selected }], false));
                    break;
                case "stash-file":
                    Assert.True(await new Commands.Stash(repo.Path).ForTest().PushAsync("Selected", pathspec, false));
                    break;
            }

            Assert.Equal("other edit\n", repo.ReadFile(other));
            Assert.Equal(operation == "unstage" ? "other edit\n" : "other base\n", await repo.GitAsync("show", ":" + other));
            if (operation == "remove")
            {
                Assert.False(File.Exists(Path.Combine(repo.Path, selected)));
                Assert.NotEqual(0, (await repo.RunAsync("--literal-pathspecs", "ls-files", "--error-unmatch", "--", selected)).ExitCode);
            }
            else
            {
                Assert.Equal(operation is "stage" or "unstage" ? "selected edit\n" : "selected base\n", repo.ReadFile(selected));
                Assert.Equal(operation == "stage" ? "selected edit\n" : "selected base\n", await repo.GitAsync("show", ":" + selected));
            }
            if (operation.StartsWith("stash-", StringComparison.Ordinal))
                Assert.Equal("selected edit\n", await repo.GitAsync("show", "stash@{0}:" + selected));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ResolveConflicts_LiteralSelection_LeavesOtherConflictUntouched(bool theirs)
        {
            using var repo = new GitRepository();
            foreach (var path in new[] { "a[1].txt", "a1.txt" })
                repo.WriteFile(path, "base\n");
            await repo.CommitAsync("Base");
            await repo.GitAsync("checkout", "-b", "topic");
            foreach (var path in new[] { "a[1].txt", "a1.txt" })
                repo.WriteFile(path, "theirs\n");
            await repo.CommitAsync("Theirs");
            await repo.GitAsync("checkout", "main");
            foreach (var path in new[] { "a[1].txt", "a1.txt" })
                repo.WriteFile(path, "ours\n");
            await repo.CommitAsync("Ours");
            Assert.Equal(1, (await repo.RunAsync("merge", "topic")).ExitCode);
            var other = repo.ReadFile("a1.txt");
            var command = new Commands.Checkout(repo.Path).ForTest();

            Assert.True(theirs ? await command.UseTheirsAsync(["a[1].txt"]) : await command.UseMineAsync(["a[1].txt"]));

            Assert.Equal(theirs ? "theirs\n" : "ours\n", repo.ReadFile("a[1].txt"));
            Assert.Equal(other, repo.ReadFile("a1.txt"));
            Assert.Contains("<<<<<<<", other);
        }
    }
}
