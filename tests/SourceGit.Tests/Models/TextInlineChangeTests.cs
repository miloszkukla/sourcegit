using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    public class TextInlineChangeTests
    {
        [TestCase("", "")]
        [TestCase("unchanged text", "unchanged text")]
        public void Compare_EqualInputs_ReturnsNoChanges(string oldValue, string newValue)
        {
            Assert.That(TextInlineChange.Compare(oldValue, newValue), Is.Empty);
        }

        [TestCase("", "new", 0, 0, 0, 3)]
        [TestCase("old", "", 0, 3, 0, 0)]
        [TestCase("left", "left right", 0, 0, 4, 6)]
        [TestCase("left right", "left", 4, 6, 0, 0)]
        public void Compare_InsertionsAndDeletions_ReturnsExactChangedRange(string oldValue, string newValue, int deletedStart, int deletedCount, int addedStart, int addedCount)
        {
            var changes = TextInlineChange.Compare(oldValue, newValue);

            Assert.That(Ranges(changes), Is.EqualTo(new[] { (deletedStart, deletedCount, addedStart, addedCount) }));
        }

        [TestCase("alpha old omega", "alpha new omega", 6, 3, 6, 3)]
        [TestCase("counter1", "counter2", 0, 8, 0, 8)]
        [TestCase("fix 旧名 value", "fix 新名 value", 4, 2, 4, 2)]
        [TestCase("café value", "cafe value", 0, 4, 0, 4)]
        public void Compare_WordReplacement_PreservesUnchangedContextAndUnicodeWords(string oldValue, string newValue, int deletedStart, int deletedCount, int addedStart, int addedCount)
        {
            var changes = TextInlineChange.Compare(oldValue, newValue);

            Assert.That(Ranges(changes), Is.EqualTo(new[] { (deletedStart, deletedCount, addedStart, addedCount) }));
        }

        [Test]
        public void Compare_AdjacentChangedWords_MergesOnlySingleCharacterGap()
        {
            var singleGap = TextInlineChange.Compare("red blue", "green black");
            var doubleGap = TextInlineChange.Compare("red  blue", "green  black");

            Assert.Multiple(() =>
            {
                Assert.That(Ranges(singleGap), Is.EqualTo(new[] { (0, 8, 0, 11) }));
                Assert.That(Ranges(doubleGap), Is.EqualTo(new[] { (0, 3, 0, 5), (5, 4, 7, 5) }));
            });
        }

        private static (int, int, int, int)[] Ranges(IEnumerable<TextInlineChange> changes) =>
            changes.Select(change => (change.DeletedStart, change.DeletedCount, change.AddedStart, change.AddedCount)).ToArray();
    }
}
