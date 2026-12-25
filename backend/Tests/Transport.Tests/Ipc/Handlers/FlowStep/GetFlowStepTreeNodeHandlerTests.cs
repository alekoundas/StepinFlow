using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>One level of the editor's tree, asked for as a row is opened.</summary>
    public sealed class GetFlowStepTreeNodeHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private Task<List<TreeNodeDto>> ChildrenAsync(int id, bool isFlow)
        {
            return _app.CallAsync<List<TreeNodeDto>>("FlowStep.getTreeNodes", new TreeNodeRequestDto { Id = id, IsFlow = isFlow });
        }

        // The flow and its first step have the same id here, as they may in a real database.
        [Fact]
        public async Task A_flow_gives_its_top_steps_in_order_and_a_step_those_right_under_it()
        {
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop" };
            FlowStep first = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "First", ParentFlowStep = loop };
            FlowStep deeper = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Deeper", ParentFlowStep = first };
            FlowStep second = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Second", ParentFlowStep = loop };
            FlowStep last = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Last" };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, loop, first, deeper, second, last);
            loop.Id.ShouldBe(flowId);
            _app.Database.SaveFlow(new Flow { Name = "Another" }, new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Not this one" });

            (await ChildrenAsync(flowId, isFlow: true)).Select(x => (x.Name, x.ParentFlowId, x.ParentFlowStepId)).ShouldBe([("Loop", flowId, null), ("Last", flowId, null)]);
            (await ChildrenAsync(loop.Id, isFlow: false)).Select(x => (x.Name, x.ParentFlowId, x.ParentFlowStepId)).ShouldBe([("First", null, loop.Id), ("Second", null, loop.Id)]);
        }

        [Theory]
        [InlineData(FlowStepTypeEnum.LOOP, true, true, false)]
        [InlineData(FlowStepTypeEnum.END_EXECUTION, true, true, false)]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE, true, false, false)]
        [InlineData(FlowStepTypeEnum.WAIT, true, false, true)]
        [InlineData(FlowStepTypeEnum.SUCCESS, false, true, false)]
        [InlineData(FlowStepTypeEnum.FAILURE, false, true, false)]
        public async Task A_row_says_whether_it_can_be_dragged_dropped_on_and_opened(FlowStepTypeEnum type, bool isDraggable, bool isDroppable, bool isLeaf)
        {
            FlowStep step = new FlowStep { FlowStepType = type, Name = "Step", IsDisabled = true };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, step);

            TreeNodeDto row = (await ChildrenAsync(flowId, isFlow: true)).ShouldHaveSingleItem();

            (row.Key, row.EntityId, row.IsFlow, row.flowStepType, row.IsDisabled, row.Selectable).ShouldBe(($"step-{step.Id}", step.Id, false, type, true, true));
            (row.Draggable, row.Droppable, row.Leaf).ShouldBe((isDraggable, isDroppable, isLeaf));
        }

        [Fact]
        public async Task A_row_names_everything_the_step_points_at()
        {
            FlowArea area = new FlowArea { Name = "Map" };
            FlowPoint start = new FlowPoint { Name = "Start" };
            FlowPoint end = new FlowPoint { Name = "End" };
            Flow flow = new Flow { Name = "Pan", FlowAreas = [area], FlowPoints = [start, end] };
            int subFlowId = _app.Database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true });
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            FlowStep everything = new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.CURSOR_DRAG,
                Name = "Everything",
                FlowArea = area,
                FlowPoint = start,
                FlowPointEnd = end,
                FlowStepReference = search,
                FlowStepReferenceEnd = search,
                SubFlowId = subFlowId,
                FlowStepTemplates =
                [
                    new FlowStepTemplate { OrderNumber = 1, FlowTemplate = new FlowTemplate { Flow = flow, Name = "template-aaaaa.png" } },
                    new FlowStepTemplate { OrderNumber = 0, FlowTemplate = new FlowTemplate { Flow = flow, Name = "template-bbbbb.png", Thumbnail = [1, 2, 3] } },
                ],
            };
            FlowStep child = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", ParentFlowStep = everything };
            int flowId = _app.Database.SaveFlow(flow, search, everything, child);

            TreeNodeDetailDto detail = (await ChildrenAsync(flowId, isFlow: true)).Last().Detail!;

            (detail.AreaName, detail.PointName, detail.PointEndName).ShouldBe(("Map", "Start", "End"));
            (detail.ReferenceStepName, detail.ReferenceStepEndName, detail.SubFlowName).ShouldBe(("Find", "Find", "Log in"));
            (detail.TemplateCount, detail.ChildCount).ShouldBe((2, 1));
            detail.Thumbnail.ShouldBe([1, 2, 3]);
        }

        // What a row shows of the step itself comes under the step's own names.
        [Fact]
        public async Task A_row_says_what_the_steps_settings_are()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });
            FlowStepDto form = new FlowStepDto();
            FormFields.ChangeAll(form);
            form.RootId = flowId;
            form.FlowId = flowId;
            await _app.CallAsync<int>("FlowStep.create", form);

            TreeNodeDetailDto detail = (await ChildrenAsync(flowId, isFlow: true)).ShouldHaveSingleItem().Detail!;

            List<string> shown = FormFields.Of(detail).Where(x => !x.EndsWith(": ", StringComparison.Ordinal)).ToList();
            shown.Except(FormFields.Of(form)).ShouldBe(["TemplateCount: 0", "ChildCount: 0"]);
            shown.Count.ShouldBeGreaterThan(20);
        }

        // A picture saved from the form gets its small one on the way in.
        [Fact]
        public async Task A_saved_template_shows_as_a_small_picture()
        {
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Log in" });
            byte[] picture = _app.Png(TestPicture.Noise(400, 300));
            await _app.CallAsync<int>("FlowStep.create", new FlowStepDto
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                Name = "Find",
                RootId = flowId,
                FlowId = flowId,
                FlowStepTemplates = [new FlowStepTemplateDto { FlowTemplate = new FlowTemplateDto { TemplateImage = picture } }],
            });

            byte[]? thumbnail = (await ChildrenAsync(flowId, isFlow: true)).ShouldHaveSingleItem().Detail!.Thumbnail;

            thumbnail.ShouldNotBeNull().Length.ShouldBeInRange(1, picture.Length / 2);
        }
    }
}
