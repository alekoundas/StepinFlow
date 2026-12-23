using Platform.Shared.Input;

namespace Platform.Shared.Tests.Input
{
    /// <summary>
    /// The global hook of a live desktop session. It only listens, so nothing on the desktop moves. A
    /// headless machine has none, so the trait leaves it out unless -p:Desktop=true asks.
    /// </summary>
    [Trait("Category", "Desktop")]
    public sealed class InputListenerPlatformLiveTests
    {
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan TO_START = TimeSpan.FromMilliseconds(500);

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        // The host waits for it as the app closes, and only then stops the execution engine.
        [Fact]
        public async Task The_hook_ends_when_it_is_cancelled()
        {
            using CancellationTokenSource stopping = new CancellationTokenSource();
            using InputListenerPlatform platform = new InputListenerPlatform(new FakeMousePlatform(), TimeProvider.System);

            Task hook = platform.StartGlobalHookAsync(stopping.Token);
            await Task.Delay(TO_START, Ct);
            hook.IsCompleted.ShouldBeFalse();

            await stopping.CancelAsync();
            await hook.WaitAsync(LONG_ENOUGH, Ct);
        }
    }
}
