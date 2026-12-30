using System.Drawing;
using System.Runtime.InteropServices;
using Core.Models.Business;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Win32.SafeHandles;
using Platform.Linux.Models;
using Platform.Linux.Screen;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.Screen
{
    /// <summary>
    /// What StepinFlow gets of the shared monitors, through a real PipeWire with <see cref="FakeMonitor"/>
    /// on it. The pictures come as they come; the clock goes on only where a test lets it.
    /// </summary>
    public sealed class ScreenCastStreamsTests
    {
        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan A_MOMENT = TimeSpan.FromMilliseconds(300);

        private static readonly Rectangle ALL = new Rectangle(0, 0, 64, 48);
        private static readonly RawImage NOTHING_YET = new RawImage { Width = 64, Height = 48 };

        private readonly FakeTimeProvider _time = new FakeTimeProvider();
        private readonly List<string> _failures = new List<string>();
        private bool _isFollowed;


        // ================================================================
        // Opening them
        // ================================================================

        [Fact]
        public async Task A_start_that_shared_no_monitor_is_refused_before_PipeWire_is_reached()
        {
            using SafeFileHandle noDescriptor = new SafeFileHandle();

            InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(
                () => ScreenCastStreams.OpenAsync(noDescriptor, new List<ScreenCastStream>(), _failures.Add, () => false, _time, Ct));

            refused.Message.ShouldBe("No monitor was shared in the desktop's dialog.");
        }

        [Fact]
        public async Task A_descriptor_that_never_came_is_told()
        {
            TestPipeWire.SkipUnlessInstalled();
            using SafeFileHandle noDescriptor = new SafeFileHandle();

            InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(
                () => ScreenCastStreams.OpenAsync(noDescriptor, [new ScreenCastStream { NodeId = 41 }], _failures.Add, () => false, _time, Ct));

            refused.Message.ShouldBe("PipeWire could not be reached for the screen: The PipeWire descriptor could not be copied.");
        }

        // It is as if PipeWire went away between the dialog and this.
        [Fact]
        public async Task A_descriptor_that_leads_to_no_PipeWire_is_told()
        {
            TestPipeWire.SkipUnlessInstalled();
            using SafeFileHandle nowhere = File.OpenHandle("/dev/null");

            Task<ScreenCastStreams> opening = ScreenCastStreams.OpenAsync(nowhere, [new ScreenCastStream { NodeId = 41 }], _failures.Add, () => false, _time, Ct);

            InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(() => WhileTimePassesAsync(opening, 100));
            refused.Message.ShouldStartWith("The screen's stream failed: PipeWire failed: connection error");
        }

        [Fact]
        public async Task Each_monitor_is_where_the_desktop_has_it_and_as_big_as_its_picture()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor left = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48)) { Position = new Point(-64, 0) };
            using FakeMonitor right = new FakeMonitor(pipeWire, TestPicture.Colours(100, 60));

            ScreenCastStreams streams = await OpenAsync(pipeWire, left, right);

            streams.Monitors().Select(x => x.Bounds).ShouldBe([new Rectangle(-64, 0, 64, 48), new Rectangle(0, 0, 100, 60)]);
            streams.Monitors().Select(x => x.IsPrimary).ShouldBe([false, true]);
            left.MaxFps().ShouldBe(10);
            streams.Close(string.Empty);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task One_that_shows_nothing_is_waited_for_five_seconds(bool isBesideAnother)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor dark = new FakeMonitor(pipeWire, NOTHING_YET);
            using FakeMonitor lit = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            List<FakeMonitor> monitors = [dark];
            if (isBesideAnother)
                monitors.Insert(0, lit);

            long began = _time.GetTimestamp();
            (await WhyNotOpenAsync(pipeWire, monitors.ToArray())).ShouldBe("The screen's stream sent no image within five seconds.");

            _time.GetElapsedTime(began).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(5));
            ShouldBeLeft(dark);
            ShouldBeLeft(lit);
        }

        // HDR's ten bits a colour, which StepinFlow does not ask for.
        [Fact]
        public async Task One_whose_pixels_it_cannot_read_is_not_opened()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48), FakeMonitor.TEN_BITS);

            (await WhyNotOpenAsync(pipeWire, monitor)).ShouldStartWith("The screen's stream ");
        }

        // As the desktop's session manager does, for reasons of its own.
        [Fact]
        public async Task One_that_is_refused_is_told_in_the_same_words()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, NOTHING_YET);

            Task<string> opening = WhyNotOpenAsync(pipeWire, monitor);
            SpinWait.SpinUntil(monitor.IsWatched, LONG_ENOUGH).ShouldBeTrue();
            monitor.Refuse("no target node available");

            (await opening).ShouldBe("The screen's stream failed: no target node available");
        }

        // Whether the stream's end or PipeWire's complaint about it is heard first is chance.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task One_that_is_cut_off_meanwhile_is_told(bool isWholePipeWire)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, NOTHING_YET);

            Task<string> opening = WhyNotOpenAsync(pipeWire, monitor);
            SpinWait.SpinUntil(monitor.IsWatched, LONG_ENOUGH).ShouldBeTrue();
            if (isWholePipeWire)
                await pipeWire.CrashAsync();
            else
                monitor.CutOff();

            (await opening).ShouldStartWith("The screen's stream failed: ");
        }

        [Fact]
        public async Task So_is_one_that_is_unplugged_meanwhile()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, NOTHING_YET);

            Task<string> opening = WhyNotOpenAsync(pipeWire, monitor);
            SpinWait.SpinUntil(monitor.IsWatched, LONG_ENOUGH).ShouldBeTrue();
            monitor.Dispose();

            (await opening).ShouldBe("The screen's stream failed: The desktop stopped sharing a monitor.");
        }

        [Fact]
        public async Task Cancelling_lets_go_of_the_monitors()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, NOTHING_YET);
            using SafeHandle connection = pipeWire.Connect();
            using CancellationTokenSource cancel = new CancellationTokenSource();

            Task opening = ScreenCastStreams.OpenAsync(connection, [StreamOf(monitor)], _failures.Add, () => false, _time, cancel.Token);
            SpinWait.SpinUntil(monitor.IsWatched, LONG_ENOUGH).ShouldBeTrue();
            await cancel.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(() => opening.WaitAsync(LONG_ENOUGH, Ct));

            // The session closes its end of it as well.
            connection.Dispose();
            ShouldBeLeft(monitor);
        }

        [Fact]
        public async Task More_than_sixteen_are_refused()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));

            string whyNot = await WhyNotOpenAsync(pipeWire, Enumerable.Repeat(monitor, 17).ToArray());

            whyNot.ShouldBe("The screen's stream could not be received.");
        }


        // ================================================================
        // Screenshots
        // ================================================================

        [Theory]
        [InlineData(FakeMonitor.BGRX)]
        [InlineData(FakeMonitor.BGRA)]
        [InlineData(FakeMonitor.RGBX)]
        [InlineData(FakeMonitor.RGBA)]
        public async Task A_screenshot_has_every_pixel_as_the_monitor_shows_it(uint layout)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor monitor = new FakeMonitor(pipeWire, picture, layout);
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            streams.Capture(ALL).Pixels.ShouldBe(picture.Pixels);
            ShouldShow(streams, new Rectangle(7, 11, 33, 21), picture);

            streams.Close(string.Empty);
        }

        [Fact]
        public async Task One_over_two_monitors_is_put_together()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage onTheLeft = TestPicture.Colours(64, 48);
            RawImage onTheRight = TestPicture.Colours(100, 60, seed: 2);
            using FakeMonitor left = new FakeMonitor(pipeWire, onTheLeft);
            using FakeMonitor right = new FakeMonitor(pipeWire, onTheRight) { Position = new Point(64, 0) };
            ScreenCastStreams streams = await OpenAsync(pipeWire, left, right);

            RawImage screenshot = streams.Capture(new Rectangle(50, 10, 40, 45));

            TestPicture.Part(screenshot, new Rectangle(0, 0, 14, 45)).Pixels.ShouldBe(TestPicture.Part(onTheLeft, new Rectangle(50, 10, 14, 45)).Pixels);
            TestPicture.Part(screenshot, new Rectangle(14, 0, 26, 45)).Pixels.ShouldBe(TestPicture.Part(onTheRight, new Rectangle(0, 10, 26, 45)).Pixels);
            streams.Close(string.Empty);
        }

        [Fact]
        public async Task So_is_one_over_a_monitor_and_the_one_below_it()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage above = TestPicture.Colours(64, 48);
            RawImage below = TestPicture.Colours(100, 60, seed: 2);
            using FakeMonitor upper = new FakeMonitor(pipeWire, above);
            using FakeMonitor lower = new FakeMonitor(pipeWire, below) { Position = new Point(0, 48) };
            ScreenCastStreams streams = await OpenAsync(pipeWire, upper, lower);

            RawImage screenshot = streams.Capture(new Rectangle(10, 40, 40, 30));

            TestPicture.Part(screenshot, new Rectangle(0, 0, 40, 8)).Pixels.ShouldBe(TestPicture.Part(above, new Rectangle(10, 40, 40, 8)).Pixels);
            TestPicture.Part(screenshot, new Rectangle(0, 8, 40, 22)).Pixels.ShouldBe(TestPicture.Part(below, new Rectangle(10, 0, 40, 22)).Pixels);
            streams.Close(string.Empty);
        }

        [Fact]
        public async Task Over_the_edge_it_is_black()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor monitor = new FakeMonitor(pipeWire, picture);
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            ShouldShow(streams, new Rectangle(-10, -5, 30, 20), picture);
            ShouldShow(streams, new Rectangle(50, 40, 30, 20), picture);
            ShouldShow(streams, new Rectangle(-3, -3, 80, 60), picture);

            streams.Close(string.Empty);
        }

        // More pictures than PipeWire has room for, so each has to be given back.
        [Fact]
        public async Task However_often_the_monitor_changes_it_is_of_the_newest_picture()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            for (int seed = 2; seed < 30; seed++)
            {
                RawImage picture = TestPicture.Colours(64, 48, seed);
                monitor.Show(picture);

                SpinWait.SpinUntil(() => streams.Capture(ALL).Pixels.SequenceEqual(picture.Pixels), LONG_ENOUGH).ShouldBeTrue($"Picture {seed} never came.");
            }

            streams.Close(string.Empty);
        }

        // As from a desktop that sends the picture alone, whose rows follow each other without a gap.
        [Fact]
        public async Task A_picture_that_says_nothing_of_itself_is_read_all_the_same()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48, seed: 2), isBare: true);
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            monitor.Spoil(FakeMonitor.NO_STRIDE);
            monitor.Show(picture);

            SpinWait.SpinUntil(() => streams.Capture(ALL).Pixels.SequenceEqual(picture.Pixels), LONG_ENOUGH).ShouldBeTrue();
            streams.SeenPointer().ShouldBeNull();
            streams.Close(string.Empty);
        }

        // As while a new resolution is on its way: the picture is still as big as the old one.
        [Fact]
        public async Task Where_only_a_part_of_the_picture_is_the_monitor_only_that_is_taken()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor monitor = new FakeMonitor(pipeWire, picture);
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            monitor.ShowOnly(new Rectangle(4, 6, 30, 20));
            monitor.Show(picture);

            SpinWait.SpinUntil(() => streams.Monitors()[0].Bounds.Size == new Size(30, 20), LONG_ENOUGH).ShouldBeTrue();
            streams.Capture(new Rectangle(0, 0, 30, 20)).Pixels.ShouldBe(TestPicture.Part(picture, new Rectangle(4, 6, 30, 20)).Pixels);
            streams.Close(string.Empty);
        }

        [Fact]
        public async Task A_new_resolution_is_taken_as_it_comes()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            // A screenshot finds the bigger one, and the list of monitors the smaller.
            RawImage bigger = TestPicture.Colours(200, 100, seed: 2);
            monitor.Show(bigger);
            SpinWait.SpinUntil(() => streams.Capture(new Rectangle(0, 0, 200, 100)).Pixels.SequenceEqual(bigger.Pixels), LONG_ENOUGH).ShouldBeTrue();

            RawImage smaller = TestPicture.Colours(40, 30, seed: 2);
            monitor.Show(smaller);
            SpinWait.SpinUntil(() => streams.Monitors()[0].Bounds.Size == new Size(40, 30), LONG_ENOUGH).ShouldBeTrue();
            ShouldShow(streams, new Rectangle(0, 0, 40, 30), smaller);

            streams.Close(string.Empty);
        }

        // KDE and GNOME mark a message so that only says where the pointer is.
        [Theory]
        [InlineData(FakeMonitor.CORRUPTED_HEADER)]
        [InlineData(FakeMonitor.CORRUPTED_IMAGE)]
        public async Task A_picture_marked_as_broken_is_left(int flaw)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor monitor = new FakeMonitor(pipeWire, picture);
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            monitor.Spoil(flaw);
            monitor.Show(TestPicture.Colours(64, 48, seed: 2));

            ShouldStillShow(streams, monitor, picture);
            streams.Close(string.Empty);
        }

        // It would read past the end of the picture, or before its start.
        [Theory]
        [InlineData(-1, 0, 30, 20)]
        [InlineData(0, -1, 30, 20)]
        [InlineData(0, 0, -5, 20)]
        [InlineData(0, 0, 30, -5)]
        [InlineData(0, 0, 64, 49)]
        [InlineData(0, 40, 64, 9)]
        [InlineData(0, 0, 73, 48)] // Each row has room for eight more.
        public async Task So_is_one_whose_part_does_not_fit_in_it(int x, int y, int width, int height)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor monitor = new FakeMonitor(pipeWire, picture);
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            monitor.ShowOnly(new Rectangle(x, y, width, height));
            monitor.Show(TestPicture.Colours(64, 48, seed: 2));

            ShouldStillShow(streams, monitor, picture);
            streams.Close(string.Empty);
        }

        // A new rate takes every picture back that StepinFlow holds.
        [Fact]
        public async Task The_last_picture_outlives_a_new_rate()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor monitor = new FakeMonitor(pipeWire, picture);
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);
            monitor.Freeze();

            streams.Follow();
            SpinWait.SpinUntil(() => monitor.MaxFps() == 20, LONG_ENOUGH).ShouldBeTrue();

            ShouldStillShow(streams, monitor, picture);
            ShouldShow(streams, new Rectangle(7, 11, 33, 21), picture);
            streams.Close(string.Empty);
        }


        // ================================================================
        // The pointer
        // ================================================================

        [Fact]
        public async Task The_pointer_is_where_the_monitor_it_is_over_says()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor left = new FakeMonitor(pipeWire, picture);
            using FakeMonitor right = new FakeMonitor(pipeWire, TestPicture.Colours(100, 60)) { Position = new Point(64, 0) };
            ScreenCastStreams streams = await OpenAsync(pipeWire, left, right);
            streams.SeenPointer().ShouldBeNull();

            left.MovePointer(new Point(5, 6));
            SpinWait.SpinUntil(() => streams.SeenPointer() == new Point(5, 6), LONG_ENOUGH).ShouldBeTrue();

            left.MovePointer(null);
            right.MovePointer(new Point(0, 59));
            SpinWait.SpinUntil(() => streams.SeenPointer() == new Point(64, 59), LONG_ENOUGH).ShouldBeTrue();

            right.MovePointer(null);
            SpinWait.SpinUntil(() => streams.SeenPointer() == null, LONG_ENOUGH).ShouldBeTrue();
            streams.Capture(ALL).Pixels.ShouldBe(picture.Pixels);
            streams.Close(string.Empty);
        }


        // ================================================================
        // Pausing them, and how often they send
        // ================================================================

        [Fact]
        public async Task Five_seconds_unused_they_pause_and_the_next_screenshot_is_of_what_is_there_by_then()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);
            Pause(monitor);
            LetPass(seconds: 60);

            RawImage later = TestPicture.Colours(64, 48, seed: 2);
            monitor.Show(later);

            streams.Capture(ALL).Pixels.ShouldBe(later.Pixels);
            monitor.IsWatched().ShouldBeTrue();
            streams.Close(string.Empty);
        }

        [Fact]
        public async Task So_is_the_next_answer_to_where_the_pointer_is()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);
            monitor.MovePointer(new Point(5, 6));
            SpinWait.SpinUntil(() => streams.SeenPointer() == new Point(5, 6), LONG_ENOUGH).ShouldBeTrue();
            Pause(monitor);

            monitor.MovePointer(new Point(40, 30));

            streams.SeenPointer().ShouldBe(new Point(40, 30));
            streams.Close(string.Empty);
        }

        [Fact]
        public async Task Used_every_few_seconds_they_stay_awake()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            LetPass(seconds: 4);
            ShouldStayAwake(monitor);
            foreach (Action use in UsesOf(streams).Values)
            {
                use();
                LetPass(seconds: 4);
                ShouldStayAwake(monitor);
            }

            streams.Close(string.Empty);
        }

        // As with a program that covers the whole screen and stands still.
        [Fact]
        public async Task Where_no_new_picture_comes_within_a_second_the_last_stands_in()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor monitor = new FakeMonitor(pipeWire, picture);
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);
            monitor.Freeze();
            Pause(monitor);

            long began = _time.GetTimestamp();
            RawImage screenshot = await WhileTimePassesAsync(Task.Run(() => streams.Capture(ALL), Ct), 100);

            screenshot.Pixels.ShouldBe(picture.Pixels);
            _time.GetElapsedTime(began).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(1));

            // The next one does not wait for it again.
            streams.Capture(ALL).Pixels.ShouldBe(picture.Pixels);
            streams.Close(string.Empty);
        }

        // As when the person stops desktop control meanwhile.
        [Fact]
        public async Task A_screenshot_that_waits_for_one_is_told_as_they_are_closed()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);
            monitor.Freeze();
            Pause(monitor);

            Task<RawImage> screenshot = Task.Run(() => streams.Capture(ALL), Ct);
            SpinWait.SpinUntil(monitor.IsWatched, LONG_ENOUGH).ShouldBeTrue();
            streams.Close("Stopped on Home.");

            (await Should.ThrowAsync<InvalidOperationException>(() => screenshot.WaitAsync(LONG_ENOUGH, Ct))).Message.ShouldBe("Stopped on Home.");
        }

        [Fact]
        public async Task A_screenshot_waits_only_for_the_monitors_it_shows()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            RawImage picture = TestPicture.Colours(64, 48);
            using FakeMonitor left = new FakeMonitor(pipeWire, picture);
            using FakeMonitor right = new FakeMonitor(pipeWire, TestPicture.Colours(100, 60)) { Position = new Point(64, 0) };
            ScreenCastStreams streams = await OpenAsync(pipeWire, left, right);
            right.Freeze();
            Pause(left);

            RawImage screenshot = await Task.Run(() => streams.Capture(ALL), Ct).WaitAsync(LONG_ENOUGH, Ct);

            screenshot.Pixels.ShouldBe(picture.Pixels);
            streams.Close(string.Empty);
        }

        [Fact]
        public async Task Followed_they_stay_awake_at_twice_the_rate_until_two_seconds_after()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);
            Pause(monitor);

            _isFollowed = true;
            streams.Follow();
            SpinWait.SpinUntil(() => monitor.IsWatched() && monitor.MaxFps() == 20, LONG_ENOUGH).ShouldBeTrue();

            LetPass(seconds: 20);
            SpinWait.SpinUntil(() => !monitor.IsWatched() || monitor.MaxFps() != 20, A_MOMENT).ShouldBeFalse();

            _isFollowed = false;
            ShouldKeepTwiceTheRateForTwoSeconds(monitor);

            LetPass(seconds: 3);
            SpinWait.SpinUntil(() => !monitor.IsWatched(), LONG_ENOUGH).ShouldBeTrue();
            streams.Close(string.Empty);
        }

        // As with the overlay, opened and closed at once.
        [Fact]
        public async Task So_they_do_when_followed_only_for_a_moment()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);
            LetPass(seconds: 3);

            streams.Follow();
            ShouldKeepTwiceTheRateForTwoSeconds(monitor);
            streams.Close(string.Empty);
        }

        // As when desktop control is allowed with the overlay open.
        [Fact]
        public async Task Followed_already_as_they_open_they_begin_at_twice_the_rate()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            _isFollowed = true;

            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            SpinWait.SpinUntil(() => monitor.MaxFps() == 20, LONG_ENOUGH).ShouldBeTrue();
            _isFollowed = false;
            ShouldKeepTwiceTheRateForTwoSeconds(monitor);
            streams.Close(string.Empty);
        }


        // ================================================================
        // The end of them
        // ================================================================

        [Theory]
        [InlineData(false, nameof(ScreenCastStreams.Monitors))]
        [InlineData(false, nameof(ScreenCastStreams.Capture))]
        [InlineData(false, nameof(ScreenCastStreams.SeenPointer))]
        [InlineData(true, nameof(ScreenCastStreams.Capture))]
        public async Task Once_one_fails_the_next_use_tells_and_so_does_every_one_after(bool isWholePipeWire, string use)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor left = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            using FakeMonitor right = new FakeMonitor(pipeWire, TestPicture.Colours(100, 60)) { Position = new Point(64, 0) };
            ScreenCastStreams streams = await OpenAsync(pipeWire, left, right);

            if (isWholePipeWire)
                await pipeWire.CrashAsync();
            else
                right.CutOff();

            string why = string.Empty;
            SpinWait.SpinUntil(() => IsFailing(UsesOf(streams)[use], out why), LONG_ENOUGH).ShouldBeTrue();
            why.ShouldStartWith("The screen's stream failed: ");
            ShouldAllThrow(streams, why);
            _failures.ShouldBe([why]);
        }

        // Mostly nobody looks at the screen as it happens, so they are paused.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task So_it_is_once_one_is_unplugged(bool isPaused)
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor left = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            using FakeMonitor right = new FakeMonitor(pipeWire, TestPicture.Colours(100, 60)) { Position = new Point(64, 0) };
            ScreenCastStreams streams = await OpenAsync(pipeWire, left, right);
            if (isPaused)
                Pause(right);

            right.Dispose();

            string why = string.Empty;
            SpinWait.SpinUntil(() => IsFailing(() => streams.Monitors(), out why), LONG_ENOUGH).ShouldBeTrue();
            why.ShouldBe("The screen's stream failed: The desktop stopped sharing a monitor.");
            ShouldAllThrow(streams, why);
            _failures.ShouldBe([why]);
        }

        [Fact]
        public async Task But_not_once_one_goes_that_they_never_showed()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor shared = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            using FakeMonitor another = new FakeMonitor(pipeWire, TestPicture.Colours(100, 60));
            ScreenCastStreams streams = await OpenAsync(pipeWire, shared);

            another.Dispose();

            SpinWait.SpinUntil(() => IsFailing(() => streams.Capture(ALL), out string _), A_MOMENT).ShouldBeFalse();
            streams.Close(string.Empty);
        }

        [Fact]
        public async Task Closed_they_let_go_of_the_monitors_and_every_use_says_why()
        {
            await using TestPipeWire pipeWire = await TestPipeWire.StartAsync();
            using FakeMonitor monitor = new FakeMonitor(pipeWire, TestPicture.Colours(64, 48));
            ScreenCastStreams streams = await OpenAsync(pipeWire, monitor);

            streams.Close("Stopped on Home.");
            ShouldBeLeft(monitor);
            ShouldAllThrow(streams, "Stopped on Home.");

            // Another reason takes its place, and none leaves it.
            streams.Close("The screen is locked.");
            streams.Close(string.Empty);
            ShouldAllThrow(streams, "The screen is locked.");

            streams.Follow();
            LetPass(seconds: 6);
            SpinWait.SpinUntil(monitor.IsWatched, A_MOMENT).ShouldBeFalse();
            _failures.ShouldBeEmpty();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static ScreenCastStream StreamOf(FakeMonitor monitor)
        {
            return new ScreenCastStream { NodeId = monitor.NodeId, Position = monitor.Position, Size = monitor.Size };
        }

        // As the session opens them.
        private async Task<ScreenCastStreams> OpenAsync(TestPipeWire pipeWire, params FakeMonitor[] monitors)
        {
            using SafeHandle connection = pipeWire.Connect();
            Task<ScreenCastStreams> opening = ScreenCastStreams.OpenAsync(connection, monitors.Select(StreamOf).ToList(), _failures.Add, () => _isFollowed, _time, Ct);
            return await WhileTimePassesAsync(opening, 10);
        }

        private async Task<string> WhyNotOpenAsync(TestPipeWire pipeWire, params FakeMonitor[] monitors)
        {
            using SafeHandle connection = pipeWire.Connect();
            Task<ScreenCastStreams> opening = ScreenCastStreams.OpenAsync(connection, monitors.Select(StreamOf).ToList(), _failures.Add, () => _isFollowed, _time, Ct);
            InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(() => WhileTimePassesAsync(opening, 100));
            return refused.Message;
        }

        // What waits by the clock goes on only as the clock does: so many of its milliseconds in ten real ones.
        private async Task<T> WhileTimePassesAsync<T>(Task<T> waiting, int milliseconds)
        {
            for (int i = 0; i < 1000 && !waiting.IsCompleted; i++)
            {
                _time.Advance(TimeSpan.FromMilliseconds(milliseconds));
                await Task.Delay(10, Ct);
            }

            return await waiting.WaitAsync(LONG_ENOUGH, Ct);
        }

        private void LetPass(int seconds)
        {
            for (int i = 0; i < seconds; i++)
                _time.Advance(TimeSpan.FromSeconds(1));
        }

        private void Pause(FakeMonitor monitor)
        {
            LetPass(seconds: 5);
            ShouldBeLeft(monitor);
        }

        private static void ShouldBeLeft(FakeMonitor monitor)
        {
            SpinWait.SpinUntil(() => !monitor.IsWatched(), LONG_ENOUGH).ShouldBeTrue();
        }

        private static void ShouldShow(ScreenCastStreams streams, Rectangle rectangle, RawImage picture)
        {
            RawImage screenshot = streams.Capture(rectangle);

            (screenshot.Width, screenshot.Height).ShouldBe((rectangle.Width, rectangle.Height));
            screenshot.Pixels.ShouldBe(TestPicture.Part(picture, rectangle).Pixels);
        }

        // The pointer's move comes after whatever was sent before it.
        private static void ShouldStillShow(ScreenCastStreams streams, FakeMonitor monitor, RawImage picture)
        {
            monitor.MovePointer(new Point(5, 6));
            SpinWait.SpinUntil(() => streams.SeenPointer() == new Point(5, 6), LONG_ENOUGH).ShouldBeTrue();

            ShouldShow(streams, ALL, picture);
        }

        private static void ShouldStayAwake(FakeMonitor monitor)
        {
            SpinWait.SpinUntil(() => !monitor.IsWatched(), A_MOMENT).ShouldBeFalse();
        }

        // Counted from here, where nothing follows the pointer any more.
        private void ShouldKeepTwiceTheRateForTwoSeconds(FakeMonitor monitor)
        {
            LetPass(seconds: 1);
            SpinWait.SpinUntil(() => monitor.MaxFps() == 20, LONG_ENOUGH).ShouldBeTrue();
            SpinWait.SpinUntil(() => monitor.MaxFps() != 20, A_MOMENT).ShouldBeFalse();

            LetPass(seconds: 1);
            SpinWait.SpinUntil(() => monitor.MaxFps() == 10, LONG_ENOUGH).ShouldBeTrue();
        }

        private static bool IsFailing(Action use, out string why)
        {
            why = string.Empty;
            try
            {
                use();
                return false;
            }
            catch (InvalidOperationException ex)
            {
                why = ex.Message;
                return true;
            }
        }

        private static Dictionary<string, Action> UsesOf(ScreenCastStreams streams)
        {
            return new Dictionary<string, Action>
            {
                [nameof(ScreenCastStreams.Monitors)] = () => streams.Monitors(),
                [nameof(ScreenCastStreams.Capture)] = () => streams.Capture(ALL),
                [nameof(ScreenCastStreams.SeenPointer)] = () => streams.SeenPointer(),
            };
        }

        private static void ShouldAllThrow(ScreenCastStreams streams, string why)
        {
            foreach (Action use in UsesOf(streams).Values)
                Should.Throw<InvalidOperationException>(use).Message.ShouldBe(why);
        }
    }
}
