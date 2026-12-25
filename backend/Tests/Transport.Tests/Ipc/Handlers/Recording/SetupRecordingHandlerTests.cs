using System.Drawing;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The recording page's first step: the flow a recording goes into, and its window.</summary>
    public sealed class SetupRecordingHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_flow_and_its_main_window_are_saved_as_the_form_says()
        {
            RecordingSetupDto form = new RecordingSetupDto
            {
                Name = " Buy ",
                Description = " Buys it. ",
                IsSubFlow = true,
                IsQaTest = true,
                ProcessName = " shop.exe ",
                TitlePattern = " Shop ",
                TitleMatchMode = TitleMatchModeEnum.STARTS_WITH,
                IgnoreWindowBorders = false,
                ScalesWith = ScalesWithEnum.AREA,
                AspectRatioWidth = 4,
                AspectRatioHeight = 3,
            };

            int id = await _app.CallAsync<int>("Recording.setup", form);

            FlowDto flow = await _app.CallAsync<FlowDto>("Flow.get", id);
            (flow.Name, flow.Description, flow.IsSubFlow, flow.IsQaTest).ShouldBe(("Buy", "Buys it.", true, true));
            FlowAreaDto area = flow.FlowAreas.ShouldHaveSingleItem();
            (area.Name, area.Type, area.IsMain, area.ProcessName, area.TitlePattern, area.TitleMatchMode).ShouldBe(("shop.exe", FlowAreaTypeEnum.APPLICATION, true, "shop.exe", "Shop", TitleMatchModeEnum.STARTS_WITH));
            (area.IgnoreWindowBorders, area.ScalesWith, area.AspectRatioWidth, area.AspectRatioHeight).ShouldBe((false, ScalesWithEnum.AREA, 4, 3));
        }

        [Fact]
        public async Task The_steps_that_ready_the_window_are_added_and_it_is_sized_at_once()
        {
            WindowHandle window = new WindowHandle(7);
            _app.Windows.With(window, "shop.exe", inside: new Rectangle(0, 0, 640, 480), processId: 9);
            _app.Processes.Launchers[9] = @"C:\Shop\shop.exe";
            RecordingSetupDto form = new RecordingSetupDto { Name = "Buy", ProcessName = "shop.exe", AddsLaunchStep = true, AddsResizeStep = true, WindowWidth = 1280, WindowHeight = 720 };

            int id = await _app.CallAsync<int>("Recording.setup", form);

            List<TreeNodeDto> steps = await _app.CallAsync<List<TreeNodeDto>>("FlowStep.getTreeNodesRecursive", id);
            steps.Select(x => x.flowStepType).ShouldBe([FlowStepTypeEnum.SYSTEM_COMMAND, FlowStepTypeEnum.WINDOW_RESIZE]);
            (await _app.CallAsync<FlowDto>("Flow.get", id)).FlowAreas.Single().LaunchCommand.ShouldBe(@"C:\Shop\shop.exe");
            _app.Windows.GetWindowBounds(window, ignoreWindowBorders: true).Size.ShouldBe(new Size(1280, 720));
        }

        [Theory]
        [InlineData(FlowAreaTypeEnum.APPLICATION, "", "Pick the application the flow works in.")]
        [InlineData(FlowAreaTypeEnum.BROWSER_TAB, "", "Pick the browser the website is open in.")]
        [InlineData(FlowAreaTypeEnum.BROWSER_TAB, "chrome.exe", "Type the website's address.")]
        [InlineData(FlowAreaTypeEnum.MONITOR, "", "A recording works in an application's window or a website's tab.")]
        public async Task Without_a_window_to_work_in_it_says_what_is_missing(FlowAreaTypeEnum type, string process, string refusal)
        {
            (await _app.RefusedAsync("Recording.setup", new RecordingSetupDto { Name = "Buy", AreaType = type, ProcessName = process })).ShouldBe(refusal);
        }

        // As a program executing as administrator does.
        [Fact]
        public async Task A_program_that_does_not_say_what_starts_it_saves_nothing()
        {
            _app.Windows.With(new WindowHandle(7), "shop.exe");
            RecordingSetupDto form = new RecordingSetupDto { Name = "Buy", ProcessName = "shop.exe", AddsLaunchStep = true };

            (await _app.RefusedAsync("Recording.setup", form)).ShouldStartWith("Could not read which program the window belongs to.");

            (await _app.CallAsync<LazyResponseDto<FlowDto>>("Flow.getLazy", new LazyRequestDto())).Data.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_name_no_file_can_have_or_another_flow_has_is_refused()
        {
            await _app.CallAsync<int>("Recording.setup", new RecordingSetupDto { Name = "Buy", ProcessName = "shop.exe" });

            (await _app.RefusedAsync("Recording.setup", new RecordingSetupDto { Name = "a/b", ProcessName = "shop.exe" })).ShouldContain("/");
            (await _app.RefusedAsync("Recording.setup", new RecordingSetupDto { Name = "buy", ProcessName = "shop.exe" })).ShouldContain("Buy");
        }
    }
}
