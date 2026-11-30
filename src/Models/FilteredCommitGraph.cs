using System;
using System.Collections.Generic;

namespace SourceGit.Models
{
    public static class FilteredCommitGraph
    {
        public static Dictionary<string, List<string>> GetParents(List<Commit> loaded, List<Commit> visible, Dictionary<string, List<string>> graphParents, bool firstParentOnly)
        {
            var loadedBySha = new Dictionary<string, Commit>();
            foreach (var commit in loaded)
                loadedBySha.TryAdd(commit.SHA, commit);

            var visibleShas = new HashSet<string>();
            foreach (var commit in visible)
                visibleShas.Add(commit.SHA);

            var resolved = new Dictionary<string, List<string>>();
            var result = new Dictionary<string, List<string>>();
            foreach (var commit in visible)
            {
                var parents = GetGraphParents(commit, graphParents);
                var count = firstParentOnly ? Math.Min(parents.Count, 1) : parents.Count;
                var projected = new List<string>();
                var seen = new HashSet<string>();
                for (var i = 0; i < count; i++)
                {
                    foreach (var parent in Resolve(parents[i], loadedBySha, visibleShas, graphParents, firstParentOnly, resolved))
                    {
                        if (seen.Add(parent))
                            projected.Add(parent);
                    }
                }
                result[commit.SHA] = projected;
            }

            foreach (var parents in result.Values)
                RemoveRedundantParents(parents, result);

            return result;
        }

        private static void RemoveRedundantParents(List<string> parents, Dictionary<string, List<string>> projectedParents)
        {
            if (parents.Count < 2)
                return;

            var candidates = new HashSet<string>(parents);
            var redundant = new HashSet<string>();
            var visited = new HashSet<string>();
            var pending = new Stack<string>();
            // Only a candidate reached through another candidate is redundant.
            foreach (var parent in parents)
            {
                if (projectedParents.TryGetValue(parent, out var ancestors))
                {
                    foreach (var ancestor in ancestors)
                        pending.Push(ancestor);
                }
            }

            while (pending.TryPop(out var sha))
            {
                if (!visited.Add(sha))
                    continue;

                if (candidates.Contains(sha))
                    redundant.Add(sha);

                if (redundant.Count == parents.Count - 1)
                    break;

                if (projectedParents.TryGetValue(sha, out var ancestors))
                {
                    foreach (var ancestor in ancestors)
                        pending.Push(ancestor);
                }
            }

            parents.RemoveAll(redundant.Contains);
        }

        private static List<string> Resolve(string sha, Dictionary<string, Commit> loaded, HashSet<string> visible, Dictionary<string, List<string>> graphParents, bool firstParentOnly, Dictionary<string, List<string>> resolved)
        {
            var pending = new Stack<(string Sha, bool ParentsReady)>();
            pending.Push((sha, false));
            while (pending.TryPop(out var entry))
            {
                if (resolved.ContainsKey(entry.Sha))
                    continue;

                if (visible.Contains(entry.Sha) || !loaded.TryGetValue(entry.Sha, out var commit))
                {
                    resolved[entry.Sha] = [entry.Sha];
                    continue;
                }

                var parents = GetGraphParents(commit, graphParents);
                var count = firstParentOnly ? Math.Min(parents.Count, 1) : parents.Count;
                if (!entry.ParentsReady)
                {
                    pending.Push((entry.Sha, true));
                    for (var i = count - 1; i >= 0; i--)
                    {
                        if (!resolved.ContainsKey(parents[i]))
                            pending.Push((parents[i], false));
                    }
                    continue;
                }

                var projected = new List<string>();
                var seen = new HashSet<string>();
                for (var i = 0; i < count; i++)
                {
                    foreach (var parent in resolved[parents[i]])
                    {
                        if (seen.Add(parent))
                            projected.Add(parent);
                    }
                }
                resolved[entry.Sha] = projected;
            }

            return resolved[sha];
        }

        private static List<string> GetGraphParents(Commit commit, Dictionary<string, List<string>> graphParents)
        {
            return graphParents != null && graphParents.TryGetValue(commit.SHA, out var parents) ? parents : commit.Parents;
        }
    }
}
