using Core.Enums;
using Core.Ports;
using static Tests.Shared.TestToken;

namespace Tests.Shared.Fakes
{
    public sealed class FakeIpcBroadcastService : IIpcBroadcastService
    {
        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(30);

        private readonly List<Waiter> _waiters = new List<Waiter>();
        private readonly TaskCompletionSource _released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        private Func<object?, bool>? _holdAt;

        public List<(BroadcastTypeEnum Type, object? Payload)> Sent { get; } = new List<(BroadcastTypeEnum Type, object? Payload)>();

        public ValueTask SendAsync<T>(BroadcastTypeEnum type, T payload)
        {
            lock (Sent)
            {
                Sent.Add((type, payload));

                foreach (Waiter waiter in _waiters.Where(x => x.Match(payload)).ToList())
                {
                    _waiters.Remove(waiter);
                    waiter.Seen.TrySetResult();
                }
            }

            if (_holdAt != null && _holdAt(payload))
                return new ValueTask(_released.Task);

            return ValueTask.CompletedTask;
        }

        /// <summary>Done once a payload that matches has been sent, counting one sent already. Fails after half a minute.</summary>
        public Task SentAsync(Func<object?, bool> match)
        {
            lock (Sent)
            {
                if (Sent.Any(x => match(x.Payload)))
                    return Task.CompletedTask;

                TaskCompletionSource seen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _waiters.Add(new Waiter(match, seen));
                return seen.Task.WaitAsync(PATIENCE, Ct);
            }
        }

        /// <summary>Keeps the sender of a payload that matches waiting until Release. It is still counted as sent.</summary>
        public void HoldAt(Func<object?, bool> match)
        {
            _holdAt = match;
        }

        public void Release()
        {
            _released.TrySetResult();
        }

        private sealed record Waiter(Func<object?, bool> Match, TaskCompletionSource Seen);
    }
}
