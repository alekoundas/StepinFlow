using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Transport.Ipc.Handlers
{
    internal class GetLazyDiscordBotHandler
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;

        public GetLazyDiscordBotHandler(IDbContextFactory<AppDbContext> dbContextFactory)
        {
            _dbContextFactory = dbContextFactory;
        }

        public async Task<ResultDto<LazyResponseDto<DiscordBotDto>>> HandleAsync(LazyRequestDto dto, CancellationToken ct)
        {
            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            // Projected so the usage count is a subquery rather than a loaded collection.
            List<DiscordBotDto> dtos = await dbContext.DiscordBots
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new DiscordBotDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    WebhookUrl = x.WebhookUrl,
                    BotName = x.BotName,
                    AvatarUrl = x.AvatarUrl,
                    RateLimitSeconds = x.RateLimitSeconds,
                    CreatedOn = x.CreatedOn,
                    UpdatedOn = x.UpdatedOn,
                    FlowStepsCount = x.FlowSteps.Count(step => dbContext.Flows.Any(flow => flow.Id == step.RootId && !flow.IsDeleted)),
                })
                .ToListAsync(ct);

            return ResultDto<LazyResponseDto<DiscordBotDto>>.Success(new LazyResponseDto<DiscordBotDto>
            {
                Data = dtos,
                TotalRecords = dtos.Count,
            });
        }
    }
}
