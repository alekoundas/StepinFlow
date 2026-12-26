using Core.Catalogs;
using Core.Enums;
using Core.Models.Business;

namespace Core.Tests.Catalogs
{
    /// <summary>The list of settings, and their defaults.</summary>
    public sealed class AppSettingCatalogTests
    {
        [Fact]
        public void Every_setting_there_is_stands_in_the_list_once()
        {
            AppSettingCatalog.All.Select(x => x.Key).ShouldBe(Enum.GetValues<AppSettingKeyEnum>(), ignoreOrder: true);
        }

        [Fact]
        public void Every_setting_has_words_for_the_Settings_page()
        {
            AppSettingCatalog.All.ShouldAllBe(x => x.Label.Length > 0 && x.Description.EndsWith('.'));
        }

        [Fact]
        public void A_setting_is_found_by_its_key()
        {
            AppSettingCatalog.Find(AppSettingKeyEnum.HOTKEY_STOP).ShouldBeSameAs(AppSettingCatalog.HotkeyStop);
            AppSettingCatalog.Find((AppSettingKeyEnum)9999).ShouldBeNull();
        }

        [Fact]
        public void The_hotkeys_are_every_setting_that_is_one()
        {
            AppSettingCatalog.Hotkeys.ShouldBe(AppSettingCatalog.All.OfType<HotkeyAppSettingDefinition>());
        }

        // The recording bar and the debugger are never up together, so the two may share a key.
        [Fact]
        public void No_two_hotkeys_of_the_recording_bar_or_of_the_debugger_are_the_same_key()
        {
            List<string> recording = AppSettingCatalog.Hotkeys.Where(x => x.Key.ToString().StartsWith("RECORDING_", StringComparison.Ordinal)).Select(x => x.DefaultAsText).ToList();
            List<string> debugger = AppSettingCatalog.Hotkeys.Where(x => x.Key.ToString().StartsWith("HOTKEY_", StringComparison.Ordinal)).Select(x => x.DefaultAsText).ToList();

            (recording.Count, debugger.Count).ShouldBe((2, 5));
            recording.ShouldBeUnique();
            debugger.ShouldBeUnique();
        }

        // A click that marks never reaches the application, which Linux has no way to promise.
        [Fact]
        public void The_recording_gestures_are_clicks_and_keys_on_Linux()
        {
            string check = "VcLeftControl+LEFT_BUTTON";
            string substitute = "VcLeftControl+RIGHT_BUTTON";
            if (OperatingSystem.IsLinux())
            {
                check = "VcLeftControl+VcF8";
                substitute = "VcLeftControl+VcF11";
            }

            AppSettingCatalog.RecordingGestureCheck.DefaultAsText.ShouldBe(check);
            AppSettingCatalog.RecordingGestureSubstitute.DefaultAsText.ShouldBe(substitute);
        }

        // One that cannot be read would leave the gesture unbound, and nobody told.
        [Fact]
        public void Every_recording_gesture_s_default_can_be_read()
        {
            List<GestureAppSettingDefinition> gestures = AppSettingCatalog.All.OfType<GestureAppSettingDefinition>().ToList();

            gestures.Select(x => x.Gesture).ShouldBe(Enum.GetValues<RecordingGestureEnum>());
            gestures.ShouldAllBe(x => PressGesture.Parse(x.Gesture, x.DefaultCombination) != null);
            AppSettingCatalog.RecordingGestureAsk.DefaultValue.ShouldBeTrue();
        }

        [Fact]
        public void Every_default_is_one_the_setting_itself_takes()
        {
            List<IntAppSettingDefinition> numbers = AppSettingCatalog.All.OfType<IntAppSettingDefinition>().ToList();
            List<ChoiceAppSettingDefinition> choices = AppSettingCatalog.All.OfType<ChoiceAppSettingDefinition>().ToList();

            numbers.ShouldAllBe(x => x.Parse(x.DefaultAsText) == x.DefaultValue);
            choices.ShouldAllBe(x => x.Options.Contains(x.DefaultValue));
        }

        // What README.md promises: nothing leaves this machine until the person says so.
        [Fact]
        public void No_cloud_model_is_set_and_none_may_see_the_screen()
        {
            AppSettingCatalog.AiCloudProvider.DefaultValue.ShouldBe(nameof(AiCloudProviderEnum.NONE));
            AppSettingCatalog.AiSendScreenContent.DefaultValue.ShouldBeFalse();
            AppSettingCatalog.AiOllamaUrl.DefaultValue.ShouldBe("http://localhost:11434");
        }

        [Fact]
        public void The_keys_that_sign_in_somewhere_are_secrets()
        {
            AppSettingCatalog.All.Where(x => x.Kind == AppSettingKindEnum.SECRET).Select(x => x.Key).ShouldBe([AppSettingKeyEnum.AI_API_KEY, AppSettingKeyEnum.GIT_REMOTE_TOKEN]);
        }
    }
}
