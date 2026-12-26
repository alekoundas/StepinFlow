using System.Drawing;

using Business.Engine.Memory;
using Core.Enums;
using Core.Helpers;
using Core.Models.Database;

namespace Business.Engine.FlowWalker
{
    /// <summary>
    /// Decides what executes next.
    ///
    /// A stack holds the steps waiting to execute:
    /// 1) the top of the stack is the next step to execute.
    /// 2) the execution ends when the stack is empty.
    /// 3) if the current step has a sibling, the sibling goes on the stack.
    /// 4) if it also has children, the sibling goes on first and then the first child, so the child
    ///    and everything under it execute next and the walk goes on with the sibling afterwards.
    ///
    /// Loops need nothing special either: a loop's next sibling is itself, so executing it again
    /// pushes its children again. A FIND_ALL search comes back the same way, once for each hit after
    /// the first, and MatchIndex says which hit is due: the engine serves it instead of searching again.
    /// </summary>
    internal sealed class EngineFlowWalker
    {
        private const int MAX_SUB_FLOW_DEPTH = 50;// A flow calling a flow calling a flow - count

        private readonly IEngineMemory _memory;
        private readonly Stack<PendingStep> _executionStack = new Stack<PendingStep>();
        private readonly Dictionary<int, int> _loopPasses = new Dictionary<int, int>();                   // How many times each loop has come round, keyed by the LOOP step
        private readonly Dictionary<int, PendingMatches> _pendingMatches = new Dictionary<int, PendingMatches>();// Which hit a FIND_ALL search is on, keyed by the search step
        private readonly Dictionary<int, int> _depthByStepId = new Dictionary<int, int>();                // Where each recorded result sits, so leaving a subtree can drop it
        private readonly Dictionary<int, ExecutionStep> _stepByDepth = new Dictionary<int, ExecutionStep>();// The steps on the path being walked, so a child can point at its parent

        private int _subFlowDepth;
        private int _executionStepSequence;

        public EngineFlowWalker(IEngineMemory memory)
        {
            _memory = memory;
        }

        public int Depth { get; private set; }

        /// <summary>
        /// The FIND_ALL hit the step just handed out is to serve, or null when the step is to be
        /// executed. A search inside a loop is executed again on the next pass, so the step alone
        /// cannot say which.
        /// </summary>
        public int? MatchIndex { get; private set; }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>
        /// Fills in everything a worker's result cannot know: which step it was, and where that sits
        /// in the execution. The walk is the only thing that knows the second part.
        /// </summary>
        public void PlaceInExecution(ExecutionStep executionStep, FlowStep flowStep)
        {
            executionStep.FlowStepId = flowStep.Id;
            executionStep.Name = flowStep.Name;
            executionStep.FlowStepType = flowStep.FlowStepType;
            executionStep.Depth = Depth;
            executionStep.Sequence = _executionStepSequence++;

            if (flowStep.FlowStepType == FlowStepTypeEnum.LOOP)
                executionStep.LoopPass = _loopPasses.GetValueOrDefault(flowStep.Id);

            // The step above on this path. Not a foreign key, but it keeps the tree.
            if (Depth > 0 && _stepByDepth.TryGetValue(Depth - 1, out ExecutionStep? parent))
                executionStep.ParentSequence = parent.Sequence;

            _stepByDepth[Depth] = executionStep;
        }

        /// <summary>The nearest step above that failed: the walk is in its Failure branch. Null when it is in none.</summary>
        public int? FailedStepAbove()
        {
            for (int depth = Depth - 1; depth >= 0; depth--)
            {
                if (_stepByDepth[depth].Outcome == StepOutcomeEnum.FAILURE)
                    return _stepByDepth[depth].FlowStepId;
            }

            return null;
        }

        public FlowStep? Start(int flowId)
        {
            FlowStep? first = FirstChildOfFlow(flowId);
            if (first == null)
                return null;

            _executionStack.Push(new PendingStep(first, 0, 0));
            return Pop();
        }

        public FlowStep? Next(FlowStep step, ExecutionStep result)
        {
            // End Execution abandons everything still pending, and the stack holds a sibling for
            // every level walked down to get here. Its own children are the cleanup, so they execute
            // against an empty stack and the walk ends when they do.
            if (step.FlowStepType == FlowStepTypeEnum.END_EXECUTION)
                _executionStack.Clear();
            else
                PushContinuation(step, result); // Siblings, loops, hits, or past what a Break leaves

            PushChild(step, result);            // Pushed last, so it executes first

            return Pop();
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void PushContinuation(FlowStep step, ExecutionStep result)
        {
            if (step.FlowStepType == FlowStepTypeEnum.BREAK && BreakOutOf(step))
                return;

            if (step.FlowStepType == FlowStepTypeEnum.LOOP && HasAnotherLoop(step)) // The loop again, for its next pass
            {
                _executionStack.Push(new PendingStep(step, Depth, _subFlowDepth));
                return;
            }

            // A hit just served: the search comes back for the next one, or the walk moves past it.
            if (MatchIndex != null)
            {
                if (_pendingMatches[step.Id].HasMoreMatches)
                {
                    _executionStack.Push(new PendingStep(step, Depth, _subFlowDepth, IsMatchRepeat: true));
                    return;
                }

                _pendingMatches.Remove(step.Id);
            }
            else if (OpenPendingMatches(step, result))
            {
                _executionStack.Push(new PendingStep(step, Depth, _subFlowDepth, IsMatchRepeat: true));
                return;
            }

            FlowStep? sibling = NextSiblingOf(step);
            if (sibling != null)
                _executionStack.Push(new PendingStep(sibling, Depth, _subFlowDepth));
        }

        private void PushChild(FlowStep step, ExecutionStep result)
        {
            if (step.FlowStepType == FlowStepTypeEnum.SUB_FLOW)
            {
                PushSubFlow(step);
                return;
            }

            FlowStep? first = FirstChildOf(step, result);
            if (first != null)
                _executionStack.Push(new PendingStep(first, Depth + 1, _subFlowDepth));
        }

        // Leaves the step a Break names as if it had just finished with nothing left inside it: what
        // is pending inside it is dropped, a loop does no more passes and a search serves no more
        // hits. False when it names nothing it sits inside, and the walk carries on past it.
        private bool BreakOutOf(FlowStep step)
        {
            if (step.FlowStepReferenceId == null)
                return false;

            FlowStep? target = Step(step.FlowStepReferenceId.Value);
            if (target == null)
                return false;

            int? targetDepth = DepthOf(target, step);
            if (targetDepth == null)
                return false;

            // Everything pending inside it sits deeper than it does.
            while (_executionStack.Count > 0 && _executionStack.Peek().Depth > targetDepth.Value)
                Abandon(_executionStack.Pop());

            // Its own continuation is itself again when another pass or hit was due. That stops here,
            // and the walk goes on to what follows it.
            if (_executionStack.Count > 0 && _executionStack.Peek().Depth == targetDepth.Value && _executionStack.Peek().Step.Id == target.Id)
            {
                PendingStep again = _executionStack.Pop();
                Abandon(again);

                FlowStep? sibling = NextSiblingOf(target);
                if (sibling != null)
                    _executionStack.Push(new PendingStep(sibling, again.Depth, again.SubFlowDepth));
            }

            _loopPasses.Remove(target.Id);
            _pendingMatches.Remove(target.Id);

            return true;
        }

        // How deep a step it sits inside executed: one level up per step, except the Success and
        // Failure rows, which never execute at a depth of their own.
        private int? DepthOf(FlowStep ancestor, FlowStep step)
        {
            int depth = Depth;
            FlowStep current = step;

            while (current.ParentFlowStepId != null)
            {
                FlowStep? parent = Step(current.ParentFlowStepId.Value);
                if (parent == null)
                    return null;

                if (!TreeStepHelper.IsBranchChild(parent.FlowStepType))
                    depth--;

                if (parent.Id == ancestor.Id)
                    return depth;

                current = parent;
            }

            return null;
        }

        // A loop or a search left part way through starts over the next time the walk reaches it.
        private void Abandon(PendingStep pending)
        {
            _loopPasses.Remove(pending.Step.Id);
            _pendingMatches.Remove(pending.Step.Id);
        }

        private void PushSubFlow(FlowStep step)
        {
            if (step.SubFlowId == null)
                return;

            // A flow may call itself, and two may call each other - that was deliberate. A stack is
            // not a loop though: it grows, so it needs a ceiling.
            if (_subFlowDepth >= MAX_SUB_FLOW_DEPTH)
                throw new InvalidOperationException($"Sub-flows are nested more than {MAX_SUB_FLOW_DEPTH} deep at \"{step.Name}\". A flow is probably calling itself with no way out.");

            FlowStep? first = FirstChildOfFlow(step.SubFlowId.Value);
            if (first == null)
                return;

            _executionStack.Push(new PendingStep(first, Depth + 1, _subFlowDepth + 1));
        }

        private FlowStep? Pop()
        {
            if (_executionStack.Count == 0)
                return null;

            PendingStep pending = _executionStack.Pop();
            Depth = pending.Depth;
            _subFlowDepth = pending.SubFlowDepth;

            // A search come back round serves its next hit. What it recorded at its depth stays:
            // the hit needs the search's matches and screenshot.
            if (pending.IsMatchRepeat)
            {
                PendingMatches matches = _pendingMatches[pending.Step.Id].Advance();
                _pendingMatches[pending.Step.Id] = matches;
                MatchIndex = matches.Index;

                return pending.Step;
            }

            MatchIndex = null;

            // Forget first: what sat at this depth or deeper was a sibling's subtree, or this step's
            // own result from the last time round.
            ForgetFrom(pending.Depth);
            _depthByStepId[pending.Step.Id] = pending.Depth;

            return pending.Step;
        }

        // Starts working through a FIND_ALL search's hits. A search that actually executed always
        // starts a fresh set: anything left over describes a screenshot that is now stale.
        private bool OpenPendingMatches(FlowStep step, ExecutionStep result)
        {
            if (step.SearchMode != SearchModeEnum.FIND_ALL || result.Outcome != StepOutcomeEnum.SUCCESS)
                return false;

            IReadOnlyList<Point>? matches = _memory.GetMatchesFrom(step.Id);
            if (matches == null || matches.Count < 2)
                return false;

            _pendingMatches[step.Id] = new PendingMatches(0, matches.Count);
            return true;
        }

        private bool HasAnotherLoop(FlowStep loop)
        {
            int passes = _loopPasses.GetValueOrDefault(loop.Id) + 1;
            _loopPasses[loop.Id] = passes;

            // Infinite is a feature!
            if (loop.IsLoopInfinite || passes < loop.LoopCount)
                return true;

            _loopPasses.Remove(loop.Id);
            return false;
        }

        // A result can only be read by a step below the one that produced it, so anything recorded
        // at this depth or deeper belongs to a subtree the walk has left.
        private void ForgetFrom(int depth)
        {
            List<int> gone = _depthByStepId
                .Where(x => x.Value >= depth)
                .Select(x => x.Key)
                .ToList();

            foreach (int flowStepId in gone)
            {
                _depthByStepId.Remove(flowStepId);
                _pendingMatches.Remove(flowStepId);
                _memory.ForgetExecutionStep(flowStepId);
            }
        }

        private FlowStep? Step(int id)
        {
            _memory.StepsById.TryGetValue(id, out FlowStep? step);
            return step;
        }

        private FlowStep? FirstChildOf(FlowStep step, ExecutionStep result)
        {
            if (!TreeStepHelper.HasBranchChildren(step.FlowStepType))
                return ChildrenOf(step.Id).FirstOrDefault();

            // The first child of the branch the result picks.
            FlowStepTypeEnum wanted;
            if (result.Outcome == StepOutcomeEnum.SUCCESS)
                wanted = FlowStepTypeEnum.SUCCESS;
            else
                wanted = FlowStepTypeEnum.FAILURE;

            FlowStep? branch = ChildrenOf(step.Id).FirstOrDefault(x => x.FlowStepType == wanted);
            if (branch == null)
                return null;

            return ChildrenOf(branch.Id).FirstOrDefault();
        }

        private FlowStep? FirstChildOfFlow(int flowId)
        {
            return _memory.StepsById.Values
                .Where(x => x.ParentFlowStepId == null && x.FlowId == flowId)
                .OrderBy(x => x.OrderNumber)
                .FirstOrDefault();
        }

        private IEnumerable<FlowStep> ChildrenOf(int parentStepId)
        {
            return _memory.StepsById.Values
                .Where(x => x.ParentFlowStepId == parentStepId)
                .OrderBy(x => x.OrderNumber);
        }

        private FlowStep? NextSiblingOf(FlowStep step)
        {
            IEnumerable<FlowStep> siblings;
            if (step.ParentFlowStepId == null)
                siblings = _memory.StepsById.Values
                    .Where(x => x.ParentFlowStepId == null && x.FlowId == step.FlowId)
                    .OrderBy(x => x.OrderNumber);
            else
                siblings = ChildrenOf(step.ParentFlowStepId.Value);

            return siblings.FirstOrDefault(x => x.OrderNumber > step.OrderNumber);
        }


        // ================================================================
        // Private types
        // ================================================================

        // A step waiting to execute, and where it sits. Depth is what tells a step over when to stop.
        // A match repeat is a search come back for its next hit, which is served, not searched for.
        private sealed record PendingStep(FlowStep Step, int Depth, int SubFlowDepth, bool IsMatchRepeat = false);

        // Which hit of how many a FIND_ALL search is on.
        private sealed record PendingMatches(int Index, int Count)
        {
            public bool HasMoreMatches
            {
                get { return Index + 1 < Count; }
            }

            public PendingMatches Advance()
            {
                return new PendingMatches(Index + 1, Count);
            }
        }
    }
}
