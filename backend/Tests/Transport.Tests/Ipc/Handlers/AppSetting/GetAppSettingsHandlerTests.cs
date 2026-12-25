using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Settings page as it opens.</summary>
    public sealed class GetAppSettingsHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_setting_comes_with_its_default_until_it_is_changed()
        {
            IReadOnlyList<AppSettingDto> settings = await _app.CallAsync<IReadOnlyList<AppSettingDto>>("Settings.getAll");

            settings.Select(x => x.Key).ShouldBe(Enum.GetValues<AppSettingKeyEnum>(), ignoreOrder: true);
            settings.ShouldAllBe(x => x.Label.Length > 0 && x.Description.Length > 0 && !x.IsSet);
            AppSettingDto limit = settings.Single(x => x.Key == AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT);
            (limit.Kind, limit.Value, limit.Minimum, limit.Maximum).ShouldBe((AppSettingKindEnum.INT, "50", 5, 100));
            AppSettingDto cloud = settings.Single(x => x.Key == AppSettingKeyEnum.AI_CLOUD_PROVIDER);
            (cloud.Kind, cloud.Value).ShouldBe((AppSettingKindEnum.CHOICE, "NONE"));
            cloud.Options.ShouldBe(["NONE", "OPENAI"]);
        }

        // The page says that one is set, never what it is.
        [Fact]
        public async Task A_secret_is_only_said_to_be_set()
        {
            await _app.DoAsync("Settings.set", new SetAppSettingDto { Key = AppSettingKeyEnum.GIT_REMOTE_TOKEN, Value = "made-up" });

            IReadOnlyList<AppSettingDto> settings = await _app.CallAsync<IReadOnlyList<AppSettingDto>>("Settings.getAll");

            settings.Where(x => x.Kind == AppSettingKindEnum.SECRET).Select(x => (x.Key, x.Value, x.IsSet))
                .ShouldBe([(AppSettingKeyEnum.AI_API_KEY, "", false), (AppSettingKeyEnum.GIT_REMOTE_TOKEN, "", true)]);
        }
    }
}
