using Business.Ai.Providers;
using Microsoft.Extensions.AI;

namespace Business.Tests.Fakes
{
    /// <summary>
    /// FakeOllama answers for a cloud model too. OpenAI's own client makes its own connection, which
    /// would go past FakeWeb to the real OpenAI.
    /// </summary>
    internal sealed class CloudPlayedByOllama : IAiClientFactory
    {
        private readonly AiClientFactory _factory;

        public CloudPlayedByOllama(AiClientFactory factory)
        {
            _factory = factory;
        }

        public Task<IChatClient?> CreateAsync(CancellationToken ct = default)
        {
            return _factory.CreateLocalAsync(ct);
        }

        public Task<IChatClient?> CreateLocalAsync(CancellationToken ct = default)
        {
            return _factory.CreateLocalAsync(ct);
        }
    }
}
