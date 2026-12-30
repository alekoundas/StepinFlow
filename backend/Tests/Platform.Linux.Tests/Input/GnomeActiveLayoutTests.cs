using Platform.Linux.Input;

namespace Platform.Linux.Tests.Input
{
    /// <summary>
    /// GNOME's active layout read from its settings, said by a stand-in for gsettings with the lines the
    /// real one prints.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class GnomeActiveLayoutTests : IDisposable
    {
        private const string LINUX_ONLY = "Executes a stand-in for gsettings, as on Linux.";
        private const string SCHEMA_FILE = "/usr/share/glib-2.0/schemas/org.gnome.desktop.input-sources.gschema.xml";

        private const string NONE = "@a(ss) []";
        private const string ENGLISH_GREEK = "[('xkb', 'us'), ('xkb', 'gr')]";

        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-gsettings-").FullName;

        public void Dispose()
        {
            Directory.Delete(_folder, recursive: true);
        }

        [Fact]
        public void The_language_last_switched_to_is_active()
        {
            Read(ENGLISH_GREEK, "[('xkb', 'gr'), ('xkb', 'us')]").ShouldBe(1);
            Read(ENGLISH_GREEK, "[('xkb', 'us'), ('xkb', 'gr')]").ShouldBe(0);
        }

        [Fact]
        public void Before_any_switch_the_first_language_is_active()
        {
            Read(ENGLISH_GREEK, NONE).ShouldBe(0);
        }

        // GNOME's keymap holds the system language's layout after it, which nobody can switch to.
        [Fact]
        public void With_one_language_it_is_active_whatever_was_used_before()
        {
            Read("[('xkb', 'de')]", "[('xkb', 'gr'), ('xkb', 'de')]").ShouldBe(0);
        }

        // GNOME types on a default of its own then.
        [Fact]
        public void With_no_language_the_first_layout_is_active()
        {
            Read(NONE, NONE).ShouldBe(0);
        }

        [Fact]
        public void One_removed_since_is_passed_over()
        {
            Read("[('xkb', 'us'), ('xkb', 'gr'), ('xkb', 'de')]", "[('xkb', 'fr'), ('xkb', 'gr'), ('xkb', 'us')]").ShouldBe(1);
        }

        // As GNOME Shell does, which orders the languages by the last used only where it finds two.
        [Fact]
        public void With_one_of_the_last_used_left_the_first_language_is_active()
        {
            Read(ENGLISH_GREEK, "[('xkb', 'fr'), ('xkb', 'gr')]").ShouldBe(0);
        }

        // The fourth and the fifth are in a keymap of their own.
        [Fact]
        public void The_keymap_holds_three_languages_at_a_time()
        {
            string five = "[('xkb', 'us'), ('xkb', 'gr'), ('xkb', 'de'), ('xkb', 'fr+oss'), ('ibus', 'anthy')]";

            Read(five, "[('ibus', 'anthy'), ('xkb', 'us')]").ShouldBe(1);
            Read(five, "[('xkb', 'fr+oss'), ('xkb', 'us')]").ShouldBe(0);
        }

        [Fact]
        public void Where_gsettings_does_not_say_it_throws()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            GnomeActiveLayout activeLayout = new GnomeActiveLayout(Program("exit 1\n"));

            Should.Throw<InvalidOperationException>(() => activeLayout.Read()).Message.ShouldBe("GNOME's settings do not say which keyboard layout is active.");
        }

        // Waits for as long as StepinFlow does, two seconds.
        [Fact]
        public void One_that_does_not_come_to_its_end_is_ended()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);
            string said = Path.Combine(_folder, "process-id");
            GnomeActiveLayout activeLayout = new GnomeActiveLayout(Program($"echo $$ > '{said}'\nexec sleep 60\n"));

            long began = TimeProvider.System.GetTimestamp();
            Should.Throw<InvalidOperationException>(() => activeLayout.Read()).Message.ShouldBe("GNOME's settings do not say which keyboard layout is active.");

            TimeProvider.System.GetElapsedTime(began).ShouldBeLessThan(TimeSpan.FromSeconds(30));
            string process = Path.Combine("/proc", File.ReadAllText(said).Trim());
            SpinWait.SpinUntil(() => !Directory.Exists(process), TimeSpan.FromSeconds(10)).ShouldBeTrue();
        }

        [Fact]
        public void Without_gsettings_it_says_so()
        {
            GnomeActiveLayout activeLayout = new GnomeActiveLayout("no-such-gsettings");

            Should.Throw<InvalidOperationException>(() => activeLayout.Read()).Message.ShouldStartWith("gsettings, which reads GNOME's settings, could not start: ");
        }

        // The stand-in prints what the real one did once, so the real one is asked too.
        [Fact]
        public void The_real_gsettings_is_understood()
        {
            Assert.SkipUnless(File.Exists("/usr/bin/gsettings") && File.Exists(SCHEMA_FILE), "Only where gsettings and GNOME's settings are installed.");

            new GnomeActiveLayout().Read().ShouldBeInRange(0, 2);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private int Read(string sources, string lastUsed)
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), LINUX_ONLY);

            string gsettings = Program($"""
                [ "$*" = 'list-recursively org.gnome.desktop.input-sources' ] || exit 1
                cat <<'END'
                org.gnome.desktop.input-sources current uint32 0
                org.gnome.desktop.input-sources mru-sources {lastUsed}
                org.gnome.desktop.input-sources per-window false
                org.gnome.desktop.input-sources show-all-sources false
                org.gnome.desktop.input-sources sources {sources}
                org.gnome.desktop.input-sources xkb-model 'pc105+inet'
                org.gnome.desktop.input-sources xkb-options @as []
                END

                """);

            return new GnomeActiveLayout(gsettings).Read();
        }

        // Executable, as a copy of sh is.
        private string Program(string script)
        {
            string path = Path.Combine(_folder, Guid.NewGuid().ToString("N"));
            File.Copy("/bin/sh", path);
            File.WriteAllText(path, "#!/bin/sh\n" + script.Replace("\r\n", "\n"));
            return path;
        }
    }
}
