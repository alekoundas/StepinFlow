using Core.Models.Business;
using Platform.Linux.Native;
using Platform.Linux.Tests.Screen;
using System.Drawing;
using System.Runtime.InteropServices;
using Tests.Shared;

namespace Platform.Linux.Tests.Native
{
    /// <summary>
    /// What StepinFlow's C library answers where ScreenCastStreams does not ask, or only as a picture
    /// changes size under it, and that it gives back what it takes. The rest of it is tested through them.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class NativeScreenTests : IDisposable
    {
        private const byte UNTOUCHED = 99;
        private const ulong NOTHING = 0;

        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);
        private static readonly RawImage NOTHING_YET = new RawImage { Width = 64, Height = 48 };

        private readonly TestEnvironment _environment = new TestEnvironment();

        public void Dispose()
        {
            _environment.Dispose();
        }


        // ================================================================
        // The picture
        // ================================================================

        // More than it has at each edge, where it is 64 by 48.
        [Theory]
        [InlineData(50, 40, 30, 20)]
        [InlineData(-10, -5, 30, 20)]
        [InlineData(64, 0, 10, 10)]
        [InlineData(0, 48, 10, 10)]
        [InlineData(-10, 0, 10, 10)]
        [InlineData(0, -10, 10, 10)]
        public async Task What_is_outside_the_picture_is_left_as_it_was(int x, int y, int width, int height)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor monitor = new FakeMonitor(pipeWire, picture);
            nint screen = Open(pipeWire, monitor);
            WaitForPicture(screen);
            byte[] destination = Untouched(width * height * 4);

            NativeScreen.Copy(screen, 0, new Rectangle(x, y, width, height), destination).ShouldNotBe(NOTHING);

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    int at = (row * width + column) * 4;
                    int from = ((y + row) * 64 + x + column) * 4;
                    bool isInside = new Rectangle(0, 0, 64, 48).Contains(x + column, y + row);
                    byte[] expected = isInside ? picture.Pixels[from..(from + 4)] : Untouched(4);

                    if (!destination.AsSpan(at, 4).SequenceEqual(expected))
                        Assert.Fail($"Wrong at {x + column}, {y + row}.");
                }
            }

            NativeScreen.Close(screen);
        }

        [Fact]
        public async Task Before_the_first_one_there_is_none_to_copy()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, NOTHING_YET);
            nint screen = Open(pipeWire, monitor);
            SpinWait.SpinUntil(monitor.IsWatched, LONG_ENOUGH).ShouldBeTrue();

            ShouldHaveNothing(screen, 0);

            NativeScreen.Close(screen);
        }

        // One byte too small, and rectangles without a size.
        [Theory]
        [InlineData(64, 48, 64 * 48 * 4 - 1)]
        [InlineData(0, 48, 64)]
        [InlineData(64, 0, 64)]
        [InlineData(-1, -1, 64)]
        public async Task Nothing_is_copied_where_there_is_no_room_for_it(int width, int height, int room)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            nint screen = Open(pipeWire, monitor);
            WaitForPicture(screen);
            byte[] destination = Untouched(room);

            NativeScreen.Copy(screen, 0, new Rectangle(0, 0, width, height), destination).ShouldBe(NOTHING);

            destination.ShouldAllBe(x => x == UNTOUCHED);
            NativeScreen.Close(screen);
        }


        // ================================================================
        // What there is not
        // ================================================================

        [Theory]
        [InlineData(-1)]
        [InlineData(1)]
        [InlineData(int.MinValue)]
        [InlineData(int.MaxValue)]
        public async Task A_stream_that_was_not_added_has_nothing(int index)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            nint screen = Open(pipeWire, monitor);
            WaitForPicture(screen);

            NativeScreen.State(screen, index, out string error).ShouldBe(NativeScreen.STATE_FAILED);
            error.ShouldBe("There is no such stream.");
            ShouldHaveNothing(screen, index);

            NativeScreen.Close(screen);
        }

        [Fact]
        public async Task One_picture_a_second_is_the_lowest_rate()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            using FakeMonitor another = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            nint screen = Open(pipeWire, monitor);

            NativeScreen.AddStream(screen, another.NodeId, 0).ShouldBe(-1);
            NativeScreen.SetMaxFps(screen, 0).ShouldBe(-1);

            NativeScreen.AddStream(screen, another.NodeId, 1).ShouldBe(1);
            NativeScreen.SetMaxFps(screen, 1).ShouldBe(0);
            SpinWait.SpinUntil(() => monitor.MaxFps() == 1 && another.MaxFps() == 1, LONG_ENOUGH).ShouldBeTrue();

            NativeScreen.Close(screen);
        }

        [Fact]
        public void Without_a_screen_nothing_is_there_and_nothing_breaks()
        {
            TestPipeWire.SkipUnlessInstalled();

            NativeScreen.AddStream(0, 41, 10).ShouldBe(-1);
            NativeScreen.SetMaxFps(0, 10).ShouldBe(-1);
            NativeScreen.State(0, 0, out string error).ShouldBe(NativeScreen.STATE_FAILED);
            error.ShouldBe("There is no such stream.");
            ShouldHaveNothing(0, 0);

            NativeScreen.SetActive(0, true);
            NativeScreen.Close(0);
        }


        // ================================================================
        // The end of it
        // ================================================================

        // As when desktop control is stopped and requested again and again. A new rate makes it copy the
        // picture it holds.
        [Fact]
        public async Task Closed_it_gives_back_all_it_took()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));

            ShouldKeepNothing(() =>
            {
                nint screen = Open(pipeWire, monitor);
                WaitForPicture(screen);
                NativeScreen.SetMaxFps(screen, 20);
                SpinWait.SpinUntil(() => monitor.MaxFps() == 20, LONG_ENOUGH);
                NativeScreen.Close(screen);
            });
        }

        // As on a PC where a part of PipeWire was never installed.
        [Fact]
        public async Task So_it_does_where_it_cannot_open()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using SafeHandle connection = pipeWire.Connect();
            _environment.Set("PIPEWIRE_CONFIG_DIR", "/nowhere");

            ShouldKeepNothing(() => NativeScreen.Open(connection, out string _).ShouldBe(0));
        }


        // ================================================================
        // Private methods
        // ================================================================

        // With the monitor's stream as its only one.
        private static nint Open(TestPipeWire pipeWire, FakeMonitor monitor)
        {
            using SafeHandle connection = pipeWire.Connect();
            nint screen = NativeScreen.Open(connection, out string error);
            screen.ShouldNotBe(0, error);
            NativeScreen.AddStream(screen, monitor.NodeId, 10).ShouldBe(0);
            return screen;
        }

        private static void WaitForPicture(nint screen)
        {
            SpinWait.SpinUntil(() => NativeScreen.Image(screen, 0, out Size _) != NOTHING, LONG_ENOUGH).ShouldBeTrue();
        }

        // Neither memory nor open files, which each of its threads has too. It is done a hundred times in all.
        private static void ShouldKeepNothing(Action once)
        {
            int files = Directory.GetFiles("/proc/self/fd").Length;

            NativeHeap.GrowthOver(20, once).ShouldBeLessThan(50_000);

            Directory.GetFiles("/proc/self/fd").Length.ShouldBeLessThan(files + 20);
        }

        private static byte[] Untouched(int size)
        {
            return Enumerable.Repeat(UNTOUCHED, size).ToArray();
        }

        private static void ShouldHaveNothing(nint screen, int index)
        {
            byte[] destination = Untouched(10 * 10 * 4);

            NativeScreen.Copy(screen, index, new Rectangle(0, 0, 10, 10), destination).ShouldBe(NOTHING);
            NativeScreen.Image(screen, index, out Size size).ShouldBe(NOTHING);
            NativeScreen.Cursor(screen, index).ShouldBeNull();

            destination.ShouldAllBe(x => x == UNTOUCHED);
            size.ShouldBe(Size.Empty);
        }
    }
}
