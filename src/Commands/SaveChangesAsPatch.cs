using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace SourceGit.Commands
{
    public static class SaveChangesAsPatch
    {
        public static async Task<bool> ProcessFileVersionsAsync(string repo, Models.FileVersion start, Models.FileVersion end, string saveTo)
        {
            await using var writer = File.Create(saveTo);
            if (start.Path.Equals(end.Path, StringComparison.Ordinal))
                return await ProcessSingleChangeAsync(repo, new Models.DiffOption(start, end), writer).ConfigureAwait(false);

            try
            {
                // A two-path commit diff also includes unrelated files which reuse either name.
                // Compare trees containing only the selected entries, retaining paths and modes
                // so Git can still produce pure renames and binary patches.
                var sourceObjects = await ReadGitAsync(repo, "rev-parse --path-format=absolute --git-path objects").ConfigureAwait(false);
                var alternates = QuoteObjectDirectory(sourceObjects.TrimEnd('\r', '\n'));
                var inheritedAlternates = Environment.GetEnvironmentVariable("GIT_ALTERNATE_OBJECT_DIRECTORIES");
                if (!string.IsNullOrEmpty(inheritedAlternates))
                    alternates += Path.PathSeparator + inheritedAlternates;

                var objects = Directory.CreateTempSubdirectory("SourceGitPatch-");
                try
                {
                    // Temporary objects never enter the repository's object database or index.
                    var startTree = await CreateVersionTreeAsync(repo, start, objects.FullName, alternates).ConfigureAwait(false);
                    var endTree = await CreateVersionTreeAsync(repo, end, objects.FullName, alternates).ConfigureAwait(false);
                    var change = new Models.Change { Path = end.Path, OriginalPath = start.Path };
                    return await ProcessSingleChangeAsync(repo, new Models.DiffOption(startTree, endTree, change), writer,
                        objects.FullName, alternates).ConfigureAwait(false);
                }
                finally
                {
                    // Git marks loose objects read-only on Windows.
                    foreach (var file in objects.EnumerateFiles("*", SearchOption.AllDirectories))
                        file.Attributes = FileAttributes.Normal;
                    objects.Delete(true);
                }
            }
            catch (Exception e)
            {
                Models.Notification.Send(repo, "Save change to patch failed: " + e.Message, true);
                return false;
            }
        }

        public static async Task<bool> ProcessLocalChangesAsync(string repo, List<Models.Change> changes, bool isUnstaged, string saveTo)
        {
            await using (var sw = File.Create(saveTo))
            {
                foreach (var change in changes)
                {
                    if (!await ProcessSingleChangeAsync(repo, new Models.DiffOption(change, isUnstaged), sw))
                        return false;
                }
            }

            return true;
        }

        public static async Task<bool> ProcessRevisionCompareChangesAsync(string repo, List<Models.Change> changes, string baseRevision, string targetRevision, string saveTo)
        {
            await using (var sw = File.Create(saveTo))
            {
                foreach (var change in changes)
                {
                    if (!await ProcessSingleChangeAsync(repo, new Models.DiffOption(baseRevision, targetRevision, change), sw))
                        return false;
                }
            }

            return true;
        }

        public static async Task<bool> ProcessStashChangesAsync(string repo, List<Models.DiffOption> opts, string saveTo)
        {
            await using (var sw = File.Create(saveTo))
            {
                foreach (var opt in opts)
                {
                    if (!await ProcessSingleChangeAsync(repo, opt, sw))
                        return false;
                }
            }
            return true;
        }

        private static async Task<string> CreateVersionTreeAsync(string repo, Models.FileVersion version, string objects, string alternates)
        {
            if (version.Change.Index == Models.ChangeState.Deleted)
                return (await ReadGitAsync(repo, "mktree -z", objects, alternates, string.Empty).ConfigureAwait(false)).Trim();

            var result = await ReadGitAsync(repo, $"--literal-pathspecs ls-tree -z {version.SHA.Quoted()} -- {version.Path.Quoted()}",
                objects, alternates).ConfigureAwait(false);
            var entries = result.Split('\0', StringSplitOptions.RemoveEmptyEntries);
            var tab = entries.Length == 1 ? entries[0].IndexOf('\t') : -1;
            if (tab < 0 || !entries[0].Substring(tab + 1).Equals(version.Path, StringComparison.Ordinal))
                throw new InvalidOperationException("The selected file version could not be found.");

            var components = version.Path.Split('/');
            var entry = entries[0].Substring(0, tab) + "\t" + components[^1] + "\0";
            var tree = (await ReadGitAsync(repo, "mktree -z", objects, alternates, entry).ConfigureAwait(false)).Trim();
            for (var i = components.Length - 2; i >= 0; i--)
            {
                entry = $"040000 tree {tree}\t{components[i]}\0";
                tree = (await ReadGitAsync(repo, "mktree -z", objects, alternates, entry).ConfigureAwait(false)).Trim();
            }
            return tree;
        }

        private static async Task<string> ReadGitAsync(string repo, string args, string objects = null, string alternates = null, string input = null)
        {
            var starter = CreateGitStartInfo(repo, args, objects, alternates);
            starter.RedirectStandardError = true;
            starter.StandardOutputEncoding = Encoding.UTF8;
            starter.StandardErrorEncoding = Encoding.UTF8;
            starter.RedirectStandardInput = input != null;
            if (input != null)
                starter.StandardInputEncoding = new UTF8Encoding(false);

            using var proc = Process.Start(starter)!;
            var output = proc.StandardOutput.ReadToEndAsync();
            var error = proc.StandardError.ReadToEndAsync();
            if (input != null)
            {
                await proc.StandardInput.WriteAsync(input).ConfigureAwait(false);
                proc.StandardInput.Close();
            }
            await proc.WaitForExitAsync().ConfigureAwait(false);
            var message = await error.ConfigureAwait(false);
            var result = await output.ConfigureAwait(false);
            if (proc.ExitCode != 0)
                throw new InvalidOperationException(message.Trim());
            return result;
        }

        private static string QuoteObjectDirectory(string path)
        {
            // Alternates use Git's C-style quoting, not process argument quoting.
            var result = new StringBuilder("\"");
            foreach (var c in path)
            {
                if (c == '\\' || c == '"')
                    result.Append('\\').Append(c);
                else if (c < ' ' || c == '\u007f')
                    result.Append('\\').Append(Convert.ToString(c, 8).PadLeft(3, '0'));
                else
                    result.Append(c);
            }
            return result.Append('"').ToString();
        }

        private static ProcessStartInfo CreateGitStartInfo(string repo, string args, string objects = null, string alternates = null)
        {
            var starter = new ProcessStartInfo();
            starter.WorkingDirectory = repo;
            starter.FileName = Native.OS.GitExecutable;
            starter.Arguments = args;
            starter.UseShellExecute = false;
            starter.CreateNoWindow = true;
            starter.WindowStyle = ProcessWindowStyle.Hidden;
            starter.RedirectStandardOutput = true;
            if (objects != null)
            {
                starter.Environment["GIT_OBJECT_DIRECTORY"] = objects;
                starter.Environment["GIT_ALTERNATE_OBJECT_DIRECTORIES"] = alternates;
            }
            return starter;
        }

        private static async Task<bool> ProcessSingleChangeAsync(string repo, Models.DiffOption opt, FileStream writer,
            string objects = null, string alternates = null)
        {
            var renames = objects != null ? "--find-renames " : string.Empty;
            var starter = CreateGitStartInfo(repo,
                $"--literal-pathspecs diff --binary --no-color --no-ext-diff --ignore-cr-at-eol --unified=4 {renames}{opt}", objects, alternates);

            try
            {
                var startPosition = writer.Position;
                using var proc = Process.Start(starter)!;
                await proc.StandardOutput.BaseStream.CopyToAsync(writer).ConfigureAwait(false);
                await proc.WaitForExitAsync().ConfigureAwait(false);
                // --no-index returns 1 for differences, but also for access errors with no patch.
                // Only count output from this command, since earlier selections share the writer.
                return proc.ExitCode == 0 ||
                    (proc.ExitCode == 1 && opt.IsNoIndex && writer.Position > startPosition);
            }
            catch (Exception e)
            {
                Models.Notification.Send(repo, "Save change to patch failed: " + e.Message, true);
                return false;
            }
        }
    }
}
