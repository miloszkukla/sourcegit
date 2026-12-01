using System.Collections.Concurrent;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GitCommandTests
    {
        [Test]
        public async Task ExecAsync_Success_ReportsCommandAndOutput()
        {
            using var repo = new GitRepository();
            var log = new RecordingLog();
            var command = new Commands.Command
            {
                WorkingDirectory = repo.Path,
                Args = "rev-parse --show-toplevel",
                Editor = Commands.Command.EditorType.None,
                Log = log,
            };

            Assert.That(await command.ExecAsync(), Is.True);

            var lines = log.Lines.ToArray();
            Assert.That(lines, Has.Length.EqualTo(3));
            Assert.That(lines[0], Is.EqualTo("$ git rev-parse --show-toplevel\n"));
            Assert.That(GitTestCommands.NormalizePath(lines[1]), Is.EqualTo(repo.Path));
            Assert.That(lines[^1], Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ExecAsync_Failure_ReportsErrorAndHonorsRaiseError(bool raiseError)
        {
            using var repo = new GitRepository();
            var log = new RecordingLog();
            var notifications = new ConcurrentQueue<Models.Notification>();
            void OnNotification(Models.Notification notification) => notifications.Enqueue(notification);
            Models.Notification.Raised += OnNotification;
            try
            {
                var command = new Commands.Command
                {
                    WorkingDirectory = repo.Path,
                    Context = "test-command-context",
                    Args = "rev-parse --verify refs/heads/nonexistent-test-branch",
                    Editor = Commands.Command.EditorType.None,
                    RaiseError = raiseError,
                    Log = log,
                };

                Assert.That(await command.ExecAsync(), Is.False);
                Assert.That(log.Lines.Any(line => line.Contains("fatal:", StringComparison.Ordinal)), Is.True);
                Assert.That(notifications.Count, Is.EqualTo(raiseError ? 1 : 0));
                if (raiseError)
                {
                    var notification = notifications.Single();
                    Assert.That(notification.Group, Is.EqualTo("test-command-context"));
                    Assert.That(notification.IsError, Is.True);
                    Assert.That(notification.Message, Does.Contain("fatal:"));
                }
            }
            finally
            {
                Models.Notification.Raised -= OnNotification;
            }
        }

        [Test]
        public async Task ExecAsync_MissingWorkingDirectory_ReturnsFalse()
        {
            using var directory = new TestDirectory();
            var command = new Commands.Command
            {
                WorkingDirectory = Path.Combine(directory.Path, "does-not-exist"),
                Args = "status --porcelain",
            }.ForTest();

            Assert.That(await command.ExecAsync(), Is.False);
        }

        [Test]
        public async Task RepositoryQueries_UnbornRepository_ReturnConsistentEmptyState()
        {
            using var directory = new TestDirectory();
            Assert.That(await new Commands.Init(directory.Path, directory.Path).ForTest().ExecAsync(), Is.True);

            var status = await new Commands.QueryRepositoryStatus(directory.Path).GetResultAsync();
            Assert.That(new Commands.QueryCurrentBranch(directory.Path).GetResult(), Is.EqualTo("main"));
            Assert.That(status.CurrentBranch, Is.EqualTo("main"));
            Assert.That(status.HasLocalChanges, Is.False);
            Assert.That(status.Ahead, Is.Zero);
            Assert.That(status.Behind, Is.Zero);
            Assert.That(await new Commands.QueryLocalChanges(directory.Path).GetResultAsync(), Is.Empty);
            Assert.That(await new Commands.CountLocalChanges(directory.Path, true).GetResultAsync(), Is.Zero);
            Assert.That(await new Commands.QueryBranches(directory.Path).GetResultAsync(), Is.Empty);
            Assert.That(await new Commands.QueryTags(directory.Path).GetResultAsync(), Is.Empty);
            Assert.That(await new Commands.QueryStashes(directory.Path).GetResultAsync(), Is.Empty);
            Assert.That(await new Commands.QueryCommits(directory.Path, "-10").GetResultAsync(), Is.Empty);
        }

        [Test]
        public async Task RepositoryQueries_NestedDirectory_ResolveOwningPaths()
        {
            using var repo = new GitRepository();
            repo.WriteFile("nested/child/file.txt", "content\n");
            await repo.CommitAsync("Initial file");
            var nested = Path.Combine(repo.Path, "nested", "child");

            var root = new Commands.QueryRepositoryRootPath(nested).GetResult();
            Assert.That(root.IsSuccess, Is.True);
            Assert.That(GitTestCommands.NormalizePath(root.StdOut), Is.EqualTo(repo.Path));
            Assert.That(new Commands.QueryGitDir(nested).GetResult(), Is.EqualTo(Path.Combine(repo.Path, ".git")));
            Assert.That(await new Commands.QueryGitCommonDir(nested).GetResultAsync(), Is.EqualTo(Path.Combine(repo.Path, ".git")));
        }

        [Test]
        public async Task RepositoryQueries_NonRepository_ReturnFailureResults()
        {
            using var directory = new TestDirectory();

            var root = await new Commands.QueryRepositoryRootPath(directory.Path).GetResultAsync();
            Assert.That(root.IsSuccess, Is.False);
            Assert.That(root.StdErr, Is.Not.Empty);
            Assert.That(new Commands.QueryGitDir(directory.Path).GetResult(), Is.Null);
            Assert.That(await new Commands.QueryGitCommonDir(directory.Path).GetResultAsync(), Is.Empty);
            Assert.That(await new Commands.QueryRepositoryStatus(directory.Path).GetResultAsync(), Is.Null);
            Assert.That(await new Commands.CountLocalChanges(directory.Path, true).GetResultAsync(), Is.Zero);
            Assert.That(await new Commands.IsBareRepository(directory.Path).GetResultAsync(), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task IsBareRepository_DistinguishesWorkingAndBareRepositories(bool bare)
        {
            using var repo = new GitRepository(bare);
            Assert.That(new Commands.IsBareRepository(repo.Path).GetResult(), Is.EqualTo(bare));
            Assert.That(await new Commands.IsBareRepository(repo.Path).GetResultAsync(), Is.EqualTo(bare));
        }

        [Test]
        public async Task Config_SetReadEmptyAndUnset_PreservesValueSemantics()
        {
            using var repo = new GitRepository();
            var config = new Commands.Config(repo.Path).ForTest();
            const string key = "sourcegittest.value";
            const string value = "left=right with café";

            Assert.That(await config.SetAsync(key, value), Is.True);
            Assert.That(config.Get(key), Is.EqualTo(value));
            Assert.That(await config.GetAsync(key), Is.EqualTo(value));
            Assert.That(config.ReadAll()[key], Is.EqualTo(value));
            Assert.That((await config.ReadAllAsync())["SOURCEGITTEST.VALUE"], Is.EqualTo(value));

            Assert.That(await config.SetAsync(key, string.Empty, allowEmpty: true), Is.True);
            var emptyValue = await repo.RunAsync("config", "--local", "--get", key);
            Assert.That(emptyValue.ExitCode, Is.Zero);
            Assert.That(emptyValue.StdOut.TrimEnd('\r', '\n'), Is.Empty);

            Assert.That(await config.SetAsync(key, "  "), Is.True);
            Assert.That((await repo.RunAsync("config", "--local", "--get", key)).ExitCode, Is.EqualTo(1));
            Assert.That(await config.SetAsync(key, string.Empty), Is.False);
        }

        private sealed class RecordingLog : Models.ICommandLog
        {
            public ConcurrentQueue<string> Lines { get; } = new();
            public void AppendLine(string line) => Lines.Enqueue(line);
        }
    }
}
