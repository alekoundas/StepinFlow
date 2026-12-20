using Core.Models.Dtos;
using Transport.Ipc.Handlers;
using Transport.Tests.Fakes;

namespace Transport.Tests.SystemPermission
{
    public sealed class SystemPermissionHandlerTests
    {
        private readonly FakeSystemPermissionService _permissions = new FakeSystemPermissionService();
        private readonly FakeExecutionEngine _engine = new FakeExecutionEngine { IsExecuting = true };

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        [Fact]
        public async Task Stopping_desktop_control_stops_the_flow_executing()
        {
            ResultDto<bool> stopped = await new StopDesktopPermissionHandler(_permissions, _engine).HandleAsync(Ct);

            stopped.IsSuccess.ShouldBeTrue();
            _permissions.WasDesktopStopped.ShouldBeTrue();
            _engine.WasStopped.ShouldBeTrue();
        }

        [Fact]
        public async Task Stopping_input_monitoring_stops_the_flow_executing()
        {
            ResultDto<bool> stopped = await new StopInputPermissionHandler(_permissions, _engine).HandleAsync(Ct);

            stopped.IsSuccess.ShouldBeTrue();
            _permissions.WasInputStopped.ShouldBeTrue();
            _engine.WasStopped.ShouldBeTrue();
        }

        [Fact]
        public async Task Stopping_window_control_stops_the_flow_executing()
        {
            ResultDto<bool> stopped = await new StopWindowPermissionHandler(_permissions, _engine).HandleAsync(Ct);

            stopped.IsSuccess.ShouldBeTrue();
            _permissions.WasWindowStopped.ShouldBeTrue();
            _engine.WasStopped.ShouldBeTrue();
        }

        [Fact]
        public async Task Stopping_browser_tabs_stops_the_flow_executing()
        {
            ResultDto<bool> stopped = await new StopBrowserTabsPermissionHandler(_permissions, _engine).HandleAsync(Ct);

            stopped.IsSuccess.ShouldBeTrue();
            _permissions.WasBrowserTabsStopped.ShouldBeTrue();
            _engine.WasStopped.ShouldBeTrue();
        }
    }
}
