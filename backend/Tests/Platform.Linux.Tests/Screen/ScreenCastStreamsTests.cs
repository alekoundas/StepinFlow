using Microsoft.Win32.SafeHandles;
using Platform.Linux.Models;
using Platform.Linux.Screen;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.Screen
{
    public sealed class ScreenCastStreamsTests
    {
        [Fact]
        public async Task A_start_that_shared_no_monitor_is_refused_before_PipeWire_is_reached()
        {
            using SafeFileHandle noDescriptor = new SafeFileHandle();

            InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(
                () => ScreenCastStreams.OpenAsync(noDescriptor, new List<ScreenCastStream>(), (string reason) => { }, () => false, TimeProvider.System, Ct));

            refused.Message.ShouldBe("No monitor was shared in the desktop's dialog.");
        }
    }
}
