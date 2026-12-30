using Platform.Linux.Models;
using Platform.Linux.Native;
using Platform.Linux.Tests.Wayland;
using System.Drawing;

namespace Platform.Linux.Tests.Native
{
    /// <summary>
    /// What StepinFlow's C library reads from the desktop: its monitors and its keymap, from every
    /// version of a compositor and from one that has none of them.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class NativeWaylandTests : IDisposable
    {
        private const string KEYMAP = "xkb_keymap { a keymap, whatever is in it: ψ };\n";

        private readonly TestEnvironment _environment = new TestEnvironment();

        public void Dispose()
        {
            _environment.Dispose();
        }


        // ================================================================
        // The monitors
        // ================================================================

        // The first at 150%, which the whole-number scale rounds up, and the second turned beside it.
        [Fact]
        public async Task Each_monitor_is_read_as_the_desktop_describes_it()
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Outputs.Add(new FakeOutput { Name = "DP-1", Description = "Dell Inc. DELL U2720Q", Mode = new Size(3840, 2160), Scale = 2, Logical = new Rectangle(0, 0, 2560, 1440) });
            compositor.Outputs.Add(new FakeOutput { Name = "HDMI-A-1", Description = "Müller & Söhne 24\"", Mode = new Size(1920, 1080), Transform = 1, Logical = new Rectangle(2560, -200, 1080, 1920) });

            List<WaylandOutput>? outputs = NativeWayland.ReadOutputs(out string error);

            error.ShouldBeEmpty();
            outputs.ShouldNotBeNull().Select(x => (x.Name, x.Description, x.LogicalBounds, x.ModeSize, x.Scale, x.Transform)).ShouldBe(
            [
                ("DP-1", "Dell Inc. DELL U2720Q", new Rectangle(0, 0, 2560, 1440), new Size(3840, 2160), 2, 0),
                ("HDMI-A-1", "Müller & Söhne 24\"", new Rectangle(2560, -200, 1080, 1920), new Size(1920, 1080), 1, 1),
            ]);
        }

        // Zero is no scale, though a desktop could send it.
        [Theory]
        [InlineData(0, 1, 3840, 2160)]
        [InlineData(0, 2, 1920, 1080)]
        [InlineData(1, 1, 2160, 3840)]
        [InlineData(2, 1, 3840, 2160)]
        [InlineData(3, 2, 1080, 1920)]
        [InlineData(4, 1, 3840, 2160)]
        [InlineData(7, 1, 2160, 3840)]
        [InlineData(0, 0, 3840, 2160)]
        public async Task Without_xdg_output_its_size_is_its_pixels_turned_and_scaled(int transform, int scale, int width, int height)
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.XdgOutputVersion = 0;
            compositor.Outputs.Add(new FakeOutput { Place = new Point(1920, 40), Mode = new Size(3840, 2160), Transform = transform, Scale = scale });

            WaylandOutput output = NativeWayland.ReadOutputs(out string _).ShouldNotBeNull().ShouldHaveSingleItem();

            output.LogicalBounds.ShouldBe(new Rectangle(1920, 40, width, height));
            output.ModeSize.ShouldBe(new Size(3840, 2160));
        }

        // The last is newer than any there is.
        [Theory]
        [InlineData(1, 2)]
        [InlineData(3, 3)]
        [InlineData(4, 0)]
        [InlineData(4, 1)]
        [InlineData(5, 4)]
        public async Task Its_name_comes_from_whichever_part_of_the_desktop_has_it(int outputVersion, int xdgOutputVersion)
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.OutputVersion = outputVersion;
            compositor.XdgOutputVersion = xdgOutputVersion;
            compositor.Outputs.Add(new FakeOutput());

            WaylandOutput output = NativeWayland.ReadOutputs(out string _).ShouldNotBeNull().ShouldHaveSingleItem();

            (output.Name, output.Description).ShouldBe(("DP-1", "Dell Inc. DELL U2720Q"));
            (output.LogicalBounds, output.Scale).ShouldBe((new Rectangle(0, 0, 1920, 1080), 1));
        }

        [Theory]
        [InlineData(1, 0)]
        [InlineData(3, 1)]
        public async Task An_older_desktop_has_no_name_for_it(int outputVersion, int xdgOutputVersion)
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.OutputVersion = outputVersion;
            compositor.XdgOutputVersion = xdgOutputVersion;
            compositor.Outputs.Add(new FakeOutput());

            WaylandOutput output = NativeWayland.ReadOutputs(out string _).ShouldNotBeNull().ShouldHaveSingleItem();

            (output.Name, output.Description).ShouldBe((string.Empty, string.Empty));
            output.LogicalBounds.ShouldBe(new Rectangle(0, 0, 1920, 1080));
        }

        [Fact]
        public async Task A_name_the_library_has_no_room_for_is_cut()
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Outputs.Add(new FakeOutput { Name = new string('n', 500), Description = new string('d', 500) });

            WaylandOutput output = NativeWayland.ReadOutputs(out string _).ShouldNotBeNull().ShouldHaveSingleItem();

            output.Name.ShouldBe(new string('n', 63));
            output.Description.ShouldBe(new string('d', 255));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(16, 16)]
        [InlineData(20, 16)]
        public async Task Sixteen_monitors_are_read_at_most(int count, int read)
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            for (int i = 1; i <= count; i++)
                compositor.Outputs.Add(new FakeOutput { Name = $"DP-{i}" });

            List<WaylandOutput> outputs = NativeWayland.ReadOutputs(out string _).ShouldNotBeNull();

            outputs.Select(x => x.Name).ShouldBe(Enumerable.Range(1, read).Select(x => $"DP-{x}"));
        }


        // ================================================================
        // The keymap
        // ================================================================

        // The last is newer than the library was written for.
        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(10)]
        public async Task The_keymap_is_read_as_the_desktop_has_it(int seatVersion)
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.SeatVersion = seatVersion;
            compositor.Keymap = KEYMAP;

            NativeWayland.ReadKeymap(out string error).ShouldBe(KEYMAP);
            error.ShouldBeEmpty();
        }

        // Exactly one page of the memory it is mapped to, so what follows it is no one's to read.
        [Fact]
        public async Task One_that_does_not_end_with_a_zero_is_read_to_its_size()
        {
            string keymap = new string('k', Environment.SystemPageSize);
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = keymap;
            compositor.EndsKeymap = false;

            NativeWayland.ReadKeymap(out string _).ShouldBe(keymap);
        }

        [Fact]
        public async Task A_desktop_that_has_none_to_give_says_why()
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);

            NativeWayland.ReadKeymap(out string noKeymap).ShouldBeNull();
            compositor.HasKeyboard = false;
            NativeWayland.ReadKeymap(out string noKeyboard).ShouldBeNull();
            compositor.SeatVersion = 0;
            NativeWayland.ReadKeymap(out string noSeat).ShouldBeNull();

            noKeymap.ShouldBe("the desktop gave no keymap.");
            noKeyboard.ShouldBe("the desktop has no keyboard to read the layouts from.");
            noSeat.ShouldBe("the desktop has no keyboard to read the layouts from.");
        }


        // ================================================================
        // A desktop that is not there, or goes away
        // ================================================================

        [Fact]
        public void Without_a_Wayland_display_neither_is_read_and_each_says_so()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux has Wayland.");
            _environment.Set("WAYLAND_DISPLAY", "/nowhere/wayland-0");

            NativeWayland.ReadOutputs(out string noMonitors).ShouldBeNull();
            NativeWayland.ReadKeymap(out string noKeymap).ShouldBeNull();

            noMonitors.ShouldBe("There is no Wayland display to ask for the monitors.");
            noKeymap.ShouldBe("there is no Wayland display to read the keyboard layouts from.");
        }

        // Each is asked for in fewer than eight requests, so it leaves between every two of them.
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(6)]
        [InlineData(7)]
        public async Task One_that_goes_away_while_it_is_asked_leaves_what_it_had_told(int requests)
        {
            await using FakeCompositor compositor = FakeCompositor.Start(_environment);
            compositor.Keymap = KEYMAP;
            compositor.Outputs.Add(new FakeOutput());
            compositor.LeavesAfter = requests;

            NativeWayland.ReadOutputs(out string _).ShouldNotBeNull().Count.ShouldBeLessThanOrEqualTo(1);
            NativeWayland.ReadKeymap(out string error).ShouldBeOneOf(KEYMAP, null);

            error.ShouldBeOneOf(string.Empty, "the desktop has no keyboard to read the layouts from.", "the desktop gave no keymap.");
        }
    }
}
