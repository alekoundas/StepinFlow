using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Transport.Ipc.Handlers
{
    /// <summary>
    /// Refused while any step still points at it.
    ///
    /// This is the one place the app does not let the user build something broken. A dangling
    /// reference inside a flow is visible in the flow the user is editing; a deleted bot breaks
    /// steps in flows they are not looking at, so it is refused rather than flagged afterwards.
    /// The refusal names the flows, otherwise the user is left hunting for them.
    /// </summary>
    internal class DeleteDiscordBotHandler
    {

        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

        public DeleteDiscordBotHandler(IDbContextFactory<AppDbContext> dbContextFactory)
        {
            _dbContextFactory = dbContextFactory;
        }

        public async Task<ResultDto<bool>> HandleAsync(int id, CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            List<string> users = await dbContext.FlowSteps
                .AsNoTracking()
                .Where(x => x.DiscordBotId == id)
                .Where(x => dbContext.Flows.Any(flow => flow.Id == x.RootId && !flow.IsDeleted))
                .Select(x => dbContext.Flows.Where(flow => flow.Id == x.RootId).Select(flow => flow.Name).First() + " - " + x.Name)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(ct);

            if (users.Count > 0)
                return ResultDto<bool>.Failure(Refusal(users));

            // A deleted flow's steps would hold on to the bot until the cleanup takes them.
            await dbContext.FlowSteps
                .Where(x => x.DiscordBotId == id && dbContext.Flows.Any(flow => flow.Id == x.RootId && flow.IsDeleted))
                .ExecuteUpdateAsync(x => x.SetProperty(step => step.DiscordBotId, (int?)null), ct);

            int count = await dbContext.DiscordBots
                .Where(x => x.Id == id)
                .ExecuteDeleteAsync(ct);

            if (count <= 0)
                return ResultDto<bool>.Failure("That Discord bot no longer exists.");

            return ResultDto<bool>.Success(true);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static string Refusal(List<string> users)
        {
            int namesShown = 5;
            string listed = string.Join(", ", users.Take(namesShown));

            string rest = users.Count > namesShown
                ? $" and {users.Count - namesShown} more"
                : string.Empty;

            return $"{users.Count} step(s) still send through this bot: {listed}{rest}. " + "Point them at another bot, or remove them, then delete it.";
        }
    }
}
