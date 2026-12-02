using System.Net;
using System.Net.Sockets;
using System.Text;

using SourceGit.AI;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class AIEndpointCacheRegressionTests
    {
        [Fact]
        public async Task ServerChange_UsesOnlyTheNewEndpointsCredentialAndDiscardsDiscoveredModels()
        {
            using var server = new LoopbackModelServer();
            var oldEndpoint = server.Endpoint + "old/v1/";
            var newEndpoint = server.Endpoint + "new/v1/";
            try
            {
                ApiKeyManager.AddOrUpdate(new ApiKey { Service = oldEndpoint, Storage = ApiKeyStorage.PlainText, KeyToAccess = "fixture-old-key" });
                ApiKeyManager.AddOrUpdate(new ApiKey { Service = newEndpoint, Storage = ApiKeyStorage.PlainText, KeyToAccess = "fixture-new-key" });
                var service = new Service { Server = oldEndpoint };

                var first = await server.FetchModelsAsync(service);
                Assert.Equal(("/old/v1/models", "Bearer fixture-old-key"), first);
                service.CachedAvailableModels = ["old-provider-model"];

                service.Server = newEndpoint;
                var second = await server.FetchModelsAsync(service);

                Assert.Multiple(
                    () => Assert.Equal(("/new/v1/models", "Bearer fixture-new-key"), second),
                    () => Assert.Empty(service.CachedAvailableModels));
            }
            finally
            {
                ApiKeyManager.Remove(oldEndpoint);
                ApiKeyManager.Remove(newEndpoint);
            }
        }

        [Fact]
        public void ServerChange_UnconfiguredEndpointDropsCredentialsAndPreservesExplicitManualModel()
        {
            var service = new Service
            {
                Server = "https://old.example.invalid/v1/",
                AutoFetchAvailableModels = false,
                Model = "manual-model",
                CachedApiKey = "fixture-old-key",
            };

            service.Server = "https://new.example.invalid/v1/";

            Assert.Multiple(
                () => Assert.Empty(service.CachedApiKey),
                () => Assert.False(service.HasValidApiKey),
                () => Assert.Equal(new[] { "manual-model" }, service.CachedAvailableModels));
        }

        private sealed class LoopbackModelServer : IDisposable
        {
            public string Endpoint { get; }

            public LoopbackModelServer()
            {
                _listener.Start();
                Endpoint = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";
            }

            public async Task<(string Path, string Authorization)> FetchModelsAsync(Service service)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var response = ReplyAsync(timeout.Token);
                var request = service.GetOpenAIClient().GetOpenAIModelClient().GetModelsAsync(timeout.Token);
                var captured = await response;
                await request;
                return captured;
            }

            public void Dispose() => _listener.Stop();

            private async Task<(string Path, string Authorization)> ReplyAsync(CancellationToken cancellation)
            {
                using var client = await _listener.AcceptTcpClientAsync(cancellation);
                await using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                var requestLine = await reader.ReadLineAsync(cancellation);
                var authorization = string.Empty;
                while (await reader.ReadLineAsync(cancellation) is { Length: > 0 } line)
                {
                    if (line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase))
                        authorization = line["Authorization:".Length..].Trim();
                }

                const string body = "{\"object\":\"list\",\"data\":[]}";
                var response = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}");
                await stream.WriteAsync(response, cancellation);
                return (requestLine!.Split(' ')[1], authorization);
            }

            private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        }
    }
}
