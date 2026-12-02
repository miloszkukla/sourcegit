using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class GitPatchHeaderFixTests
    {
        [Theory]
        [InlineData("tab")]
        [InlineData("newline")]
        [InlineData("carriage-return")]
        [InlineData("quote-and-backslash")]
        [InlineData("space-and-unicode")]
        public async Task SelectedLinePatch_SpecialFilename_AppliesAndReversesExactContent(string nameCase)
        {
            var path = nameCase switch
            {
                "tab" => "tab\tfile.txt",
                "newline" => "line\nfile.txt",
                "carriage-return" => "return\rfile.txt",
                "quote-and-backslash" => "back\\\"quote.txt",
                _ => " leading café.txt",
            };
            using var repo = new GitRepository();
            var parent = await GitObjectFixture.WriteRevisionAsync(repo, null, (path, "alpha\nold\nomega\n"));
            var child = await GitObjectFixture.WriteRevisionAsync(repo, parent, (path, "alpha\nnew\nomega\n"));
            await repo.GitAsync("read-tree", parent);
            var option = new Models.DiffOption(parent, child, new Models.Change { Path = path, Index = Models.ChangeState.Modified });
            var diff = await new Commands.Diff(repo.Path, option, 4, false, false).ReadAsync();
            Assert.NotNull(diff.TextDiff);
            var patch = repo.SiblingPath("selected.patch");
            var generator = new Models.PatchGenerator(option, diff.TextDiff, 0, diff.TextDiff.Lines.Count - 1, true, false);

            generator.Generate(patch, false);
            await repo.GitAsync("apply", "--cached", "--check", patch);
            await repo.GitAsync("apply", "--cached", patch);

            Assert.Equal(await repo.RevParseAsync(child + "^{tree}"), (await repo.GitAsync("write-tree")).Trim());
            await repo.GitAsync("apply", "--cached", "--reverse", patch);
            Assert.Equal(await repo.RevParseAsync(parent + "^{tree}"), (await repo.GitAsync("write-tree")).Trim());
        }
    }
}
