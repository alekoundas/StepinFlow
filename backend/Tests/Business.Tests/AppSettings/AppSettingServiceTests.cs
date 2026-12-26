using Business.AppSettings;
using Core.Catalogs;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace Business.Tests.AppSettings
{
    /// <summary>Reading and changing settings. A row is there only for one that was changed.</summary>
    public sealed class AppSettingServiceTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly AppSettingService _service;

        public AppSettingServiceTests()
        {
            _service = new AppSettingService(_database);
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private List<AppSetting> Rows()
        {
            using AppDbContext db = _database.CreateDbContext();
            return db.AppSettings.ToList();
        }

        // ================================================================
        // Reading one
        // ================================================================

        [Fact]
        public async Task One_never_changed_reads_as_its_default()
        {
            (await _service.GetAsync(AppSettingCatalog.ExecutionScreenshotLimit, Ct)).ShouldBe(50);
            (await _service.GetTextAsync(AppSettingCatalog.AiOllamaUrl, Ct)).ShouldBe("http://localhost:11434");
            (await _service.GetTextAsync(AppSettingCatalog.HotkeyStop, Ct)).ShouldBe("VcF8");
            (await _service.GetTextAsync(AppSettingCatalog.RecordingGestureAsk, Ct)).ShouldBe("true");
        }

        [Fact]
        public async Task One_that_was_changed_reads_as_what_it_was_changed_to()
        {
            _database.SaveSetting(AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT, "70");
            _database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_URL, "http://other:11434");
            _database.SaveSetting(AppSettingKeyEnum.HOTKEY_STOP, "VcF7");

            (await _service.GetAsync(AppSettingCatalog.ExecutionScreenshotLimit, Ct)).ShouldBe(70);
            (await _service.GetTextAsync(AppSettingCatalog.AiOllamaUrl, Ct)).ShouldBe("http://other:11434");
            (await _service.GetTextAsync(AppSettingCatalog.HotkeyStop, Ct)).ShouldBe("VcF7");
        }

        [Theory]
        [InlineData("1000", 100)]
        [InlineData("many", 50)]
        public async Task A_number_edited_by_hand_is_still_one_the_app_can_use(string stored, int read)
        {
            _database.SaveSetting(AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT, stored);

            (await _service.GetAsync(AppSettingCatalog.ExecutionScreenshotLimit, Ct)).ShouldBe(read);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public async Task A_text_that_was_emptied_reads_as_its_default(string stored)
        {
            _database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_URL, stored);

            (await _service.GetTextAsync(AppSettingCatalog.AiOllamaUrl, Ct)).ShouldBe("http://localhost:11434");
        }

        // As the Settings page shows it: no key at all.
        [Fact]
        public async Task A_hotkey_or_a_gesture_that_was_cleared_stays_without_a_key()
        {
            _database.SaveSetting(AppSettingKeyEnum.HOTKEY_STOP, string.Empty);
            _database.SaveSetting(AppSettingKeyEnum.RECORDING_HOTKEY_CHECK, string.Empty);

            (await _service.GetTextAsync(AppSettingCatalog.HotkeyStop, Ct)).ShouldBeEmpty();
            (await _service.GetTextAsync(AppSettingCatalog.RecordingGestureCheck, Ct)).ShouldBeEmpty();
        }

        // What needs a secret reads it here. The page never gets it.
        [Fact]
        public async Task A_secret_reads_as_it_was_typed()
        {
            _database.SaveSetting(AppSettingKeyEnum.AI_API_KEY, "made-up");

            (await _service.GetTextAsync(AppSettingCatalog.AiApiKey, Ct)).ShouldBe("made-up");
        }

        // ================================================================
        // The Settings page
        // ================================================================

        [Fact]
        public async Task The_page_gets_every_setting_with_what_it_needs_to_show_it()
        {
            IReadOnlyList<AppSettingDto> settings = await _service.GetAllAsync(Ct);

            settings.Select(x => x.Key).ShouldBe(AppSettingCatalog.All.Select(x => x.Key));
            settings.ShouldAllBe(x => !x.IsSet);

            AppSettingDto limit = settings.Single(x => x.Key == AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT);
            AppSettingDefinition definition = AppSettingCatalog.ExecutionScreenshotLimit;
            (limit.Kind, limit.Label, limit.Description).ShouldBe((AppSettingKindEnum.INT, definition.Label, definition.Description));
            (limit.Value, limit.Minimum, limit.Maximum).ShouldBe(("50", 5, 100));
            limit.Options.ShouldBeEmpty();

            AppSettingDto provider = settings.Single(x => x.Key == AppSettingKeyEnum.AI_CLOUD_PROVIDER);
            (provider.Kind, provider.Value, provider.Minimum, provider.Maximum).ShouldBe((AppSettingKindEnum.CHOICE, "NONE", null, null));
            provider.Options.ShouldBe(["NONE", "OPENAI"]);
        }

        [Fact]
        public async Task The_page_shows_what_was_changed_and_a_key_that_was_cleared()
        {
            _database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, "qwen3.5:4b");
            _database.SaveSetting(AppSettingKeyEnum.HOTKEY_STOP, string.Empty);

            IReadOnlyList<AppSettingDto> settings = await _service.GetAllAsync(Ct);

            AppSettingDto model = settings.Single(x => x.Key == AppSettingKeyEnum.AI_OLLAMA_MODEL);
            (model.Value, model.IsSet).ShouldBe(("qwen3.5:4b", true));

            AppSettingDto hotkey = settings.Single(x => x.Key == AppSettingKeyEnum.HOTKEY_STOP);
            (hotkey.Value, hotkey.IsSet).ShouldBe(("", false));
        }

        [Fact]
        public async Task The_page_learns_that_a_secret_is_set_and_never_what_it_is()
        {
            _database.SaveSetting(AppSettingKeyEnum.AI_API_KEY, "made-up");
            _database.SaveSetting(AppSettingKeyEnum.GIT_REMOTE_TOKEN, " ");

            IReadOnlyList<AppSettingDto> settings = await _service.GetAllAsync(Ct);

            AppSettingDto key = settings.Single(x => x.Key == AppSettingKeyEnum.AI_API_KEY);
            (key.Kind, key.Value, key.IsSet).ShouldBe((AppSettingKindEnum.SECRET, "", true));
            settings.Single(x => x.Key == AppSettingKeyEnum.GIT_REMOTE_TOKEN).IsSet.ShouldBeFalse();
        }

        // ================================================================
        // Changing one
        // ================================================================

        [Fact]
        public async Task Changing_one_twice_keeps_one_row_with_the_last_value()
        {
            await _service.SetAsync(AppSettingKeyEnum.AI_OLLAMA_MODEL, "gemma4:12b", Ct);
            await _service.SetAsync(AppSettingKeyEnum.AI_OLLAMA_MODEL, "qwen3.5:4b", Ct);
            await _service.SetAsync(AppSettingKeyEnum.RECORDING_GESTURE_ASK, "false", Ct);

            Rows().Select(x => (x.Key, x.Value)).ShouldBe([(AppSettingKeyEnum.AI_OLLAMA_MODEL, "qwen3.5:4b"), (AppSettingKeyEnum.RECORDING_GESTURE_ASK, "false")], ignoreOrder: true);
        }

        [Theory]
        [InlineData("70", "70")]
        [InlineData("1000", "100")]
        [InlineData("-1", "5")]
        [InlineData("many", "50")]
        public async Task A_number_is_stored_within_its_limits(string sent, string stored)
        {
            await _service.SetAsync(AppSettingKeyEnum.EXECUTION_SCREENSHOT_LIMIT, sent, Ct);

            Rows().ShouldHaveSingleItem().Value.ShouldBe(stored);
        }

        [Fact]
        public async Task Anything_else_is_stored_as_it_was_typed()
        {
            await _service.SetAsync(AppSettingKeyEnum.GIT_AUTHOR_NAME, " Someone ", Ct);

            Rows().ShouldHaveSingleItem().Value.ShouldBe(" Someone ");
        }
    }
}
