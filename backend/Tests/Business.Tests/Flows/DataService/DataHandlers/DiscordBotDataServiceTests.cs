using Business.FlowScript.Diagnostics;
using Business.FlowScript.Models;
using Business.Flows.DataService.DataHandlers;
using Core.Enums;
using Core.Models.Database;
using DataAccess;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace Business.Tests.Flows
{
    /// <summary>
    /// The Discord bots a script knows by name, found among the ones here, and named again for an export.
    /// </summary>
    public sealed class DiscordBotDataServiceTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly DiscordBotDataService _bots;

        public DiscordBotDataServiceTests()
        {
            _bots = new DiscordBotDataService(_database);
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private int SaveBot(string name)
        {
            using AppDbContext db = _database.CreateDbContext();
            DiscordBot bot = new DiscordBot { Name = name };
            db.DiscordBots.Add(bot);
            db.SaveChanges();

            return bot.Id;
        }

        // A Notify step for each name, as a script reads: the first bot is on line 5, the next on line 6.
        private static FlowScriptSchema ScriptThatNames(params string[] names)
        {
            FlowScriptSchema schema = new FlowScriptSchema();
            for (int i = 0; i < names.Length; i++)
            {
                FlowStep notify = new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, OrderNumber = i };
                schema.Steps.Add(notify);
                schema.DiscordBots[notify] = new DiscordBotReference { Name = names[i], Line = 5 + i };
            }

            return schema;
        }

        // ================================================================
        // From a name to its bot
        // ================================================================

        [Fact]
        public async Task Each_step_gets_the_bot_it_names()
        {
            int alerts = SaveBot("Alerts");
            int nightShift = SaveBot("Night shift");
            FlowScriptSchema schema = ScriptThatNames("Night shift", "Alerts", "Night shift");

            List<Diagnostic> warnings = await _bots.LinkAsync(schema, Ct);

            warnings.ShouldBeEmpty();
            schema.Steps.Select(x => (x.DiscordBotId, x.DiscordBot)).ShouldBe([(nightShift, null), (alerts, null), (nightShift, null)]);
        }

        // Two bots can differ only in their capitals, and then each name finds its own.
        [Fact]
        public async Task A_name_finds_the_bot_written_the_same_before_one_in_other_capitals()
        {
            int shouting = SaveBot("ALERTS");
            int alerts = SaveBot("Alerts");
            FlowScriptSchema schema = ScriptThatNames("Alerts", "ALERTS", "alerts");

            (await _bots.LinkAsync(schema, Ct)).ShouldBeEmpty();

            schema.Steps.Select(x => x.DiscordBotId).ShouldBe([alerts, shouting, shouting]);
        }

        // Nothing keeps two bots from having the same name.
        [Fact]
        public async Task A_name_two_bots_have_finds_the_older_one()
        {
            int alerts = SaveBot("Alerts");
            SaveBot("Alerts");
            FlowScriptSchema schema = ScriptThatNames("Alerts");

            (await _bots.LinkAsync(schema, Ct)).ShouldBeEmpty();

            schema.Steps.Single().DiscordBotId.ShouldBe(alerts);
        }

        // It is saved with the steps, so a script that is only looked at adds none.
        [Fact]
        public async Task A_name_no_bot_here_has_becomes_one_new_bot_for_all_its_steps()
        {
            SaveBot("Alerts");
            FlowScriptSchema schema = ScriptThatNames("Night shift", "Alerts", "night shift", "Ops");

            List<Diagnostic> warnings = await _bots.LinkAsync(schema, Ct);

            DiscordBot nightShift = schema.Steps[0].DiscordBot.ShouldNotBeNull();
            (nightShift.Id, nightShift.Name, nightShift.WebhookUrl).ShouldBe((0, "Night shift", ""));
            schema.Steps.Select(x => x.DiscordBot?.Name).ShouldBe(["Night shift", null, "Night shift", "Ops"]);
            schema.Steps[2].DiscordBot.ShouldBeSameAs(nightShift);
            schema.Steps.Where(x => x.DiscordBotId == null).Count().ShouldBe(3);

            warnings.Select(x => (x.Code, x.Severity, x.Line, x.Column)).ShouldBe(
            [
                (DiagnosticCodeEnum.DISCORD_BOT_UNKNOWN, DiagnosticSeverityEnum.WARNING, 5, 1),
                (DiagnosticCodeEnum.DISCORD_BOT_UNKNOWN, DiagnosticSeverityEnum.WARNING, 8, 1),
            ]);
            warnings[0].Message.ShouldBe("""No Discord bot here is called "Night shift", so one is added by that name with no webhook. What it sends goes nowhere until its webhook is pasted in under Settings, Discord bots.""");

            using AppDbContext db = _database.CreateDbContext();
            db.DiscordBots.Select(x => x.Name).ShouldBe(["Alerts"]);
        }

        [Fact]
        public async Task A_script_that_names_no_bot_gets_none()
        {
            SaveBot("Alerts");
            FlowScriptSchema schema = new FlowScriptSchema { Steps = { new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY } } };

            (await _bots.LinkAsync(schema, Ct)).ShouldBeEmpty();

            (schema.Steps[0].DiscordBotId, schema.Steps[0].DiscordBot).ShouldBe((null, null));
        }

        // ================================================================
        // From a bot to its name
        // ================================================================

        [Fact]
        public async Task Each_step_with_a_bot_gets_its_name()
        {
            int alerts = SaveBot("Alerts");
            int nightShift = SaveBot("Night shift");
            FlowScriptSchema schema = new FlowScriptSchema();
            schema.Steps.AddRange([new FlowStep { DiscordBotId = nightShift }, new FlowStep(), new FlowStep { DiscordBotId = alerts }, new FlowStep { DiscordBotId = nightShift }]);

            await _bots.NameAsync(schema, Ct);

            schema.Steps.Select(x => schema.DiscordBots.GetValueOrDefault(x)?.Name).ShouldBe(["Night shift", null, "Alerts", "Night shift"]);
        }

        // A name the script gave stays, and with it the line it was given on.
        [Fact]
        public async Task A_step_whose_bot_is_named_keeps_that_name()
        {
            FlowScriptSchema schema = ScriptThatNames("alerts");
            schema.Steps[0].DiscordBotId = SaveBot("Alerts");

            await _bots.NameAsync(schema, Ct);

            (schema.DiscordBots.Single().Value.Name, schema.DiscordBots.Single().Value.Line).ShouldBe(("alerts", 5));
        }

        [Fact]
        public async Task A_bot_that_is_gone_has_no_name()
        {
            FlowScriptSchema schema = new FlowScriptSchema { Steps = { new FlowStep { DiscordBotId = 9 } } };

            await _bots.NameAsync(schema, Ct);

            schema.DiscordBots.ShouldBeEmpty();
        }
    }
}
