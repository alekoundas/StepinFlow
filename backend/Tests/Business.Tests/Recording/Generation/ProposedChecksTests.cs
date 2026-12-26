using Business.FlowScript.Export;
using Business.FlowScript.Import;
using Business.FlowScript.Models;
using Business.Recording.Generation;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;

namespace Business.Tests.Recording.Generation
{
    /// <summary>
    /// The checks a model added, told from the script it was given by comparing, held to what the
    /// recording's screenshots showed, and taken out again with what they held kept.
    /// </summary>
    public sealed class ProposedChecksTests
    {
        private const string HEADER = """
            Flow:    Add to cart
            Id:      8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111
            Kind:    qa test

            Areas:
              <[ Browser ]>   main   window process <[ chrome.exe ]>

            Templates:
              <[ template-a7k2m.png ]>    click 48 16
              <[ template-c3x9w.png ]>    click 12 12

            Steps:

            """;

        private const string ADD_TO_CART = """
            Find Image  <[ Find Add to cart ]>   template <[ template-a7k2m.png ]>   in <[ Browser ]>   timeout 10000ms
             Failure:
              End Execution  failed  <[ no add button ]>
             Success:
              Move   to <[ Find Add to cart ]>
              Click

            """;

        // A check the model put after the click, with the test's pass under it.
        private const string REMOVE_CHECK = """
            Find Image  <[ Find Add to cart ]>   template <[ template-a7k2m.png ]>   in <[ Browser ]>   timeout 10000ms
             Failure:
              End Execution  failed  <[ no add button ]>
             Success:
              Move   to <[ Find Add to cart ]>
              Click
              Wait For Text  <[ Cart shows Remove ]>   contains <[ Remove ]>   in <[ Browser ]>   timeout 10000ms
               Failure:
                End Execution  failed  <[ the item never went into the cart ]>
               Success:
                End Execution  passed

            """;

        // The tester's own.
        private const string BADGE_CHECK = """
            Wait For Image  <[ Check badge ]>   template <[ template-c3x9w.png ]>   in <[ Browser ]>   timeout 10000ms
             Failure:
              End Execution  failed  <[ no badge ]>

            """;

        private static FlowScriptSchema Read(string steps)
        {
            FlowScriptSchema schema = Scanner.Read(HEADER + steps);
            schema.IsValid.ShouldBeTrue(string.Join("\n", schema.Diagnostics.Select(x => $"{x.Line}: {x.Message}")));

            return schema;
        }

        private static List<string> Added(string before, string after, params string[] undecided)
        {
            return ProposedChecks.Find(Read(before), Read(after), undecided).Select(x => x.Name).ToList();
        }

        [Fact]
        public void A_check_nothing_moves_to_that_the_draft_did_not_have_is_added()
        {
            Added(ADD_TO_CART, REMOVE_CHECK).ShouldBe(["Cart shows Remove"]);
        }

        // Renamed, the tester's own check is still theirs, and a click's search is never a check.
        [Fact]
        public void A_click_s_search_and_the_tester_s_own_check_are_not_added()
        {
            string draft = ADD_TO_CART + BADGE_CHECK;
            string answer = draft.Replace("Find Add to cart", "Find the add button").Replace("Check badge", "The badge shows one item");

            Added(draft, answer).ShouldBeEmpty();
        }

        [Fact]
        public void A_wait_for_a_picture_a_click_searches_for_is_added()
        {
            string answer = ADD_TO_CART + """
                Wait For Image  <[ Add button is back ]>   template <[ template-a7k2m.png ]>   in <[ Browser ]>   timeout 10000ms
                 Failure:
                  End Execution  failed  <[ the add button did not come back ]>

                """;

            Added(ADD_TO_CART, answer).ShouldBe(["Add button is back"]);
        }

        [Fact]
        public void A_check_for_other_words_or_another_picture_is_a_new_one()
        {
            Added(REMOVE_CHECK, REMOVE_CHECK.Replace("contains <[ Remove ]>", "contains <[ Checkout ]>")).ShouldBe(["Cart shows Remove"]);
            Added(BADGE_CHECK, BADGE_CHECK.Replace("template-c3x9w.png", "template-a7k2m.png")).ShouldBe(["Check badge"]);
        }

        [Fact]
        public void The_same_check_once_more_is_a_new_one()
        {
            string again = REMOVE_CHECK + BADGE_CHECK + BADGE_CHECK.Replace("Check badge", "The badge is still there");

            Added(REMOVE_CHECK + BADGE_CHECK, again).ShouldBe(["The badge is still there"]);
            Added(again, again).ShouldBeEmpty();
        }

        // Before a revision it is in the flow, so only its name says it was never kept.
        [Fact]
        public void An_undecided_check_is_offered_again_after_a_revision_even_renamed()
        {
            string revised = REMOVE_CHECK.Replace("Cart shows Remove", "The item is in the cart");

            Added(REMOVE_CHECK, revised).ShouldBeEmpty();
            Added(REMOVE_CHECK, revised, "Cart shows Remove").ShouldBe(["The item is in the cart"]);
        }

        // Tested as an execution tests it, so case does not matter.
        [Fact]
        public void Words_are_read_on_screen_when_a_line_satisfies_them_as_an_execution_would()
        {
            FlowStep check = ProposedChecks.Find(Read(ADD_TO_CART), Read(REMOVE_CHECK), []).ShouldHaveSingleItem();

            ProposedChecks.IsReadOnScreen(check, ["Products", "Add to cart"]).ShouldBe(false);
            ProposedChecks.IsReadOnScreen(check, ["Products", "REMOVE"]).ShouldBe(true);
        }

        [Fact]
        public void Words_an_execution_fills_in_and_pictures_are_not_held_to_the_screen()
        {
            FlowScriptSchema answer = Read(REMOVE_CHECK.Replace("contains <[ Remove ]>", "contains <[ {{username}} ]>") + BADGE_CHECK);

            ProposedChecks.IsReadOnScreen(ProposedChecks.Named(answer, "Cart shows Remove")!, ["Products"]).ShouldBeNull();
            ProposedChecks.IsReadOnScreen(ProposedChecks.Named(answer, "Check badge")!, ["Products"]).ShouldBeNull();
        }

        [Fact]
        public void The_Check_page_is_told_its_line_and_what_it_sits_under()
        {
            FlowScriptSchema answer = Read(REMOVE_CHECK);
            string script = Printer.Write(answer);

            ProposedCheckDto proposed = ProposedChecks.ToDtos(ProposedChecks.Find(Read(ADD_TO_CART), answer, []), script, ["Remove"]).ShouldHaveSingleItem();

            proposed.Text.ShouldStartWith("Wait For Text");
            script.Split('\n')[proposed.Line - 1].ShouldContain("<[ Cart shows Remove ]>");
            proposed.Under.ShouldBe("Find Add to cart");
            proposed.IsReadOnScreen.ShouldBe(true);
        }

        [Fact]
        public void A_check_only_a_comment_names_has_no_line()
        {
            FlowStep check = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, Name = "Cart shows Remove", ConditionText = "Remove" };

            ProposedCheckDto proposed = ProposedChecks.ToDtos([check], "# Wait For Text  <[ Cart shows Remove ]>\nClick\n", []).ShouldHaveSingleItem();

            (proposed.Line, proposed.Text, proposed.Under).ShouldBe((0, "", ""));
        }

        [Fact]
        public void What_a_check_sits_under_is_a_step_and_never_a_branch()
        {
            FlowStep find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find Add to cart" };
            FlowStep loop = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Every item" };

            UnderOf(new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = find }).ShouldBe("Find Add to cart");
            UnderOf(new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, Name = "Failure", ParentFlowStep = find }).ShouldBe("Find Add to cart");
            UnderOf(loop).ShouldBe("Every item");
            UnderOf(null).ShouldBeEmpty();
        }

        private static string UnderOf(FlowStep? parent)
        {
            FlowStep check = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, Name = "Cart shows Remove", ConditionText = "Remove", ParentFlowStep = parent };
            return ProposedChecks.ToDtos([check], string.Empty, []).ShouldHaveSingleItem().Under;
        }

        // The pass the model nested under the check is the test's, not the check's.
        [Fact]
        public void A_dropped_check_leaves_what_its_Success_branch_held_in_its_place()
        {
            FlowScriptSchema flow = Read(REMOVE_CHECK);

            ProposedChecks.Drop(flow, "Cart shows Remove").ShouldBeNull();

            FlowScriptSchema dropped = Scanner.Read(Printer.Write(flow));
            dropped.IsValid.ShouldBeTrue();
            dropped.Steps.ShouldNotContain(x => x.Name == "Cart shows Remove");
            dropped.Steps.ShouldNotContain(x => x.Message == "the item never went into the cart");

            FlowStep passed = dropped.Steps.Single(x => x.FlowStepType == FlowStepTypeEnum.END_EXECUTION && x.EndExecutionAsSuccess);
            passed.ParentFlowStep!.ParentFlowStep!.Name.ShouldBe("Find Add to cart");

            List<FlowStepTypeEnum> success = dropped.Steps.Where(x => x.ParentFlowStep == passed.ParentFlowStep).OrderBy(x => x.OrderNumber).Select(x => x.FlowStepType).ToList();
            success.ShouldBe([FlowStepTypeEnum.CURSOR_RELOCATE, FlowStepTypeEnum.CURSOR_CLICK, FlowStepTypeEnum.END_EXECUTION]);
        }

        [Theory]
        [InlineData("Notify  <[ Read {{Cart shows Remove}} ]>")]
        [InlineData("Notify  <[ It is in the cart ]>   with result of <[ Cart shows Remove ]>")]
        public void A_check_another_step_uses_is_not_dropped(string notify)
        {
            FlowScriptSchema flow = Read(REMOVE_CHECK.Replace("    End Execution  passed", $"    {notify}\n    End Execution  passed"));
            int count = flow.Steps.Count;

            // Named when it was saved.
            flow.Steps.Single(x => x.FlowStepType == FlowStepTypeEnum.NOTIFY).Name = "Notify";

            ProposedChecks.Drop(flow, "Cart shows Remove").ShouldBe("\"Notify\" uses what \"Cart shows Remove\" found, so it cannot be dropped here. Change that step in the editor first.");
            flow.Steps.Count.ShouldBe(count);
        }

        [Fact]
        public void Of_two_steps_that_use_a_check_the_first_is_named()
        {
            const string USE = "    Notify  <[ Read {{Cart shows Remove}} ]>\n";
            FlowScriptSchema flow = Read(REMOVE_CHECK.Replace("    End Execution  passed", $"{USE}{USE}    End Execution  passed"));

            List<FlowStep> notifies = flow.Steps.Where(x => x.FlowStepType == FlowStepTypeEnum.NOTIFY).ToList();
            (notifies[0].Name, notifies[1].Name) = ("Tell the team", "Tell the shop");

            ProposedChecks.Drop(flow, "Cart shows Remove").ShouldNotBeNull().ShouldStartWith("\"Tell the team\" uses");
        }

        [Fact]
        public void A_click_s_search_is_never_dropped()
        {
            ProposedChecks.Drop(Read(REMOVE_CHECK), "Find Add to cart").ShouldBe("The flow no longer has a check called \"Find Add to cart\".");
        }

        // A stack of its own, as the walker keeps: .NET cannot catch a stack overflow, so the backend
        // would close. On a small stack, a walk calling itself for each level runs out first.
        [Fact]
        public void A_check_whose_Failure_branch_nests_ten_thousand_deep_is_dropped_whole()
        {
            const int DEPTH = 10000;
            const int STACK_SIZE = 256 * 1024;

            FlowScriptSchema flow = new FlowScriptSchema();
            FlowStep check = new FlowStep { OrderNumber = 0, FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, Name = "Cart shows Remove" };
            FlowStep success = new FlowStep { ParentFlowStep = check, OrderNumber = 0, FlowStepType = FlowStepTypeEnum.SUCCESS };
            FlowStep failure = new FlowStep { ParentFlowStep = check, OrderNumber = 1, FlowStepType = FlowStepTypeEnum.FAILURE };
            FlowStep after = new FlowStep { OrderNumber = 1, FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 100 };
            flow.Steps.AddRange([check, success, failure, after]);

            FlowStep parent = failure;
            for (int level = 1; level <= DEPTH; level++)
            {
                FlowStep loop = new FlowStep { ParentFlowStep = parent, FlowStepType = FlowStepTypeEnum.LOOP, Name = "Loop " + level, LoopCount = 1 };
                flow.Steps.Add(loop);
                parent = loop;
            }

            string? refusal = null;
            Exception? error = null;
            Thread thread = new Thread(() =>
            {
                try
                {
                    refusal = ProposedChecks.Drop(flow, "Cart shows Remove");
                }
                catch (Exception exception)
                {
                    error = exception;
                }
            }, STACK_SIZE);
            thread.Start();
            thread.Join();

            error.ShouldBeNull();
            refusal.ShouldBeNull();
            flow.Steps.ShouldHaveSingleItem().ShouldBeSameAs(after);
        }
    }
}
