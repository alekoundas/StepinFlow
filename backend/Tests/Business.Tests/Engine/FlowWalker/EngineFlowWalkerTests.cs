using System.Drawing;

using Business.Engine.FlowWalker;
using Business.Engine.Memory;
using Business.Tests.Engine.Workers;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.Engine.FlowWalker
{
    /// <summary>
    /// Which step executes next. The walker executes nothing - it is handed each step's result - so a
    /// flow is built in memory, outcomes are decided by name, and the test reads the order the
    /// steps were walked in.
    /// </summary>
    public sealed class EngineFlowWalkerTests
    {
        private readonly List<FlowStep> _steps = new List<FlowStep>();
        private readonly HashSet<string> _failing = new HashSet<string>();
        private readonly List<ExecutionStep> _placed = new List<ExecutionStep>();
        private EngineMemory _memory = null!;
        private EngineFlowWalker _walker = null!;

        // What a step does when it executes, beyond passing or failing - a search recording its hits.
        private readonly Dictionary<string, Action<FlowStep>> _effects = new Dictionary<string, Action<FlowStep>>();

        private FlowStep Add(string name, FlowStepTypeEnum type = FlowStepTypeEnum.WAIT, FlowStep? parent = null, int flowId = 1)
        {
            FlowStep step = new FlowStep
            {
                Id = _steps.Count + 1,
                Name = name,
                FlowStepType = type,
                RootId = flowId,
                ParentFlowStepId = parent?.Id,
                OrderNumber = _steps.Count(x => x.ParentFlowStepId == parent?.Id && x.RootId == flowId),
            };

            if (parent == null)
                step.FlowId = flowId;

            _steps.Add(step);
            return step;
        }

        private FlowStep Search(string name, FlowStep? parent = null, SearchModeEnum mode = SearchModeEnum.FIND_BEST)
        {
            FlowStep search = Add(name, FlowStepTypeEnum.SEARCH_IMAGE, parent);
            search.SearchMode = mode;
            return search;
        }

        private FlowStep Success(FlowStep step)
        {
            return Add(step.Name + " succeeded", FlowStepTypeEnum.SUCCESS, step);
        }

        private FlowStep Failure(FlowStep step)
        {
            return Add(step.Name + " failed", FlowStepTypeEnum.FAILURE, step);
        }

        // Walks the way the engine does: a step handed back for a FIND_ALL hit is served from the
        // search's matches instead of executed, then placed and recorded like any other.
        private List<string> Walk(int maxSteps = 100)
        {
            _memory = WorkerMemory.For([.. _steps]);
            _walker = new EngineFlowWalker(_memory);
            List<string> walked = new List<string>();

            FlowStep? step = _walker.Start(1);
            while (step != null && walked.Count < maxSteps)
            {
                ExecutionStep result;
                if (_walker.MatchIndex is int matchIndex)
                {
                    IReadOnlyList<Point> matches = _memory.GetMatchesFrom(step.Id)!;
                    result = ExecutionStep.Success(matches[matchIndex]);
                    result.MatchIndex = matchIndex;
                    result.MatchCount = matches.Count;
                    walked.Add($"{step.Name} hit {matchIndex + 1} of {matches.Count}");
                }
                else
                {
                    if (_effects.TryGetValue(step.Name, out Action<FlowStep>? effect))
                        effect(step);

                    result = ExecutionStep.Success();
                    if (_failing.Contains(step.Name))
                        result = ExecutionStep.Failure();

                    walked.Add(step.Name);
                }

                _walker.PlaceInExecution(result, step);
                _memory.RecordExecutionStep(step.Id, result);
                _placed.Add(result);

                step = _walker.Next(step, result);
            }

            return walked;
        }

        // ================================================================
        // Order and branches
        // ================================================================

        [Fact]
        public void Top_level_steps_execute_in_order()
        {
            Add("A");
            Add("B");
            Add("C");

            Walk().ShouldBe(["A", "B", "C"]);
        }

        [Fact]
        public void An_empty_flow_walks_nothing()
        {
            Walk().ShouldBeEmpty();
        }

        [Fact]
        public void A_step_that_passes_executes_its_success_branch_and_carries_on()
        {
            FlowStep find = Search("Find");
            Add("Click", parent: Success(find));
            Add("Report", parent: Failure(find));
            Add("After");

            Walk().ShouldBe(["Find", "Click", "After"]);
        }

        [Fact]
        public void A_step_that_fails_executes_its_failure_branch_and_carries_on()
        {
            FlowStep find = Search("Find");
            Add("Click", parent: Success(find));
            Add("Report", parent: Failure(find));
            Add("After");
            _failing.Add("Find");

            Walk().ShouldBe(["Find", "Report", "After"]);
        }

        [Fact]
        public void Branches_nest_and_the_walk_comes_back_out_to_where_it_was()
        {
            FlowStep outer = Search("Outer");
            FlowStep found = Success(outer);
            FlowStep inner = Search("Inner", found);
            Add("Inner click", parent: Success(inner));
            Add("Outer click", parent: found);
            Add("After");

            Walk().ShouldBe(["Outer", "Inner", "Inner click", "Outer click", "After"]);
        }

        [Fact]
        public void Each_step_knows_how_deep_it_executed_and_under_which_step()
        {
            FlowStep outer = Search("Outer");
            Add("Inner", parent: Success(outer));

            Walk();

            _placed.Select(x => (x.Name, x.Depth, x.ParentSequence)).ShouldBe([("Outer", 0, null), ("Inner", 1, 0)]);
        }

        // ================================================================
        // Loops
        // ================================================================

        [Fact]
        public void A_loop_executes_its_body_its_count_and_numbers_each_pass()
        {
            FlowStep loop = Add("Loop", FlowStepTypeEnum.LOOP);
            loop.LoopCount = 3;
            Add("Body", parent: loop);
            Add("After");

            Walk().ShouldBe(["Loop", "Body", "Loop", "Body", "Loop", "Body", "After"]);
            _placed.Where(x => x.Name == "Loop").Select(x => x.LoopPass).ShouldBe([0, 1, 2]);
        }

        [Fact]
        public void A_loop_for_ever_does_not_stop_on_its_own()
        {
            FlowStep loop = Add("Loop", FlowStepTypeEnum.LOOP);
            loop.IsLoopInfinite = true;
            Add("Body", parent: loop);

            (Walk(maxSteps: 40)).Count.ShouldBe(40);
        }

        [Fact]
        public void A_loop_reached_again_later_starts_counting_from_the_beginning()
        {
            FlowStep outer = Add("Outer", FlowStepTypeEnum.LOOP);
            outer.LoopCount = 2;
            FlowStep inner = Add("Inner", FlowStepTypeEnum.LOOP, outer);
            inner.LoopCount = 2;
            Add("Body", parent: inner);

            Walk().Count(x => x == "Body").ShouldBe(4);
        }

        // ================================================================
        // Break, End Execution and sub-flows
        // ================================================================

        [Fact]
        public void Break_ends_a_loop_and_the_walk_carries_on_after_it()
        {
            FlowStep loop = Add("Loop", FlowStepTypeEnum.LOOP);
            loop.IsLoopInfinite = true;
            Add("A", parent: loop);
            FlowStep leave = Add("Break", FlowStepTypeEnum.BREAK, loop);
            leave.FlowStepReferenceId = loop.Id;
            Add("Never", parent: loop);
            Add("After");

            Walk().ShouldBe(["Loop", "A", "Break", "After"]);
        }

        // A retry: what follows the loop executes once, however many tries it took. Going back to the
        // search from its Failure branch used to leave what follows it pending once per try.
        [Fact]
        public void A_retry_loop_left_on_success_executes_what_follows_it_once()
        {
            FlowStep loop = Add("Retry", FlowStepTypeEnum.LOOP);
            loop.LoopCount = 5;
            FlowStep find = Search("Find", loop);
            FlowStep leave = Add("Break", FlowStepTypeEnum.BREAK, Success(find));
            leave.FlowStepReferenceId = loop.Id;
            Add("Fix", parent: Failure(find));
            Add("After");

            int attempts = 0;
            _failing.Add("Find");
            _effects["Find"] = _ =>
            {
                attempts++;
                if (attempts == 3)
                    _failing.Remove("Find");
            };

            Walk().ShouldBe(["Retry", "Find", "Fix", "Retry", "Find", "Fix", "Retry", "Find", "Break", "After"]);
        }

        [Fact]
        public void Break_out_of_a_check_skips_the_rest_of_its_branch()
        {
            FlowStep find = Search("Find");
            FlowStep success = Success(find);
            Add("A", parent: success);
            FlowStep leave = Add("Break", FlowStepTypeEnum.BREAK, success);
            leave.FlowStepReferenceId = find.Id;
            Add("Never", parent: success);
            Add("After");

            Walk().ShouldBe(["Find", "A", "Break", "After"]);
        }

        [Fact]
        public void Break_out_of_every_match_skips_the_hits_left()
        {
            FlowStep find = Search("Find all", mode: SearchModeEnum.FIND_ALL);
            FlowStep success = Success(find);
            Add("Click", parent: success);
            FlowStep leave = Add("Break", FlowStepTypeEnum.BREAK, success);
            leave.FlowStepReferenceId = find.Id;
            Add("After");

            _effects["Find all"] = x => _memory.RecordMatches(x.Id, [new Point(10, 10), new Point(20, 10), new Point(30, 10)]);

            Walk().ShouldBe(["Find all", "Click", "Break", "After"]);
        }

        // The loop it leaves, and every loop it leaves on the way, counts from the first pass when
        // the walk reaches it again.
        [Fact]
        public void Loops_left_by_a_break_start_counting_again_next_time()
        {
            FlowStep outer = Add("Outer", FlowStepTypeEnum.LOOP);
            outer.LoopCount = 2;
            FlowStep middle = Add("Middle", FlowStepTypeEnum.LOOP, outer);
            middle.LoopCount = 3;
            FlowStep inner = Add("Inner", FlowStepTypeEnum.LOOP, middle);
            inner.LoopCount = 3;
            FlowStep leave = Add("Break", FlowStepTypeEnum.BREAK, inner);
            leave.FlowStepReferenceId = middle.Id;
            Add("After");

            Walk().ShouldBe(["Outer", "Middle", "Inner", "Break", "Outer", "Middle", "Inner", "Break", "After"]);
            _placed.Where(x => x.Name == "Middle").Select(x => x.LoopPass).ShouldBe([0, 0]);
            _placed.Where(x => x.Name == "Inner").Select(x => x.LoopPass).ShouldBe([0, 0]);
        }

        [Fact]
        public void Break_with_nothing_to_leave_carries_on_to_the_next_step()
        {
            Add("Break", FlowStepTypeEnum.BREAK);
            Add("B");

            Walk().ShouldBe(["Break", "B"]);
        }

        [Fact]
        public void End_execution_abandons_everything_pending_but_executes_its_own_cleanup()
        {
            FlowStep find = Search("Find");
            FlowStep end = Add("End", FlowStepTypeEnum.END_EXECUTION, Failure(find));
            Add("Close the browser", parent: end);
            Add("After the search");
            _failing.Add("Find");

            Walk().ShouldBe(["Find", "End", "Close the browser"]);
        }

        [Fact]
        public void A_sub_flow_executes_its_steps_and_the_walk_comes_back()
        {
            FlowStep call = Add("Call checkout", FlowStepTypeEnum.SUB_FLOW);
            call.SubFlowId = 2;
            Add("After");
            Add("Pay", flowId: 2);
            Add("Confirm", flowId: 2);

            Walk().ShouldBe(["Call checkout", "Pay", "Confirm", "After"]);
        }

        [Fact]
        public void A_flow_that_calls_itself_with_no_way_out_is_stopped()
        {
            FlowStep call = Add("Call myself", FlowStepTypeEnum.SUB_FLOW);
            call.SubFlowId = 1;

            InvalidOperationException error = Should.Throw<InvalidOperationException>(() => Walk(maxSteps: 1000));

            error.Message.ShouldContain("nested more than 50 deep");
        }

        // ================================================================
        // The failed step above
        // ================================================================

        // The step the walker names as the one whose Failure branch led to "End".
        private int? FailedAboveEnd()
        {
            int? failedStepId = null;
            _effects["End"] = x => failedStepId = _walker.FailedStepAbove();

            Walk().ShouldContain("End");

            return failedStepId;
        }

        [Fact]
        public void In_a_Failure_branch_it_is_the_step_that_failed()
        {
            FlowStep find = Search("Find");
            FlowStep failed = Failure(find);
            Add("Report", parent: failed);
            Add("End", parent: failed);
            _failing.Add("Find");

            FailedAboveEnd().ShouldBe(find.Id);
        }

        [Fact]
        public void A_failure_the_walk_has_left_is_not_above_it()
        {
            Add("Report", parent: Failure(Search("Find")));
            Add("End");
            _failing.Add("Find");

            FailedAboveEnd().ShouldBeNull();
        }

        [Fact]
        public void Of_a_failure_inside_another_it_is_the_nearest()
        {
            FlowStep find = Search("Find");
            FlowStep retry = Search("Try again", Failure(find));
            Add("End", parent: Failure(retry));
            _failing.UnionWith(["Find", "Try again"]);

            FailedAboveEnd().ShouldBe(retry.Id);
        }

        [Fact]
        public void A_loop_and_a_check_that_passed_in_between_are_not_it()
        {
            FlowStep find = Search("Find");
            FlowStep loop = Add("Loop", FlowStepTypeEnum.LOOP, Failure(find));
            loop.LoopCount = 1;
            Add("End", parent: Success(Search("Find the error", loop)));
            _failing.Add("Find");

            FailedAboveEnd().ShouldBe(find.Id);
        }

        // One flow that ends every test the same way, called where a check fails.
        [Fact]
        public void In_a_sub_flow_it_is_the_step_that_failed_in_the_flow_calling_it()
        {
            FlowStep find = Search("Find");
            FlowStep call = Add("Report and end", FlowStepTypeEnum.SUB_FLOW, Failure(find));
            call.SubFlowId = 2;
            Add("End", flowId: 2);
            _failing.Add("Find");

            FailedAboveEnd().ShouldBe(find.Id);
        }

        [Fact]
        public void In_a_flow_that_calls_itself_it_is_the_time_the_step_failed()
        {
            FlowStep find = Search("Find");
            Add("End", parent: Success(find));
            FlowStep call = Add("Start over", FlowStepTypeEnum.SUB_FLOW, Failure(find));
            call.SubFlowId = 1;

            // The second time it is there.
            _failing.Add("Find");
            _effects["Start over"] = x => _failing.Remove("Find");

            FailedAboveEnd().ShouldBe(find.Id);
        }

        // ================================================================
        // FIND_ALL and results
        // ================================================================

        [Fact]
        public void Find_all_executes_its_success_branch_once_per_hit_from_one_screenshot()
        {
            FlowStep find = Search("Find all", mode: SearchModeEnum.FIND_ALL);
            FlowStep click = Add("Click", parent: Success(find));
            Add("After");

            List<Point> hits = [new Point(10, 10), new Point(20, 10), new Point(30, 10)];
            List<Point?> clickedAt = new List<Point?>();
            _effects["Find all"] = x => _memory.RecordMatches(x.Id, hits);
            _effects["Click"] = x => clickedAt.Add(_memory.GetStepLocationFrom(find.Id));

            List<string> walked = Walk();

            walked.ShouldBe(["Find all", "Click", "Find all hit 2 of 3", "Click", "Find all hit 3 of 3", "Click", "After"]);
            clickedAt.Skip(1).ShouldBe([hits[1], hits[2]]);
        }

        [Fact]
        public void Find_all_with_one_hit_is_just_a_search()
        {
            FlowStep find = Search("Find all", mode: SearchModeEnum.FIND_ALL);
            Add("Click", parent: Success(find));
            _effects["Find all"] = x => _memory.RecordMatches(x.Id, [new Point(10, 10)]);

            Walk().ShouldBe(["Find all", "Click"]);
        }

        [Fact]
        public void A_result_is_readable_below_its_step_and_forgotten_once_the_walk_leaves_it()
        {
            FlowStep find = Search("Find");
            Add("Inside", parent: Success(find));
            Add("After");

            bool readableInside = false;
            bool readableAfter = true;
            _effects["Inside"] = x => readableInside = _memory.GetExecutionStepFrom(find.Id) != null;
            _effects["After"] = x => readableAfter = _memory.GetExecutionStepFrom(find.Id) != null;

            Walk().ShouldBe(["Find", "Inside", "After"]);

            readableInside.ShouldBeTrue();
            readableAfter.ShouldBeFalse();
        }

        // A Read Text keeps what it read when it fails, so its Failure side can still say it.
        [Fact]
        public void A_result_is_readable_on_its_Failure_side_and_further_down()
        {
            FlowStep find = Search("Find");
            _failing.Add("Find");
            FlowStep loop = Add("Loop", FlowStepTypeEnum.LOOP, Failure(find));
            loop.LoopCount = 1;
            Add("Report", parent: loop);

            bool readable = false;
            _effects["Report"] = x => readable = _memory.GetExecutionStepFrom(find.Id) != null;

            Walk().ShouldBe(["Find", "Loop", "Report"]);

            readable.ShouldBeTrue();
        }
    }
}
