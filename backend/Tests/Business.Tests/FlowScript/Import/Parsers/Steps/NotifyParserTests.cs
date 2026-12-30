using Business.FlowScript.Import.Parsers.Steps;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers.Steps
{
    public sealed class NotifyParserTests
    {
        private readonly LinesAbove _above = new LinesAbove();

        private FlowStep Read(string line)
        {
            return new NotifyParser(TestLine.Tokens(line), _above.Scope).Parse();
        }

        // A quote ends with its line, so a message of several lines is a quote for each.
        [Theory]
        [InlineData("Notify <[ done ]>", "done")]
        [InlineData("Notify <[ first ]> <[ second ]>", "first\nsecond")]
        [InlineData("Notify <[ first ]> <[  ]> <[ third ]>", "first\n\nthird")]
        [InlineData("Notify <[  ]>", "")]
        public void A_message_is_a_quote_for_each_of_its_lines(string line, string message)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = message });
        }

        // The bot's name as its own line gives it, for the import to find it by.
        [Theory]
        [InlineData("Notify <[ done ]> through <[ Alerts ]>")]
        [InlineData("Notify <[ done ]> through <[ alerts ]>")]
        public void A_message_goes_through_the_bot_the_header_lists(string line)
        {
            Read(line).ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "done", DiscordBot = new DiscordBot { Name = "Alerts" } });
        }

        [Fact]
        public void A_message_carries_what_a_step_found()
        {
            Read("Notify <[ done ]> with result of <[ Read the total ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "done", FlowStepReference = _above.Total });
        }

        [Fact]
        public void A_line_names_its_bot_ahead_of_the_step()
        {
            FlowStep step = Read("Notify <[ first ]> <[ second ]> through <[ Alerts ]> with result of <[ Read the total ]>");

            step.ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "first\nsecond", DiscordBot = new DiscordBot { Name = "Alerts" }, FlowStepReference = _above.Total });
        }

        [Fact]
        public void A_step_saved_with_no_bot_and_no_result_picked_has_neither()
        {
            Read("Notify <[ done ]> through <[  ]> with result of <[  ]>").ShouldBeEquivalentTo(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "done" });
            _above.Diagnostics.ShouldBeEmpty();
        }

        [Theory]
        [InlineData("Night shift")]
        [InlineData("A")]
        public void A_bot_the_header_does_not_list_is_reported_at_its_name_and_the_rest_is_still_read(string bot)
        {
            FlowStep step = Read($"Notify <[ done ]> through <[ {bot} ]> with result of <[ Read the total ]>");

            step.DiscordBot.ShouldBeNull();
            step.FlowStepReference.ShouldBeSameAs(_above.Total);
            _above.Diagnostics.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
                x => x.Code.ShouldBe(DiagnosticCodeEnum.DISCORD_BOT_UNDECLARED),
                x => x.Column.ShouldBe(30));
        }

        [Theory]
        [InlineData("Break <[ done ]>", 1, """Unexpected "Break", expected "Notify".""")]
        [InlineData("Notify", 7, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Notify done", 8, """Unexpected "done", expected "<[".""")]
        [InlineData("Notify <[ done ]> there", 19, """Unexpected "there", expected "<[", "through", "with result of" or the end of the line.""")]
        [InlineData("Notify <[ first ]> <[ second", 29, """Unexpected end of the line, expected "]>".""")]
        [InlineData("Notify <[ done ]> through Alerts", 27, """Unexpected "Alerts", expected "<[".""")]
        [InlineData("Notify <[ done ]> through <[ Alerts ]> now", 40, """Unexpected "now", expected "with result of" or the end of the line.""")]
        [InlineData("Notify <[ done ]> with result of", 33, """Unexpected end of the line, expected "<[".""")]
        [InlineData("Notify <[ done ]> with result of <[ Read the total ]> through <[ Alerts ]>", 55, """Unexpected "through", expected the end of the line.""")]
        public void A_line_it_cannot_read_is_refused_where_it_goes_wrong(string line, int column, string message)
        {
            TestLine.Refusal(() => Read(line)).ShouldBe((column, message));
        }
    }
}
