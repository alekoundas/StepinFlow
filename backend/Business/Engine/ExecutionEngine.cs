using System.Diagnostics.CodeAnalysis;
using System.Drawing;

using Business.Engine.FlowWalker;
using Business.Engine.History;
using Business.Engine.Memory;
using Business.Engine.Workers;
using Core.Ports;
using Core.Enums;
using Core.Helpers;
using Core.Models.Database;
using Core.Models.Dtos;

using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Business.Engine
{
    /// <summary>
    /// Executes a flow.
    ///
    /// A singleton holding the one execution that is allowed to be going. A second start is refused.
    ///
    /// What each step does belongs to a worker and what executes next belongs to the walker, so the
    /// only thing in here is the walking, the pause gate and cancellation.
    /// </summary>
    [SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
        Justification = "The source is never timed and never holds a registration - the one token linked to it is disposed by the using that made it - and the semaphore never builds its wait handle, because nothing asks for AvailableWaitHandle, so there is nothing for Dispose to release. Owning a disposable field is not owning a resource. Making the engine IDisposable put Stop in a race with Reset over a source it could then cancel after disposal: 25 lines of guarding around a no-op.")]
    public sealed class ExecutionEngine : IExecutionEngine
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly IStepWorkerFactory _workerFactory;
        private readonly IEngineMemory _memory;
        private readonly IExecutionHistoryService _history;
        private readonly IIpcBroadcastService _broadcastService;
        private readonly IInputSimulatorService _inputSimulatorService;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<ExecutionEngine> _logger;
        private EngineFlowWalker _walker = null!;


        // Every change of state goes through it. Two starts arriving together would otherwise both
        // get past the check - two walks, one mouse - and a command landing as an execution ends
        // could write over FINISHED and leave the engine claimed until the app restarts.
        private readonly Lock _lockObj = new Lock();
        private CancellationTokenSource _cancellation = new CancellationTokenSource();
        private Task _completion = Task.CompletedTask;


        private int? _debuggerStepOverDepth;// Set while stepping over, so the walk goes on until it is back at or above this depth
        private readonly SemaphoreSlim _debuggerWake = new SemaphoreSlim(0);// Released by Continue, Step Into and Step Over, waited on by a parked walk

        // Written by whichever thread the IPC call arrives on, read by the walk. Volatile rather
        // than locked: the pause gate reads them each time it wakes and must see the write that woke it.
        private volatile bool _debuggerSignalNextStep;// Step into and step over stay paused but let one step through
        private volatile EngineStateEnum _state = EngineStateEnum.FINISHED;
        private HashSet<int> _debuggerBreakpoints = new HashSet<int>();
        private int _currentDepth;
        private int? _currentStepId;
        private volatile int _stepCount;// Counted as it goes, so a stopped or errored execution still says how many steps it executed

        public ExecutionEngine(
            IDbContextFactory<AppDbContext> dbContextFactory,
            IStepWorkerFactory workerFactory,
            IEngineMemory memory,
            IExecutionHistoryService history,
            IIpcBroadcastService broadcastService,
            IInputSimulatorService inputSimulatorService,
            TimeProvider timeProvider,
            ILogger<ExecutionEngine> logger)
        {
            _dbContextFactory = dbContextFactory;
            _workerFactory = workerFactory;
            _memory = memory;
            _history = history;
            _broadcastService = broadcastService;
            _inputSimulatorService = inputSimulatorService;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        public int FlowId { get; private set; }
        public int ExecutionId { get; private set; }
        public bool IsExecuting
        {
            get { return State != EngineStateEnum.FINISHED; }
        }
        public EngineStateEnum State
        {
            get { return _state; }
            private set { _state = value; }
        }

        /// <summary>The steps the current execution, or the last one, has executed so far.</summary>
        public int StepCount
        {
            get { return _stepCount; }
        }

        /// <summary>
        /// The current execution, or the last one. Done once its history is written and its end is
        /// broadcast.
        /// </summary>
        public Task Completion
        {
            get { return _completion; }
        }


        // ================================================================
        // Public methods
        // ================================================================

        [SuppressMessage("Reliability", "CA2016:Forward the CancellationToken parameter to methods that take one",
            Justification = "The walk outlives this call. ct is honoured inside through the linked source; handing it to Task.Run as well would let an already cancelled token stop the delegate before it starts, so nothing writes the history and the execution stays RUNNING.")]
        public async Task<int> StartAsync(ExecutionStartDto dto, CancellationToken ct)
        {
            CancellationToken executionToken;
            lock (_lockObj)
            {
                if (IsExecuting)
                    throw new InvalidOperationException("A flow is already executing. Stop it first - two flows cannot share the mouse.");

                // The last one has let go but its end is still on the way to the page, which would
                // take it for this one's.
                if (!_completion.IsCompleted)
                    throw new InvalidOperationException("The last execution is still finishing. Try again in a moment.");

                Reset(dto);
                executionToken = _cancellation.Token;
            }

            ExecutionStatusEnum status = ExecutionStatusEnum.COMPLETED;
            string error = string.Empty;
            int? errorStepId = null;

            // Load. The engine is claimed already, and a throw from here would leave it claimed for
            // good - every later start refused - so it lets go before passing the exception on.
            bool isQaTest;
            try
            {
                await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

                isQaTest = await dbContext.Flows.Where(x => x.Id == dto.FlowId).Select(x => x.IsQaTest).FirstOrDefaultAsync(ct);
                Dictionary<int, FlowStep> stepsById = await LoadReachableStepsAsync(dbContext, dto.FlowId, ct);
                Dictionary<string, string> inputValues = await LoadInputValuesAsync(dbContext, dto.FlowId, stepsById, ct);
                _memory.Reset(stepsById, inputValues, dto.HistoryLevel == ExecutionHistoryLevelEnum.STEPS_AND_IMAGES);
                ExecutionId = await _history.StartAsync(dto, ct); // History creates the Execution db row.
            }
            catch
            {
                LetGo();
                throw;
            }

            _walker = new EngineFlowWalker(_memory);
            int executionId = ExecutionId;

            // Not awaited: the caller gets the execution's id while the walk goes on. Kept so shutdown
            // and the tests can wait for the history to be written. Assigned under the lock, so the
            // walk cannot let go before a start can see it is still finishing.
            lock (_lockObj)
            {
                _completion = Task.Run(async () =>
                {
                    try
                    {
                        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(ct, executionToken);
                        WalkOutcome outcome = await WalkAsync(isQaTest, linked.Token);

                        status = outcome.Status;
                        error = outcome.Reason;
                    }
                    catch (OperationCanceledException)  // Cancellation is how an execution is stopped, not a fault.
                    {
                        status = ExecutionStatusEnum.STOPPED;
                    }
                    catch (Exception ex)
                    {
                        status = ExecutionStatusEnum.ERRORED;
                        error = ex.Message;
                        errorStepId = _currentStepId;

                        _logger.LogWarning(ex, "Execution {ExecutionId} stopped at step {FlowStepId}.", executionId, _currentStepId);
                    }

                    // A step can leave a key or a mouse button down - a Hold whose Release never came,
                    // because the flow failed or was stopped between them. Nothing stays held on the
                    // machine once the execution is over.
                    try
                    {
                        _inputSimulatorService.ReleaseHeld();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Execution {ExecutionId} could not let go of what it held.", executionId);
                    }

                    try
                    {
                        await FinishAsync(executionId, status, error, errorStepId, _stepCount);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Execution {ExecutionId} could not be closed off.", executionId);
                        LetGo();
                    }
                });
            }

            return executionId;
        }

        public bool Stop()
        {
            CancellationTokenSource cancellation;
            int executionId;
            lock (_lockObj)
            {
                if (State == EngineStateEnum.FINISHED || State == EngineStateEnum.STOPPING)
                    return false;

                State = EngineStateEnum.STOPPING;
                cancellation = _cancellation;
                executionId = ExecutionId;
            }

            // A parked walk waits on the wake with this token, so cancelling is what ends the wait.
            cancellation.Cancel();

            // Said now, from the key as from the button: writing the history can take a moment.
            _ = BroadcastAsync(ExecutionEventDto.Stopping(executionId));
            return true;
        }

        public bool Pause()
        {
            lock (_lockObj)
            {
                if (State != EngineStateEnum.EXECUTING)
                    return false;

                State = EngineStateEnum.PAUSED;
                return true;
            }
        }

        public bool Continue()
        {
            lock (_lockObj)
            {
                if (State != EngineStateEnum.PAUSED)
                    return false;

                _debuggerStepOverDepth = null;
                State = EngineStateEnum.EXECUTING;
            }

            _debuggerWake.Release();
            return true;
        }

        public bool StepInto()
        {
            lock (_lockObj)
            {
                if (State != EngineStateEnum.PAUSED)
                    return false;

                _debuggerStepOverDepth = null;
                _debuggerSignalNextStep = true;
            }

            _debuggerWake.Release();
            return true;
        }

        public bool StepOver()
        {
            lock (_lockObj)
            {
                if (State != EngineStateEnum.PAUSED)
                    return false;

                _debuggerStepOverDepth = _currentDepth;
                _debuggerSignalNextStep = true;
            }

            _debuggerWake.Release();
            return true;
        }

        public void SetBreakpoints(IEnumerable<int> flowStepIds)
        {
            _debuggerBreakpoints = flowStepIds.ToHashSet();
        }

        /// <summary>Whether the execution going now started from that flow, or calls it as a sub-flow.</summary>
        public bool IsExecutingFlow(int flowId)
        {
            if (!IsExecuting)
                return false;

            return FlowId == flowId || _memory.StepsById.Values.Any(x => x.RootId == flowId);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Reset(ExecutionStartDto dto)
        {
            State = EngineStateEnum.EXECUTING;
            FlowId = dto.FlowId;
            ExecutionId = 0;

            _debuggerStepOverDepth = null;
            _currentDepth = 0;
            _currentStepId = null;
            _stepCount = 0;

            _debuggerSignalNextStep = false;
            _debuggerBreakpoints = dto.Breakpoints.ToHashSet();

            // A cancelled source stays cancelled, so the last execution's cannot be reused. Dropped
            // rather than disposed - see the suppression on the class.
            _cancellation = new CancellationTokenSource();
        }

        // FINISHED goes in under the lock the commands take, so none of them can write over it.
        private void LetGo()
        {
            lock (_lockObj)
            {
                State = EngineStateEnum.FINISHED;
            }
        }


        /// <summary>
        /// Every step of the flow and of every sub-flow it can reach, in one pass. RootId is what
        /// makes that a handful of queries instead of one per descent.
        /// </summary>
        private static async Task<Dictionary<int, FlowStep>> LoadReachableStepsAsync(AppDbContext dbContext, int flowId, CancellationToken ct)
        {
            Dictionary<int, FlowStep> stepsById = new Dictionary<int, FlowStep>();
            HashSet<int> loadedFlowIds = new HashSet<int>();
            Queue<int> pending = new Queue<int>();

            pending.Enqueue(flowId);

            while (pending.Count > 0)
            {
                int currentFlowId = pending.Dequeue();
                if (!loadedFlowIds.Add(currentFlowId))
                    continue;

                List<FlowStep> steps = await dbContext.FlowSteps
                    .AsNoTracking()
                    .Include(x => x.FlowStepTemplates).ThenInclude(x => x.FlowTemplate)
                    .Include(x => x.FlowArea)
                    .Where(x => x.RootId == currentFlowId)
                    .ToListAsync(ct);

                // A disabled step is not there, and neither is the sub-flow it would have called.
                foreach (FlowStep step in TreeStepHelper.WithoutDisabled(steps))
                {
                    stepsById[step.Id] = step;

                    if (step.SubFlowId != null)
                        pending.Enqueue(step.SubFlowId.Value);
                }
            }

            return stepsById;
        }

        // The value of every input the reached flows have, a secret's from the database. The flow
        // started comes first, so its value wins over a sub-flow's input of the same name. An empty
        // value is none, and the step that types it says so.
        private static async Task<Dictionary<string, string>> LoadInputValuesAsync(AppDbContext dbContext, int flowId, IReadOnlyDictionary<int, FlowStep> stepsById, CancellationToken ct)
        {
            HashSet<int> flowIds = stepsById.Values.Select(x => x.RootId).ToHashSet();
            flowIds.Add(flowId);

            List<FlowInput> inputs = await dbContext.FlowInputs
                .AsNoTracking()
                .Where(x => flowIds.Contains(x.FlowId))
                .ToListAsync(ct);

            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (FlowInput input in inputs.OrderBy(x => x.FlowId == flowId ? 0 : 1))
            {
                string value = input.DefaultValue;
                if (input.IsSecret)
                    value = input.SecretValue;

                if (value.Length > 0)
                    values.TryAdd(input.Name.Trim(), value);
            }

            return values;
        }


        private async Task<WalkOutcome> WalkAsync(bool isQaTest, CancellationToken ct)
        {
            FlowStep? step = _walker.Start(FlowId);
            WalkOutcome? verdict = null;

            while (step != null)
            {
                ct.ThrowIfCancellationRequested();

                _currentDepth = _walker.Depth;
                _currentStepId = step.Id;
                int? matchIndex = _walker.MatchIndex;

                await DebugWaitAsync(step, ct);
                ct.ThrowIfCancellationRequested();

                ExecutionStep result = await ExecuteAsync(step, matchIndex, ct);
                _stepCount++;

                // The one step that ends an execution on purpose, and says how it ended. It does
                // not stop the walk - the walker drops everything pending and pushes this step's
                // children, so the cleanup written under it still executes. The verdict is latched
                // because that cleanup must not be able to change what the flow already said.
                if (step.FlowStepType == FlowStepTypeEnum.END_EXECUTION && verdict == null)
                {
                    verdict = new WalkOutcome(
                        step.EndExecutionAsSuccess ? ExecutionStatusEnum.COMPLETED : ExecutionStatusEnum.FAILED,
                        step.Message);
                }

                step = _walker.Next(step, result);
            }

            // Nobody said how it went. An automation that reached its end did what it was written to
            // do; a QA test whose checks all failed would look the same, so it has to say.
            if (verdict == null && isQaTest)
                return new WalkOutcome(ExecutionStatusEnum.INCONCLUSIVE, string.Empty);

            if (verdict == null)
                return new WalkOutcome(ExecutionStatusEnum.COMPLETED, string.Empty);

            return verdict;
        }

        // A FIND_ALL search's later hits are served rather than searched for: the walker hands the
        // search back with the hit that is due.
        private async Task<ExecutionStep> ExecuteAsync(FlowStep step, int? matchIndex, CancellationToken ct)
        {
            DateTime startedOn = _timeProvider.GetUtcNow().UtcDateTime;
            long startedAt = _timeProvider.GetTimestamp();
            await BroadcastAsync(ExecutionEventDto.Started(ExecutionId, step));

            ExecutionStep executionStep;
            if (matchIndex == null)
                executionStep = await _workerFactory.GetWorker(step.FlowStepType).ExecuteAsync(step, _memory, ct);
            else
                executionStep = HitOf(step, matchIndex.Value);

            // A worker reports what happened; where it happened in the execution is not its business.
            executionStep.StartedOn = startedOn;
            executionStep.DurationMilliseconds = (int)_timeProvider.GetElapsedTime(startedAt).TotalMilliseconds;

            _walker.PlaceInExecution(executionStep, step);

            _memory.RecordExecutionStep(step.Id, executionStep);
            await _history.RecordAsync(executionStep);
            await BroadcastAsync(ExecutionEventDto.Finished(ExecutionId, executionStep));

            return executionStep;
        }

        // Every hit came off the one screenshot the search took, so they share it.
        private ExecutionStep HitOf(FlowStep step, int matchIndex)
        {
            IReadOnlyList<Point>? matches = _memory.GetMatchesFrom(step.Id);
            if (matches == null || matchIndex >= matches.Count)
                throw new InvalidOperationException($"\"{step.Name}\" has no hit {matchIndex + 1} to serve.");

            ExecutionStep hit = ExecutionStep.Success(matches[matchIndex]);
            hit.MatchIndex = matchIndex;
            hit.MatchCount = matches.Count;
            hit.Screenshot = _memory.GetExecutionStepFrom(step.Id)?.Screenshot;

            return hit;
        }

        /// <summary>
        /// Parks before a step when the execution is paused, on a breakpoint, or back at the depth a
        /// step over started from.
        /// </summary>
        private async Task DebugWaitAsync(FlowStep step, CancellationToken ct)
        {
            // A breakpoint wins over a step over. Landing on one inside the subtree being stepped
            // past abandons the step and parks here, which is what every debugger does.
            if (_debuggerBreakpoints.Contains(step.Id))
            {
                lock (_lockObj)
                {
                    if (State == EngineStateEnum.EXECUTING)
                        State = EngineStateEnum.PAUSED;
                }

                _debuggerStepOverDepth = null;
            }

            // Still inside the subtree being stepped past, so keep going without parking.
            if (_debuggerStepOverDepth != null && _currentDepth > _debuggerStepOverDepth.Value)
                return;

            _debuggerStepOverDepth = null;

            if (State != EngineStateEnum.PAUSED)
                return;

            // Cleared before parking, wakes and all, so a press that landed while a slow step was
            // still executing cannot skip this stop. One arriving from here on is kept and moves the
            // walk along.
            _debuggerSignalNextStep = false;
            while (_debuggerWake.Wait(0, ct))
            {
            }

            await _history.FlushAsync();
            await BroadcastAsync(ExecutionEventDto.Paused(ExecutionId, step));

            // Woken by Continue, Step Into or Step Over, and ended by Stop cancelling.
            while (State == EngineStateEnum.PAUSED && !_debuggerSignalNextStep)
                await _debuggerWake.WaitAsync(ct);
        }

        // The history first, then the engine lets go, then the page hears. A start let in before the
        // history was written would reset it under the execution still closing.
        private async Task FinishAsync(int executionId, ExecutionStatusEnum status, string error, int? errorStepId, int stepCount)
        {
            await _history.CompleteAsync(status, error, errorStepId, stepCount);
            LetGo();
            await BroadcastAsync(ExecutionEventDto.Ended(executionId, status, error));
        }

        private async Task BroadcastAsync(ExecutionEventDto payload)
        {
            await _broadcastService.SendAsync(BroadcastTypeEnum.EXECUTION_EVENT, payload);
        }


        // ================================================================
        // Private types
        // ================================================================

        // How the walk ended, when it reached its end.
        private sealed record WalkOutcome(ExecutionStatusEnum Status, string Reason);
    }
}
