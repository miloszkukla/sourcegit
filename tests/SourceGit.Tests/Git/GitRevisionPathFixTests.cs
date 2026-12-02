using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class GitRevisionPathFixTests
    {
        [Fact]
        public async Task RevisionObjectsAndNames_NulRecords_PreserveEveryFilenameAndObject()
        {
            using var repo = new GitRepository();
            string[] paths = [" leading.txt", "leading.txt", "quote\"file.txt", "tab\tfile.txt", "line\nfile.txt", "return\rfile.txt", "back\\\"tail\\", "café name.txt"];
            var commit = await GitObjectFixture.WriteRevisionAsync(repo, null, paths.Select((path, i) => (path, $"content {i}\n")).ToArray());

            var objects = await new Commands.QueryRevisionObjects(repo.Path, commit, "").GetResultAsync();
            var names = await new Commands.QueryRevisionFileNames(repo.Path, commit).GetResultAsync();

            Assert.Equal(paths.Order(StringComparer.Ordinal), objects.Select(o => o.Path).Order(StringComparer.Ordinal));
            Assert.Equal(paths.Order(StringComparer.Ordinal), names.Order(StringComparer.Ordinal));
            foreach (var obj in objects)
            {
                Assert.Equal(Models.ObjectType.Blob, obj.Type);
                Assert.Equal(await repo.RevParseAsync(commit + ":" + obj.Path), obj.SHA);
            }
        }

        [Theory]
        [InlineData("leading")]
        [InlineData("quote")]
        [InlineData("controls")]
        [InlineData("backslash")]
        [InlineData("magic")]
        [InlineData("record-marker")]
        public async Task FileHistory_NulRecords_PreserveRenamePathsAndCommitMetadata(string nameCase)
        {
            var name = nameCase switch
            {
                "leading" => " leading",
                "quote" => "quote\"file",
                "controls" => "\tline\ncarriage\r",
                "backslash" => "back\\\"tail\\",
                "magic" => ":(glob)*",
                _ => "@record",
            };
            var original = name + "-old.txt";
            var renamed = name + "-new.txt";
            using var repo = new GitRepository();
            var added = await GitObjectFixture.WriteRevisionAsync(repo, null, (original, "base\nsecond\nthird\n"), ("other.txt", "other\n"));
            var modified = await GitObjectFixture.WriteRevisionAsync(repo, added, (original, "edit\nsecond\nthird\n"), ("other.txt", "other\n"));
            var moved = await GitObjectFixture.WriteRevisionAsync(repo, modified, (renamed, "edit\nsecond\nthird\n"), ("other.txt", "other\n"));
            var deleted = await GitObjectFixture.WriteRevisionAsync(repo, moved, ("other.txt", "other\n"));

            var history = await new Commands.QueryFileHistory(repo.Path, renamed, deleted).GetResultAsync();

            Assert.Equal(new[]
            {
                (deleted, renamed, "", Models.ChangeState.Deleted, true),
                (moved, renamed, original, Models.ChangeState.Renamed, true),
                (modified, original, "", Models.ChangeState.Modified, true),
                (added, original, "", Models.ChangeState.Added, false),
            }, history.Select(v => (v.SHA, v.Path, v.OriginalPath, v.Change.Index, v.HasParent)));
            Assert.All(history, v =>
            {
                Assert.Equal(GitTestEnvironment.UserName, v.Author.Name);
                Assert.Equal(GitTestEnvironment.Timestamp, v.AuthorTime);
                Assert.Equal("Fixture revision", v.Subject);
            });
        }
    }
}
