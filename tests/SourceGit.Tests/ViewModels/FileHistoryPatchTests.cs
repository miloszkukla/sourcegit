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

        [AvaloniaTheory]
        [InlineData(true, false, true)]
        [InlineData(false, true, true)]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        public async Task FileHistory_SaveComparisonPatch_ReusedPathsContainOnlySelectedVersions(bool reuseOldPath, bool occupyNewPath, bool changeContent)
        {
            const string original = "one\ntwo\nthree\nfour\n";
            const string replacement = "a different file at the old name\n";
            const string occupied = "a different file at the new name\n";
            using var source = new GitRepository();
            source.WriteFile("a.txt", original);
            if (occupyNewPath)
                source.WriteFile("b.txt", occupied);
            var before = await source.CommitAsync("Before rename");
            if (occupyNewPath)
                File.Delete(Path.Combine(source.Path, "b.txt"));
            await source.GitAsync("mv", "a.txt", "b.txt");
            await source.CommitAsync("Rename selected file");
            var changed = changeContent ? "one\ntwo changed\nthree\nfour\n" : original;
            source.WriteFile("b.txt", changed);
            if (reuseOldPath)
                source.WriteFile("a.txt", replacement);
            var after = await source.CommitAsync("After rename and unrelated changes");
            var compare = new ViewModels.FileHistoriesCompareRevisions(source.Path,
                new() { SHA = before, Change = new() { Path = "a.txt", Index = Models.ChangeState.Added } },
                new() { SHA = after, HasParent = true, Change = new() { Path = "b.txt", OriginalPath = "a.txt", Index = Models.ChangeState.Renamed } });
            var patch = source.SiblingPath("selected-file.patch");
            var reversePatch = source.SiblingPath("selected-file-reverse.patch");
            var index = await File.ReadAllBytesAsync(Path.Combine(source.Path, ".git", "index"));
            var objects = ObjectFiles(source);

            Assert.True(await compare.SaveAsPatch(patch));
            compare.Swap();
            Assert.True(await compare.SaveAsPatch(reversePatch));

            var contents = await File.ReadAllTextAsync(patch);
            Assert.DoesNotContain(replacement.TrimEnd(), contents);
            Assert.DoesNotContain(occupied.TrimEnd(), contents);
            Assert.Equal(1, contents.Split("diff --git ").Length - 1);
            Assert.Equal(index, await File.ReadAllBytesAsync(Path.Combine(source.Path, ".git", "index")));
            Assert.Equal(objects, ObjectFiles(source));
            Assert.Equal(after, await source.HeadAsync());
            Assert.Equal(changed, source.ReadFile("b.txt"));

            // Apply in a checkout with the selected source and a free destination.
            // Unrelated occupants in the history are not part of this patch.
            using var target = new GitRepository();
            target.WriteFile("a.txt", original);
            target.WriteFile("untouched.txt", "keep me\n");
            await target.CommitAsync("Selected source only");
            await target.GitAsync("apply", "--check", patch);
            await target.GitAsync("apply", patch);
            Assert.False(File.Exists(Path.Combine(target.Path, "a.txt")));
            Assert.Equal(changed, target.ReadFile("b.txt"));
            Assert.Equal("keep me\n", target.ReadFile("untouched.txt"));
            await target.GitAsync("apply", "--check", reversePatch);
            await target.GitAsync("apply", reversePatch);
            Assert.Equal(original, target.ReadFile("a.txt"));
            Assert.False(File.Exists(Path.Combine(target.Path, "b.txt")));
            Assert.Equal("keep me\n", target.ReadFile("untouched.txt"));

            if (reuseOldPath)
            {
                Assert.NotEqual(0, (await source.RunAsync("apply", "--check", reversePatch)).ExitCode);
                Assert.Equal(replacement, source.ReadFile("a.txt"));
                Assert.Equal(changed, source.ReadFile("b.txt"));
            }
            if (occupyNewPath)
            {
                await source.GitAsync("checkout", "--detach", before);
                Assert.NotEqual(0, (await source.RunAsync("apply", "--check", patch)).ExitCode);
                Assert.Equal(original, source.ReadFile("a.txt"));
                Assert.Equal(occupied, source.ReadFile("b.txt"));
            }
        }

        [AvaloniaTheory]
        [InlineData("sha1")]
        [InlineData("sha256")]
        public async Task FileHistory_SaveComparisonPatch_BinaryRenamePreservesNestedPathsModesAndObjectFormat(string objectFormat)
        {
            const string oldPath = "before/nested\t\"old.bin";
            const string newPath = "after/deeper/new\nname.bin";
            using var git = new GitRepository(objectFormat: objectFormat);
            var blobFile = git.SiblingPath("contents.bin");
            var original = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
            await File.WriteAllBytesAsync(blobFile, original);
            var originalBlob = (await git.GitAsync("hash-object", "-w", "--", blobFile)).Trim();
            await git.GitAsync("update-index", "--add", "--cacheinfo", $"100644,{originalBlob},{oldPath}");
            var beforeTree = (await git.GitAsync("write-tree")).Trim();
            var before = (await git.GitAsync("commit-tree", beforeTree, "-m", "Before")).Trim();
            var changed = (byte[])original.Clone();
            changed[100] = 42;
            await File.WriteAllBytesAsync(blobFile, changed);
            var changedBlob = (await git.GitAsync("hash-object", "-w", "--", blobFile)).Trim();
            await git.GitAsync("update-index", "--force-remove", "--", oldPath);
            await git.GitAsync("update-index", "--add", "--cacheinfo", $"100755,{changedBlob},{newPath}");
            var afterTree = (await git.GitAsync("write-tree")).Trim();
            var after = (await git.GitAsync("commit-tree", afterTree, "-p", before, "-m", "After")).Trim();
            var patch = git.SiblingPath("binary-rename.patch");

            Assert.True(await Commands.SaveChangesAsPatch.ProcessFileVersionsAsync(git.Path,
                new() { SHA = before, Change = new() { Path = oldPath, Index = Models.ChangeState.Added } },
                new() { SHA = after, HasParent = true, Change = new() { Path = newPath, OriginalPath = oldPath, Index = Models.ChangeState.Renamed } }, patch));

            Assert.Contains("GIT binary patch", await File.ReadAllTextAsync(patch));
            await git.GitAsync("read-tree", beforeTree);
            await git.GitAsync("apply", "--cached", "--check", patch);
            await git.GitAsync("apply", "--cached", patch);
            Assert.Equal(afterTree, (await git.GitAsync("write-tree")).Trim());
            await git.GitAsync("apply", "--cached", "--reverse", patch);
            Assert.Equal(beforeTree, (await git.GitAsync("write-tree")).Trim());
        }

        [AvaloniaFact]
        public async Task FileHistory_SaveComparisonPatch_LinkedWorktreeWithInheritedAlternates_PreservesRepositoryState()
        {
            using var git = new GitRepository();
            git.WriteFile("old.txt", "selected bytes\n");
            var before = await git.CommitAsync("Before");
            await git.GitAsync("mv", "old.txt", "new.txt");
            var after = await git.CommitAsync("Rename");
            var suffix = Path.PathSeparator + " spaced" + (OperatingSystem.IsWindows() ? string.Empty : " \\\"");
            var repo = git.SiblingPath("relocated-repo" + suffix);
            Directory.Move(git.Path, repo);
            var worktree = git.SiblingPath("linked-worktree");
            Assert.Equal(0, (await GitRepository.RunAtAsync(repo, ["worktree", "add", "--detach", worktree, after])).ExitCode);
            var indexPath = (await GitRepository.RunAtAsync(worktree, ["rev-parse", "--path-format=absolute", "--git-path", "index"])).StdOut.Trim();
            var index = await File.ReadAllBytesAsync(indexPath);
            var objects = Path.Combine(repo, ".git", "objects");
            var alternate = git.SiblingPath("alternate-objects" + suffix);
            Directory.Move(objects, alternate);
            Directory.CreateDirectory(objects);
            var originalObjects = Directory.EnumerateFiles(alternate, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray();
            var previousAlternates = Environment.GetEnvironmentVariable("GIT_ALTERNATE_OBJECT_DIRECTORIES");
            var patch = git.SiblingPath("linked-worktree.patch");
            try
            {
                // The linked worktree's shared object directory is empty. The commit and
                // blobs are reachable only through this inherited, C-quoted alternate.
                var quoted = "\"" + alternate.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
                Environment.SetEnvironmentVariable("GIT_ALTERNATE_OBJECT_DIRECTORIES", quoted);
                Assert.True(await Commands.SaveChangesAsPatch.ProcessFileVersionsAsync(worktree,
                    new() { SHA = before, Change = new() { Path = "old.txt", Index = Models.ChangeState.Added } },
                    new() { SHA = after, HasParent = true, Change = new() { Path = "new.txt", OriginalPath = "old.txt", Index = Models.ChangeState.Renamed } }, patch));
            }
            finally
            {
                Environment.SetEnvironmentVariable("GIT_ALTERNATE_OBJECT_DIRECTORIES", previousAlternates);
            }

            Assert.Equal(index, await File.ReadAllBytesAsync(indexPath));
            Assert.Empty(Directory.EnumerateFiles(objects, "*", SearchOption.AllDirectories));
            Assert.Equal(originalObjects, Directory.EnumerateFiles(alternate, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
            Assert.Equal("selected bytes\n", await File.ReadAllTextAsync(Path.Combine(worktree, "new.txt")));
            Assert.False(File.Exists(Path.Combine(worktree, "old.txt")));
            using var target = new GitRepository();
            target.WriteFile("old.txt", "selected bytes\n");
            await target.CommitAsync("Apply target");
            await target.GitAsync("apply", patch);
            Assert.Equal("selected bytes\n", target.ReadFile("new.txt"));
            Assert.False(File.Exists(Path.Combine(target.Path, "old.txt")));
            await target.GitAsync("apply", "--reverse", patch);
            Assert.Equal("selected bytes\n", target.ReadFile("old.txt"));
            Assert.False(File.Exists(Path.Combine(target.Path, "new.txt")));
        }

        private static string[] ObjectFiles(GitRepository git) =>
            Directory.EnumerateFiles(Path.Combine(git.Path, ".git", "objects"), "*", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal).ToArray();
    }
}
