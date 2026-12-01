using System.Text;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GitHistoryTests
    {
        [Test]
        public async Task QueryCommits_History_ParsesOrderParentsAuthorsAndDecorators()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "first\n");
            var first = await repo.CommitAsync("Initial café", "Alice Example", "alice@example.invalid");
            repo.WriteFile("file.txt", "second\n");
            var second = await repo.CommitAsync("Fix parser alpha", "Bob Example", "bob@example.invalid");
            repo.WriteFile("docs/note.txt", "notes\n");
            await repo.GitAsync("add", "--all");
            var thirdCommit = await GitRepository.RunAtAsync(repo.Path, ["commit", "--quiet", "-m", "Document parser"],
                new Dictionary<string, string>
                {
                    ["GIT_AUTHOR_NAME"] = "Alice Example",
                    ["GIT_AUTHOR_EMAIL"] = "alice@example.invalid",
                    ["GIT_AUTHOR_DATE"] = $"@{GitTestEnvironment.Timestamp + 300} +0000",
                    ["GIT_COMMITTER_DATE"] = $"@{GitTestEnvironment.Timestamp + 3} +0000",
                });
            Assert.That(thirdCommit.ExitCode, Is.Zero, thirdCommit.StdErr);
            var third = await repo.HeadAsync();
            await repo.GitAsync("tag", "v1", first);
            await repo.GitAsync("branch", "topic", second);

            var commits = await new Commands.QueryCommits(repo.Path, "-10 --date-order").GetResultAsync();
            Assert.That(commits.Select(c => c.SHA), Is.EqualTo(new[] { third, second, first }));
            Assert.That(commits[0].Parents, Is.EqualTo(new[] { second }));
            Assert.That(commits[1].Parents, Is.EqualTo(new[] { first }));
            Assert.That(commits[2].Parents, Is.Empty);
            Assert.That(commits.Select(c => c.Subject), Is.EqualTo(new[] { "Document parser", "Fix parser alpha", "Initial café" }));
            Assert.That(commits.Select(c => (c.Author.Name, c.Author.Email)), Is.EqualTo(new[]
            {
                ("Alice Example", "alice@example.invalid"), ("Bob Example", "bob@example.invalid"),
                ("Alice Example", "alice@example.invalid"),
            }));
            Assert.That(commits.Select(c => c.AuthorTime), Is.EqualTo(new[]
            {
                GitTestEnvironment.Timestamp + 300, GitTestEnvironment.Timestamp + 2, GitTestEnvironment.Timestamp + 1,
            }));
            Assert.That(commits.Select(c => c.CommitterTime), Is.EqualTo(new[]
            {
                GitTestEnvironment.Timestamp + 3, GitTestEnvironment.Timestamp + 2, GitTestEnvironment.Timestamp + 1,
            }));
            Assert.That(commits.Select(c => (c.Committer.Name, c.Committer.Email)), Is.EqualTo(new[]
            {
                (GitTestEnvironment.UserName, GitTestEnvironment.UserEmail),
                (GitTestEnvironment.UserName, GitTestEnvironment.UserEmail),
                (GitTestEnvironment.UserName, GitTestEnvironment.UserEmail),
            }));
            Assert.That(commits[0].IsCurrentHead, Is.True);
            Assert.That(commits[0].Decorators.Select(d => (d.Type, d.Name)), Is.EqualTo(new[] { (Models.DecoratorType.CurrentBranchHead, "main") }));
            Assert.That(commits[1].Decorators.Select(d => (d.Type, d.Name)), Is.EqualTo(new[] { (Models.DecoratorType.LocalBranchHead, "topic") }));
            Assert.That(commits[2].Decorators.Select(d => (d.Type, d.Name)), Is.EqualTo(new[] { (Models.DecoratorType.Tag, "v1") }));

            var authors = await new Commands.QueryAuthors(repo.Path).GetResultAsync();
            Assert.That(authors.Select(a => (a.Name, a.Email)), Is.EquivalentTo(new[]
            {
                ("Alice Example", "alice@example.invalid"), ("Bob Example", "bob@example.invalid"),
            }));
        }

        [Test]
        public async Task QueryCurrentBranchCommitHashes_InclusiveTimestamp_FiltersAtBoundary()
        {
            using var repo = new GitRepository();
            var first = await repo.CommitAsync("First");
            var second = await repo.CommitAsync("Second");
            var third = await repo.CommitAsync("Third");

            Assert.That(await new Commands.QueryCurrentBranchCommitHashes(repo.Path, GitTestEnvironment.Timestamp + 1).GetResultAsync(),
                Is.EquivalentTo(new[] { first, second, third }));
            Assert.That(await new Commands.QueryCurrentBranchCommitHashes(repo.Path, GitTestEnvironment.Timestamp + 2).GetResultAsync(),
                Is.EquivalentTo(new[] { second, third }));
            Assert.That(await new Commands.QueryCurrentBranchCommitHashes(repo.Path, GitTestEnvironment.Timestamp + 4).GetResultAsync(), Is.Empty);
        }

        [TestCase(Models.CommitSearchMethod.ByAuthor, "bOb", "second", TestName = "QueryCommits_ByAuthor_MatchesCaseInsensitively")]
        [TestCase(Models.CommitSearchMethod.ByMessage, "PARSER alpha", "second", TestName = "QueryCommits_ByMessage_RequiresEveryWord")]
        [TestCase(Models.CommitSearchMethod.ByPath, "docs/readme.txt", "third", TestName = "QueryCommits_ByPath_FiltersTouchedFiles")]
        [TestCase(Models.CommitSearchMethod.ByContent, "needle-[0-9]+", "second", TestName = "QueryCommits_ByContent_FiltersChangedLines")]
        public async Task QueryCommits_SearchMethods_ApplyDistinctFilters(Models.CommitSearchMethod method, string filter, string expected)
        {
            using var repo = new GitRepository();
            repo.WriteFile("src/module.txt", "base\n");
            await repo.CommitAsync("Initial module", "Alice Example", "alice@example.invalid");
            repo.WriteFile("src/module.txt", "needle-42\n");
            var second = await repo.CommitAsync("Fix parser alpha", "Bob Example", "bob@example.invalid");
            repo.WriteFile("docs/readme.txt", "notes\n");
            var third = await repo.CommitAsync("Fix parser beta", "Alice Example", "alice@example.invalid");

            var commits = await new Commands.QueryCommits(repo.Path, filter, method, onlyCurrentBranch: true).GetResultAsync();

            Assert.That(commits.Select(c => c.SHA), Is.EqualTo(new[] { expected == "second" ? second : third }));
        }

        [Test]
        public async Task QueryCommits_AllBranches_IncludesUnmergedSideHistory()
        {
            using var repo = new GitRepository();
            var first = await repo.CommitAsync("Common starting point");
            var main = await repo.CommitAsync("Search target on main");
            await repo.GitAsync("checkout", "-b", "topic", first);
            var side = await repo.CommitAsync("Search target on topic");
            await repo.GitAsync("checkout", "main");

            var current = await new Commands.QueryCommits(repo.Path, "Search target", Models.CommitSearchMethod.ByMessage, true).GetResultAsync();
            var all = await new Commands.QueryCommits(repo.Path, "Search target", Models.CommitSearchMethod.ByMessage, false).GetResultAsync();

            Assert.That(current.Select(c => c.SHA), Is.EqualTo(new[] { main }));
            Assert.That(all.Select(c => c.SHA), Is.EquivalentTo(new[] { main, side }));
        }

        [Test]
        public async Task RevisionLookups_CommitBlobAndMissingRef_ReturnDistinctResults()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "stored\n");
            var commit = await repo.CommitAsync("Stored subject\n\nStored body");
            var blob = await repo.RevParseAsync("HEAD:file.txt");

            var single = new Commands.QuerySingleCommit(repo.Path, commit).GetResult();
            Assert.That(single.SHA, Is.EqualTo(commit));
            Assert.That(single.Subject, Is.EqualTo("Stored subject"));
            Assert.That(single.Parents, Is.Empty);
            Assert.That(single.Author.Email, Is.EqualTo(GitTestEnvironment.UserEmail));
            Assert.That(single.CommitterTime, Is.EqualTo(GitTestEnvironment.Timestamp + 1));
            Assert.That(await new Commands.QueryCommitFullMessage(repo.Path, commit).GetResultAsync(), Is.EqualTo("Stored subject\n\nStored body"));
            Assert.That(new Commands.QueryRevisionByRefName(repo.Path, "main").GetResult(), Is.EqualTo(commit));
            Assert.That(await new Commands.IsCommitSHA(repo.Path, commit).GetResultAsync(), Is.True);
            Assert.That(await new Commands.IsCommitSHA(repo.Path, blob).GetResultAsync(), Is.False);
            Assert.That(await new Commands.IsCommitSHA(repo.Path, "missing-test-ref").GetResultAsync(), Is.False);
            Assert.That(await new Commands.QuerySingleCommit(repo.Path, "missing-test-ref").GetResultAsync(), Is.Null);
            Assert.That(await new Commands.QueryRevisionByRefName(repo.Path, "missing-test-ref").GetResultAsync(), Is.Null);
            Assert.That(new Commands.QueryCommitFullMessage(repo.Path, "missing-test-ref").GetResult(), Is.Empty);
        }

        [Test]
        public async Task QueryFileHistory_RenamedFile_FollowsOriginalPathAndSortsChanges()
        {
            using var repo = new GitRepository();
            repo.WriteFile("original name.txt", "line 1\nline 2\nline 3\nline 4\nline 5\n");
            var first = await repo.CommitAsync("Add original");
            await repo.GitAsync("mv", "original name.txt", "renamed café.txt");
            var second = await repo.CommitAsync("Rename file");
            repo.WriteFile("renamed café.txt", "line 1\nchanged\nline 3\nline 4\nline 5\n");
            repo.WriteFile("file10.txt", "ten\n");
            repo.WriteFile("file2.txt", "two\n");
            var third = await repo.CommitAsync("Modify renamed file");

            var history = await new Commands.QueryFileHistory(repo.Path, "renamed café.txt", third).GetResultAsync();
            Assert.That(history.Select(v => v.SHA), Is.EqualTo(new[] { third, second, first }));
            Assert.That(history.Select(v => v.Change.Index), Is.EqualTo(new[]
            {
                Models.ChangeState.Modified, Models.ChangeState.Renamed, Models.ChangeState.Added,
            }));
            Assert.That(history[1].OriginalPath, Is.EqualTo("original name.txt"));
            Assert.That(history[1].Path, Is.EqualTo("renamed café.txt"));
            Assert.That(history.Select(v => v.HasParent), Is.EqualTo(new[] { true, true, false }));
            Assert.That(await new Commands.QueryFileHistory(repo.Path, "missing.txt", third).GetResultAsync(), Is.Empty);

            var changes = await new Commands.CompareRevisions(repo.Path, first, third).ReadAsync();
            Assert.That(changes.Select(c => c.Path), Is.EqualTo(new[] { "file2.txt", "file10.txt", "renamed café.txt" }));
            Assert.That(changes[^1].Index, Is.EqualTo(Models.ChangeState.Renamed));
            Assert.That(changes[^1].OriginalPath, Is.EqualTo("original name.txt"));
            var selected = await new Commands.CompareRevisions(repo.Path, second, third, "renamed café.txt").ReadAsync();
            Assert.That(selected.Select(c => (c.Path, c.Index)), Is.EqualTo(new[] { ("renamed café.txt", Models.ChangeState.Modified) }));
        }

        [Test]
        public async Task RevisionContentQueries_BinaryAndText_ReturnExactStoredBytes()
        {
            using var repo = new GitRepository();
            const string text = "café\n二\n";
            byte[] binary = [0, 1, 2, 255, 13, 10];
            repo.WriteFile("folder/café note.txt", text);
            repo.WriteBytes("blob.bin", binary);
            repo.WriteFile("empty.txt", string.Empty);
            var commit = await repo.CommitAsync("Store text and binary");

            var files = await new Commands.QueryRevisionFileNames(repo.Path, commit).GetResultAsync();
            Assert.That(files, Is.EquivalentTo(new[] { "folder/café note.txt", "blob.bin", "empty.txt" }));
            var objects = await new Commands.QueryRevisionObjects(repo.Path, commit, string.Empty).GetResultAsync();
            Assert.That(objects.Select(o => (o.Path, o.Type)), Is.EquivalentTo(new[]
            {
                ("folder", Models.ObjectType.Tree), ("blob.bin", Models.ObjectType.Blob), ("empty.txt", Models.ObjectType.Blob),
            }));
            Assert.That(objects.Single(o => o.Path == "folder").SHA, Is.EqualTo(await repo.RevParseAsync("HEAD:folder")));
            await using var textStream = await Commands.QueryFileContent.RunAsync(repo.Path, commit, "folder/café note.txt");
            Assert.That(textStream.Position, Is.Zero);
            using var textReader = new StreamReader(textStream, Encoding.UTF8, leaveOpen: true);
            Assert.That(await textReader.ReadToEndAsync(), Is.EqualTo(text));
            await using var binaryStream = await Commands.QueryFileContent.RunAsync(repo.Path, commit, "blob.bin");
            using var copy = new MemoryStream();
            await binaryStream.CopyToAsync(copy);
            Assert.That(copy.ToArray(), Is.EqualTo(binary));
            Assert.That(await new Commands.QueryFileSize(repo.Path, "folder/café note.txt", commit).GetResultAsync(), Is.EqualTo(Encoding.UTF8.GetByteCount(text)));
            Assert.That(await new Commands.QueryFileSize(repo.Path, "empty.txt", commit).GetResultAsync(), Is.Zero);
            Assert.That(await new Commands.QueryFileSize(repo.Path, "missing.txt", commit).GetResultAsync(), Is.Zero);
            Assert.That(await new Commands.IsBinary(repo.Path, commit, "blob.bin").GetResultAsync(), Is.True);
            Assert.That(await new Commands.IsBinary(repo.Path, commit, "folder/café note.txt").GetResultAsync(), Is.False);

            var saved = repo.SiblingPath("export/nested/copy.bin");
            await Commands.SaveRevisionFile.RunAsync(repo.Path, commit, "blob.bin", saved);
            Assert.That(await File.ReadAllBytesAsync(saved), Is.EqualTo(binary));
        }

        [Test]
        public async Task Blame_MultipleAuthors_PreservesLinesAndCommitGroups()
        {
            using var repo = new GitRepository();
            repo.WriteFile("blame.txt", "first\nsecond\nthird\nfourth\n");
            var first = await repo.CommitAsync("Original lines", "Alice Example", "alice@example.invalid");
            repo.WriteFile("blame.txt", "first\nsecond\nchanged\nfourth\n");
            var second = await repo.CommitAsync("Change third line", "Bob Example", "bob@example.invalid");

            var blame = await new Commands.Blame(repo.Path, "blame.txt", second, false).ReadAsync();

            Assert.That(blame.IsBinary, Is.False);
            Assert.That(blame.Content, Is.EqualTo("first\nsecond\nchanged\nfourth"));
            Assert.That(blame.LineInfos.Select(line => line.IsFirstInGroup), Is.EqualTo(new[] { true, false, true, true }));
            Assert.That(blame.LineInfos.Select(line => line.Author.Trim()), Is.EqualTo(new[] { "Alice Example", "Alice Example", "Bob Example", "Alice Example" }));
            Assert.That(blame.LineInfos.Select(line => line.File), Is.EqualTo(new[] { "blame.txt", "blame.txt", "blame.txt", "blame.txt" }));
            Assert.That(blame.LineInfos.Select(line => line.CommitSHA.Length).Distinct().Count(), Is.EqualTo(1));
            string[] expectedShas = [first, first, second, first];
            for (var index = 0; index < expectedShas.Length; index++)
            {
                Assert.That(blame.LineInfos[index].CommitSHA.Length, Is.GreaterThanOrEqualTo(7));
                Assert.That(expectedShas[index], Does.StartWith(blame.LineInfos[index].CommitSHA));
                Assert.That(blame.LineInfos[index].Timestamp, Is.EqualTo(GitTestEnvironment.Timestamp + (index == 2 ? 2UL : 1UL)));
            }
        }

        [TestCase("empty.txt", TestName = "Blame_EmptyFile_ReturnsNoLines")]
        [TestCase("missing.txt", TestName = "Blame_MissingFile_ReturnsNoLines")]
        public async Task Blame_EmptyOrMissingFile_ReturnsNoLines(string file)
        {
            using var repo = new GitRepository();
            repo.WriteFile("empty.txt", string.Empty);
            var commit = await repo.CommitAsync("Empty file");

            var blame = await new Commands.Blame(repo.Path, file, commit, false).ReadAsync();

            Assert.That(blame.Content, Is.Empty);
            Assert.That(blame.LineInfos, Is.Empty);
        }
    }
}
