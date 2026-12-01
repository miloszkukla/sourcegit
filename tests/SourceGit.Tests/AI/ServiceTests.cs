using System.Text.Json;
using NUnit.Framework;
using SourceGit.AI;

namespace SourceGit.Tests
{
    [TestFixture]
    public class ServiceTests
    {
        [Test]
        public void ModelSelection_TracksManualModelAndInvalidatesCacheWhenModeChanges()
        {
            var service = new Service { CachedAvailableModels = ["discovered-a", "discovered-b"] };
            service.Model = "chosen";
            Assert.That(service.CachedAvailableModels, Is.EqualTo(new[] { "discovered-a", "discovered-b" }));

            service.AutoFetchAvailableModels = false;
            Assert.That(service.CachedAvailableModels, Is.EqualTo(new[] { "chosen" }));
            service.Model = "replacement";
            Assert.That(service.CachedAvailableModels, Is.EqualTo(new[] { "replacement" }));
            service.Model = string.Empty;
            Assert.That(service.CachedAvailableModels, Is.Empty);
            service.Model = "manual";
            service.AutoFetchAvailableModels = true;
            Assert.That(service.CachedAvailableModels, Is.Empty);
        }

        [Test]
        public void Serialize_PersistsServiceSettingsButExcludesCachedSecretsAndModelResults()
        {
            var service = new Service
            {
                Name = "Fixture service",
                Server = "https://example.invalid/v1/",
                Model = "fixture-model",
                AdditionalPrompt = "Use a concise subject",
                ExtraHeaders = "X-Fixture: value",
                AutoFetchAvailableModels = false,
                CachedApiKey = "fixture-only-secret",
                CachedAvailableModels = ["transient-result"],
            };

            var serialized = JsonSerializer.Serialize(service);
            using var doc = JsonDocument.Parse(serialized);
            var roundTrip = JsonSerializer.Deserialize<Service>(serialized)!;

            Assert.Multiple(() =>
            {
                Assert.That(doc.RootElement.TryGetProperty(nameof(Service.CachedApiKey), out _), Is.False);
                Assert.That(doc.RootElement.TryGetProperty(nameof(Service.CachedAvailableModels), out _), Is.False);
                Assert.That(doc.RootElement.TryGetProperty(nameof(Service.HasValidApiKey), out _), Is.False);
                Assert.That(serialized, Does.Not.Contain("fixture-only-secret").And.Not.Contain("transient-result"));
                Assert.That(roundTrip.Name, Is.EqualTo(service.Name));
                Assert.That(roundTrip.Server, Is.EqualTo(service.Server));
                Assert.That(roundTrip.Model, Is.EqualTo(service.Model));
                Assert.That(roundTrip.AdditionalPrompt, Is.EqualTo(service.AdditionalPrompt));
                Assert.That(roundTrip.ExtraHeaders, Is.EqualTo(service.ExtraHeaders));
                Assert.That(roundTrip.AutoFetchAvailableModels, Is.False);
                Assert.That(roundTrip.CachedApiKey, Is.Empty);
            });
        }
    }
}
