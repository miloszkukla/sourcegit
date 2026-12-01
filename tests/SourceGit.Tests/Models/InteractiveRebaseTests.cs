using NUnit.Framework;
using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    public class InteractiveRebaseTests
    {
        [Test]
        public void WriteTodoList_PreservesJobOrderAndMapsEveryAction()
        {
            using var directory = new TestDirectory();
            var path = directory.WriteFile("todo", "stale todo");
            var jobs = new InteractiveRebaseJobCollection
            {
                Jobs =
                [
                    new() { SHA = "aaaa", Action = InteractiveRebaseAction.Reword, Message = "not part of todo" },
                    new() { SHA = "bbbb", Action = InteractiveRebaseAction.Pick },
                    new() { SHA = "cccc", Action = InteractiveRebaseAction.Edit },
                    new() { SHA = "dddd", Action = InteractiveRebaseAction.Squash },
                    new() { SHA = "eeee", Action = InteractiveRebaseAction.Fixup },
                    new() { SHA = "ffff", Action = InteractiveRebaseAction.Drop },
                ],
            };

            jobs.WriteTodoList(path);

            Assert.That(File.ReadAllText(path), Is.EqualTo(string.Join(Environment.NewLine,
                "r aaaa", "p bbbb", "e cccc", "s dddd", "f eeee", "d ffff", "")));
        }

        [Test]
        public void WriteTodoList_EmptyJobsTruncatesAnExistingTodo()
        {
            using var directory = new TestDirectory();
            var path = directory.WriteFile("todo", "pick old");

            new InteractiveRebaseJobCollection().WriteTodoList(path);

            Assert.That(File.ReadAllBytes(path), Is.Empty);
        }

        [TestCase(40, 4, TestName = "WriteCommitMessage_UsesLastCompletedAbbreviatedCommitAndPreservesMessage")]
        [TestCase(64, 64, TestName = "WriteCommitMessage_AcceptsFullSha256AndPreservesMessage")]
        public void WriteCommitMessage_UsesLastCompletedCommitAndPreservesMessage(int hashLength, int doneHashLength)
        {
            using var directory = new TestDirectory();
            var first = new string('a', hashLength);
            var current = "bcde" + new string('f', hashLength - 4);
            var done = directory.WriteFile("done", $"pick {first} earlier\r\nreword {current[..doneHashLength]} current subject\r\n\r\n");
            var message = directory.WriteFile("message", "old message");
            const string expected = "Fix na\u00efve parsing\n\nBody with spaces  \nCo-authored-by: Test <test@example.invalid>\n";
            var jobs = new InteractiveRebaseJobCollection
            {
                Jobs = [new() { SHA = first, Message = "first" }, new() { SHA = current, Message = expected }],
            };

            jobs.WriteCommitMessage(done, message);

            Assert.That(File.ReadAllText(message), Is.EqualTo(expected));
        }

        [TestCase("", TestName = "WriteCommitMessage_EmptyDonePreservesExistingMessage")]
        [TestCase("\r\n \n", TestName = "WriteCommitMessage_WhitespaceDonePreservesExistingMessage")]
        [TestCase("reword abc too short", TestName = "WriteCommitMessage_ShortHashPreservesExistingMessage")]
        [TestCase("reword zzzz invalid hex", TestName = "WriteCommitMessage_InvalidHashPreservesExistingMessage")]
        [TestCase("reword ffff unmatched", TestName = "WriteCommitMessage_UnknownCommitPreservesExistingMessage")]
        [TestCase("# comment", TestName = "WriteCommitMessage_NonCommandPreservesExistingMessage")]
        public void WriteCommitMessage_UnmatchedDonePreservesExistingMessage(string doneText)
        {
            using var directory = new TestDirectory();
            var done = directory.WriteFile("done", doneText);
            byte[] expected = [0xef, 0xbb, 0xbf, 0x61, 0x0d, 0x0a];
            var message = directory.WriteBytes("message", expected);
            var jobs = new InteractiveRebaseJobCollection { Jobs = [new() { SHA = new string('a', 40), Message = "replacement" }] };

            jobs.WriteCommitMessage(done, message);

            Assert.That(File.ReadAllBytes(message), Is.EqualTo(expected));
        }
    }
}
