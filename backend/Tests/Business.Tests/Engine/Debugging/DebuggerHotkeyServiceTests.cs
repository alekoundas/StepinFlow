using Business.AppSettings;
using Business.Engine.Debugging;
using Business.Tests.Fakes;
using Core.Enums;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace Business.Tests.Engine.Debugging
{
    /// <summary>
    /// The debugger's keys come from the hook, so they work whatever window is in front. Each calls
    /// the engine as its button does, and the engine refuses what does not apply. The defaults:
    /// Continue F5, Step into F11, Step over F10, Pause F9, Stop F8.
    /// </summary>
    public sealed class DebuggerHotkeyServiceTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly FakeExecutionEngine _engine = new FakeExecutionEngine { IsExecuting = true };
        private readonly FakeInputListenerService _listener = new FakeInputListenerService();

        // The execution being listened through, which a test ends when it wants.
        private readonly TaskCompletionSource _execution = new TaskCompletionSource();
        private DebuggerHotkeyService? _service;
        private Task _listening = Task.CompletedTask;

        public void Dispose()
        {
            _database.Dispose();
        }

        private async Task BindAsync()
        {
            _service = new DebuggerHotkeyService(_engine, _listener, new AppSettingService(_database));
            await _service.BindAsync(Ct);
            _listening = _service.ListenUntilAsync(_execution.Task);
        }

        private async Task EndExecutionAsync()
        {
            _execution.SetResult();
            await _listening;
        }

        private void Tap(string key)
        {
            _listener.Press(key);
            _listener.Release(key);
        }

        [Theory]
        [InlineData("VcF5", "Continue")]
        [InlineData("VcF11", "StepInto")]
        [InlineData("VcF10", "StepOver")]
        [InlineData("VcF9", "Pause")]
        [InlineData("VcF8", "Stop")]
        public async Task A_key_calls_the_engine_as_its_button_does(string key, string command)
        {
            await BindAsync();

            Tap(key);

            _engine.Commands.ShouldBe([command]);
        }

        [Fact]
        public async Task Nothing_is_listened_for_before_an_execution_starts()
        {
            DebuggerHotkeyService service = new DebuggerHotkeyService(_engine, _listener, new AppSettingService(_database));
            await service.BindAsync(Ct);

            Tap("VcF8");

            _listener.KeyListeners.ShouldBe(0);
            _engine.Commands.ShouldBeEmpty();
        }

        [Fact]
        public async Task Nothing_is_listened_for_once_the_execution_ends()
        {
            await BindAsync();
            _listener.KeyListeners.ShouldBe(1);

            await EndExecutionAsync();
            Tap("VcF8");

            _listener.KeyListeners.ShouldBe(0);
            _engine.Commands.ShouldBeEmpty();
        }

        // Its release came while nothing listened, so it is not still down next time.
        [Fact]
        public async Task A_key_let_go_between_two_executions_is_not_held_in_the_second()
        {
            await BindAsync();
            _listener.Press("VcF9");
            await EndExecutionAsync();
            _engine.Commands.Clear();

            _listening = _service!.ListenUntilAsync(new TaskCompletionSource().Task);
            Tap("VcF9");

            _engine.Commands.ShouldBe(["Pause"]);
        }

        [Fact]
        public async Task A_key_held_down_acts_once()
        {
            await BindAsync();

            _listener.Press("VcF9");
            _listener.Press("VcF9");
            _listener.Press("VcF9");

            _engine.Commands.ShouldBe(["Pause"]);
        }

        [Fact]
        public async Task A_combination_needs_exactly_its_keys_with_its_last_key_last()
        {
            _database.SaveSetting(AppSettingKeyEnum.HOTKEY_STOP, "VcLeftControl+VcF8");
            await BindAsync();

            Tap("VcF8");
            _listener.Press("VcLeftShift");
            _listener.Press("VcLeftControl");
            Tap("VcF8");
            _listener.Release("VcLeftShift");
            Tap("VcF8");

            _engine.Commands.ShouldBe(["Stop"]);
        }

        [Fact]
        public async Task The_keys_are_the_ones_in_Settings_when_the_execution_started()
        {
            _database.SaveSetting(AppSettingKeyEnum.HOTKEY_PAUSE, "VcF6");
            await BindAsync();

            Tap("VcF9");
            Tap("VcF6");

            _engine.Commands.ShouldBe(["Pause"]);
        }

        [Fact]
        public async Task A_key_cleared_in_Settings_is_unbound()
        {
            _database.SaveSetting(AppSettingKeyEnum.HOTKEY_PAUSE, string.Empty);
            await BindAsync();

            Tap("VcF9");

            _engine.Commands.ShouldBeEmpty();
        }
    }
}
