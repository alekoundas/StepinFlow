using Business.Flows.DataService;
using Business.Flows.DataService.DataHandlers;
using Business.Flows.FlowValidationService;
using Business.Repository;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Tests.Shared.Fakes;

namespace Business.Tests.Fakes
{
    /// <summary>The data services over a test database, wired the way the app wires them.</summary>
    public static class TestDataService
    {
        public static DataService For(IDbContextFactory<AppDbContext> database, FlowChangeQueue? flowChangeQueue = null)
        {
            FlowValidationService validation = new FlowValidationService(new FakeOcrService(), new FakeProcessService(), new FakeScreenService(), new FakeSystemPermissionService());
            FlowChangeQueue changes = flowChangeQueue ?? new FlowChangeQueue();

            return new DataService(
                new FlowDataService(database, validation, changes),
                new FlowStepDataService(database, validation, changes),
                new FlowAreaDataService(database, validation, changes),
                new FlowPointDataService(database, validation, changes),
                new FlowInputDataService(database, validation, changes),
                new FlowTemplateDataService(database, validation, changes),
                new DiscordBotDataService(database),
                new ExecutionDataService(database));
        }

        /// <summary>The flows it said have changed since the last look, for the repository to write again.</summary>
        public static List<int> ChangedFlowIds(FlowChangeQueue flowChangeQueue)
        {
            List<int> flowIds = [];
            while (flowChangeQueue.Reader.TryRead(out int flowId))
                flowIds.Add(flowId);

            return flowIds;
        }
    }
}
