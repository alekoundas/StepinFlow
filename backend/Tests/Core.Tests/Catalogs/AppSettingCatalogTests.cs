using Core.Catalogs;
using Core.Models.Business;

namespace Core.Tests.Catalogs
{
    /// <summary>The settings' defaults.</summary>
    public sealed class AppSettingCatalogTests
    {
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

            gestures.Count.ShouldBe(2);
            gestures.ShouldAllBe(x => PressGesture.Parse(x.Gesture, x.DefaultCombination) != null);
        }
    }
}
