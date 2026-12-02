using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class FileHistoryPatchTests
    {
        [AvaloniaTheory]
        [InlineData(false, true)]
        [InlineData(true, true)]
        [InlineData(true, false)]
        public async Task FileHistory_SaveComparisonPatch_ContainsSelectedFileAndAppliesInBothDirections(bool rename, bool changeContent)
        {
            using var git = new GitRepository();
            git.WriteFile("before.txt", "one\ntwo\nthree\nfour\n");
            git.WriteFile("unrelated.txt", "unrelated before\n");
            var before = await git.CommitAsync("Before");
            var path = rename ? "after.txt" : "before.txt";
            if (rename)
                await git.GitAsync("mv", "before.txt", path);
            var changedContents = changeContent ? "one\ntwo changed\nthree\nfour\n" : "one\ntwo\nthree\nfour\n";
            git.WriteFile(path, changedContents);
            git.WriteFile("unrelated.txt", "unrelated after\n");
            var after = await git.CommitAsync("After");
            var start = new Models.FileVersion { SHA = before, Change = new() { Path = "before.txt", Index = Models.ChangeState.Added } };
            var end = new Models.FileVersion { SHA = after, HasParent = true, Change = new() { Path = path, OriginalPath = rename ? "before.txt" : "", Index = rename ? Models.ChangeState.Renamed : Models.ChangeState.Modified } };
            var compare = new ViewModels.FileHistoriesCompareRevisions(git.Path, start, end);
            var patch = git.SiblingPath("file-history.patch");

            Assert.True(await compare.SaveAsPatch(patch));

            var contents = await File.ReadAllTextAsync(patch);
            if (changeContent)
            {
                Assert.Contains("-two\n", contents);
                Assert.Contains("+two changed\n", contents);
            }
            else
            {
                Assert.Contains("rename from before.txt", contents);
                Assert.Contains("rename to after.txt", contents);
            }
            Assert.DoesNotContain("unrelated.txt", contents);
            await git.GitAsync("checkout", "--detach", before);
            await git.GitAsync("apply", "--check", patch);
            await git.GitAsync("apply", patch);
            Assert.Equal(changedContents, git.ReadFile(path));
            Assert.Equal("unrelated before\n", git.ReadFile("unrelated.txt"));

            compare.Swap();
            Assert.True(await compare.SaveAsPatch(patch));
            await git.GitAsync("apply", "--check", patch);
            await git.GitAsync("apply", patch);
            Assert.Equal("one\ntwo\nthree\nfour\n", git.ReadFile("before.txt"));
            if (rename)
                Assert.False(File.Exists(Path.Combine(git.Path, "after.txt")));
        }

        [AvaloniaFact]
        public async Task FileHistory_SaveComparisonPatch_ExportsDeletedVersion()
        {
            using var git = new GitRepository();
            git.WriteFile("file.txt", "deleted contents\n");
            var before = await git.CommitAsync("Before");
            File.Delete(Path.Combine(git.Path, "file.txt"));
            var after = await git.CommitAsync("Delete");
            var compare = new ViewModels.FileHistoriesCompareRevisions(git.Path,
                new() { SHA = before, Change = new() { Path = "file.txt", Index = Models.ChangeState.Added } },
                new() { SHA = after, HasParent = true, Change = new() { Path = "file.txt", Index = Models.ChangeState.Deleted } });
            var patch = git.SiblingPath("deletion.patch");

            Assert.True(await compare.SaveAsPatch(patch));

            Assert.Contains("deleted file mode", await File.ReadAllTextAsync(patch));
            await git.GitAsync("checkout", "--detach", before);
            await git.GitAsync("apply", patch);
            Assert.False(File.Exists(Path.Combine(git.Path, "file.txt")));
        }
    }
}
