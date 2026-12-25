using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>A copy of a flow under a name of its own. That no column is left behind is the golden flow's to test.</summary>
    public sealed class CloneFlowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task The_copy_reads_as_the_flow_does_but_for_its_name_id_and_description()
        {
            Flow flow = new Flow { Name = "Claim rewards", Description = "Every morning." };
            FlowArea area = new FlowArea { Name = "Game", Flow = flow, Type = FlowAreaTypeEnum.MONITOR, IsMain = true };
            FlowPoint point = new FlowPoint { Name = "Chest", Flow = flow, FlowArea = area, LocationX = 40, LocationY = 30 };
            FlowInput input = new FlowInput { Name = "player", DefaultValue = "Ann", Flow = flow };
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop", LoopCount = 3 };
            FlowStep click = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move", FlowPoint = point, ParentFlowStep = loop };
            FlowStep type = new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, Name = "Type", KeyboardInputType = KeyboardInputTypeEnum.TEXT, KeyboardInputText = "{{player}}" };
            flow.FlowInputs = [input];
            int id = _app.Database.SaveFlow(flow, loop, click, type);

            int copyId = await _app.CallAsync<int>("Flow.clone", new CloneFlowDto { FlowId = id, Name = "Claim rewards twice", Description = "And at night." });

            List<string> before = await LinesOfAsync(id);
            List<string> copy = await LinesOfAsync(copyId);
            copy.Except(before).ShouldBe(["Flow:    Claim rewards twice", $"Id:      {PublicIdOf(copyId)}", "  # And at night."]);
            copy.Count.ShouldBe(before.Count);
        }

        [Fact]
        public async Task A_name_no_file_can_have_is_refused()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });

            (await _app.RefusedAsync("Flow.clone", new CloneFlowDto { FlowId = id, Name = "a/b" })).ShouldContain("it can't contain");
            CountOfFlows().ShouldBe(1);
        }

        [Fact]
        public async Task The_flows_own_name_is_refused()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" });

            (await _app.RefusedAsync("Flow.clone", new CloneFlowDto { FlowId = id, Name = "claim rewards" })).ShouldStartWith("Another flow is already called \"Claim rewards\".");
            CountOfFlows().ShouldBe(1);
        }

        [Fact]
        public async Task A_flow_that_is_gone_is_not_copied()
        {
            int id = _app.Database.SaveFlow(new Flow { Name = "Claim rewards", IsDeleted = true, IsHidden = true });

            (await _app.RefusedAsync("Flow.clone", new CloneFlowDto { FlowId = id, Name = "Copy" })).ShouldBe("That flow no longer exists.");
            (await _app.RefusedAsync("Flow.clone", new CloneFlowDto { FlowId = id + 1, Name = "Copy" })).ShouldBe("That flow no longer exists.");
        }

        private async Task<List<string>> LinesOfAsync(int flowId)
        {
            string script = await _app.CallAsync<string>("FlowScript.render", flowId);

            return script.ReplaceLineEndings("\n").Split('\n').ToList();
        }

        private Guid PublicIdOf(int flowId)
        {
            using AppDbContext db = _app.Database.CreateDbContext();

            return db.Flows.Single(x => x.Id == flowId).PublicId;
        }

        private int CountOfFlows()
        {
            using AppDbContext db = _app.Database.CreateDbContext();

            return db.Flows.Count();
        }
    }
}
