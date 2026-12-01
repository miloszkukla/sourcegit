using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    public class GitMetadataTests
    {
        [Test]
        public void ParseDecorators_MixedReferences_SortsAndIdentifiesCurrentHead()
        {
            var commit = new Commit();

            commit.ParseDecorators("tag: refs/tags/v10, refs/remotes/origin/HEAD, refs/heads/topic10, HEAD -> refs/heads/main, refs/remotes/origin/main, refs/heads/topic2, tag: refs/tags/v2, unrelated");

            Assert.Multiple(() =>
            {
                Assert.That(commit.Decorators.Select(d => (d.Type, d.Name)), Is.EqualTo(new[]
                {
                    (DecoratorType.CurrentBranchHead, "main"),
                    (DecoratorType.LocalBranchHead, "topic2"),
                    (DecoratorType.LocalBranchHead, "topic10"),
                    (DecoratorType.RemoteBranchHead, "origin/main"),
                    (DecoratorType.Tag, "v2"),
                    (DecoratorType.Tag, "v10"),
                }));
                Assert.That(commit.IsMerged, Is.True);
                Assert.That(commit.IsCurrentHead, Is.True);
            });
        }

        [Test]
        public void ParseDecorators_DetachedHead_UsesCurrentCommitDecoration()
        {
            var commit = new Commit();

            commit.ParseDecorators("HEAD");

            Assert.Multiple(() =>
            {
                Assert.That(commit.Decorators.Select(d => (d.Type, d.Name)), Is.EqualTo(new[] { (DecoratorType.CurrentCommitHead, "HEAD") }));
                Assert.That(commit.IsMerged, Is.True);
                Assert.That(commit.IsCurrentHead, Is.True);
            });
        }

        [Test]
        public void ParseDecorators_NoCurrentHead_LeavesCommitUnmerged()
        {
            var commit = new Commit();

            commit.ParseDecorators("tag: refs/tags/v1, refs/heads/topic");

            Assert.Multiple(() =>
            {
                Assert.That(commit.Decorators.Select(d => (d.Type, d.Name)), Is.EqualTo(new[]
                {
                    (DecoratorType.LocalBranchHead, "topic"),
                    (DecoratorType.Tag, "v1"),
                }));
                Assert.That(commit.IsMerged, Is.False);
                Assert.That(commit.IsCurrentHead, Is.False);
            });
        }

        [TestCase(DecoratorType.LocalBranchHead, "topic")]
        [TestCase(DecoratorType.RemoteBranchHead, "origin/topic")]
        public void GetFriendlyName_DecoratorPriority_UsesBranchThenTagThenShortSha(DecoratorType branchType, string branchName)
        {
            var commit = new Commit { SHA = "0123456789abcdef0123456789abcdef01234567" };
            commit.Decorators.Add(new Decorator { Type = DecoratorType.Tag, Name = "v1" });
            commit.Decorators.Add(new Decorator { Type = branchType, Name = branchName });

            Assert.That(commit.GetFriendlyName(), Is.EqualTo(branchName));

            commit.Decorators.RemoveAt(1);
            Assert.That(commit.GetFriendlyName(), Is.EqualTo("v1"));

            commit.Decorators.Clear();
            Assert.That(commit.GetFriendlyName(), Is.EqualTo("0123456789"));
        }

        [Test]
        public void ParseParents_WhitespaceAndRootCommit_ProducesOnlyRealParents()
        {
            const string first = "1111111111111111111111111111111111111111";
            const string second = "2222222222222222222222222222222222222222";
            var commit = new Commit();

            commit.ParseParents("");
            Assert.That(commit.Parents, Is.Empty);

            commit.ParseParents($"  {first}   {second}  ");
            Assert.That(commit.Parents, Is.EqualTo(new[] { first, second }));
        }

        [TestCase(ChangeState.Renamed, ChangeState.None)]
        [TestCase(ChangeState.Copied, ChangeState.None)]
        [TestCase(ChangeState.None, ChangeState.Renamed)]
        public void ChangeSet_RenameAndCopyStates_SplitsAndUnquotesBothPaths(ChangeState index, ChangeState workTree)
        {
            var change = new Change { Path = "\"old name\"\t\"new name\"" };

            change.Set(index, workTree);

            Assert.Multiple(() =>
            {
                Assert.That(change.OriginalPath, Is.EqualTo("old name"));
                Assert.That(change.Path, Is.EqualTo("new name"));
                Assert.That(change.Index, Is.EqualTo(index));
                Assert.That(change.WorkTree, Is.EqualTo(workTree));
            });
        }

        [Test]
        public void ChangeSet_ArrowSyntax_IsOnlySplitForRenameStates()
        {
            var rename = new Change { Path = "old -> new" };
            var modified = new Change { Path = "old -> new" };

            rename.Set(ChangeState.Renamed);
            modified.Set(ChangeState.Modified);

            Assert.Multiple(() =>
            {
                Assert.That((rename.OriginalPath, rename.Path), Is.EqualTo(("old", "new")));
                Assert.That((modified.OriginalPath, modified.Path), Is.EqualTo(("", "old -> new")));
            });
        }

        [TestCase("Ada±ada@example.org", "Ada", "ada@example.org", "Ada <ada@example.org>")]
        [TestCase("ada@example.org", "", "ada@example.org", " <ada@example.org>")]
        [TestCase("Ada±part±rest", "Ada", "part±rest", "Ada <part±rest>")]
        public void User_ParseIdentity_SplitsOnlyTheFirstSeparator(string input, string name, string email, string display)
        {
            var user = new User(input);

            Assert.Multiple(() =>
            {
                Assert.That(user.Name, Is.EqualTo(name));
                Assert.That(user.Email, Is.EqualTo(email));
                Assert.That(user.ToString(), Is.EqualTo(display));
            });
        }

        [TestCase("topic2", "topic10", -1)]
        [TestCase("topic02", "topic2", 1)]
        [TestCase("topic9a", "topic9b", -1)]
        [TestCase("A2", "a2", 0)]
        [TestCase("", "a", -1)]
        [TestCase("a", "ab", -1)]
        [TestCase("v2", "va", -1)]
        public void NumericSort_ReferenceNames_UsesDigitRunsAndCaseInsensitiveText(string first, string second, int sign)
        {
            Assert.Multiple(() =>
            {
                Assert.That(Math.Sign(NumericSort.Compare(first, second)), Is.EqualTo(sign));
                Assert.That(Math.Sign(NumericSort.Compare(second, first)), Is.EqualTo(-sign));
            });
        }
    }
}
