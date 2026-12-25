using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>One setting, saved as soon as it is changed.</summary>
    public sealed class SetAppSettingHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Theory]
        [InlineData(AppSettingKeyEnum.AI_OLLAMA_MODEL, "qwen3.5:4b", "qwen3.5:4b")]
        [InlineData(AppSettingKeyEnum.RECORDING_GESTURE_ASK, "false", "false")]
        [InlineData(AppSettingKeyEnum.HOTKEY_STOP, "VcF7", "VcF7")]
        // Cleared is unbound, not back at its default.
        [InlineData(AppSettingKeyEnum.HOTKEY_STOP, "", "")]
        [InlineData(AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT, "70", "70")]
        [InlineData(AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT, "1000", "100")]
        [InlineData(AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT, "-1", "5")]
        [InlineData(AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT, "many", "50")]
        public async Task A_value_is_kept_and_a_number_stays_within_its_limits(AppSettingKeyEnum key, string sent, string kept)
        {
            await _app.DoAsync("Settings.set", new SetAppSettingDto { Key = key, Value = "8" });
            await _app.DoAsync("Settings.set", new SetAppSettingDto { Key = key, Value = sent });

            IReadOnlyList<AppSettingDto> settings = await _app.CallAsync<IReadOnlyList<AppSettingDto>>("Settings.getAll");
            settings.Single(x => x.Key == key).Value.ShouldBe(kept);
        }
    }
}
