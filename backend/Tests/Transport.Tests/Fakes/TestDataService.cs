using Business.Flows.DataService;
using Business.Flows.DataService.DataHandlers;
using Business.Flows.FlowValidationService;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Transport.Tests.Fakes
{
    /// <summary>The data services over a test database, wired the way the app wires them. The same as Business.Tests'.</summary>
    public static class TestDataService
    {
        public static DataService For(IDbContextFactory<AppDbContext> database)
        {
            FlowValidationService validation = new FlowValidationService(new FakeOcrService());
            FakeGitRepositoryService repository = new FakeGitRepositoryService();

            return new DataService(
                new FlowDataService(database, validation, repository),
                new FlowStepDataService(database, validation, repository),
                new FlowAreaDataService(database, validation, repository),
                new FlowPointDataService(database, validation, repository),
                new FlowInputDataService(database, validation, repository),
                new FlowTemplateDataService(database, validation, repository),
                new DiscordBotDataService(database),
                new ExecutionDataService(database));
        }
    }
}
