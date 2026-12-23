using Microsoft.Extensions.Logging.Abstractions;
using Transport.Ipc;
using Transport.Ipc.Models;
using Transport.Ipc.Protobuf;

namespace Transport.Tests.Ipc
{
    /// <summary>Which lane an action takes, read before anything is answered.</summary>
    public sealed class IpcDispatcherTests
    {
        private readonly IpcDispatcher _dispatcher = new IpcDispatcher(new NoServices(), NullLogger<IpcDispatcher>.Instance);

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        // A write, the execution, and anything nobody wrote a route for wait their turn.
        [Theory]
        [InlineData("Flow.update", true)]
        [InlineData("FlowStep.move", true)]
        [InlineData("Settings.set", true)]
        [InlineData("Execution.start", true)]
        [InlineData("Execution.stop", true)]
        [InlineData("Repository.switchBranch", true)]
        [InlineData("System.startInputCapture", true)]
        [InlineData("System.stopInputCapture", true)]
        [InlineData("No.suchAction", true)]
        [InlineData("Flow.get", false)]
        [InlineData("FlowArea.getPreview", false)]
        [InlineData("Repository.push", false)]
        [InlineData("Ai.getStatus", false)]
        [InlineData("Cleanup.getStatus", false)]
        [InlineData("SystemPermission.getStatus", false)]
        [InlineData("SystemPermission.requestDesktop", true)]
        [InlineData("SystemPermission.stopDesktop", true)]
        [InlineData("SystemPermission.requestInput", true)]
        [InlineData("SystemPermission.stopInput", true)]
        [InlineData("SystemPermission.requestWindow", true)]
        [InlineData("SystemPermission.stopWindow", true)]
        [InlineData("SystemPermission.requestBrowserTabs", true)]
        [InlineData("SystemPermission.stopBrowserTabs", true)]
        public void Each_action_takes_its_lane(string action, bool waitsItsTurn)
        {
            IpcCall call = _dispatcher.Prepare(new IpcRequest { Action = action, CorrelationId = "1" }, Ct);

            call.WaitsItsTurn.ShouldBe(waitsItsTurn);
        }

        [Fact]
        public async Task An_action_nobody_wrote_a_route_for_is_answered_with_an_error()
        {
            IpcResponse response = await _dispatcher.Prepare(new IpcRequest { Action = "No.suchAction", CorrelationId = "7" }, Ct).Answer();

            (response.CorrelationId, response.Error).ShouldBe(("7", "Unknown action: No.suchAction"));
        }


        // ================================================================
        // Private types
        // ================================================================

        // Nothing is answered here, only routed.
        private sealed class NoServices : IServiceProvider
        {
            public object? GetService(Type serviceType)
            {
                return null;
            }
        }
    }
}
