using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    public class LfsObjectTests
    {
        private const string Oid = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

        [TestCaseSource(nameof(ValidPointers))]
        public void Parse_ValidPointer_ExtractsOidAndSize(string pointer, long expectedSize)
        {
            var result = LFSObject.Parse(pointer);

            Assert.That(result, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(result.Oid, Is.EqualTo(Oid));
                Assert.That(result.Size, Is.EqualTo(expectedSize));
            });
        }

        [TestCaseSource(nameof(InvalidPointers))]
        public void Parse_MalformedPointer_ReturnsNull(string pointer)
        {
            Assert.That(LFSObject.Parse(pointer), Is.Null);
        }

        [Test]
        public void Parse_SizeBeyondInt64_ThrowsOverflowException()
        {
            var pointer = $"version https://git-lfs.github.com/spec/v1\noid sha256:{Oid}\nsize 9223372036854775808\n";

            Assert.Throws<OverflowException>(() => LFSObject.Parse(pointer));
        }

        private static IEnumerable<TestCaseData> ValidPointers()
        {
            yield return new TestCaseData($"version https://git-lfs.github.com/spec/v1\noid sha256:{Oid}\nsize 0", 0L)
                .SetName("Parse_ValidPointer_ExtractsOidAndSize_EmptyFileWithoutFinalNewline");
            yield return new TestCaseData($"version https://git-lfs.github.com/spec/v1\noid sha256:{Oid}\nsize 4294967296\n", 4294967296L)
                .SetName("Parse_ValidPointer_ExtractsOidAndSize_LargeFileWithLf");
            yield return new TestCaseData($"version https://git-lfs.github.com/spec/v1\r\noid sha256:{Oid}\r\nsize 42\r\n", 42L)
                .SetName("Parse_ValidPointer_ExtractsOidAndSize_WindowsLineEndings");
        }

        private static IEnumerable<TestCaseData> InvalidPointers()
        {
            (string Id, string Value)[] cases =
            [
                ("Empty", ""),
                ("WrongSpecification", $"version https://example.org/spec/v1\noid sha256:{Oid}\nsize 42\n"),
                ("MissingOid", "version https://git-lfs.github.com/spec/v1\nsize 42\n"),
                ("MissingSize", $"version https://git-lfs.github.com/spec/v1\noid sha256:{Oid}\n"),
                ("UppercaseOid", $"version https://git-lfs.github.com/spec/v1\noid sha256:{Oid.ToUpperInvariant()}\nsize 42\n"),
                ("NonHexOid", "version https://git-lfs.github.com/spec/v1\noid sha256:xyz\nsize 42\n"),
                ("NegativeSize", $"version https://git-lfs.github.com/spec/v1\noid sha256:{Oid}\nsize -1\n"),
                ("TrailingContent", $"version https://git-lfs.github.com/spec/v1\noid sha256:{Oid}\nsize 42\nextra"),
            ];

            foreach (var (id, value) in cases)
                yield return new TestCaseData(value).SetName($"Parse_MalformedPointer_ReturnsNull_{id}");
        }
    }
}
