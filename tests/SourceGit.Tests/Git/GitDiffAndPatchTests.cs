using System.Text;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GitDiffAndPatchTests
    {
        [Test]
        public async Task Diff_TextChanges_PreserveLineNumbersBytesAndMissingFinalNewline()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "alpha\nold\n");
            await repo.CommitAsync("Diff base");
            repo.WriteFile("file.txt", "alpha\nnew");

            var result = await ReadWorkingDiff(repo, "file.txt");

            Assert.That(result.IsBinary, Is.False);
            Assert.That(result.IsSubmoduleChange, Is.False);
            Assert.That(result.TextDiff, Is.Not.Null);
            var text = result.TextDiff;
            Assert.That(text.Lines[0].Type, Is.EqualTo(Models.TextDiffLineType.Indicator));
            Assert.That(text.Lines.Skip(1).Select(line => (line.Type, line.Content, line.OldLineNumber, line.NewLineNumber)), Is.EqualTo(new[]
            {
                (Models.TextDiffLineType.Normal, "alpha", 1, 1),
                (Models.TextDiffLineType.Deleted, "old", 2, 0),
                (Models.TextDiffLineType.Added, "new", 0, 2),
            }));
            Assert.That(text.AddedLines, Is.EqualTo(1));
            Assert.That(text.DeletedLines, Is.EqualTo(1));
            Assert.That(text.Lines[^1].NoNewLineEndOfFile, Is.True);
            Assert.That(text.Lines[^2].NoNewLineEndOfFile, Is.False);
            Assert.That(text.Lines[^1].RawContent, Is.EqualTo(Encoding.UTF8.GetBytes("new")));
            Assert.That(result.OldHash, Is.EqualTo(await repo.RevParseAsync("HEAD:file.txt")));
            Assert.That(result.NewHash, Is.EqualTo((await repo.GitAsync("hash-object", "file.txt")).Trim()));
        }

        [TestCase("spaces", TestName = "Diff_IgnoreWhitespace_SuppressesSpaceOnlyChange")]
        [TestCase("blank-lines", TestName = "Diff_IgnoreWhitespace_SuppressesBlankLineOnlyChange")]
        [TestCase("carriage-return", TestName = "Diff_IgnoreCRAtEOL_SuppressesLineEndingOnlyChange")]
        public async Task Diff_WhitespaceOptions_SuppressOnlySelectedChanges(string scenario)
        {
            using var repo = new GitRepository();
            var original = scenario == "blank-lines" ? "alpha\nbeta\n" : "alpha beta\n";
            var changed = scenario switch
            {
                "spaces" => "alpha   beta\n",
                "blank-lines" => "alpha\n\nbeta\n",
                _ => "alpha beta\r\n",
            };
            repo.WriteFile("file.txt", original);
            await repo.CommitAsync("Whitespace base");
            repo.WriteFile("file.txt", changed);

            Assert.That((await ReadWorkingDiff(repo, "file.txt")).TextDiff, Is.Not.Null);
            var ignored = await ReadWorkingDiff(repo, "file.txt", scenario != "carriage-return", scenario == "carriage-return");
            Assert.That(ignored.TextDiff, Is.Null);

            repo.WriteFile("file.txt", "meaningfully different text\n");
            var meaningful = await ReadWorkingDiff(repo, "file.txt", scenario != "carriage-return", scenario == "carriage-return");
            Assert.That(meaningful.TextDiff.Lines.Where(line => line.Type == Models.TextDiffLineType.Added).Select(line => line.Content),
                Is.EqualTo(new[] { "meaningfully different text" }));
        }

        [Test]
        public async Task Diff_BinaryFile_SelectsBinaryResult()
        {
            using var repo = new GitRepository();
            repo.WriteBytes("binary.bin", [0, 1, 2]);
            await repo.CommitAsync("Binary base");
            repo.WriteBytes("binary.bin", [0, 3, 4]);

            var result = await ReadWorkingDiff(repo, "binary.bin");

            Assert.That(result.IsBinary, Is.True);
            Assert.That(result.TextDiff, Is.Null);
            Assert.That(result.LFSDiff, Is.Null);
            Assert.That(result.OldHash, Is.EqualTo(await repo.RevParseAsync("HEAD:binary.bin")));
        }

        [Test]
        public async Task Diff_LFSPointerText_ParsesObjectIdsAndSizesWithoutLFSProcess()
        {
            using var repo = new GitRepository();
            var oldOid = new string('1', 64);
            var newOid = new string('2', 64);
            repo.WriteFile("pointer.txt", $"version https://git-lfs.github.com/spec/v1\noid sha256:{oldOid}\nsize 123\n");
            await repo.CommitAsync("Pointer base");
            repo.WriteFile("pointer.txt", $"version https://git-lfs.github.com/spec/v1\noid sha256:{newOid}\nsize 456\n");

            var result = await ReadWorkingDiff(repo, "pointer.txt");

            Assert.That(result.IsBinary, Is.False);
            Assert.That(result.TextDiff, Is.Null);
            Assert.That(result.LFSDiff.Old.Oid, Is.EqualTo(oldOid));
            Assert.That(result.LFSDiff.New.Oid, Is.EqualTo(newOid));
            Assert.That(result.LFSDiff.Old.Size, Is.EqualTo(123));
            Assert.That(result.LFSDiff.New.Size, Is.EqualTo(456));
        }

        [Test]
        public async Task Diff_GitlinkChange_SelectsSubmoduleResult()
        {
            using var repo = new GitRepository();
            var first = await repo.CommitAsync("First object");
            var second = await repo.CommitAsync("Second object");
            await repo.GitAsync("update-index", "--add", "--cacheinfo", $"160000,{first},module");
            await repo.GitAsync("commit", "--quiet", "-m", "Add gitlink");
            await repo.GitAsync("update-index", "--cacheinfo", $"160000,{second},module");
            var option = new Models.DiffOption(new Models.Change { Path = "module", Index = Models.ChangeState.Modified }, false);

            var result = await new Commands.Diff(repo.Path, option, 4, false, false).ReadAsync();

            Assert.That(result.IsSubmoduleChange, Is.True);
            Assert.That(result.IsBinary, Is.False);
            Assert.That(result.TextDiff, Is.Null);
            Assert.That(result.OldHash, Is.EqualTo(first));
            Assert.That(result.NewHash, Is.EqualTo(second));
        }

        [Test]
        public async Task Diff_NewAndDeletedFiles_PreserveModesAndLineCounts()
        {
            using var repo = new GitRepository();
            repo.WriteFile("deleted.txt", "first\nsecond\n");
            await repo.CommitAsync("Base");
            File.Delete(Path.Combine(repo.Path, "deleted.txt"));
            repo.WriteFile("added.txt", "new line\n");
            await repo.GitAsync("add", "--all");

            var added = await new Commands.Diff(repo.Path,
                new Models.DiffOption(new Models.Change { Path = "added.txt", Index = Models.ChangeState.Added }, false), 4, false, false).ReadAsync();
            var deleted = await new Commands.Diff(repo.Path,
                new Models.DiffOption(new Models.Change { Path = "deleted.txt", Index = Models.ChangeState.Deleted }, false), 4, false, false).ReadAsync();

            Assert.That((added.OldMode, added.NewMode), Is.EqualTo((0, 100644)));
            Assert.That((deleted.OldMode, deleted.NewMode), Is.EqualTo((100644, 0)));
            Assert.That(added.TextDiff.IsNewOrDeletedFile, Is.True);
            Assert.That(deleted.TextDiff.IsNewOrDeletedFile, Is.True);
            Assert.That((added.TextDiff.AddedLines, added.TextDiff.DeletedLines), Is.EqualTo((1, 0)));
            Assert.That((deleted.TextDiff.AddedLines, deleted.TextDiff.DeletedLines), Is.EqualTo((0, 2)));
        }

        [Test]
        public async Task Diff_UntrackedFile_ReturnsNewFileContent()
        {
            using var repo = new GitRepository();
            await repo.CommitAsync("Base");
            repo.WriteFile("new café.txt", "untracked text\n");
            var option = new Models.DiffOption(new Models.Change { Path = "new café.txt", WorkTree = Models.ChangeState.Untracked }, true);

            var result = await new Commands.Diff(repo.Path, option, 4, false, false).ReadAsync();

            Assert.That(result.NewMode, Is.EqualTo(100644));
            Assert.That(result.OldMode, Is.Zero);
            Assert.That(result.TextDiff.Lines.Where(line => line.Type == Models.TextDiffLineType.Added).Select(line => line.Content),
                Is.EqualTo(new[] { "untracked text" }));
            Assert.That(result.TextDiff.AddedLines, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SaveChangesAsPatch_TrackedChanges_ApplyOnlySelectedContent(bool staged)
        {
            using var repo = new GitRepository();
            repo.WriteFile("file café.txt", "one\nbefore\nthree\n");
            repo.WriteFile("unrelated.txt", "unrelated base\n");
            await repo.CommitAsync("Patch base");
            repo.WriteFile("file café.txt", "one\nafter\nthree\n");
            repo.WriteFile("unrelated.txt", "unrelated edit\n");
            if (staged)
                await repo.GitAsync("add", "--all");
            var change = new Models.Change
            {
                Path = "file café.txt",
                Index = staged ? Models.ChangeState.Modified : Models.ChangeState.None,
                WorkTree = staged ? Models.ChangeState.None : Models.ChangeState.Modified,
            };
            var patch = repo.SiblingPath("selected patch.diff");

            Assert.That(await Commands.SaveChangesAsPatch.ProcessLocalChangesAsync(repo.Path, [change], !staged, patch), Is.True);
            var patchText = await File.ReadAllTextAsync(patch);
            Assert.That(patchText, Does.Contain("-before\n+after"));
            Assert.That(patchText, Does.Not.Contain("unrelated.txt"));
            await repo.GitAsync("reset", "--hard", "HEAD");
            Assert.That(await new Commands.Apply(repo.Path, patch, false, "nowarn", string.Empty).ForTest().ExecAsync(), Is.True);

            Assert.That(repo.ReadFile("file café.txt"), Is.EqualTo("one\nafter\nthree\n"));
            Assert.That(repo.ReadFile("unrelated.txt"), Is.EqualTo("unrelated base\n"));
            Assert.That(await repo.GitAsync("show", ":file café.txt"), Is.EqualTo("one\nbefore\nthree\n"));
        }

        [Test]
        public async Task SaveChangesAsPatch_RevisionComparison_RecreatesTargetBytes()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "first version\n");
            var first = await repo.CommitAsync("First");
            repo.WriteFile("file.txt", "second version\n");
            var second = await repo.CommitAsync("Second");
            var changes = await new Commands.CompareRevisions(repo.Path, first, second).ReadAsync();
            var patch = repo.SiblingPath("revisions.diff");

            Assert.That(await Commands.SaveChangesAsPatch.ProcessRevisionCompareChangesAsync(repo.Path, changes, first, second, patch), Is.True);
            await repo.GitAsync("checkout", "--detach", first);
            Assert.That(await new Commands.Apply(repo.Path, patch, false, "nowarn", string.Empty).ForTest().ExecAsync(), Is.True);

            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("second version\n"));
            Assert.That(await repo.HeadAsync(), Is.EqualTo(first));
            Assert.That(await repo.GitAsync("show", ":file.txt"), Is.EqualTo("first version\n"));
        }

        [Test]
        public async Task Apply_InvalidPatch_FailsWithoutChangingContent()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "preserved\n");
            var head = await repo.CommitAsync("Base");
            var patch = repo.SiblingPath("invalid.diff");
            await File.WriteAllTextAsync(patch, "This is not a patch.\n");

            Assert.That(await new Commands.Apply(repo.Path, patch, false, "nowarn", string.Empty).ForTest().ExecAsync(), Is.False);

            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("preserved\n"));
            Assert.That(await repo.HeadAsync(), Is.EqualTo(head));
            Assert.That(await repo.GitAsync("status", "--porcelain"), Is.Empty);
        }

        [Test]
        public async Task Apply_WhitespaceMismatch_RequiresIgnoreWhitespaceOption()
        {
            using var repo = new GitRepository();
            repo.WriteFile("file.txt", "context  line\nold\nlast\n");
            await repo.CommitAsync("Whitespace context");
            var patch = repo.SiblingPath("whitespace.diff");
            await File.WriteAllTextAsync(patch,
                "diff --git a/file.txt b/file.txt\n--- a/file.txt\n+++ b/file.txt\n@@ -1,3 +1,3 @@\n context line\n-old\n+new\n last\n");

            Assert.That(await new Commands.Apply(repo.Path, patch, false, "nowarn", string.Empty).ForTest().ExecAsync(), Is.False);
            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("context  line\nold\nlast\n"));
            Assert.That(await new Commands.Apply(repo.Path, patch, true, "nowarn", string.Empty).ForTest().ExecAsync(), Is.True);
            Assert.That(repo.ReadFile("file.txt"), Is.EqualTo("context  line\nnew\nlast\n"));
        }

        private static Task<Models.DiffResult> ReadWorkingDiff(GitRepository repo, string path,
            bool ignoreWhitespace = false, bool ignoreCR = false) =>
            new Commands.Diff(repo.Path, new Models.DiffOption(new Models.Change
            {
                Path = path,
                WorkTree = Models.ChangeState.Modified,
            }, true), 4, ignoreWhitespace, ignoreCR).ReadAsync();
    }
}
