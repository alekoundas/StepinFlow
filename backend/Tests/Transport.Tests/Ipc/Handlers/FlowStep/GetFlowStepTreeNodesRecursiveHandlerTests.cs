using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A flow's whole tree at once, for the execution page and Expand all.</summary>
    public sealed class GetFlowStepTreeNodesRecursiveHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_step_hangs_under_its_own_in_order()
        {
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            FlowStep success = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = search };
            FlowStep failure = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, Name = "Failure", ParentFlowStep = search };
            FlowStep move = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move", ParentFlowStep = success };
            FlowStep click = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK, Name = "Click", ParentFlowStep = success };
            FlowStep last = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait" };
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, search, success, failure, move, click, last);
            _app.Database.SaveFlow(new Flow { Name = "Another" }, new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Elsewhere" });

            List<TreeNodeDto> roots = await _app.CallAsync<List<TreeNodeDto>>("FlowStep.getTreeNodesRecursive", flowId);

            Outline(roots).ShouldBe(["Find", "  Success", "    Move", "    Click", "  Failure", "Wait"]);
            (roots[0].Key, roots[0].Droppable, roots[1].Leaf).ShouldBe(($"step-{search.Id}", false, true));
        }

        // Electron hands the page 332 at most.
        [Fact]
        public async Task A_flow_of_three_hundred_steps_inside_each_other_comes_whole()
        {
            const int LEVELS = 300;
            List<FlowStep> steps = new List<FlowStep>();
            FlowStep? above = null;
            for (int level = 0; level < LEVELS; level++)
            {
                above = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = $"Loop {level}", ParentFlowStep = above };
                steps.Add(above);
            }
            int flowId = _app.Database.SaveFlow(new Flow { Name = "Deep" }, steps.ToArray());

            List<TreeNodeDto> roots = await _app.CallAsync<List<TreeNodeDto>>("FlowStep.getTreeNodesRecursive", flowId);

            Outline(roots).Count.ShouldBe(LEVELS);
        }

        private static List<string> Outline(IEnumerable<TreeNodeDto> nodes, string indent = "")
        {
            return nodes.SelectMany(x => Outline(x.Children, indent + "  ").Prepend(indent + x.Name)).ToList();
        }
    }
}
