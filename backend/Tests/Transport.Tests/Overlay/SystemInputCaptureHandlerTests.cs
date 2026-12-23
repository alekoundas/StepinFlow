using Business.Input;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Transport.Ipc;
using Transport.Ipc.Handlers;
using Transport.Ipc.Protobuf;
using Transport.Tests.Fakes;

namespace Transport.Tests.Overlay
{
    public sealed class SystemInputCaptureHandlerTests
    {
        private readonly FakeSystemPermissionService _permissions = new FakeSystemPermissionService();
        private readonly FakeInputListenerService _listener = new FakeInputListenerService();

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        private Task<ResultDto<bool>> StartAsync(InputCaptureEnum capture)
        {
            return new SystemStartInputCaptureHandler(_listener, _permissions).HandleAsync(capture, Ct);
        }

        [Theory]
        [InlineData(InputCaptureEnum.OVERLAY)]
        [InlineData(InputCaptureEnum.POINT)]
        [InlineData(InputCaptureEnum.HOTKEY)]
        public async Task A_capture_starts_with_both_permissions_on(InputCaptureEnum capture)
        {
            (await StartAsync(capture)).IsSuccess.ShouldBeTrue();

            _listener.Started.ShouldBe([capture]);
        }

        [Theory]
        [InlineData(InputCaptureEnum.OVERLAY)]
        [InlineData(InputCaptureEnum.POINT)]
        public async Task A_place_on_the_screen_is_refused_while_desktop_control_is_off(InputCaptureEnum capture)
        {
            _permissions.DesktopState = PermissionStateEnum.NOT_GRANTED;

            ResultDto<bool> started = await StartAsync(capture);

            started.IsSuccess.ShouldBeFalse();
            started.ErrorMessage.ShouldNotBeNull().ShouldContain("Desktop control is off");
            _listener.Started.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_hotkey_needs_no_desktop_control()
        {
            _permissions.DesktopState = PermissionStateEnum.NOT_GRANTED;

            (await StartAsync(InputCaptureEnum.HOTKEY)).IsSuccess.ShouldBeTrue();
        }

        [Theory]
        [InlineData(InputCaptureEnum.OVERLAY)]
        [InlineData(InputCaptureEnum.POINT)]
        [InlineData(InputCaptureEnum.HOTKEY)]
        public async Task Every_capture_is_refused_while_input_monitoring_is_off(InputCaptureEnum capture)
        {
            _permissions.InputState = PermissionStateEnum.NOT_GRANTED;

            ResultDto<bool> started = await StartAsync(capture);

            started.IsSuccess.ShouldBeFalse();
            started.ErrorMessage.ShouldNotBeNull().ShouldContain("Input monitoring is off");
            _listener.Started.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_capture_that_cannot_listen_says_why()
        {
            _listener.WhyNot = "A recording is already running.";

            ResultDto<bool> started = await StartAsync(InputCaptureEnum.HOTKEY);

            (started.IsSuccess, started.ErrorMessage).ShouldBe((false, _listener.WhyNot));
        }

        // The settings page stops a capture as it ends and again as it closes, and catches nothing.
        [Fact]
        public async Task A_stop_succeeds_every_time()
        {
            SystemStopInputCaptureHandler handler = new SystemStopInputCaptureHandler(_listener);

            (await handler.HandleAsync(InputCaptureEnum.HOTKEY, Ct)).IsSuccess.ShouldBeTrue();
            (await handler.HandleAsync(InputCaptureEnum.HOTKEY, Ct)).IsSuccess.ShouldBeTrue();

            _listener.Stopped.ShouldBe([InputCaptureEnum.HOTKEY, InputCaptureEnum.HOTKEY]);
        }

        // As the frontend and Electron send it.
        [Fact]
        public async Task A_request_names_its_capture()
        {
            using ServiceProvider services = new ServiceCollection()
                .AddSingleton<IInputListenerService>(_listener)
                .AddTransient<SystemStopInputCaptureHandler>()
                .BuildServiceProvider();
            IpcDispatcher dispatcher = new IpcDispatcher(services, NullLogger<IpcDispatcher>.Instance);

            await dispatcher.Prepare(new IpcRequest { Action = "System.stopInputCapture", Payload = "\"POINT\""u8.ToArray(), CorrelationId = "1" }, Ct).Answer();

            _listener.Stopped.ShouldBe([InputCaptureEnum.POINT]);
        }


        // ================================================================
        // Private types
        // ================================================================

        // Keeps which captures were asked for; hears nothing.
        private sealed class FakeInputListenerService : IInputListenerService
        {
            public event Action<RecordedInput>? InputRecorded { add { } remove { } }
            public event Action<RecordedInput>? PersonKeyChanged { add { } remove { } }

            public List<InputCaptureEnum> Started { get; } = new List<InputCaptureEnum>();
            public List<InputCaptureEnum> Stopped { get; } = new List<InputCaptureEnum>();

            public string? WhyNot { get; set; }

            public string? StartCapture(InputCaptureEnum capture)
            {
                Started.Add(capture);
                return WhyNot;
            }

            public void StopCapture(InputCaptureEnum capture)
            {
                Stopped.Add(capture);
            }

            public string? StartRecording()
            {
                throw new NotImplementedException();
            }

            public void StopRecording()
            {
                throw new NotImplementedException();
            }

            public void HoldBackPresses(IReadOnlyList<PressGesture> gestures)
            {
                throw new NotImplementedException();
            }

            public void StartListeningForKeys()
            {
                throw new NotImplementedException();
            }

            public void StopListeningForKeys()
            {
                throw new NotImplementedException();
            }
        }
    }
}
