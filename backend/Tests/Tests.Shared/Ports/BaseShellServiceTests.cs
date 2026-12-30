using Core.Ports;
using Shouldly;
using Xunit;

namespace Tests.Shared.Ports
{
    /// <summary>
    /// What Business counts on from any system's shell. Each system's service passes these with commands of
    /// its own, and so does the fake that stands in for it.
    /// </summary>
    public abstract class BaseShellServiceTests
    {
        protected abstract IShellService Shell { get; }

        /// <summary>A command that goes on for a minute.</summary>
        protected abstract string LongCommand { get; }

        [Fact]
        public async Task A_command_cancelled_while_it_executes_ends_then()
        {
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestToken.Ct);
            Task command = Shell.ExecuteAsync(LongCommand, string.Empty, stop.Token);

            stop.CancelAfter(TimeSpan.FromMilliseconds(500));

            await Should.ThrowAsync<OperationCanceledException>(command.WaitAsync(TimeSpan.FromSeconds(30), TestToken.Ct));
        }

        [Fact]
        public async Task A_command_cancelled_before_it_starts_has_no_answer()
        {
            using CancellationTokenSource stop = new CancellationTokenSource();
            await stop.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(Shell.ExecuteAsync(LongCommand, string.Empty, stop.Token));
        }
    }
}
