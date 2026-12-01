using System.Text.Json;
using NUnit.Framework;
using SourceGit.AI;

namespace SourceGit.Tests
{
    [TestFixture, NonParallelizable]
    public class ApiKeyTests
    {
        [Test]
        public void GetRawApiKey_ResolvesEnvironmentAtReadTimeAndPreservesLiteralPlainText()
        {
            var variable = $"SOURCEGIT_TEST_APIKEY_{Guid.NewGuid():N}";
            var previous = Environment.GetEnvironmentVariable(variable);
            try
            {
                var key = new ApiKey { Storage = ApiKeyStorage.EnvironmentVariable, KeyToAccess = variable };
                Environment.SetEnvironmentVariable(variable, "fixture-first");
                Assert.That(key.GetRawApiKey(), Is.EqualTo("fixture-first"));
                Environment.SetEnvironmentVariable(variable, "fixture-second");
                Assert.That(key.GetRawApiKey(), Is.EqualTo("fixture-second"));
                Environment.SetEnvironmentVariable(variable, null);
                Assert.That(key.GetRawApiKey(), Is.Null);

                key.Storage = ApiKeyStorage.PlainText;
                Assert.That(key.GetRawApiKey(), Is.EqualTo(variable));
            }
            finally
            {
                Environment.SetEnvironmentVariable(variable, previous);
            }
        }

        [Test]
        public void AddOrUpdate_UpdatesOneServiceAndPersistsRemovalWithoutAffectingAnother()
        {
            var first = $"https://first-{Guid.NewGuid():N}.invalid/";
            var second = $"https://second-{Guid.NewGuid():N}.invalid/";
            var configFile = Path.Combine(Native.OS.BasicDirectories.ConfigDir, "api_keys.json");
            try
            {
                ApiKeyManager.AddOrUpdate(new ApiKey { Service = first, Storage = ApiKeyStorage.PlainText, KeyToAccess = "fixture-old" });
                ApiKeyManager.AddOrUpdate(new ApiKey { Service = second, Storage = ApiKeyStorage.PlainText, KeyToAccess = "fixture-other" });
                ApiKeyManager.AddOrUpdate(new ApiKey { Service = first, Storage = ApiKeyStorage.EnvironmentVariable, KeyToAccess = "SOURCEGIT_TEST_FAKE_KEY" });
                ApiKeyManager.AddOrUpdate(new ApiKey { Service = first, Storage = ApiKeyStorage.EnvironmentVariable, KeyToAccess = "SOURCEGIT_TEST_FAKE_KEY" });

                var saved = JsonSerializer.Deserialize<List<ApiKey>>(File.ReadAllText(configFile))!;
                Assert.Multiple(() =>
                {
                    Assert.That(saved.Count(key => key.Service == first), Is.EqualTo(1));
                    Assert.That(saved.Single(key => key.Service == first).Storage, Is.EqualTo(ApiKeyStorage.EnvironmentVariable));
                    Assert.That(saved.Single(key => key.Service == first).KeyToAccess, Is.EqualTo("SOURCEGIT_TEST_FAKE_KEY"));
                    Assert.That(ApiKeyManager.Get(first).KeyToAccess, Is.EqualTo("SOURCEGIT_TEST_FAKE_KEY"));
                    Assert.That(ApiKeyManager.Get(first.ToUpperInvariant()), Is.Null);
                    Assert.That(new Service { Server = first }.HasValidApiKey, Is.True);
                    Assert.That(File.Exists(configFile + ".tmp"), Is.False);
                });

                ApiKeyManager.Remove(first);
                ApiKeyManager.Remove(first);
                saved = JsonSerializer.Deserialize<List<ApiKey>>(File.ReadAllText(configFile))!;
                Assert.Multiple(() =>
                {
                    Assert.That(saved.Any(key => key.Service == first), Is.False);
                    Assert.That(saved.Single(key => key.Service == second).KeyToAccess, Is.EqualTo("fixture-other"));
                    Assert.That(ApiKeyManager.Get(first), Is.Null);
                    Assert.That(ApiKeyManager.Get(second).GetRawApiKey(), Is.EqualTo("fixture-other"));
                    Assert.That(new Service { Server = first }.HasValidApiKey, Is.False);
                });
            }
            finally
            {
                ApiKeyManager.Remove(first);
                ApiKeyManager.Remove(second);
            }
        }
    }
}
