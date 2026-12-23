using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using Core.Ports;
using Transport.Ipc.Handlers;
using Transport.Tests.Fakes;

namespace Transport.Tests.Overlay
{
    public sealed class SystemInputRecordStartHandlerTests
    {
        private readonly FakeSystemPermissionService _permissions = new FakeSystemPermissionService();
        private readonly StartCountingInputRecordService _inputRecord = new StartCountingInputRecordService();

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        [Fact]
        public async Task The_overlay_is_refused_while_desktop_control_is_off()
        {
            _permissions.DesktopState = PermissionStateEnum.NOT_GRANTED;

            ResultDto<bool> started = await new SystemInputRecordOverlayStartHandler(_inputRecord, _permissions).HandleAsync(Ct);

            started.IsSuccess.ShouldBeFalse();
            started.ErrorMessage.ShouldNotBeNull().ShouldContain("Desktop control is off");
            _inputRecord.Starts.ShouldBe(0);
        }

        [Fact]
        public async Task Pick_a_point_is_refused_while_desktop_control_is_off()
        {
            _permissions.DesktopState = PermissionStateEnum.NOT_GRANTED;

            ResultDto<bool> started = await new SystemInputRecordPointCaptureStartHandler(_inputRecord, _permissions).HandleAsync(Ct);

            started.IsSuccess.ShouldBeFalse();
            started.ErrorMessage.ShouldNotBeNull().ShouldContain("Desktop control is off");
            _inputRecord.Starts.ShouldBe(0);
        }

        [Fact]
        public async Task The_overlay_starts_with_both_permissions_on()
        {
            ResultDto<bool> started = await new SystemInputRecordOverlayStartHandler(_inputRecord, _permissions).HandleAsync(Ct);

            started.IsSuccess.ShouldBeTrue();
            _inputRecord.Starts.ShouldBe(1);
        }


        // ================================================================
        // Private types
        // ================================================================

        // Counts the recordings started; hears nothing.
        private sealed class StartCountingInputRecordService : IInputRecordService
        {
            public event Action<RecordedInput>? ActionRecorded { add { } remove { } }
            public event Action<RecordedInput>? PersonKeyChanged { add { } remove { } }

            public int Starts { get; private set; }

            public void StartListeningForKeys()
            {
            }

            public void StopListeningForKeys()
            {
            }

            public Task StartGlobalHookAsync(CancellationToken ct)
            {
                return Task.CompletedTask;
            }

            public Task<string?> StartRecordingAllAsync()
            {
                Starts++;
                return Task.FromResult<string?>(null);
            }

            public Task<bool> StopRecordingAllAsync()
            {
                return Task.FromResult(true);
            }

            public void HoldBackPresses(IReadOnlyList<PressGesture> gestures)
            {
            }

            public Task<bool> StartRecordingOverlayAsync()
            {
                return Started();
            }

            public Task<bool> StopRecordingOverlayAsync()
            {
                return Task.FromResult(true);
            }

            public Task<bool> StartRecordingPointCaptureAsync()
            {
                return Started();
            }

            public Task<bool> StopRecordingPointCaptureAsync()
            {
                return Task.FromResult(true);
            }

            public Task<bool> StartRecordingHotkeyAsync()
            {
                return Started();
            }

            public Task<bool> StopRecordingHotkeyAsync()
            {
                return Task.FromResult(true);
            }

            private Task<bool> Started()
            {
                Starts++;
                return Task.FromResult(true);
            }
        }
    }
}
