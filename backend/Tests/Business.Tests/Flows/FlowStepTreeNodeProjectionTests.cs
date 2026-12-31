using Business.Flows;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Tests.Shared;
using static Business.Tests.Flows.FlowTree;

namespace Business.Tests.Flows
{
    /// <summary>What a row of the tree shows of its step.</summary>
    public sealed class FlowStepTreeNodeProjectionTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        private TreeNodeDto RowOf(FlowStep step)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowSteps.Where(x => x.Id == step.Id).Select(FlowStepTreeNodeProjection.Row).Single();
        }

        // What it shows of the step itself comes under the step's own names.
        [Fact]
        public void A_row_has_its_steps_settings_and_the_names_of_all_it_points_at()
        {
            int logIn = _database.SaveFlow(new Flow { Name = "Log in", IsSubFlow = true });
            Flow flow = new Flow { Name = "Pan", FlowAreas = [new FlowArea { Name = "Map" }], FlowPoints = [new FlowPoint { Name = "Start" }, new FlowPoint { Name = "End" }] };
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find again");
            FlowStep step = new FlowStep();
            FormFields.ChangeAll(step);
            step.ParentFlowStep = find;
            step.FlowArea = flow.FlowAreas.Single();
            (step.FlowPoint, step.FlowPointEnd) = (flow.FlowPoints.First(), flow.FlowPoints.Last());
            (step.FlowStepReference, step.FlowStepReferenceEnd) = (find, again);
            step.SubFlowId = logIn;
            _database.SaveFlow(flow, find, again, step, Loop("One", step), Loop("Two", step), Loop("Under it", find));

            TreeNodeDto row = RowOf(step);

            (row.EntityId, row.Name, row.flowStepType, row.OrderNumber, row.IsDisabled).ShouldBe((step.Id, step.Name, step.FlowStepType, step.OrderNumber, true));
            (row.ParentFlowId, row.ParentFlowStepId, row.IsFlow, row.IsNew, row.Selectable).ShouldBe((null, find.Id, false, false, true));
            string[] names = ["AreaName", "PointName", "PointEndName", "ReferenceStepName", "ReferenceStepEndName", "SubFlowName"];
            FormFields.Of(row.Detail!, [.. names, "TemplateCount", "ChildCount"]).ShouldBeSubsetOf(FormFields.Of(step));
            FormFields.Of(row.Detail!).Where(x => names.Any(name => x.StartsWith(name, StringComparison.Ordinal))).ShouldBe(
            [
                "AreaName: Map",
                "PointName: Start",
                "PointEndName: End",
                "ReferenceStepName: Find",
                "ReferenceStepEndName: Find again",
                "SubFlowName: Log in",
            ]);
            (row.Detail!.TemplateCount, row.Detail.ChildCount).ShouldBe((0, 2));
        }

        [Fact]
        public void A_step_at_the_top_that_points_at_nothing_has_its_flow_and_no_names()
        {
            FlowStep retry = Loop("Retry");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, Loop("First"), retry);

            TreeNodeDto row = RowOf(retry);

            (row.ParentFlowId, row.ParentFlowStepId, row.OrderNumber, row.IsDisabled).ShouldBe((flowId, null, 1, false));
            TreeNodeDetailDto detail = row.Detail!;
            new[] { detail.AreaName, detail.PointName, detail.PointEndName, detail.ReferenceStepName, detail.ReferenceStepEndName, detail.SubFlowName }.ShouldAllBe(x => x == null);
            (detail.TemplateCount, detail.ChildCount, detail.Thumbnail).ShouldBe((0, 0, null));
        }

        // The pictures themselves would make a tree of a few hundred steps slow to open.
        [Fact]
        public void A_row_shows_its_first_template_image_small_and_never_reads_the_picture()
        {
            Flow flow = new Flow { Name = "Shop" };
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates =
            [
                new FlowStepTemplate { OrderNumber = 2, FlowTemplate = new FlowTemplate { Flow = flow, TemplateImage = [1, 1], Thumbnail = [1] } },
                new FlowStepTemplate { OrderNumber = 1, FlowTemplate = new FlowTemplate { Flow = flow, TemplateImage = [2, 2], Thumbnail = [2] } },
            ];
            _database.SaveFlow(flow, find);

            TreeNodeDetailDto detail = RowOf(find).Detail!;

            detail.TemplateCount.ShouldBe(2);
            detail.Thumbnail.ShouldBe([2]);
            using AppDbContext db = _database.CreateDbContext();
            db.FlowSteps.Select(FlowStepTreeNodeProjection.Row).ToQueryString().ShouldNotContain("TemplateImage");
        }

        // Success and Failure belong to the step above them, so they stay where they are.
        [Theory]
        [InlineData(FlowStepTypeEnum.LOOP, true, true, false)]
        [InlineData(FlowStepTypeEnum.END_EXECUTION, true, true, false)]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE, true, false, false)]
        [InlineData(FlowStepTypeEnum.WAIT, true, false, true)]
        [InlineData(FlowStepTypeEnum.SUCCESS, false, true, false)]
        [InlineData(FlowStepTypeEnum.FAILURE, false, true, false)]
        public void A_row_says_whether_it_can_be_dragged_dropped_on_and_opened(FlowStepTypeEnum type, bool isDraggable, bool isDroppable, bool isLeaf)
        {
            TreeNodeDto row = new TreeNodeDto { EntityId = 12, flowStepType = type };

            FlowStepTreeNodeProjection.Describe(row);

            (row.Key, row.Draggable, row.Droppable, row.Leaf).ShouldBe(("step-12", isDraggable, isDroppable, isLeaf));
        }
    }
}
