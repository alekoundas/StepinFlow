using Business.Engine;
using Business.Engine.Debugging;
using Business.Engine.History;
using Business.Engine.Memory;
using Business.Engine.Workers;
using Core.Helpers;

using Microsoft.Extensions.DependencyInjection;

namespace App.DependencyInjection
{
    /// <summary>
    /// The execution engine and what it is made of. Which worker executes which step type is the
    /// factory's, in Business, where its switch makes a forgotten type a build error.
    /// </summary>
    public static class ExecutionServiceRegistration
    {
        public static void AddExecutionEngine(IServiceCollection services)
        {
            services.AddSingleton<PassThroughStepWorker>();
            services.AddSingleton<WaitStepWorker>();
            services.AddSingleton<NotifyStepWorker>();
            services.AddSingleton<CursorStepWorker>();
            services.AddSingleton<WindowStepWorker>();
            services.AddSingleton<KeyboardStepWorker>();
            services.AddSingleton<SearchImageStepWorker>();
            services.AddSingleton<SearchTextStepWorker>();
            services.AddSingleton<CheckValueStepWorker>();
            services.AddSingleton<SystemCommandStepWorker>();
            services.AddSingleton<SystemActionStepWorker>();
            services.AddSingleton<EndExecutionStepWorker>();
            services.AddSingleton<IStepWorkerFactory, StepWorkerFactory>();

            services.AddSingleton<IEngineMemory, EngineMemory>();
            services.AddSingleton<IExecutionHistoryService>(x => ActivatorUtilities.CreateInstance<ExecutionHistoryService>(x, PathHelper.GetExecutionHistoryDataPath()));
            services.AddSingleton<IExecutionEngine, ExecutionEngine>();
            services.AddSingleton<IDebuggerHotkeyService, DebuggerHotkeyService>();
        }
    }
}
