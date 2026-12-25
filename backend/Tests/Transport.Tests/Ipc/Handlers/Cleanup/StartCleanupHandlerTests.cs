using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The cleanup card's button. What a cleanup takes is CleanupService's to test.</summary>
    public sealed class StartCleanupHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task It_starts_and_a_second_one_waits_for_the_first()
        {
            _app.Database.SaveFlow(new Flow { Name = "Old", IsDeleted = true, IsHidden = true });
            _app.Broadcasts.HoldAt(x => x is CleanupProgressDto);

            await _app.DoAsync("Cleanup.start");
            (await _app.RefusedAsync("Cleanup.start")).ShouldBe("A cleanup is going already.");

            _app.Broadcasts.Release();
            await _app.Broadcasts.SentAsync(x => x is CleanupProgressDto { IsDone: true });
            using AppDbContext db = _app.Database.CreateDbContext();
            db.Flows.ShouldBeEmpty();
        }
    }
}
