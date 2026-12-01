using System.ClientModel.Primitives;
using NUnit.Framework;
using SourceGit.AI;

namespace SourceGit.Tests
{
    [TestFixture]
    public class ExtraHeadersPolicyTests
    {
        [TestCase(false, TestName = "ExtraHeaders_SynchronousPipelineTrimsParsesAndContinuesOnce")]
        [TestCase(true, TestName = "ExtraHeaders_AsynchronousPipelineTrimsParsesAndContinuesOnce")]
        public async Task ExtraHeaders_ParsesHeaderLinesAndPassesTheSameMessage(bool asynchronous)
        {
            // Only create an SDK request. The terminal policy never sends it.
            var client = ClientPipeline.Create(new ClientPipelineOptions());
            using var message = client.CreateMessage();
            message.Request.Headers.Add("X-Existing", "preserved");
            var policy = new ExtraHeadersPolicy("  X-First : value  \r\nX-Url: https://example.invalid:8443/path\ninvalid\r: missing-key\nX-Empty:   \n\r\n");
            var terminal = new RecordingPolicy();
            PipelinePolicy[] pipeline = [policy, terminal];

            if (asynchronous)
                await policy.ProcessAsync(message, pipeline, 0);
            else
                policy.Process(message, pipeline, 0);

            Assert.Multiple(() =>
            {
                Assert.That(terminal.SeenMessage, Is.SameAs(message));
                Assert.That(terminal.SyncCalls, Is.EqualTo(asynchronous ? 0 : 1));
                Assert.That(terminal.AsyncCalls, Is.EqualTo(asynchronous ? 1 : 0));
                Assert.That(terminal.Headers, Is.EquivalentTo(new[]
                {
                    "X-Existing=preserved", "X-First=value", "X-Url=https://example.invalid:8443/path",
                }));
            });
        }

        private sealed class RecordingPolicy : PipelinePolicy
        {
            public PipelineMessage? SeenMessage { get; private set; }
            public string[] Headers { get; private set; } = [];
            public int SyncCalls { get; private set; }
            public int AsyncCalls { get; private set; }

            public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
            {
                SyncCalls++;
                Record(message);
            }

            public override ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
            {
                AsyncCalls++;
                Record(message);
                return ValueTask.CompletedTask;
            }

            private void Record(PipelineMessage message)
            {
                SeenMessage = message;
                Headers = message.Request.Headers.Select(pair => $"{pair.Key}={pair.Value}").ToArray();
            }
        }
    }
}
