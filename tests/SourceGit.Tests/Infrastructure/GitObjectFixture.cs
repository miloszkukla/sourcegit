using System.Text;

using Xunit;

namespace SourceGit.Tests
{
    internal static class GitObjectFixture
    {
        public static async Task<string> WriteRevisionAsync(GitRepository repo, string? parent,
            params (string Path, string Content)[] files)
        {
            // Construct trees directly: names need not be representable by the host filesystem.
            using var tree = new MemoryStream();
            var contentFile = repo.SiblingPath("object-content");
            foreach (var (path, content) in files.OrderBy(f => f.Path, StringComparer.Ordinal))
            {
                await File.WriteAllTextAsync(contentFile, content, new UTF8Encoding(false), TestContext.Current.CancellationToken);
                var blob = (await repo.GitAsync("hash-object", "-w", "--", contentFile)).Trim();
                tree.Write(Encoding.UTF8.GetBytes($"100644 {path}\0"));
                tree.Write(Convert.FromHexString(blob));
            }

            var treeFile = repo.SiblingPath("tree-content");
            await File.WriteAllBytesAsync(treeFile, tree.ToArray(), TestContext.Current.CancellationToken);
            var treeHash = (await repo.GitAsync("hash-object", "-t", "tree", "-w", "--", treeFile)).Trim();
            var arguments = new List<string> { "commit-tree", treeHash, "-m", "Fixture revision" };
            if (parent != null)
                arguments.AddRange(["-p", parent]);
            return (await repo.GitAsync(arguments.ToArray())).Trim();
        }
    }
}
