using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RemoteTests
    {
        [TestCase("https://host.example/group/repo", false)]
        [TestCase("http://host.example/group/repo.git", false)]
        [TestCase("git://host.example/group/repo", false)]
        [TestCase("git@host.example:group/repo.git", true)]
        [TestCase("ssh://user@host.example:2222/group/repo.git", true)]
        [TestCase("ssh://host.example/group/repo", true)]
        [TestCase("file:///repo", false)]
        [TestCase("./repo", false)]
        [TestCase("../repo", false)]
        public void IsValidUrl_SupportedForms_RecognizesTransport(string value, bool isSsh)
        {
            Assert.Multiple(() =>
            {
                Assert.That(Remote.IsValidURL(value), Is.True);
                Assert.That(Remote.IsSSH(value), Is.EqualTo(isSsh));
            });
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("https://host.example/")]
        [TestCase("https://host.example/repo.")]
        [TestCase("ftp://host.example/group/repo")]
        public void IsValidUrl_InvalidForms_RejectsInput(string? value)
        {
            Assert.Multiple(() =>
            {
                Assert.That(Remote.IsValidURL(value!), Is.False);
                Assert.That(Remote.IsSSH(value!), Is.False);
            });
        }

        [Test]
        public void IsValidUrl_LocalDirectory_AcceptsOnlyExistingAbsolutePath()
        {
            using var directory = new TestDirectory();

            Assert.Multiple(() =>
            {
                Assert.That(Remote.IsValidURL(directory.Path), Is.True);
                Assert.That(Remote.IsValidURL(Path.Combine(directory.Path, "missing")), Is.False);
            });
        }

        [TestCase("https://user:password@gitlab.example:8443/group/repo.git", "https://gitlab.example:8443/group/repo")]
        [TestCase("https://user:password@github.com:443/org/repo.git", "https://github.com/org/repo")]
        [TestCase("http://user:password@forge.example:80/org/repo.git", "http://forge.example/org/repo")]
        [TestCase("https://forge.example/org/repo?secret=discard#fragment", "https://forge.example/org/repo")]
        public void TryGetVisitUrl_Http_RemovesPrivatePartsAndPreservesNonDefaultPort(string remoteUrl, string expected)
        {
            var remote = new Remote { URL = remoteUrl };

            var result = remote.TryGetVisitURL(out var visitUrl);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(visitUrl, Is.EqualTo(expected));
            });
        }

        [TestCase("git@github.com:org/repo.git", "github.com", "https://github.com/org/repo")]
        [TestCase("git@ssh.bitbucket.org:org/repo.git", "bitbucket.org", "https://bitbucket.org/org/repo")]
        public void TryGetVisitUrl_Ssh_UsesKnownHttpsAndBitbucketWebHosts(string remoteUrl, string httpsHost, string expected)
        {
            // These built-in host branches seed the cache without starting a network check.
            HTTPSValidator.Add(httpsHost);
            var remote = new Remote { URL = remoteUrl };

            var result = remote.TryGetVisitURL(out var visitUrl);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(visitUrl, Is.EqualTo(expected));
            });
        }

        [Test]
        public void TryGetVisitUrl_UnsupportedTransport_ReturnsNoLink()
        {
            var remote = new Remote { URL = "file:///repo" };

            Assert.Multiple(() =>
            {
                Assert.That(remote.TryGetVisitURL(out var url), Is.False);
                Assert.That(url, Is.Null);
            });
        }

        [Test]
        public void TryGetVisitUrl_UncachedSshHost_UsesHttpWithoutCheckingNetwork()
        {
            var remote = new Remote { URL = "git@sourcegit-uncached-tests.invalid:team/repo.git" };

            var result = remote.TryGetVisitURL(out var url);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(url, Is.EqualTo("http://sourcegit-uncached-tests.invalid/team/repo"));
            });
        }

        [TestCase("github.com", "/compare/feature%2fa+b?expand=1")]
        [TestCase("gitlab.example", "/-/merge_requests/new?merge_request%5Bsource_branch%5D=feature%2fa+b")]
        [TestCase("gitee.com", "/pulls/new?source=feature%2fa+b")]
        [TestCase("bitbucket.org", "/pull-requests/new?source=feature%2fa+b")]
        [TestCase("gitea.org", "/compare/feature%2fa+b")]
        [TestCase("dev.azure.com", "/pullrequestcreate?sourceRef=feature%2fa+b")]
        [TestCase("team.visualstudio.com", "/pullrequestcreate?sourceRef=feature%2fa+b")]
        public void TryGetCreatePullRequestUrl_SupportedHost_EncodesBranchInServiceRoute(string host, string suffix)
        {
            var remote = new Remote { URL = $"https://{host}/org/repo.git" };

            var result = remote.TryGetCreatePullRequestURL(out var url, "feature/a b");

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(url, Is.EqualTo($"https://{host}/org/repo{suffix}"));
            });
        }

        [TestCase("https://unknown.example/org/repo")]
        [TestCase("file:///repo")]
        public void TryGetCreatePullRequestUrl_UnsupportedRemote_ReturnsNoLink(string remoteUrl)
        {
            var remote = new Remote { URL = remoteUrl };

            Assert.Multiple(() =>
            {
                Assert.That(remote.TryGetCreatePullRequestURL(out var url, "topic"), Is.False);
                Assert.That(url, Is.Null);
            });
        }

        [Test]
        public void CommitLinks_MixedHosts_PreservesOrderAndSelectsDistinctCommitRoutes()
        {
            var remotes = new List<Remote>
            {
                new() { URL = "https://github.com/org/one.git" },
                new() { URL = "https://unknown.example/org/ignored.git" },
                new() { URL = "https://gitlab.example/team/two.git" },
                new() { URL = "file:///ignored" },
                new() { URL = "https://bitbucket.org/team/three.git" },
                new() { URL = "https://codeberg.org/team/four.git" },
                new() { URL = "https://git.sr.ht/~team/five" },
            };

            var links = CommitLink.Get(remotes);

            Assert.That(links.Select(link => (link.Name, link.URLPrefix)), Is.EqualTo(new[]
            {
                ("GitHub (org/one)", "https://github.com/org/one/commit/"),
                ("GitLab (team/two)", "https://gitlab.example/team/two/-/commit/"),
                ("BitBucket (team/three)", "https://bitbucket.org/team/three/commits/"),
                ("Codeberg (team/four)", "https://codeberg.org/team/four/commit/"),
                ("sourcehut (~team/five)", "https://git.sr.ht/~team/five/commit/"),
            }));
        }
    }
}
