using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class GitConfigCaseFixTests
    {
        [Fact]
        public async Task ReadConfigAndRemotes_SubsectionCase_PreservesDistinctRemoteSettings()
        {
            using var repo = new GitRepository();
            await repo.GitAsync("config", "Remote.Origin.URL", "/first repository");
            await repo.GitAsync("config", "remote.origin.url", "/second repository");
            await repo.GitAsync("config", "remote.Origin.pushURL", "/first push");
            await repo.GitAsync("config", "remote.origin.pushurl", "/second push");
            await repo.GitAsync("config", "REMOTE.Origin.DisableAutoFetch", "true");
            var config = new Commands.Config(repo.Path);

            var sync = config.ReadAll();
            var async = await config.ReadAllAsync();
            var remotes = await new Commands.QueryRemotes(repo.Path).GetResultAsync();

            Assert.Equal("/first repository", sync["remote.Origin.url"]);
            Assert.Equal("/second repository", sync["remote.origin.url"]);
            Assert.Equal("/first repository", sync["REMOTE.Origin.URL"]);
            Assert.Equal("/second repository", async["REMOTE.origin.URL"]);
            Assert.Equal(sync.OrderBy(p => p.Key, StringComparer.Ordinal), async.OrderBy(p => p.Key, StringComparer.Ordinal));
            Assert.Equal(new[]
            {
                ("Origin", "/first repository", "/first push", true),
                ("origin", "/second repository", "/second push", false),
            }, remotes.Select(r => (r.Name, r.URL, r.PushURL, r.DisableAutoFetch)));
        }
    }
}
