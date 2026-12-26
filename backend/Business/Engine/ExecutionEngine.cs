using Business.Engine.FlowWalker;
using Business.Engine.History;
using Business.Engine.Memory;
using Business.Engine.Workers;
using Business.Input;
using Core.Enums;
using Core.Helpers;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Ports;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;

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
    internal sealed class ExecutionEngine : IExecutionEngine
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly IStepWorkerFactory _workerFactory;
        private readonly IEngineMemory _memory;
        private readonly IExecutionHistoryService _history;
        private readonly IIpcBroadcastService _broadcastService;
        private readonly IMouseService _mouseService;
        private readonly IKeyboardService _keyboardService;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<ExecutionEngine> _logger;
        private EngineFlowWalker _walker = null!;


        // Thread safe. Every change of state goes through it. 
        private readonly Lock _lockObj = new Lock();
        private CancellationTokenSource _cancellation = new CancellationTokenSource();
        private Task _completion = Task.CompletedTask;


        private int? _debuggerStepOverDepth;// Set while stepping over, so the walk goes on until it is back at or above this depth
        private readonly SemaphoreSlim _debuggerWake = new SemaphoreSlim(0);// Released by Continue, Step Into and Step Over, waited on by a parked walk

        // Volatile ensures all threads see the latest value immediately(no stale cache).
        private volatile bool _debuggerSignalNextStep;// Step into and step over stay paused but let one step through
        private volatile EngineStateEnum _state = EngineStateEnum.FINISHED;
        private volatile int _stepCount;// Counted as it goes, so a stopped or errored execution still says how many steps it executed


        private HashSet<int> _debuggerBreakpoints = new HashSet<int>();
        private List<string> _secrets = new List<string>();// The longest first, since one can stand inside another
        private int _flowId;
        private int _executionId;
        private int _currentDepth;
        private int? _currentStepId;

        public ExecutionEngine(
            IDbContextFactory<AppDbContext> dbContextFactory,
            IStepWorkerFactory workerFactory,
            IEngineMemory memory,
            IExecutionHistoryService history,
            IIpcBroadcastService broadcastService,
            IMouseService mouseService,
            IKeyboardService keyboardService,
            TimeProvider timeProvider,
            ILogger<ExecutionEngine> logger)
        {
            _dbContextFactory = dbContextFactory;
            _workerFactory = workerFactory;
            _memory = memory;
            _history = history;
            _broadcastService = broadcastService;
            _mouseService = mouseService;
            _keyboardService = keyboardService;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        public bool IsExecuting
        {
            get { return _state != EngineStateEnum.FINISHED; }
        }

        /// <summary> The current execution, or the last one. Taks completes once its history is written and its end is broadcasted. </summary>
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
            // Read before the claim: the memory is reset with it, and a lock cannot wait on the database.
            bool isQaTest;
            ReachedSteps reached;
            Dictionary<string, string> stepInputs;
            List<string> secrets;
            await using (AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct))
            {
                isQaTest = await dbContext.Flows.Where(x => x.Id == dto.FlowId).Select(x => x.IsQaTest).FirstOrDefaultAsync(ct);
                reached = await LoadExecutionStepsAsync(dbContext, dto.FlowId, ct);
                stepInputs = await LoadStepInputsAsync(dbContext, reached.FlowIds, ct);
                secrets = await LoadSecretsAsync(dbContext, reached.FlowIds, ct);
            }

            CancellationToken executionToken;
            lock (_lockObj)
            {
                if (IsExecuting)
                    throw new InvalidOperationException("A flow is already executing. Stop it first - two flows cannot share the mouse.");

                // The last one has let go but its end is still on the way to the page, which would
                // take it for this one's.
                if (!_completion.IsCompleted)
                    throw new InvalidOperationException("The last execution is still finishing. Try again in a moment.");

                // After the checks, so a refused start never wipes the memory of the execution going.
                Reset(dto);
                _secrets = secrets;
                _memory.Reset(reached.StepsById, stepInputs, dto.HistoryLevel == ExecutionHistoryLevelEnum.STEPS_AND_IMAGES);
                executionToken = _cancellation.Token;
            }

            int executionId;
            try
            {
                executionId = await _history.StartAsync(dto, ct); // History creates the Execution db row.
            }
            catch
            {
                LetGo();
                throw;
            }

            _walker = new EngineFlowWalker(_memory);

            ExecutionStatusEnum status = ExecutionStatusEnum.COMPLETED;
            string error = string.Empty;
            int? errorStepId = null;

            // Not awaited: the caller gets the execution's id while the walk goes on. Kept so shutdown
            // and the tests can wait for the history to be written. Assigned under the lock, so the
            // walk cannot let go before a start can see it is still finishing.
            lock (_lockObj)
            {
                _executionId = executionId;
                _completion = Task.Run(async () =>
                {
                    try
                    {
                        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(ct, executionToken);
                        WalkOutcome outcome = await WalkAsync(isQaTest, linked.Token);

                        status = outcome.Status;
                        error = outcome.Reason;
                        errorStepId = outcome.FailedStepId;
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

                    // Release heald keys (if any).
                    // A step can leave a key or a mouse button down if the flow failed or was stopped between them.
                    try
                    {
                        _keyboardService.ReleaseHeld();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Execution {ExecutionId} could not let go of the keys it held.", executionId);
                    }

                    try
                    {
                        _mouseService.ReleaseHeld();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Execution {ExecutionId} could not let go of the mouse buttons it held.", executionId);
                    }

                    try
                    {
                        await _history.CompleteAsync(status, error, errorStepId, _stepCount);
                        LetGo();
                        await BroadcastAsync(ExecutionEventDto.Ended(executionId, status, error, errorStepId));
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

        /// <summary> Set the flow steps with breakpoints untill the next execution starts. </summary>
        public void SetBreakpoints(IEnumerable<int> flowStepIds)
        {
            _debuggerBreakpoints = flowStepIds.ToHashSet();
        }

        /// <summary>What the engine is doing, read under the lock so the fields come from one moment.</summary>
        public ExecutionStateDto GetState()
        {
            lock (_lockObj)
            {
                return new ExecutionStateDto
                {
                    State = _state,
                    IsExecuting = _state != EngineStateEnum.FINISHED,
                    ExecutionId = _executionId,
                    FlowId = _flowId,
                    StepCount = _stepCount,
                };
            }
        }

        /// <summary> Whether the execution going now started from that flow, or calls it as a sub-flow.</summary>
        public bool IsExecutingFlow(int flowId)
        {
            lock (_lockObj)
            {
                if (_state == EngineStateEnum.FINISHED)
                    return false;

                return _flowId == flowId || _memory.StepsById.Values.Any(x => x.RootId == flowId);
            }
        }



        public bool Stop()
        {
            CancellationTokenSource cancellation;
            int executionId;
            lock (_lockObj)
            {
                if (_state == EngineStateEnum.FINISHED || _state == EngineStateEnum.STOPPING)
                    return false;

                _state = EngineStateEnum.STOPPING;
                cancellation = _cancellation;
                executionId = _executionId;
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
                if (_state != EngineStateEnum.EXECUTING)
                    return false;

                _state = EngineStateEnum.PAUSED;
                return true;
            }
        }

        public bool Continue()
        {
            lock (_lockObj)
            {
                if (_state != EngineStateEnum.PAUSED)
                    return false;

                _debuggerStepOverDepth = null;
                _state = EngineStateEnum.EXECUTING;
            }

            _debuggerWake.Release();
            return true;
        }

        public bool StepInto()
        {
            lock (_lockObj)
            {
                if (_state != EngineStateEnum.PAUSED)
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
                if (_state != EngineStateEnum.PAUSED)
                    return false;

                _debuggerStepOverDepth = _currentDepth;
                _debuggerSignalNextStep = true;
            }

            _debuggerWake.Release();
            return true;
        }

     

        // ================================================================
        // Private methods
        // ================================================================

        // Reset/Clear the engine.
        private void Reset(ExecutionStartDto dto)
        {
            _state = EngineStateEnum.EXECUTING;
            _flowId = dto.FlowId;
            _executionId = 0;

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
                _state = EngineStateEnum.FINISHED;
            }
        }


        // Load every step of the flow and of every sub-flow it can reach. Via RootId is what
        private static async Task<ReachedSteps> LoadExecutionStepsAsync(AppDbContext dbContext, int flowId, CancellationToken ct)
        {
            Dictionary<int, FlowStep> stepsById = new Dictionary<int, FlowStep>();
            List<int> flowIds = new List<int>();
            Queue<int> pendingFlowIds = new Queue<int>();

            pendingFlowIds.Enqueue(flowId);

            while (pendingFlowIds.Count > 0)
            {
                int currentFlowId = pendingFlowIds.Dequeue();
                if (flowIds.Contains(currentFlowId))
                    continue;

                flowIds.Add(currentFlowId);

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
                        pendingFlowIds.Enqueue(step.SubFlowId.Value);
                }
            }

            return new ReachedSteps(stepsById, flowIds);
        }

        // The value of every input the reached flows have, a secret's from the database. A flow
        // reached sooner wins over a later one's input of the same name, so the flow started wins
        // over its sub-flows. An empty value is none, and the step that types it says so.
        private static async Task<Dictionary<string, string>> LoadStepInputsAsync(AppDbContext dbContext, List<int> flowIds, CancellationToken ct)
        {
            List<FlowInput> inputs = await dbContext.FlowInputs
                .AsNoTracking()
                .Where(x => flowIds.Contains(x.FlowId))
                .ToListAsync(ct);

            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (FlowInput input in inputs.OrderBy(x => flowIds.IndexOf(x.FlowId)))
            {
                string value = input.DefaultValue;
                if (input.IsSecret)
                    value = input.SecretValue;

                if (value.Length > 0)
                    values.TryAdd(input.Name.Trim(), value);
            }

            return values;
        }

        private static async Task<List<string>> LoadSecretsAsync(AppDbContext dbContext, List<int> flowIds, CancellationToken ct)
        {
            return await dbContext.FlowInputs
                .Where(x => flowIds.Contains(x.FlowId) && x.IsSecret && x.SecretValue != string.Empty)
                .Select(x => x.SecretValue)
                .OrderByDescending(x => x.Length)
                .ToListAsync(ct);
        }


        private async Task<WalkOutcome> WalkAsync(bool isQaTest, CancellationToken ct)
        {
            FlowStep? step = _walker.Start(_flowId);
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

                // The one step that ends an execution on purpose, and says how it ended.
                // It does not stop the walk! The walker drops everything pending and pushes this step's children,
                // so the cleanup written under it still executes
                if (step.FlowStepType == FlowStepTypeEnum.END_EXECUTION && verdict == null)
                {
                    if (step.EndExecutionAsSuccess)
                        verdict = new WalkOutcome(ExecutionStatusEnum.COMPLETED, step.Message);
                    else
                        verdict = new WalkOutcome(ExecutionStatusEnum.FAILED, step.Message, _walker.FailedStepAbove());
                }

                // Get next step to be executed.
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
            
            // Broadcast to Electron.
            await BroadcastAsync(ExecutionEventDto.Started(_executionId, step));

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

            // Not in the value: a step below reads it as it is.
            executionStep.Message = HideSecrets(executionStep.Message);
            executionStep.Error = HideSecrets(executionStep.Error);
            executionStep.Command = HideSecrets(executionStep.Command);

            await _history.RecordAsync(executionStep);
            await BroadcastAsync(ExecutionEventDto.Finished(_executionId, executionStep));

            return executionStep;
        }

        private string? HideSecrets(string? text)
        {
            foreach (string secret in _secrets)
                text = text?.Replace(secret, "***", StringComparison.Ordinal);

            return text;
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
                    if (_state == EngineStateEnum.EXECUTING)
                        _state = EngineStateEnum.PAUSED;
                }

                _debuggerStepOverDepth = null;
            }

            // Still inside the subtree being stepped past, so keep going without parking.
            if (_debuggerStepOverDepth != null && _currentDepth > _debuggerStepOverDepth.Value)
                return;

            _debuggerStepOverDepth = null;

            if (_state != EngineStateEnum.PAUSED)
                return;

            // Cleared before parking, wakes and all, so a press that landed while a slow step was
            // still executing cannot skip this stop. One arriving from here on is kept and moves the
            // walk along.
            _debuggerSignalNextStep = false;
            while (_debuggerWake.Wait(0, ct))
            {
            }

            await _history.FlushAsync();
            await BroadcastAsync(ExecutionEventDto.Paused(_executionId, step));

            // Woken by Continue, Step Into or Step Over, and ended by Stop cancelling.
            while (_state == EngineStateEnum.PAUSED && !_debuggerSignalNextStep)
                await _debuggerWake.WaitAsync(ct);
        }


        private async Task BroadcastAsync(ExecutionEventDto payload)
        {
            await _broadcastService.SendAsync(BroadcastTypeEnum.EXECUTION_EVENT, payload);
        }


        // ================================================================
        // Private types
        // ================================================================

        // How the walk ended, when it reached its end, and the step whose Failure branch failed it.
        private sealed record WalkOutcome(ExecutionStatusEnum Status, string Reason, int? FailedStepId = null);

        // The steps an execution can reach, and the flows they are in, the started one first.
        private sealed record ReachedSteps(Dictionary<int, FlowStep> StepsById, List<int> FlowIds);
    }
}
