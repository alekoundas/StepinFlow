using Business.Engine.Memory;
using Business.Notification;
using Core.Models.Business;
using Core.Models.Database;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Business.Engine.Workers
{
    /// <summary>
    /// Always succeeds. A notification that could not be delivered is not a reason to stop execution.
    /// </summary>
    internal class NotifyStepWorker : IStepWorker
    {
        private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
        private readonly IDiscordSendQueue _sendQueue;

        public NotifyStepWorker(IDbContextFactory<AppDbContext> dbContextFactory, IDiscordSendQueue sendQueue)
        {
            _dbContextFactory = dbContextFactory;
            _sendQueue = sendQueue;
        }

        public async Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            if (step.DiscordBotId == null)
                return ExecutionStep.Success(message: "No bot selected, so nothing was sent.");

            await using AppDbContext dbContext = await _dbContextFactory.CreateDbContextAsync(ct);

            DiscordBot? bot = await dbContext.DiscordBots
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == step.DiscordBotId.Value, ct);

            if (bot == null)
                return ExecutionStep.Success(message: "That bot no longer exists.");

            // One an import added by the name its file gave, until the webhook is pasted in.
            if (string.IsNullOrWhiteSpace(bot.WebhookUrl))
                return ExecutionStep.Success(message: $"\"{bot.Name}\" has no webhook yet, so nothing was sent. Paste it in under Settings, Discord bots.");

            // A step's result is kept for everything under it, and this one sits under it.
            FlowStep? reportedStep = null;
            ExecutionStep? reportedResult = null;
            if (step.FlowStepReferenceId is int reportedId && memory.StepsById.TryGetValue(reportedId, out reportedStep))
                reportedResult = memory.GetExecutionStepFrom(reportedId);

            VariableTranslationResult notifyMessage = memory.TranslateVariables(step.Message);

            string flowName = await FlowNameAsync(dbContext, step, ct);

            DiscordMessage message = new DiscordMessage
            {
                DiscordBotId = bot.Id,
                WebhookUrl = bot.WebhookUrl,
                BotName = bot.BotName,
                AvatarUrl = bot.AvatarUrl,
                Content = NotifyMessageBuilder.Build(flowName, notifyMessage.Text, reportedStep, reportedResult),
            };

            bool queued = _sendQueue.Enqueue(message, TimeSpan.FromSeconds(bot.RateLimitSeconds));

            return ExecutionStep.Success(message: queued ? null : "Dropped: sent again inside the bot's rate limit.");
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static async Task<string> FlowNameAsync(AppDbContext dbContext, FlowStep step, CancellationToken ct)
        {
            string? name = await dbContext.Flows
                .AsNoTracking()
                .Where(x => x.Id == step.RootId)
                .Select(x => x.Name)
                .FirstOrDefaultAsync(ct);

            return name ?? string.Empty;
        }
    }
}
