using System.Drawing;

using Core.Enums;
using Core.Models.Business.AreaPointResolution;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Transport.Ipc.Handlers;
using Transport.Tests.Fakes;

namespace Transport.Tests.FlowAreas
{
    /// <summary>What the area form shows of a saved area: its picture now, or why it has none.</summary>
    public sealed class GetFlowAreaPreviewHandlerTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly FakeAreaPointResolver _resolver = new FakeAreaPointResolver();

        private static CancellationToken Ct
        {
            get { return TestContext.Current.CancellationToken; }
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private async Task<FlowAreaPreviewDto> PreviewAsync(AreaResolution resolution)
        {
            await using AppDbContext db = _database.CreateDbContext();
            Flow flow = new Flow { Name = "Invoices" };
            db.Flows.Add(flow);
            await db.SaveChangesAsync(Ct);

            FlowArea area = new FlowArea { FlowId = flow.Id, Name = "Billing portal", Type = FlowAreaTypeEnum.MONITOR };
            db.FlowAreas.Add(area);
            await db.SaveChangesAsync(Ct);

            _resolver.Areas[area.Id] = resolution;

            GetFlowAreaPreviewHandler handler = new GetFlowAreaPreviewHandler(_resolver, new FakeScreenshotService(), new FakeImageCodecService(), _database);
            ResultDto<FlowAreaPreviewDto> result = await handler.HandleAsync(area.Id, Ct);

            return result.Data!;
        }

        [Fact]
        public async Task A_preview_is_a_screenshot_of_the_area_where_it_is_now()
        {
            FlowAreaPreviewDto preview = await PreviewAsync(AreaResolution.Ok(new Rectangle(10, 20, 30, 40)));

            preview.IsResolved.ShouldBeTrue();
            preview.Screenshot.ShouldBe(new byte[] { 10, 20, 30, 40 });
        }

        [Fact]
        public async Task An_area_that_is_not_found_says_why()
        {
            FlowAreaPreviewDto preview = await PreviewAsync(AreaResolution.Fail("The window is not open.", AreaUnresolvedEnum.NOT_ON_SCREEN));

            preview.IsResolved.ShouldBeFalse();
            preview.ErrorMessage.ShouldBe("The window is not open.");
        }
    }
}
