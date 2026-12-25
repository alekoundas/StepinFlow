using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The executions page's feed, a page at a time.</summary>
    public sealed class GetExecutionFeedHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find Login" };
        private readonly int _login;
        private readonly int _price;

        public GetExecutionFeedHandlerTests()
        {
            _login = _app.Database.SaveFlow(new Flow { Name = "Login" }, _find);
            _price = _app.Database.SaveFlow(new Flow { Name = "Price" });
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<List<ExecutionFeedItemDto>> FeedAsync(ExecutionFeedRequestDto? request = null)
        {
            return _app.CallAsync<List<ExecutionFeedItemDto>>("Execution.getFeed", request ?? new ExecutionFeedRequestDto());
        }

        private int Execution(int flowId, ExecutionStatusEnum status = ExecutionStatusEnum.COMPLETED)
        {
            return _app.Database.SaveExecution(new Execution { FlowId = flowId, Status = status });
        }

        [Fact]
        public async Task Every_flows_executions_come_newest_first_with_the_flows_name()
        {
            int first = Execution(_login);
            int second = Execution(_price, ExecutionStatusEnum.FAILED);

            List<ExecutionFeedItemDto> feed = await FeedAsync();

            feed.Select(x => (x.Id, x.FlowId, x.FlowName, x.Status)).ShouldBe([(second, _price, "Price", ExecutionStatusEnum.FAILED), (first, _login, "Login", ExecutionStatusEnum.COMPLETED)]);
        }

        // An execution that starts meanwhile cannot push a row into the next page a second time.
        [Fact]
        public async Task The_next_page_starts_below_the_id_the_last_one_ended_on()
        {
            List<int> ids = Enumerable.Range(0, 51).Select(_ => Execution(_login)).ToList();

            List<ExecutionFeedItemDto> page = await FeedAsync();
            Execution(_login);
            List<ExecutionFeedItemDto> next = await FeedAsync(new ExecutionFeedRequestDto { BeforeId = page[^1].Id });

            page.Select(x => x.Id).ShouldBe(ids.Skip(1).Reverse());
            next.Select(x => x.Id).ShouldBe([ids[0]]);
        }

        [Fact]
        public async Task One_flow_and_some_outcomes_narrow_it()
        {
            Execution(_login);
            int failed = Execution(_login, ExecutionStatusEnum.FAILED);
            int errored = Execution(_login, ExecutionStatusEnum.ERRORED);
            Execution(_price, ExecutionStatusEnum.FAILED);

            List<ExecutionFeedItemDto> feed = await FeedAsync(new ExecutionFeedRequestDto { FlowId = _login, Statuses = [ExecutionStatusEnum.FAILED, ExecutionStatusEnum.ERRORED] });

            feed.Select(x => x.Id).ShouldBe([errored, failed]);
        }

        [Fact]
        public async Task A_deleted_execution_and_a_flow_the_branch_hides_are_left_out()
        {
            int kept = Execution(_login);
            await _app.DoAsync("Execution.delete", Execution(_login));
            Execution(_app.Database.SaveFlow(new Flow { Name = "On another branch", IsHidden = true }));

            (await FeedAsync()).Select(x => x.Id).ShouldBe([kept]);
        }

        [Fact]
        public async Task An_errored_execution_names_the_step_that_threw_while_it_is_there()
        {
            _app.Database.SaveExecution(new Execution { FlowId = _login, Status = ExecutionStatusEnum.ERRORED, ErrorFlowStepId = _find.Id, ErrorMessage = "The window is gone." });
            Execution(_login);

            List<ExecutionFeedItemDto> before = await FeedAsync();
            await _app.DoAsync("FlowStep.delete", _find.Id);
            List<ExecutionFeedItemDto> after = await FeedAsync();

            before.Select(x => (x.ErrorStepName, x.ErrorMessage)).ShouldBe([(null, ""), ("Find Login", "The window is gone.")]);
            after.Select(x => x.ErrorStepName).ShouldBe([null, null]);
        }

        // A name that would lead out of the history opens nothing.
        [Theory]
        [InlineData("Login - 2026-11-07 12.00.00", true)]
        [InlineData("../Database", false)]
        [InlineData(null, false)]
        public async Task Its_screenshots_are_found_inside_the_history(string? folder, bool isFound)
        {
            _app.Database.SaveExecution(new Execution { FlowId = _login, ScreenshotFolderName = folder });

            string? path = (await FeedAsync()).ShouldHaveSingleItem().ScreenshotFolderPath;

            path.ShouldBe(isFound ? Path.Combine(_app.Paths.GetExecutionHistoryDataPath(), folder!) : null);
        }

        // Without a zone it goes out without one, and the page reads it as local time.
        [Fact]
        public async Task Its_times_are_marked_as_utc()
        {
            _app.Database.SaveExecution(new Execution { FlowId = _login, CompletedAt = new DateTime(2026, 11, 7, 12, 0, 0) });

            ExecutionFeedItemDto item = (await FeedAsync()).ShouldHaveSingleItem();

            (item.CreatedOn.Kind, item.CompletedAt?.Kind).ShouldBe((DateTimeKind.Utc, DateTimeKind.Utc));
        }
    }
}
