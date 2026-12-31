using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>
    /// A step and everything under it lifted into a sub-flow of its own, with a step that calls it in its place.
    /// The copies of its areas, locations, templates and inputs are the data service's to test.
    /// </summary>
    public sealed class ExtractSubFlowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly FlowStep _first = Wait("First");
        private readonly FlowStep _loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop", LoopCount = 2 };
        private readonly FlowStep _inside;
        private readonly FlowStep _last = Wait("Last");
        private readonly int _flowId;

        public ExtractSubFlowHandlerTests()
        {
            _inside = Wait("Inside");
            _inside.ParentFlowStep = _loop;
            _flowId = _app.Database.SaveFlow(new Flow { Name = "Claim rewards" }, _first, _loop, _inside, _last);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private static ExtractSubFlowDto Extract(FlowStep step, string name)
        {
            return new ExtractSubFlowDto { FlowStepId = step.Id, Name = name };
        }

        [Fact]
        public async Task The_steps_move_and_a_call_takes_their_place()
        {
            ExtractSubFlowResultDto result = await _app.CallAsync<ExtractSubFlowResultDto>("Flow.extractSubFlow", Extract(_loop, " Twice "));

            result.MovedCount.ShouldBe(2);
            FlowDto subFlow = await _app.CallAsync<FlowDto>("Flow.get", result.SubFlowId);
            (subFlow.Name, subFlow.IsSubFlow, subFlow.Description).ShouldBe(("Twice", true, "Extracted from Claim rewards."));

            StepsOf(result.SubFlowId).Select(x => (x.Id, x.ParentFlowStepId, x.FlowId, x.OrderNumber)).ShouldBe([(_loop.Id, null, result.SubFlowId, 0), (_inside.Id, _loop.Id, null, 0)]);
            StepsOf(_flowId).Select(x => (x.Id, x.Name, x.FlowStepType, x.SubFlowId)).ShouldBe([
                (_first.Id, "First", FlowStepTypeEnum.WAIT, null),
                (result.FlowStepId, "Twice", FlowStepTypeEnum.SUB_FLOW, result.SubFlowId),
                (_last.Id, "Last", FlowStepTypeEnum.WAIT, null),
            ]);
        }

        [Fact]
        public async Task A_step_inside_another_leaves_its_call_inside_it()
        {
            ExtractSubFlowResultDto result = await _app.CallAsync<ExtractSubFlowResultDto>("Flow.extractSubFlow", Extract(_inside, "Once"));

            FlowStep call = StepsOf(_flowId).Single(x => x.Id == result.FlowStepId);
            (call.ParentFlowStepId, call.FlowId, call.OrderNumber).ShouldBe((_loop.Id, null, 0));
        }

        [Theory]
        [InlineData("", "Give the sub-flow a name.")]
        [InlineData("   ", "Give the sub-flow a name.")]
        [InlineData("a|b", "The name becomes a file name, so it can't contain")]
        [InlineData("claim REWARDS", "Another flow is already called \"Claim rewards\".")]
        public async Task A_name_it_cannot_have_is_refused(string name, string why)
        {
            (await _app.RefusedAsync("Flow.extractSubFlow", Extract(_loop, name))).ShouldStartWith(why);
            NothingMoved();
        }

        [Fact]
        public async Task A_step_that_is_gone_is_refused()
        {
            (await _app.RefusedAsync("Flow.extractSubFlow", new ExtractSubFlowDto { FlowStepId = 99, Name = "Twice" })).ShouldBe("That step no longer exists.");
            NothingMoved();
        }

        [Fact]
        public async Task A_branch_is_refused_without_its_step()
        {
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            FlowStep success = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = search };
            _app.Database.SaveFlow(new Flow { Name = "Search" }, search, success);

            (await _app.RefusedAsync("Flow.extractSubFlow", Extract(success, "Found"))).ShouldBe("Success and Failure belong to the step above them and cannot be extracted on their own.");
        }

        // A step's result is read by its id, which no longer reaches across two flows.
        [Theory]
        [InlineData(true, "\"Inside\" reads the result of \"First\", which is staying behind.")]
        [InlineData(false, "\"Last\" reads the result of \"Inside\", which is being extracted.")]
        public async Task A_step_that_reads_the_other_side_is_refused(bool isReaderExtracted, string why)
        {
            using (AppDbContext db = _app.Database.CreateDbContext())
            {
                if (isReaderExtracted)
                    db.FlowSteps.Single(x => x.Id == _inside.Id).FlowStepReferenceId = _first.Id;
                else
                    db.FlowSteps.Single(x => x.Id == _last.Id).FlowStepReferenceEndId = _inside.Id;
                db.SaveChanges();
            }

            (await _app.RefusedAsync("Flow.extractSubFlow", Extract(_loop, "Twice"))).ShouldStartWith(why);
            NothingMoved();
        }

        // The call is the last row saved, once the sub-flow is made and the steps have moved.
        [Fact]
        public async Task A_save_that_fails_is_refused_and_nothing_is_half_done()
        {
            using (AppDbContext db = _app.Database.CreateDbContext())
                db.Database.ExecuteSql($"CREATE TRIGGER NoNewStep BEFORE INSERT ON FlowSteps BEGIN SELECT RAISE(ABORT, 'database or disk is full'); END");

            await _app.RefusedAsync("Flow.extractSubFlow", Extract(_loop, "Twice"));

            NothingMoved();
        }

        private void NothingMoved()
        {
            StepsOf(_flowId).Select(x => x.Id).ShouldBe([_first.Id, _loop.Id, _inside.Id, _last.Id], ignoreOrder: true);

            using AppDbContext db = _app.Database.CreateDbContext();
            db.Flows.ShouldNotContain(x => x.IsSubFlow);
        }

        // Those at the top in their order, then the ones inside.
        private List<FlowStep> StepsOf(int flowId)
        {
            using AppDbContext db = _app.Database.CreateDbContext();

            return db.FlowSteps
                .Where(x => x.RootId == flowId)
                .OrderBy(x => x.ParentFlowStepId)
                .ThenBy(x => x.OrderNumber)
                .ToList();
        }

        private static FlowStep Wait(string name)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = name, WaitForMilliseconds = 100 };
        }
    }
}
