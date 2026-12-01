using System.Text.Json;
using NUnit.Framework;
using OpenAI.Chat;
using SourceGit.AI;

namespace SourceGit.Tests
{
    [TestFixture, NonParallelizable]
    public class ChatToolsTests
    {
        [Test]
        public void ProcessAsync_RejectsMalformedJsonBeforeStartingGit()
        {
            var messages = new List<string>();
            var call = CreateCall("{");

            Assert.CatchAsync<JsonException>(() => ChatTools.ProcessAsync(call, "unused", "", messages.Add));
            Assert.That(messages, Is.Empty);
        }

        [Test]
        public void ProcessAsync_RejectsUnknownToolsBeforeStartingGit()
        {
            var messages = new List<string>();
            var call = ChatToolCall.CreateFunctionToolCall("fixture-call", "UnknownTool", BinaryData.FromString("{}"));

            var exception = Assert.ThrowsAsync<NotSupportedException>(() => ChatTools.ProcessAsync(call, "unused", "", messages.Add));
            Assert.Multiple(() =>
            {
                Assert.That(exception!.Message, Does.Contain("UnknownTool"));
                Assert.That(messages, Is.Empty);
            });
        }

        [Test]
        public void ProcessAsync_RequiresAFileArgument()
        {
            var messages = new List<string>();

            Assert.ThrowsAsync<ArgumentException>(() => ChatTools.ProcessAsync(CreateCall("{}"), "unused", "", messages.Add));
            Assert.That(messages, Is.Empty);
        }

        [TestCase("[]", TestName = "ProcessAsync_RejectsNonObjectArguments")]
        [TestCase("{\"file\":123}", TestName = "ProcessAsync_RejectsNonStringFile")]
        public void ProcessAsync_RejectsWrongArgumentTypesBeforeStartingGit(string arguments)
        {
            var messages = new List<string>();

            Assert.ThrowsAsync<InvalidOperationException>(() => ChatTools.ProcessAsync(CreateCall(arguments), "unused", "", messages.Add));
            Assert.That(messages, Is.Empty);
        }

        [Test]
        public async Task ProcessAsync_ReturnsOnlyTheSelectedStagedDiffAndPreservesCallId()
        {
            using var repository = new GitRepository();
            repository.WriteFile("selected file.txt", "base\n");
            repository.WriteFile("other.txt", "other base\n");
            await repository.CommitAsync("initial");
            repository.WriteFile("selected file.txt", "staged change\n");
            repository.WriteFile("other.txt", "other staged\n");
            await repository.GitAsync("add", "--all");
            repository.WriteFile("selected file.txt", "unstaged change\n");
            var messages = new List<string>();
            var expected = await repository.GitAsync("diff", "--no-color", "--no-ext-diff", "--diff-algorithm=minimal", "--cached", "--", "selected file.txt");

            var result = await ChatTools.ProcessAsync(CreateCall("{\"file\":\"selected file.txt\"}"), repository.Path, "", messages.Add);
            var text = string.Concat(result.Content.Select(part => part.Text));

            Assert.Multiple(() =>
            {
                Assert.That(result.ToolCallId, Is.EqualTo("fixture-call"));
                Assert.That(messages, Is.EqualTo(new[] { "Read changes in file: selected file.txt" }));
                Assert.That(text, Is.EqualTo(expected));
                Assert.That(text, Does.Contain("-base\n").And.Contain("+staged change\n"));
                Assert.That(text, Does.Not.Contain("unstaged change").And.Not.Contain("other.txt"));
            });
        }

        [Test]
        public async Task ProcessAsync_FailedGitReadReturnsAnEmptyToolMessage()
        {
            using var directory = new TestDirectory();
            var messages = new List<string>();

            var result = await ChatTools.ProcessAsync(CreateCall("{\"file\":\"file.txt\"}"), directory.Path, "", messages.Add);

            Assert.Multiple(() =>
            {
                Assert.That(result.ToolCallId, Is.EqualTo("fixture-call"));
                Assert.That(string.Concat(result.Content.Select(part => part.Text)), Is.Empty);
                Assert.That(messages, Is.EqualTo(new[] { "Read changes in file: file.txt" }));
            });
        }

        [Test]
        public async Task ProcessAsync_RenamedFileIncludesTheOriginalPath()
        {
            using var repository = new GitRepository();
            repository.WriteFile("before.txt", "unchanged content\n");
            await repository.CommitAsync("initial");
            await repository.GitAsync("mv", "before.txt", "after.txt");

            var result = await ChatTools.ProcessAsync(CreateCall("{\"file\":\"after.txt\",\"originalFile\":\"before.txt\"}"), repository.Path, "", _ => { });
            var text = string.Concat(result.Content.Select(part => part.Text));

            Assert.Multiple(() =>
            {
                Assert.That(result.ToolCallId, Is.EqualTo("fixture-call"));
                Assert.That(text, Is.EqualTo("diff --git a/before.txt b/after.txt\nsimilarity index 100%\nrename from before.txt\nrename to after.txt\n"));
            });
        }

        private static ChatToolCall CreateCall(string arguments) => ChatToolCall.CreateFunctionToolCall(
            "fixture-call", ChatTools.GetDetailChangesInFile.FunctionName, BinaryData.FromString(arguments));
    }
}
