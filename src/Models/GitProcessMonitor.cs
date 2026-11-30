using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace SourceGit.Models
{
    public enum GitCommandPurpose
    {
        General,
        History,
        CommitSearch,
    }

    public record GitProcessEntry(long Sequence, DateTime StartTime, int ProcessId, Type Origin, GitCommandPurpose Purpose, string WorkingDirectory, string Executable, string Arguments)
    {
        public string OriginName => Purpose == GitCommandPurpose.General ? Origin.Name : $"{Origin.Name} ({Purpose})";
        public string Command => $"\"{Executable}\" {Arguments}";
    }

    public static class GitProcessMonitor
    {
        public const int Capacity = 4096;

        public static void Start(Process process, Type origin, GitCommandPurpose purpose = GitCommandPurpose.General)
        {
            var startTime = DateTime.Now;
            if (!process.Start())
                throw new InvalidOperationException("Failed to start Git process.");

            var info = process.StartInfo;
            lock (s_lock)
            {
                var directory = string.IsNullOrEmpty(info.WorkingDirectory) ? Environment.CurrentDirectory : info.WorkingDirectory;
                s_entries.Enqueue(new GitProcessEntry(++s_sequence, startTime, process.Id, origin, purpose, directory, info.FileName, info.Arguments));
                if (s_entries.Count > Capacity)
                    s_entries.Dequeue();
            }
        }

        public static Process Start(ProcessStartInfo info, Type origin, GitCommandPurpose purpose = GitCommandPurpose.General)
        {
            var process = new Process { StartInfo = info };
            try
            {
                Start(process, origin, purpose);
                return process;
            }
            catch
            {
                process.Dispose();
                throw;
            }
        }

        public static bool IsGitExecutable(string executable)
        {
            if (string.IsNullOrEmpty(executable))
                return false;

            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (string.Equals(executable, Native.OS.GitExecutable, comparison))
                return true;

            var name = Path.GetFileName(executable);
            return string.Equals(name, "git", comparison) || (OperatingSystem.IsWindows() && string.Equals(name, "git.exe", comparison));
        }

        public static GitProcessEntry[] Snapshot()
        {
            lock (s_lock)
                return s_entries.ToArray();
        }

        public static void Clear()
        {
            lock (s_lock)
                s_entries.Clear();
        }

        private static readonly object s_lock = new();
        private static readonly Queue<GitProcessEntry> s_entries = new();
        private static long s_sequence;
    }
}
