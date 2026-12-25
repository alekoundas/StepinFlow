using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The Flows page's list, and the Sub-flows page's.</summary>
    public sealed class GetLazyFlowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Theory]
        [InlineData(false, new[] { "Claim rewards", "Open the map" })]
        [InlineData(true, new[] { "Log in" })]
        [InlineData(null, new[] { "Claim rewards", "Log in", "Open the map" })]
        public async Task Each_page_lists_its_own_kind_by_name_and_a_lookup_both(bool? isSubFlow, string[] names)
        {
            _app.Database.SaveFlow(new Flow { Name = "Open the map" });
            _app.Database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true });
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards", Description = "Every morning.", IsQaTest = true });
            _app.Database.SaveFlow(new Flow { Name = "On another branch", IsHidden = true });

            LazyResponseDto<FlowDto> list = await _app.CallAsync<LazyResponseDto<FlowDto>>("Flow.getLazy", new LazyRequestDto { IsSubFlow = isSubFlow });

            list.Data.Select(x => x.Name).ShouldBe(names);
            list.TotalRecords.ShouldBe(names.Length);
        }

        [Fact]
        public async Task A_row_says_what_the_flow_is_and_what_it_holds()
        {
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            int id = _app.Database.SaveFlow(
                new Flow
                {
                    Name = "Claim rewards",
                    Description = "Every morning.",
                    IsQaTest = true,
                    FlowAreas = [new FlowArea { Name = "Game" }, new FlowArea { Name = "Map" }],
                    FlowPoints = [new FlowPoint { Name = "Chest" }],
                },
                search,
                new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait" });

            LazyResponseDto<FlowDto> list = await _app.CallAsync<LazyResponseDto<FlowDto>>("Flow.getLazy", new LazyRequestDto { IsSubFlow = false });

            FlowDto row = list.Data.ShouldHaveSingleItem();
            (row.Id, row.Name, row.Description, row.IsSubFlow, row.IsQaTest).ShouldBe((id, "Claim rewards", "Every morning.", false, true));
            (row.StepCount, row.AreaCount, row.PointCount, row.CallerCount).ShouldBe((2, 2, 1, 0));
        }

        // Success and Failure come with their step, so nobody counts them as steps of their own.
        [Fact]
        public async Task Its_steps_are_counted_however_deep_they_are()
        {
            FlowStep find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            FlowStep found = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = find };
            FlowStep notFound = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, Name = "Failure", ParentFlowStep = find };
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop", ParentFlowStep = found };
            FlowStep click = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, Name = "Click", ParentFlowStep = loop };
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, find, found, notFound, loop, click);
            _app.Database.SaveFlow(new Flow { Name = "Open the map" }, new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait" });

            LazyResponseDto<FlowDto> list = await _app.CallAsync<LazyResponseDto<FlowDto>>("Flow.getLazy", new LazyRequestDto { IsSubFlow = false });

            list.Data.Select(x => x.StepCount).ShouldBe([3, 1]);
        }

        // Without a zone they go out without one, and the page reads them as local time.
        [Fact]
        public async Task Its_times_are_marked_as_utc()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });
            await _app.CallAsync<FlowDto>("Flow.update", new FlowDto { Id = id, Name = "Claim the rewards" });

            LazyResponseDto<FlowDto> list = await _app.CallAsync<LazyResponseDto<FlowDto>>("Flow.getLazy", new LazyRequestDto { IsSubFlow = false });

            FlowDto row = list.Data.ShouldHaveSingleItem();
            (row.CreatedOn.Kind, row.UpdatedOn?.Kind).ShouldBe((DateTimeKind.Utc, DateTimeKind.Utc));
        }

        // A flow that calls it twice is one flow, and one the branch hid is none.
        [Fact]
        public async Task A_sub_flow_says_how_many_flows_call_it()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true });
            _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, Call(id), Call(id));
            _app.Database.SaveFlow(new Flow { Name = "Open the map" }, Call(id));
            _app.Database.SaveFlow(new Flow { Name = "On another branch", IsHidden = true }, Call(id));

            LazyResponseDto<FlowDto> list = await _app.CallAsync<LazyResponseDto<FlowDto>>("Flow.getLazy", new LazyRequestDto { IsSubFlow = true });

            list.Data.ShouldHaveSingleItem().CallerCount.ShouldBe(2);
        }

        private static FlowStep Call(int subFlowId)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Log in", SubFlowId = subFlowId };
        }
    }
}
