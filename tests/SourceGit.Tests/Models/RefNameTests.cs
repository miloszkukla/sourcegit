using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    public class RefNameTests
    {
        [TestCase("main")]
        [TestCase("feature/topic")]
        [TestCase("release/v1.2")]
        [TestCase("topic@user")]
        [TestCase("head")]
        [TestCase("feature/naïve")]
        [TestCase("topic.locked")]
        [TestCase("topic/child.LOCK")]
        public void IsValidBranchAndTagName_ValidNames_AcceptsGitReferencePartitions(string name)
        {
            Assert.Multiple(() =>
            {
                Assert.That(RefName.IsValidBranchName(name), Is.True);
                Assert.That(RefName.IsValidTagName(name), Is.True);
            });
        }

        [TestCaseSource(nameof(InvalidNames))]
        public void IsValidBranchAndTagName_InvalidNames_RejectsEachGitRule(string? name)
        {
            Assert.Multiple(() =>
            {
                Assert.That(RefName.IsValidBranchName(name!), Is.False);
                Assert.That(RefName.IsValidTagName(name!), Is.False);
            });
        }

        [Test]
        public void IsValidBranchName_Head_IsReservedOnlyForBranches()
        {
            Assert.Multiple(() =>
            {
                Assert.That(RefName.IsValidBranchName("HEAD"), Is.False);
                Assert.That(RefName.IsValidTagName("HEAD"), Is.True);
            });
        }

        private static IEnumerable<TestCaseData> InvalidNames()
        {
            (string Id, string? Value)[] cases =
            [
                ("Null", null),
                ("Empty", ""),
                ("OptionPrefix", "-main"),
                ("AtSignOnly", "@"),
                ("LeadingSlash", "/main"),
                ("TrailingSlash", "main/"),
                ("RepeatedSlash", "a//b"),
                ("TrailingDot", "main."),
                ("RepeatedDot", "a..b"),
                ("ReflogSyntax", "a@{b"),
                ("HiddenFirstComponent", ".hidden"),
                ("HiddenNestedComponent", "a/.hidden"),
                ("LockSuffix", "a.lock"),
                ("LockDirectory", "a.lock/b"),
                ("Space", "a b"),
                ("Tilde", "a~b"),
                ("Caret", "a^b"),
                ("Colon", "a:b"),
                ("QuestionMark", "a?b"),
                ("Asterisk", "a*b"),
                ("OpeningBracket", "a[b"),
                ("Backslash", "a\\b"),
                ("ControlCharacter", "a\u001fb"),
                ("DeleteCharacter", "a\u007fb"),
            ];

            foreach (var (id, value) in cases)
                yield return new TestCaseData(value).SetName($"IsValidBranchAndTagName_InvalidNames_RejectsEachGitRule_{id}");
        }
    }
}
