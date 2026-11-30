using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SourceGit.Commands
{
    public class QueryGraphParents : Command
    {
        public QueryGraphParents(string repo)
        {
            WorkingDirectory = repo;
            Context = repo;
            Purpose = Models.GitCommandPurpose.History;
            Args = "rev-list --ignore-missing --no-walk=unsorted --parents --stdin";
        }

        public async Task<Dictionary<string, List<string>>> GetResultAsync(List<Models.Commit> commits, bool firstParentOnly, CancellationToken token)
        {
            var visible = new HashSet<string>(commits.Select(c => c.SHA));
            var missing = new HashSet<string>();
            var examined = new HashSet<string>();
            var hiddenMerges = new Dictionary<string, List<string>>();
            foreach (var commit in commits)
            {
                foreach (var parent in commit.Parents)
                {
                    if (!visible.Contains(parent))
                        missing.Add(parent);
                }
            }

            while (missing.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                var batch = missing;
                missing = [];
                examined.UnionWith(batch);
                var parentsByCommit = await ReadParentsAsync(batch, token).ConfigureAwait(false);
                foreach (var entry in parentsByCommit)
                {
                    if (entry.Value.Count < 2)
                        continue;

                    hiddenMerges.Add(entry.Key, entry.Value);
                    var count = firstParentOnly ? 1 : entry.Value.Count;
                    for (var i = 0; i < count; i++)
                    {
                        var parent = entry.Value[i];
                        if (!visible.Contains(parent) && !examined.Contains(parent))
                            missing.Add(parent);
                    }
                }
            }

            var result = new Dictionary<string, List<string>>();
            foreach (var commit in commits)
            {
                var parents = new List<string>();
                var seen = new HashSet<string>();
                var expanded = new HashSet<string>();
                var pending = new Stack<string>();
                for (var i = commit.Parents.Count - 1; i >= 0; i--)
                    pending.Push(commit.Parents[i]);

                while (pending.TryPop(out var parent))
                {
                    if (hiddenMerges.TryGetValue(parent, out var mergeParents))
                    {
                        if (!expanded.Add(parent))
                            continue;
                        var count = firstParentOnly ? 1 : mergeParents.Count;
                        for (var i = count - 1; i >= 0; i--)
                            pending.Push(mergeParents[i]);
                    }
                    else if (seen.Add(parent))
                    {
                        parents.Add(parent);
                    }
                }

                result[commit.SHA] = parents;
            }

            return result;
        }

        private async Task<Dictionary<string, List<string>>> ReadParentsAsync(HashSet<string> commits, CancellationToken token)
        {
            using var process = new Process();
            process.StartInfo = CreateGitStartInfo(true);
            process.StartInfo.RedirectStandardInput = true;
            StartGitProcess(process);

            var output = process.StandardOutput.ReadToEndAsync(token);
            var errors = process.StandardError.ReadToEndAsync(token);
            try
            {
                foreach (var commit in commits)
                    await process.StandardInput.WriteLineAsync(commit.AsMemory(), token).ConfigureAwait(false);
                process.StandardInput.Close();
                await process.WaitForExitAsync(token).ConfigureAwait(false);
                var text = await output.ConfigureAwait(false);
                var error = await errors.ConfigureAwait(false);
                if (process.ExitCode != 0)
                    throw new IOException($"Failed to query commit parents: {error.Trim()}");

                var result = new Dictionary<string, List<string>>();
                foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (parts.Length > 0)
                        result.Add(parts[0], new List<string>(parts[1..]));
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                throw;
            }
        }
    }
}
