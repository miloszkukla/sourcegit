using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    public class SafeDirectoriesTests
    {
        [TestCase("fatal: detected dubious ownership in repository at '/repo'", true)]
        [TestCase("fatal: UNSAFE REPOSITORY found", true)]
        [TestCase("fatal: not a git repository", false)]
        [TestCase(" ", false)]
        [TestCase(null, false)]
        public void IsUntrustedRepository_KnownDiagnostics_DistinguishesOwnershipErrors(string? output, bool expected)
        {
            Assert.That(SafeDirectories.IsUntrustedRepository(output!), Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(GitHints))]
        public void TryGetSafeDirectoryValue_GitHint_PrefersAndDequotesSuggestedPath(string hint, string expected)
        {
            var result = SafeDirectories.TryGetSafeDirectoryValue("/fallback", hint, out var value);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(value, Is.EqualTo(expected));
            });
        }

        [TestCase("")]
        [TestCase("git config --global --add safe.directory '/unterminated")]
        [TestCase("git config --global --add safe.directory '/bad'quote'")]
        public void TryGetSafeDirectoryValue_MissingOrMalformedHint_NormalizesFallback(string hint)
        {
            var result = SafeDirectories.TryGetSafeDirectoryValue("C:\\work\\repo\\", hint, out var value);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(value, Is.EqualTo("C:/work/repo"));
            });
        }

        [Test]
        public void TryGetSafeDirectoryValue_UncFallback_UsesPlatformSpecificGitPrefix()
        {
            var result = SafeDirectories.TryGetSafeDirectoryValue("\\\\server\\share\\repo\\", "", out var value);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(value, Is.EqualTo(OperatingSystem.IsWindows() ? "%(prefix)///server/share/repo" : "//server/share/repo"));
            });
        }

        [TestCase(null)]
        [TestCase("")]
        public void TryGetSafeDirectoryValue_NoPathOrHint_ReturnsFalse(string? path)
        {
            var result = SafeDirectories.TryGetSafeDirectoryValue(path!, "", out var value);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.False);
                Assert.That(value, Is.Empty);
            });
        }

        private static IEnumerable<TestCaseData> GitHints()
        {
            yield return new TestCaseData("git config --global --add safe.directory /suggested/repo", "/suggested/repo")
                .SetName("TryGetSafeDirectoryValue_GitHint_PrefersAndDequotesSuggestedPath_Unquoted");
            yield return new TestCaseData("git config --global --add safe.directory \"C:/team repo\"", "C:/team repo")
                .SetName("TryGetSafeDirectoryValue_GitHint_PrefersAndDequotesSuggestedPath_DoubleQuoted");
            yield return new TestCaseData("fatal: ownership\r\n\tgit config --global --add safe.directory '/team'\\''s'\\!'repo'\r\n", "/team's!repo")
                .SetName("TryGetSafeDirectoryValue_GitHint_PrefersAndDequotesSuggestedPath_GitEscapesAndCrLf");
        }
    }
}
