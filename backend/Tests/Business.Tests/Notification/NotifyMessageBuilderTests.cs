using Business.Notification;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.Notification
{
    /// <summary>What a Notify step posts: which flow and step, how that step went, and the person's own words.</summary>
    public sealed class NotifyMessageBuilderTests
    {
        private const int LONGEST = DiscordNotifier.MaxContentLength;

        // One line on how the step went, as it is posted.
        private static string Said(FlowStep step, ExecutionStep? result)
        {
            step.Name = "Look";
            string[] lines = NotifyMessageBuilder.Build("Nightly", string.Empty, step, result).Split('\n', 2);

            lines[0].ShouldBe($"**Nightly — Look — {NotifyMessageBuilder.DisplayType(step.FlowStepType)}**");
            return lines[1];
        }

        private static FlowStep Images(SearchModeEnum mode = SearchModeEnum.FIND_BEST)
        {
            return new FlowStep
            {
                FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE,
                SearchMode = mode,
                FlowStepTemplates =
                [
                    new FlowStepTemplate { Id = 4, Accuracy = 0.9f, FlowTemplate = new FlowTemplate { Name = "logo" } },
                    new FlowStepTemplate { Id = 5, Accuracy = 0.85f, FlowTemplate = new FlowTemplate { Name = "login button" } },
                ],
            };
        }

        private static ExecutionStep Scored(ExecutionStep result, float? score, int? templateId, int matches = 1)
        {
            result.BestScore = score;
            result.BestTemplateId = templateId;
            result.MatchCount = matches;

            return result;
        }

        private static FlowStep Text(SearchModeEnum mode = SearchModeEnum.FIND_BEST)
        {
            return new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, SearchMode = mode };
        }

        private static ExecutionStep With(ExecutionStep result, string? value, int? exitCode = null)
        {
            result.Value = value;
            result.ExitCode = exitCode;

            return result;
        }

        private static FlowStep Command()
        {
            return new FlowStep { Name = "Dump", FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND };
        }

        // ================================================================
        // The whole message
        // ================================================================

        [Fact]
        public void With_no_step_to_report_on_it_is_the_flow_name_and_the_message()
        {
            NotifyMessageBuilder.Build("Nightly", " all done ", null, null).ShouldBe("**Nightly**\nall done");
            NotifyMessageBuilder.Build("Nightly", "  ", null, null).ShouldBe("**Nightly**");
        }

        [Fact]
        public void The_person_s_words_stand_below_how_the_step_went()
        {
            FlowStep read = Text();
            read.Name = "Read order";

            string content = NotifyMessageBuilder.Build("Nightly", " checkout finished\n", read, With(ExecutionStep.Success(), "Order 1234"));

            content.ShouldBe("**Nightly — Read order — Search Text**\nText found: \"Order 1234\"\n\ncheckout finished");
        }

        [Theory]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE, "Search Image")]
        [InlineData(FlowStepTypeEnum.WAIT, "Wait")]
        [InlineData(FlowStepTypeEnum.SYSTEM_COMMAND, "System Command")]
        public void A_type_is_said_as_the_app_shows_it(FlowStepTypeEnum type, string said)
        {
            NotifyMessageBuilder.DisplayType(type).ShouldBe(said);
        }

        // ================================================================
        // How the step went
        // ================================================================

        [Fact]
        public void A_step_not_executed_yet_says_there_is_no_result()
        {
            Said(Images(), null).ShouldBe("No result yet: it has not been executed.");
        }

        [Fact]
        public void A_found_image_says_which_one_at_what_accuracy_against_what_was_needed()
        {
            Said(Images(), Scored(ExecutionStep.Success(), 0.94f, 5)).ShouldBe("Found \"login button\" at 0.94 accuracy, 0.85 needed.");
            Said(Images(SearchModeEnum.FIND_ALL), Scored(ExecutionStep.Success(), 0.94f, 5, matches: 3)).ShouldBe("Found 3 times. Best was \"login button\" at 0.94 accuracy, 0.85 needed.");
        }

        [Fact]
        public void An_image_not_found_says_how_close_it_came()
        {
            Said(Images(), Scored(ExecutionStep.Failure("no template matched"), 0.71f, 5)).ShouldBe("Not found. Closest was \"login button\" at 0.71 accuracy, 0.85 needed.");
        }

        [Fact]
        public void An_image_search_with_nothing_to_compare_gives_the_engine_s_words()
        {
            Said(Images(), Scored(ExecutionStep.Failure("No window matches."), null, null)).ShouldBe("Not found: No window matches.");
            Said(Images(), Scored(ExecutionStep.Success(), null, 5)).ShouldBe("Found.");

            // Its template was taken off the step meanwhile.
            Said(Images(), Scored(ExecutionStep.Success(), 0.94f, 77)).ShouldBe("Found.");
        }

        [Fact]
        public void Waiting_for_an_image_to_go_says_whether_it_went()
        {
            FlowStep wait = Images(SearchModeEnum.WAIT_UNTIL_NOT_FOUND);

            Said(wait, Scored(ExecutionStep.Success(), 0.94f, 5)).ShouldBe("No longer on screen.");
            Said(wait, Scored(ExecutionStep.Failure("still there"), 0.94f, 5)).ShouldBe("Still on screen: \"login button\" at 0.94 accuracy, 0.85 needed.");
        }

        [Fact]
        public void A_text_search_gives_what_it_read()
        {
            Said(Text(), With(ExecutionStep.Success(), "Order 1234")).ShouldBe("Text found: \"Order 1234\"");
            Said(Text(), With(ExecutionStep.Failure("\"Order\" is not in it."), "Basket")).ShouldBe("Text not found: \"Order\" is not in it.");
        }

        [Fact]
        public void A_text_search_that_read_nothing_gives_the_engine_s_words()
        {
            Said(Text(), ExecutionStep.Failure("No chrome window has \"shop.example.com\" in front.")).ShouldBe("Not found: No chrome window has \"shop.example.com\" in front.");
            Said(Text(), ExecutionStep.Success()).ShouldBe("Found.");
        }

        [Fact]
        public void Waiting_for_a_text_to_go_does_not_show_the_text()
        {
            FlowStep wait = Text(SearchModeEnum.WAIT_UNTIL_NOT_FOUND);

            Said(wait, With(ExecutionStep.Success(message: "It is gone."), "Loading")).ShouldBe("Found: It is gone.");
            Said(wait, With(ExecutionStep.Failure("It is still there."), "Loading")).ShouldBe("Not found: It is still there.");
        }

        [Fact]
        public void A_check_says_the_value_and_what_was_asked_of_it()
        {
            FlowStep check = new FlowStep { FlowStepType = FlowStepTypeEnum.CHECK_VALUE, ConditionType = ConditionTypeEnum.GREATER_THAN, ConditionText = "100" };

            Said(check, With(ExecutionStep.Success(), "104.12")).ShouldBe("\"104.12\" satisfies GREATER_THAN 100.");
            Said(check, With(ExecutionStep.Failure("\"90\" is not greater than 100."), "90")).ShouldBe("Failed: \"90\" is not greater than 100.");
        }

        [Fact]
        public void A_command_says_its_exit_code_and_what_it_printed()
        {
            Said(Command(), With(ExecutionStep.Success(), " C: 41 GB free\n", exitCode: 0)).ShouldBe("Exit code 0.\n```\nC: 41 GB free\n```");
            Said(Command(), With(ExecutionStep.Success(), "  ", exitCode: 3)).ShouldBe("Exit code 3.");
        }

        [Fact]
        public void A_command_without_an_exit_code_or_that_failed_gives_the_engine_s_words()
        {
            Said(Command(), ExecutionStep.Success(message: "Opened Notepad.")).ShouldBe("Succeeded: Opened Notepad.");
            Said(Command(), With(ExecutionStep.Failure("Exit code 1, not 0."), "disk full", exitCode: 1)).ShouldBe("Failed: Exit code 1, not 0.\n```\ndisk full\n```");
        }

        [Fact]
        public void Any_other_step_says_whether_it_succeeded()
        {
            FlowStep click = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK };

            Said(click, With(ExecutionStep.Success(), "never shown")).ShouldBe("Succeeded.");
            Said(click, ExecutionStep.Failure(" ")).ShouldBe("Failed.");
            Said(click, ExecutionStep.Failure("The window is gone.")).ShouldBe("Failed: The window is gone.");
        }

        // ================================================================
        // Too long for Discord
        // ================================================================

        [Fact]
        public void A_long_output_is_cut_and_the_users_line_is_kept()
        {
            string content = NotifyMessageBuilder.Build("Nightly", "look at the server", Command(), With(ExecutionStep.Success(), new string('x', 5000), exitCode: 0));

            content.Length.ShouldBeInRange(LONGEST - 5, LONGEST);
            content.ShouldContain("x\n(truncated)\n```\n\n");
            content.ShouldEndWith("\n\nlook at the server");
        }

        [Theory]
        [InlineData(1900, true)]
        [InlineData(1901, false)]
        public void An_output_with_room_for_a_few_letters_only_is_left_out(int written, bool isShown)
        {
            string message = new string('m', written);

            string content = NotifyMessageBuilder.Build("Nightly", message, Command(), With(ExecutionStep.Success(), new string('x', 5000), exitCode: 0));

            content.ShouldStartWith("**Nightly — Dump — System Command**\nExit code 0.\n");
            content.ShouldEndWith($"\n\n{message}");
            content.Contains("xxx\n(truncated)", StringComparison.Ordinal).ShouldBe(isShown);
        }

        [Fact]
        public void An_output_that_just_fits_is_whole()
        {
            int fits = LONGEST - Printed(1).Length;

            Printed(fits).ShouldNotContain("(truncated)");
            Printed(fits + 1).ShouldContain("(truncated)");
        }

        private static string Printed(int letters)
        {
            return NotifyMessageBuilder.Build("Nightly", string.Empty, Command(), With(ExecutionStep.Success(), new string('x', letters), exitCode: 0));
        }

        [Fact]
        public void The_engine_s_words_are_cut_before_the_person_s()
        {
            FlowStep click = new FlowStep { Name = "Press", FlowStepType = FlowStepTypeEnum.CURSOR_CLICK };

            string content = NotifyMessageBuilder.Build("Nightly", "look at the server", click, ExecutionStep.Failure(new string('w', 5000)));

            content.Length.ShouldBe(LONGEST);
            content.ShouldStartWith("**Nightly — Press — Cursor Click**\nFailed: www");
            content.ShouldEndWith("w\n(truncated)\n\nlook at the server");
        }

        [Fact]
        public void A_message_longer_than_Discord_takes_loses_its_end()
        {
            string alone = NotifyMessageBuilder.Build("Nightly", new string('m', 5000), null, null);
            string below = NotifyMessageBuilder.Build("Nightly", new string('m', 5000), Images(), Scored(ExecutionStep.Success(), 0.94f, 5));

            alone.Length.ShouldBe(LONGEST);
            alone.ShouldStartWith("**Nightly**\nmmm");
            below.Length.ShouldBe(LONGEST);
            below.ShouldEndWith("mmm");
        }
    }
}
