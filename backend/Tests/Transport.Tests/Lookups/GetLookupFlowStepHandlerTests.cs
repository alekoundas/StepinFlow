using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Tests.Shared;
using Transport.Ipc.Handlers;
using static Tests.Shared.TestToken;

namespace Transport.Tests.Lookups
{
    /// <summary>The steps a Move, a Drag or a Check Value is offered to read.</summary>
    public sealed class GetLookupFlowStepHandlerTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();

        public void Dispose()
        {
            _database.Dispose();
        }

        [Fact]
        public async Task A_search_that_waits_until_it_finds_nothing_is_not_offered()
        {
            FlowStep loaded = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Page loaded", SearchMode = SearchModeEnum.WAIT_UNTIL_FOUND };
            FlowStep loadedSuccess = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, ParentFlowStep = loaded };
            FlowStep spinnerGone = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Spinner gone", SearchMode = SearchModeEnum.WAIT_UNTIL_NOT_FOUND, ParentFlowStep = loadedSuccess };
            FlowStep goneSuccess = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, ParentFlowStep = spinnerGone };
            FlowStep move = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_RELOCATE, Name = "Move", ParentFlowStep = goneSuccess };
            _database.SaveFlow(new Flow { Name = "Invoices" }, loaded, loadedSuccess, spinnerGone, goneSuccess, move);

            LookupRequestDto request = new LookupRequestDto { FlowStepId = move.Id, ResultKind = StepResultKindEnum.LOCATION };
            ResultDto<LookupResponseDto> result = await new GetLookupFlowStepHandler(_database).HandleAsync(request, Ct);
            LookupResponseDto response = result.Data!;

            response.Data.Select(x => x.Label).ShouldBe(["Page loaded"]);
        }
    }
}
