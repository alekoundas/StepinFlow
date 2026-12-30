using Business.FlowScript.Export;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export
{
    /// <summary>
    /// Which lines a flow's script has, in what order and how far in. What each line says is its
    /// writer's.
    /// </summary>
    public sealed class PrinterTests
    {
        private const string HEADER = "Script Language: v1\nFlow:    Shop\nId:      8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111\nKind:    automation\n";

        private readonly FlowScriptSchema _schema = new FlowScriptSchema
        {
            Flow = new Flow { Name = "Shop", PublicId = Guid.Parse("8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111") },
        };

        private string Print()
        {
            return Printer.Write(_schema).ReplaceLineEndings("\n");
        }

        private FlowStep Add(int orderNumber, FlowStep step, FlowStep? parent = null)
        {
            step.OrderNumber = orderNumber;
            step.ParentFlowStep = parent;
            _schema.Steps.Add(step);

            return step;
        }

        private FlowStep AddLoop(int orderNumber, string name, FlowStep? parent = null)
        {
            return Add(orderNumber, new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = name, LoopCount = 2 }, parent);
        }

        private FlowStep AddWait(int orderNumber, int milliseconds, FlowStep? parent = null)
        {
            return Add(orderNumber, new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = milliseconds }, parent);
        }

        // ================================================================
        // The header
        // ================================================================

        [Fact]
        public void A_flow_with_nothing_in_it_is_its_own_lines_and_no_steps()
        {
            Print().ShouldBe(HEADER + "\nSteps:\n");
        }

        // A blank line of it is a bare #, so that it is not the end of the description.
        [Theory]
        [InlineData("Logs in.", "  # Logs in.\n")]
        [InlineData("Logs in.\n\nThen shops.", "  # Logs in.\n  #\n  # Then shops.\n")]
        [InlineData("Logs in.\r\nThen shops.", "  # Logs in.\n  # Then shops.\n")]
        public void The_description_is_a_comment_for_each_of_its_lines(string description, string lines)
        {
            _schema.Flow.Description = description;

            Print().ShouldBe(HEADER + "Description:\n" + lines + "\nSteps:\n");
        }

        [Theory]
        [InlineData("   ")]
        [InlineData("\r\n\r\n")]
        public void A_blank_description_is_left_out(string description)
        {
            _schema.Flow.Description = description;

            Print().ShouldBe(HEADER + "\nSteps:\n");
        }

        // A child after its parent, so that the name it is inside of has always been read. By name,
        // capitals first, so that the same flow is the same file on every computer.
        [Fact]
        public void Areas_are_in_the_order_of_their_names_with_the_ones_inside_them_below()
        {
            FlowArea zebra = new FlowArea { Name = "Zebra", Type = FlowAreaTypeEnum.MONITOR };
            _schema.Areas.AddRange(
            [
                new FlowArea { Name = "a badge", ParentFlowArea = zebra, Width = 1, Height = 1 },
                new FlowArea { Name = "apple", Type = FlowAreaTypeEnum.MONITOR },
                new FlowArea { Name = "Header", ParentFlowArea = zebra, Width = 2, Height = 2 },
                zebra,
                new FlowArea { Name = "Screen", Type = FlowAreaTypeEnum.MONITOR },
            ]);

            Print().ShouldBe(HEADER + """

                Areas:
                  <[ Screen ]>        monitor primary
                  <[ Zebra ]>         monitor primary
                  <[ Header ]>        inside <[ Zebra ]>   offset 0 0  size 2 2
                  <[ a badge ]>       inside <[ Zebra ]>   offset 0 0  size 1 1
                  <[ apple ]>         monitor primary

                Steps:

                """.ReplaceLineEndings("\n"));
        }

        [Fact]
        public void Points_are_in_the_order_of_their_names()
        {
            _schema.Points.AddRange([new FlowPoint { Name = "menu" }, new FlowPoint { Name = "Origin" }, new FlowPoint { Name = "Corner" }]);

            Print().ShouldBe(HEADER + """

                Points:
                  <[ Corner ]>        on screen   offset 0 0
                  <[ Origin ]>        on screen   offset 0 0
                  <[ menu ]>          on screen   offset 0 0

                Steps:

                """.ReplaceLineEndings("\n"));
        }

        [Fact]
        public void Inputs_are_in_the_order_they_are_asked_in()
        {
            _schema.Inputs.AddRange([new FlowInput { Name = "a", OrderNumber = 2 }, new FlowInput { Name = "b", OrderNumber = 0 }, new FlowInput { Name = "c", OrderNumber = 1 }]);

            Print().ShouldBe(HEADER + "\nInputs:\n  <[ b ]>\n  <[ c ]>\n  <[ a ]>\n\nSteps:\n");
        }

        // The bots of this computer that the flow sends through, not every one it has.
        [Fact]
        public void Each_bot_a_step_sends_through_is_listed_once()
        {
            string[] names = ["Night shift", "Alerts", "Night shift", "alerts"];
            for (int i = 0; i < names.Length; i++)
                _schema.DiscordBots[Add(i, new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "done" })] = new DiscordBotReference { Name = names[i] };

            Print().ShouldStartWith(HEADER + "\nDiscord Bots:\n  <[ Alerts ]>\n  <[ Night shift ]>\n\nSteps:\n", Case.Sensitive);
        }

        [Fact]
        public void Each_template_a_step_searches_for_is_listed_once()
        {
            FlowTemplate login = new FlowTemplate { Name = "login.png", ClickOffsetX = 1, ClickOffsetY = 2 };
            FlowTemplate logo = new FlowTemplate { Name = "Logo.png" };
            FlowTemplate cart = new FlowTemplate { Name = "cart.png" };
            Add(0, new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = login }, new FlowStepTemplate { FlowTemplate = logo }] });
            Add(1, new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = cart }, new FlowStepTemplate { FlowTemplate = login }] });

            Print().ShouldStartWith(HEADER + """

                Templates:
                  <[ Logo.png ]>              click 0 0
                  <[ cart.png ]>              click 0 0
                  <[ login.png ]>             click 1 2

                Steps:

                """.ReplaceLineEndings("\n"), Case.Sensitive);
        }

        [Fact]
        public void Every_section_has_its_place_and_a_blank_line_after_it()
        {
            _schema.Flow.Description = "Shops.";
            _schema.Areas.Add(new FlowArea { Name = "Screen", Type = FlowAreaTypeEnum.MONITOR });
            _schema.Points.Add(new FlowPoint { Name = "Corner" });
            _schema.Inputs.Add(new FlowInput { Name = "email" });
            Add(0, new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Login", FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = new FlowTemplate { Name = "login.png" } }] });
            _schema.DiscordBots[Add(1, new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "done" })] = new DiscordBotReference { Name = "Alerts" };

            Print().ShouldBe(HEADER + """
                Description:
                  # Shops.

                Areas:
                  <[ Screen ]>        monitor primary

                Points:
                  <[ Corner ]>        on screen   offset 0 0

                Inputs:
                  <[ email ]>

                Discord Bots:
                  <[ Alerts ]>

                Templates:
                  <[ login.png ]>             click 0 0

                Steps:

                Find Image      <[ Login ]>   template <[ login.png ]> accuracy 0.8

                Notify          <[ done ]>   through <[ Alerts ]>

                """.ReplaceLineEndings("\n"));
        }

        // ================================================================
        // The steps
        // ================================================================

        [Fact]
        public void Steps_are_in_their_order_each_level_a_space_further_in()
        {
            FlowStep retry = AddLoop(1, "Retry");
            AddWait(2, 500);
            AddWait(2, 400, retry);
            FlowStep inner = AddLoop(1, "Inner", retry);
            AddWait(0, 200, retry);
            AddWait(0, 300, inner);
            AddWait(0, 100);

            Print().ShouldBe(HEADER + """

                Steps:

                Wait            100ms

                Loop            <[ Retry ]>   2 times
                 Wait            200ms
                 Loop            <[ Inner ]>   2 times
                  Wait            300ms
                 Wait            400ms

                Wait            500ms

                """.ReplaceLineEndings("\n"));
        }

        [Fact]
        public void A_comment_stands_above_its_step_as_far_in_as_the_step()
        {
            FlowStep retry = AddLoop(0, "Retry");
            retry.CodeComment = "Slow at night.";
            AddWait(0, 100, retry).CodeComment = "First.\r\n\r\nThird.";
            AddWait(1, 200, retry).CodeComment = "  ";

            Print().ShouldBe(HEADER + """

                Steps:

                # Slow at night.
                Loop            <[ Retry ]>   2 times
                 # First.
                 #
                 # Third.
                 Wait            100ms
                 Wait            200ms

                """.ReplaceLineEndings("\n"));
        }

        // An empty one says nothing, unless its comment says why it is empty.
        [Fact]
        public void A_branch_with_nothing_in_it_is_left_out()
        {
            FlowStep both = Add(0, new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Both" });
            AddWait(0, 100, Add(0, new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS }, both));
            AddWait(0, 200, Add(1, new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE }, both));
            FlowStep none = Add(1, new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "None" });
            Add(0, new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS }, none);
            Add(1, new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, CodeComment = " " }, none);
            FlowStep said = Add(2, new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Said" });
            Add(0, new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, CodeComment = "Already open." }, said);
            Add(1, new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE }, said);

            Print().ShouldBe(HEADER + """

                Steps:

                Find Image      <[ Both ]>
                 Success:
                  Wait            100ms
                 Failure:
                  Wait            200ms

                Find Image      <[ None ]>

                Find Image      <[ Said ]>
                 # Already open.
                 Success:

                """.ReplaceLineEndings("\n"));
        }

        // Only a branch is left out for being empty.
        [Fact]
        public void A_loop_with_nothing_in_it_is_kept()
        {
            AddLoop(0, "Retry");

            Print().ShouldBe(HEADER + "\nSteps:\n\nLoop            <[ Retry ]>   2 times\n");
        }

        [Fact]
        public void A_disabled_step_has_the_word_before_its_line_and_the_steps_in_it_do_not()
        {
            FlowStep retry = AddLoop(0, "Retry");
            retry.IsDisabled = true;
            retry.CodeComment = "Off for now.";
            AddWait(0, 100, retry);

            Print().ShouldBe(HEADER + """

                Steps:

                # Off for now.
                Disabled Loop            <[ Retry ]>   2 times
                 Wait            100ms

                """.ReplaceLineEndings("\n"));
        }

        // A stack of its own, as the walker keeps: .NET cannot catch a stack overflow, so the backend
        // would close. On a small stack, a printer calling itself for each level runs out first.
        [Fact]
        public void A_flow_nested_ten_thousand_deep_prints_to_the_bottom()
        {
            const int DEPTH = 10000;
            const int STACK_SIZE = 256 * 1024;

            FlowStep? parent = null;
            for (int level = 1; level <= DEPTH; level++)
                parent = AddLoop(0, "Loop " + level, parent);

            AddWait(1, 200, parent);
            AddWait(0, 100, parent);
            AddWait(1, 300);

            string? script = null;
            Exception? error = null;
            Thread thread = new Thread(() =>
            {
                try
                {
                    script = Print();
                }
                catch (Exception exception)
                {
                    error = exception;
                }
            }, STACK_SIZE);
            thread.Start();
            thread.Join();

            // The bottom two, a space in for each level and in their order, then the step after.
            string indent = new string(' ', DEPTH);
            error.ShouldBeNull();
            script.ShouldNotBeNull().EndsWith($"\n{indent}Wait            100ms\n{indent}Wait            200ms\n\nWait            300ms\n", StringComparison.Ordinal).ShouldBeTrue();
        }

        // ================================================================
        // One step on its own, as its form shows it
        // ================================================================

        [Fact]
        public void A_step_on_its_own_has_its_comment_and_no_indent()
        {
            FlowStep wait = AddWait(3, 800, AddLoop(0, "Retry"));
            wait.CodeComment = "First.\nSecond.";
            wait.IsDisabled = true;

            Printer.WriteStep(wait, null, null).ReplaceLineEndings("\n").ShouldBe("# First.\n# Second.\nDisabled Wait            800ms");
        }

        [Fact]
        public void A_step_on_its_own_names_the_flow_it_calls_and_the_bot_it_sends_through()
        {
            FlowStep pay = new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay" };
            SubFlowReference checkout = new SubFlowReference { Name = "Checkout", PublicId = Guid.Parse("3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d") };
            FlowStep notify = new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "done" };

            Printer.WriteStep(pay, checkout, null).ShouldBe("Sub Flow        <[ Pay ]>   <[ Checkout ]>   id <[ 3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d ]>");
            Printer.WriteStep(pay, null, null).ShouldBe("Sub Flow        <[ Pay ]>   <[  ]>");
            Printer.WriteStep(notify, null, new DiscordBotReference { Name = "Alerts" }).ShouldBe("Notify          <[ done ]>   through <[ Alerts ]>");
            Printer.WriteStep(notify, null, null).ShouldBe("Notify          <[ done ]>");
        }

        // Rather than a line nothing could read back.
        [Fact]
        public void A_type_of_step_with_no_writer_is_an_error()
        {
            FlowStep step = new FlowStep { FlowStepType = (FlowStepTypeEnum)999 };

            Should.Throw<InvalidOperationException>(() => Printer.StepWriter(step, _schema)).Message.ShouldBe("No writer writes a 999 step.");
        }
    }
}
