using NUnit.Framework;
using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    public class BinaryFileTests
    {
        [Test]
        public void Read_RefillsBufferInBothDirectionsAndClampsRequestAndEndOfFile()
        {
            using var directory = new TestDirectory();
            var bytes = Enumerable.Range(0, 40003).Select(i => (byte)((i * 17 + i / 251) % 256)).ToArray();
            var path = directory.WriteBytes("large.bin", bytes);
            using var file = new BinaryFile(path);
            Assert.That(file.Size, Is.EqualTo(bytes.Length));

            // Each assertion consumes the shared buffer before a subsequent read.
            foreach (var (offset, requested, count) in new (int, int, int)[]
            {
                (0, 32, 32), (16380, 16, 16), (32000, 256, 256),
                (101, 8193, 8192), (40000, 500, 3), (40003, 1, 0), (50000, 1, 0), (0, 0, 0),
            })
            {
                Assert.That(file.Read(offset, requested).ToArray(), Is.EqualTo(bytes.Skip(offset).Take(count).ToArray()),
                    $"Reading offset {offset}, length {requested}");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Dispose_OnlyDeletesOwnedFilesAndMakesFurtherReadsEmpty(bool ownsFile)
        {
            using var directory = new TestDirectory();
            var path = directory.WriteBytes("owned.bin", [1, 2, 3]);
            var file = new BinaryFile(path, ownsFile);

            file.Dispose();
            file.Dispose();

            Assert.Multiple(() =>
            {
                Assert.That(File.Exists(path), Is.EqualTo(!ownsFile));
                Assert.That(file.Read(0, 3), Is.Empty);
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Read_EmptyAndMissingFilesHaveNoBytes(bool createFile)
        {
            using var directory = new TestDirectory();
            var path = Path.Combine(directory.Path, "empty.bin");
            if (createFile)
                File.WriteAllBytes(path, []);
            using var file = new BinaryFile(path);

            Assert.Multiple(() =>
            {
                Assert.That(file.Size, Is.Zero);
                Assert.That(file.Read(0, 8192), Is.Empty);
            });
        }
    }
}
