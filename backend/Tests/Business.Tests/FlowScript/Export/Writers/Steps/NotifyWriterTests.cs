using Business.FlowScript.Export.Writers.Steps;
using Business.FlowScript.Models;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class NotifyWriterTests
    {
        // A quote ends with its line, so a message of several lines is a quote for each.
        [Theory]
        [InlineData("done", "Notify          <[ done ]>")]
        [InlineData("", "Notify          <[  ]>")]
        [InlineData("first\nsecond", "Notify          <[ first ]>  <[ second ]>")]
        [InlineData("first\r\nsecond\rthird", "Notify          <[ first ]>  <[ second ]>  <[ third ]>")]
        [InlineData("first\n\nthird\n", "Notify          <[ first ]>  <[  ]>  <[ third ]>  <[  ]>")]
        public void A_message_is_a_quote_for_each_of_its_lines(string message, string line)
        {
            new NotifyWriter(new FlowStep { Message = message }, null).Write().ShouldBe(line);
        }

        [Fact]
        public void The_bot_stands_ahead_of_the_step_it_reports()
        {
            DiscordBotReference bot = new DiscordBotReference { Name = "Alerts" };
            FlowStep reported = new FlowStep { Name = "Read it" };

            new NotifyWriter(new FlowStep { Message = "done" }, bot).Write().ShouldBe("Notify          <[ done ]>   through <[ Alerts ]>");
            new NotifyWriter(new FlowStep { Message = "done", FlowStepReference = reported }, null).Write().ShouldBe("Notify          <[ done ]>   with result of <[ Read it ]>");
            new NotifyWriter(new FlowStep { Message = "done", FlowStepReference = reported }, bot).Write().ShouldBe("Notify          <[ done ]>   through <[ Alerts ]>   with result of <[ Read it ]>");
        }
    }
}
