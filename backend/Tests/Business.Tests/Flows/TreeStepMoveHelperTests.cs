using Business.Flows;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Business.Tests.Flows
{
    /// <summary>
    /// What a drag and a paste do to the tree: where a step may land, what can no longer be read
    /// there, and the order its new siblings get.
    /// </summary>
    public sealed class TreeStepMoveHelperTests
    {
        private const int FLOW_ID = 1;
        private const int GONE_ID = 99;

        // Find the cart
        //   Success
        //     Move to it      reads "Find the cart"
        //     Retry
        //       Wait
        //       Give up       breaks out of "Retry"
        //   Failure
        //     Tell            reports on "Find the cart"
        // Stop
        private readonly StepTree _tree = new StepTree();
        private readonly FlowStep _find;
        private readonly FlowStep _success;
        private readonly FlowStep _move;
        private readonly FlowStep _retry;
        private readonly FlowStep _wait;
        private readonly FlowStep _giveUp;
        private readonly FlowStep _failure;
        private readonly FlowStep _tell;
        private readonly FlowStep _stop;

        public TreeStepMoveHelperTests()
        {
            _find = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find the cart");
            _success = _tree.Success(_find);
            _move = _tree.Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move to it", _success);
            _retry = _tree.Add(FlowStepTypeEnum.LOOP, "Retry", _success);
            _wait = _tree.Add(FlowStepTypeEnum.WAIT, "Wait", _retry);
            _giveUp = _tree.Add(FlowStepTypeEnum.BREAK, "Give up", _retry);
            _failure = _tree.Failure(_find);
            _tell = _tree.Add(FlowStepTypeEnum.NOTIFY, "Tell", _failure);
            _stop = _tree.Add(FlowStepTypeEnum.END_EXECUTION, "Stop");

            _move.FlowStepReferenceId = _find.Id;
            _giveUp.FlowStepReferenceId = _retry.Id;
            _tell.FlowStepReferenceId = _find.Id;
        }

        // ================================================================
        // Where a step may land
        // ================================================================

        private string? Validate(int stepId, int? targetParentId, int? targetFlowId = null)
        {
            return TreeStepMoveHelper.Validate(_tree.Steps, new FlowStepMoveDto { FlowStepId = stepId, TargetParentFlowStepId = targetParentId, TargetFlowId = targetFlowId });
        }

        [Fact]
        public void A_step_moves_into_any_step_that_holds_others_and_to_the_top_of_the_flow()
        {
            foreach (FlowStep holder in new[] { _success, _retry, _failure, _stop })
                Validate(_wait.Id, holder.Id).ShouldBeNull(holder.Name);

            Validate(_wait.Id, null, FLOW_ID).ShouldBeNull();
            Validate(_find.Id, _stop.Id).ShouldBeNull();
        }

        [Fact]
        public void A_move_that_would_corrupt_the_tree_is_refused_with_a_reason()
        {
            Validate(GONE_ID, _retry.Id).ShouldBe("The step being moved no longer exists.");
            Validate(_wait.Id, null).ShouldBe("A move needs a destination.");
            Validate(_wait.Id, _retry.Id, FLOW_ID).ShouldBe("A step lands either under another step or at the root of the flow, not both.");
            Validate(_retry.Id, _retry.Id).ShouldBe("A step cannot be dropped into itself.");
            Validate(_wait.Id, GONE_ID).ShouldBe("The destination step no longer exists.");
            Validate(_wait.Id, _find.Id).ShouldBe("\"Find the cart\" holds steps in its branches, not directly.");
            Validate(_find.Id, _success.Id).ShouldBe("A step cannot be dropped inside one of its own children.");
            Validate(_find.Id, _retry.Id).ShouldBe("A step cannot be dropped inside one of its own children.");
        }

        [Fact]
        public void Descendants_are_everything_below_and_not_the_step_itself()
        {
            TreeStepMoveHelper.GetDescendantIds(_tree.Steps, _find.Id).Order().ShouldBe([_success.Id, _move.Id, _retry.Id, _wait.Id, _giveUp.Id, _failure.Id, _tell.Id]);
            TreeStepMoveHelper.GetDescendantIds(_tree.Steps, _retry.Id).Order().ShouldBe([_wait.Id, _giveUp.Id]);
            TreeStepMoveHelper.GetDescendantIds(_tree.Steps, _wait.Id).ShouldBeEmpty();
        }

        // Only a damaged database holds such rows.
        [Fact]
        public void Steps_that_circle_back_do_not_keep_the_search_going()
        {
            _find.ParentFlowStepId = _retry.Id;

            TreeStepMoveHelper.GetDescendantIds(_tree.Steps, _retry.Id).Count.ShouldBe(_tree.Steps.Count - 1);
        }

        // ================================================================
        // What a move breaks
        // ================================================================

        private List<FlowStepBrokenReferenceDto> Broken(FlowStep moved, FlowStep? target)
        {
            int? targetFlowId = null;
            if (target == null)
                targetFlowId = FLOW_ID;

            return TreeStepMoveHelper.FindBrokenReferences(_tree.Steps, new FlowStepMoveDto { FlowStepId = moved.Id, TargetParentFlowStepId = target?.Id, TargetFlowId = targetFlowId });
        }

        private static FlowStepBrokenReferenceDto Reference(FlowStep reader, FlowStep read, bool isEnd = false)
        {
            return new FlowStepBrokenReferenceDto { FlowStepId = reader.Id, FlowStepName = reader.Name, ReferencedStepName = read.Name, IsEndReference = isEnd };
        }

        // A search has a location only once it has found something.
        [Fact]
        public void A_step_reads_a_search_only_from_under_its_Success()
        {
            Broken(_move, _retry).ShouldBeEmpty();
            Broken(_move, _failure).ShouldBeEquivalentTo(new List<FlowStepBrokenReferenceDto> { Reference(_move, _find) });
            Broken(_move, null).ShouldBeEquivalentTo(new List<FlowStepBrokenReferenceDto> { Reference(_move, _find) });
        }

        [Fact]
        public void A_Notify_reports_on_a_step_from_under_either_of_its_branches()
        {
            Broken(_tell, _success).ShouldBeEmpty();
            Broken(_tell, _retry).ShouldBeEmpty();
            Broken(_tell, _stop).ShouldBeEquivalentTo(new List<FlowStepBrokenReferenceDto> { Reference(_tell, _find) });
        }

        [Fact]
        public void A_Break_leaves_a_loop_only_from_inside_it()
        {
            FlowStep inner = _tree.Add(FlowStepTypeEnum.LOOP, "Inner", _retry);

            Broken(_giveUp, inner).ShouldBeEmpty();
            Broken(_giveUp, _success).ShouldBeEquivalentTo(new List<FlowStepBrokenReferenceDto> { Reference(_giveUp, _retry) });
        }

        // Each end is a reference of its own, and only the one that breaks is told.
        [Fact]
        public void A_drag_can_lose_either_end_or_both()
        {
            FlowStep again = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find it again", _success);
            FlowStep foundAgain = _tree.Success(again);
            FlowStep there = _tree.Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag there", foundAgain);
            (there.FlowStepReferenceId, there.FlowStepReferenceEndId) = (_find.Id, again.Id);
            FlowStep back = _tree.Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag back", foundAgain);
            (back.FlowStepReferenceId, back.FlowStepReferenceEndId) = (again.Id, _find.Id);

            Broken(there, _success).ShouldBeEquivalentTo(new List<FlowStepBrokenReferenceDto> { Reference(there, again, isEnd: true) });
            Broken(back, _success).ShouldBeEquivalentTo(new List<FlowStepBrokenReferenceDto> { Reference(back, again) });
            Broken(there, null).ShouldBeEquivalentTo(new List<FlowStepBrokenReferenceDto> { Reference(there, _find), Reference(there, again, isEnd: true) });
        }

        // Whatever is under the moved step moves with it, and may be what reads or what is read.
        [Fact]
        public void A_step_that_moves_takes_the_steps_under_it_along()
        {
            _wait.FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE;
            _wait.FlowStepReferenceId = _find.Id;

            Broken(_retry, _stop).ShouldBeEquivalentTo(new List<FlowStepBrokenReferenceDto> { Reference(_wait, _find) });
            Broken(_find, _stop).ShouldBeEmpty();
        }

        // The validator says so already, and nobody could put it right by not moving.
        [Fact]
        public void What_was_broken_before_is_not_this_moves_fault()
        {
            FlowStep late = _tree.Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag");
            (late.FlowStepReferenceId, late.FlowStepReferenceEndId) = (_find.Id, GONE_ID);

            Broken(late, _stop).ShouldBeEmpty();
            Broken(_wait, _stop).ShouldBeEmpty();
        }

        // ================================================================
        // What a pasted copy loses
        // ================================================================

        // The rows of the steps it is a copy of, with their ids, pasted under another step.
        private List<(int? Start, int? End)> Pasted(FlowStep? target, params FlowStep[] steps)
        {
            List<FlowStep> copy = steps
                .Select(x => new FlowStep { Id = x.Id, ParentFlowStepId = x.ParentFlowStepId, FlowStepType = x.FlowStepType, FlowStepReferenceId = x.FlowStepReferenceId, FlowStepReferenceEndId = x.FlowStepReferenceEndId })
                .ToList();

            TreeStepMoveHelper.ClearUnreachableReferences(_tree.Steps, copy, target?.Id);

            return copy.Select(x => (x.FlowStepReferenceId, x.FlowStepReferenceEndId)).ToList();
        }

        [Fact]
        public void A_copy_keeps_what_it_can_read_where_it_lands()
        {
            Pasted(_retry, _move).ShouldBe([(_find.Id, null)]);
            Pasted(_failure, _move).ShouldBe([(null, null)]);
            Pasted(null, _move).ShouldBe([(null, null)]);

            Pasted(_success, _tell).ShouldBe([(_find.Id, null)]);
            Pasted(_stop, _tell).ShouldBe([(null, null)]);

            Pasted(_retry, _giveUp).ShouldBe([(_retry.Id, null)]);
            Pasted(_success, _giveUp).ShouldBe([(null, null)]);
        }

        [Fact]
        public void A_copied_drag_loses_only_the_end_it_can_no_longer_read()
        {
            FlowStep again = _tree.Add(FlowStepTypeEnum.SEARCH_IMAGE, "Find it again", _success);
            FlowStep foundAgain = _tree.Success(again);
            FlowStep there = _tree.Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag there", foundAgain);
            (there.FlowStepReferenceId, there.FlowStepReferenceEndId) = (_find.Id, again.Id);
            FlowStep back = _tree.Add(FlowStepTypeEnum.CURSOR_DRAG, "Drag back", foundAgain);
            (back.FlowStepReferenceId, back.FlowStepReferenceEndId) = (again.Id, _find.Id);

            Pasted(foundAgain, there).ShouldBe([(_find.Id, again.Id)]);
            Pasted(_success, there).ShouldBe([(_find.Id, null)]);
            Pasted(_success, back).ShouldBe([(null, _find.Id)]);
            Pasted(_stop, back).ShouldBe([(null, null)]);
        }

        // It reads from where the copy is, whatever the steps it was copied from sit under.
        [Fact]
        public void A_step_inside_the_copy_reads_from_where_the_copy_lands()
        {
            FlowStep look = _tree.Add(FlowStepTypeEnum.LOOP, "Look");
            FlowStep inner = _tree.Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Move there", look);
            inner.FlowStepReferenceId = _find.Id;

            Pasted(_success, look, inner).ShouldBe([(null, null), (_find.Id, null)]);
            Pasted(_stop, look, inner).ShouldBe([(null, null), (null, null)]);
        }

        // ================================================================
        // The order
        // ================================================================

        // The rows come in any order, with the gap a deleted step leaves.
        private static List<FlowStep> Siblings()
        {
            return
            [
                new FlowStep { Id = 3, Name = "C", OrderNumber = 7 },
                new FlowStep { Id = 1, Name = "A", OrderNumber = 2 },
                new FlowStep { Id = 2, Name = "B", OrderNumber = 4 },
            ];
        }

        private static string OrderOf(IEnumerable<FlowStep> steps)
        {
            return string.Join(" ", steps.OrderBy(x => x.OrderNumber).Select(x => $"{x.OrderNumber}{x.Name}"));
        }

        [Theory]
        [InlineData(-1, "0X 1A 2B 3C")]
        [InlineData(0, "0X 1A 2B 3C")]
        [InlineData(1, "0A 1X 2B 3C")]
        [InlineData(3, "0A 1B 2C 3X")]
        [InlineData(99, "0A 1B 2C 3X")]
        public void The_moved_step_is_inserted_at_its_index_and_the_siblings_renumbered(int index, string order)
        {
            List<FlowStep> siblings = Siblings();
            FlowStep moved = new FlowStep { Id = 9, Name = "X", OrderNumber = 3 };

            TreeStepMoveHelper.ApplyOrder(siblings, moved, index);

            OrderOf([.. siblings, moved]).ShouldBe(order);
        }

        [Theory]
        [InlineData(0, "0B 1A 2C")]
        [InlineData(1, "0A 1B 2C")]
        [InlineData(2, "0A 1C 2B")]
        public void A_step_moved_within_its_own_siblings_is_not_counted_twice(int index, string order)
        {
            List<FlowStep> siblings = Siblings();

            TreeStepMoveHelper.ApplyOrder(siblings, siblings.Single(x => x.Name == "B"), index);

            OrderOf(siblings).ShouldBe(order);
        }

        [Fact]
        public void The_siblings_a_step_left_are_only_renumbered()
        {
            List<FlowStep> siblings = Siblings();

            TreeStepMoveHelper.ApplyOrder(siblings, moved: null, targetIndex: 0);

            OrderOf(siblings).ShouldBe("0A 1B 2C");
        }

        // ================================================================
        // Depth
        // ================================================================

        // .NET cannot catch a stack overflow, so the backend would close instead. On a small stack a
        // walk that calls itself for each level ends long before the bottom.
        [Fact]
        public void A_step_moves_out_from_under_ten_thousand_others()
        {
            const int DEPTH = 10_000;
            const int STACK_SIZE = 256 * 1024;

            FlowStep parent = _success;
            for (int level = 1; level <= DEPTH; level++)
                parent = _tree.Add(FlowStepTypeEnum.LOOP, "Loop " + level, parent);

            FlowStep deepest = _tree.Add(FlowStepTypeEnum.CURSOR_RELOCATE, "Deepest", parent);
            deepest.FlowStepReferenceId = _find.Id;

            string? refused = null;
            List<FlowStepBrokenReferenceDto> broken = [];
            List<(int? Start, int? End)> pasted = [];
            Thread thread = new Thread(() =>
            {
                refused = Validate(_find.Id, parent.Id);
                broken = Broken(deepest, null);
                pasted = Pasted(parent, deepest);
            }, STACK_SIZE);
            thread.Start();
            thread.Join();

            refused.ShouldBe("A step cannot be dropped inside one of its own children.");
            broken.ShouldBeEquivalentTo(new List<FlowStepBrokenReferenceDto> { Reference(deepest, _find) });
            pasted.ShouldBe([(_find.Id, null)]);
        }
    }
}
