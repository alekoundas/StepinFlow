using System.Drawing;
using System.Text.Json;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The monitors a monitor area can be.</summary>
    public sealed class GetLookupMonitorHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public GetLookupMonitorHandlerTests()
        {
            _app.Screens.Monitors.Add(new MonitorInfo { DeviceId = "LEFT", FriendlyName = "Old one", Bounds = new Rectangle(-1280, 0, 1280, 1024) });
            _app.Screens.Monitors.Add(new MonitorInfo { DeviceId = "MAIN", FriendlyName = "Big one", Bounds = new Rectangle(0, 0, 3840, 2160), IsPrimary = true });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // The primary one, whichever that is, means the same on another PC.
        [Fact]
        public async Task The_primary_one_is_the_first_choice_and_each_monitor_is_one_too()
        {
            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.monitor", new LookupRequestDto());

            response.Data.Select(x => (x.Value, x.Label, x.Description)).ShouldBe([
                ("", "Primary monitor", "currently Big one"),
                ("LEFT", "Old one", "1280×1024 @ (-1280, 0)"),
                ("MAIN", "Big one", "3840×2160 @ (0, 0)"),
            ]);
            JsonElement left = (JsonElement)response.Data[1].ExtraData.ShouldNotBeNull();
            (left.GetProperty("deviceName").GetString(), left.GetProperty("isPrimary").GetBoolean(), left.GetProperty("x").GetInt32(), left.GetProperty("width").GetInt32())
                .ShouldBe(("LEFT", false, -1280, 1280));
        }

        // Linux names them only once desktop control is on.
        [Fact]
        public async Task Without_desktop_control_the_primary_one_is_the_only_choice()
        {
            _app.Permissions.DesktopState = PermissionStateEnum.NOT_GRANTED;

            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.monitor", new LookupRequestDto());

            response.Data.Select(x => (x.Value, x.Label, x.Description)).ShouldBe([("", "Primary monitor", "whichever monitor is primary")]);
        }
    }
}
