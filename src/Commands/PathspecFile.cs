using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace SourceGit.Commands
{
    internal static class PathspecFile
    {
        // Paired with --pathspec-file-nul so every selected filename is one record.
        public static async Task WriteAsync(string file, IEnumerable<string> paths)
        {
            await using var writer = new StreamWriter(file, false, new UTF8Encoding(false));
            foreach (var path in paths)
                await writer.WriteAsync(path + "\0").ConfigureAwait(false);
        }
    }
}
