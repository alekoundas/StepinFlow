using System.Drawing;
using Core.Enums;
using Core.Ports;
using Platform.Shared.Input;

namespace Platform.Shared.Tests.Input
{
    /// <summary>
    /// A listening mode follows the cursor until its stop, so on Linux the stream stays awake and a
    /// press is placed where it happened. The hook never runs here.
    /// </summary>
    public sealed class InputRecordServiceFollowingTests : IDisposable
    {
        private readonly CountingMouseService _mouse = new CountingMouseService();
        private readonly InputRecordService _service;

        public InputRecordServiceFollowingTests()
        {
            _service = new InputRecordService(new SilentBroadcastService(), _mouse, TimeProvider.System);
        }

        public void Dispose()
        {
            _service.Dispose();
        }

        [Fact]
        public async Task A_listening_mode_follows_the_cursor_until_its_stop()
        {
            (await _service.StartRecordingOverlayAsync()).ShouldBeTrue();
            _mouse.Followers.ShouldBe(1);

            (await _service.StopRecordingOverlayAsync()).ShouldBeTrue();
            _mouse.Followers.ShouldBe(0);
        }

        // Stopping is fire and forget from the window's side, so a reopen can come before it.
        [Fact]
        public async Task The_same_mode_started_again_follows_once()
        {
            await _service.StartRecordingHotkeyAsync();
            await _service.StartRecordingHotkeyAsync();
            _mouse.Followers.ShouldBe(1);

            await _service.StopRecordingHotkeyAsync();
            _mouse.Followers.ShouldBe(0);
        }

        [Fact]
        public async Task A_refused_start_or_stop_leaves_the_following_alone()
        {
            await _service.StartRecordingAllAsync();

            (await _service.StartRecordingPointCaptureAsync()).ShouldBeFalse();
            (await _service.StopRecordingPointCaptureAsync()).ShouldBeFalse();
            _mouse.Followers.ShouldBe(1);

            await _service.StopRecordingAllAsync();
            _mouse.Followers.ShouldBe(0);
        }


        // ================================================================
        // Private types
        // ================================================================

        private sealed class SilentBroadcastService : IIpcBroadcastService
        {
            public ValueTask SendAsync<T>(BroadcastTypeEnum type, T payload)
            {
                return ValueTask.CompletedTask;
            }
        }

        private sealed class CountingMouseService : IMouseService
        {
            public int Followers { get; private set; }

            public Point CursorPosition()
            {
                return Point.Empty;
            }

            public bool MoveCursor(int x, int y)
            {
                return true;
            }

            public uint ScrollPerNotch(bool isHorizontal)
            {
                return 0;
            }

            public void StartFollowingCursor()
            {
                Followers++;
            }

            public void StopFollowingCursor()
            {
                Followers--;
            }
        }
    }
}
