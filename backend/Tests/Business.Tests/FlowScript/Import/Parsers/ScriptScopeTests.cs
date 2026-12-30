using Business.FlowScript.Diagnostics;
using Business.FlowScript.Enums;
using Business.FlowScript.Import.Parsers;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers
{
    public sealed class ScriptScopeTests
    {
        private static readonly ScriptToken Above = new ScriptToken(ScriptTokenKindEnum.QUOTE, "above", 3, 6);
        private static readonly ScriptToken Here = new ScriptToken(ScriptTokenKindEnum.QUOTE, "here", 7, 20);

        private readonly List<Diagnostic> _diagnostics = new List<Diagnostic>();
        private readonly ScriptScope _scope;

        public ScriptScopeTests()
        {
            _scope = new ScriptScope(_diagnostics);
        }

        // The only thing reported, at the token asked about.
        private void ShouldHaveReported(DiagnosticCodeEnum code, string message)
        {
            Diagnostic diagnostic = _diagnostics.ShouldHaveSingleItem();

            (diagnostic.Code, diagnostic.Severity, diagnostic.Line, diagnostic.Column).ShouldBe((code, DiagnosticSeverityEnum.ERROR, 7, 20));
            diagnostic.Message.ShouldBe(message);
            _diagnostics.Clear();
        }

        // ================================================================
        // Finding a row by its name
        // ================================================================

        // The row itself, so what a step holds and what the header declared are one.
        [Fact]
        public void A_name_finds_the_row_declared_with_it_whatever_its_case()
        {
            FlowArea area = new FlowArea { Name = "Browser" };
            FlowPoint point = new FlowPoint { Name = "Origin" };
            FlowStep step = new FlowStep { Name = "Read the total" };
            FlowTemplate template = new FlowTemplate { Name = "login.png" };
            DiscordBotReference bot = new DiscordBotReference { Name = "Alerts" };
            _scope.Declare(area, Above);
            _scope.Declare(point, Above);
            _scope.Declare(step, Above);
            _scope.Declare(template, Above);
            _scope.Declare(bot, Above);

            _scope.Area("BROWSER", Here).ShouldBeSameAs(area);
            _scope.ParentArea("browser", Here).ShouldBeSameAs(area);
            _scope.Point("ORIGIN", Here).ShouldBeSameAs(point);
            _scope.Step("read THE total", Here).ShouldBeSameAs(step);
            _scope.Template("Login.png", Here).ShouldBeSameAs(template);
            _scope.DiscordBot("alerts", Here).ShouldBeSameAs(bot);
            _scope.DeclaredDiscordBot("ALERTS").ShouldBeSameAs(bot);
            _diagnostics.ShouldBeEmpty();
        }

        [Fact]
        public void A_name_nothing_declares_finds_nothing_and_is_reported()
        {
            _scope.Area("Shop", Here).ShouldBeNull();
            ShouldHaveReported(DiagnosticCodeEnum.NAME_UNKNOWN, """Nothing above this line is called "Shop", so there is no area to point at.""");

            _scope.ParentArea("Shop", Here).ShouldBeNull();
            ShouldHaveReported(DiagnosticCodeEnum.NAME_UNKNOWN, """Nothing above this line is called "Shop", so there is no area to point at.""");

            _scope.Point("Corner", Here).ShouldBeNull();
            ShouldHaveReported(DiagnosticCodeEnum.NAME_UNKNOWN, """Nothing above this line is called "Corner", so there is no point to point at.""");

            _scope.Step("Login", Here).ShouldBeNull();
            ShouldHaveReported(DiagnosticCodeEnum.NAME_UNKNOWN, """Nothing above this line is called "Login", so there is no step to point at.""");

            _scope.Template("gone.png", Here).ShouldBeNull();
            ShouldHaveReported(DiagnosticCodeEnum.TEMPLATE_UNKNOWN, "\"gone.png\" has no line under Templates above, so nothing says where it is clicked.");

            _scope.DiscordBot("Night shift", Here).ShouldBeNull();
            ShouldHaveReported(DiagnosticCodeEnum.DISCORD_BOT_UNDECLARED, "\"Night shift\" is not under Discord Bots above, where a flow lists the bots it sends through.");
        }

        [Fact]
        public void A_name_finds_nothing_but_the_kind_of_row_it_was_declared_as()
        {
            _scope.Declare(new FlowArea { Name = "area" }, Above);
            _scope.Declare(new FlowPoint { Name = "point" }, Above);
            _scope.Declare(new FlowStep { Name = "step" }, Above);
            _scope.Declare(new FlowInput { Name = "input" }, Above);

            foreach (string name in new[] { "point", "step", "input" })
                _scope.Area(name, Here).ShouldBeNull(name);

            foreach (string name in new[] { "area", "step", "input" })
                _scope.Point(name, Here).ShouldBeNull(name);

            foreach (string name in new[] { "area", "point", "input" })
                _scope.Step(name, Here).ShouldBeNull(name);
        }

        // Named as declared, not as the line asking wrote them.
        [Fact]
        public void An_area_inside_another_takes_none_inside_itself()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            _scope.Declare(browser, Above);
            _scope.Declare(new FlowArea { Name = "Cart badge", ParentFlowArea = browser }, Above);

            _scope.ParentArea("CART BADGE", Here).ShouldBeNull();

            ShouldHaveReported(DiagnosticCodeEnum.AREA_TOO_DEEP, "\"Cart badge\" is already inside \"Browser\", and areas go one level deep.");
        }

        // ================================================================
        // One set of names
        // ================================================================

        [Fact]
        public void Steps_areas_points_and_inputs_share_one_set_of_names()
        {
            Action<string, ScriptToken, ScriptScope>[] kinds =
            [
                (name, at, scope) => scope.Declare(new FlowStep { Name = name }, at),
                (name, at, scope) => scope.Declare(new FlowArea { Name = name }, at),
                (name, at, scope) => scope.Declare(new FlowPoint { Name = name }, at),
                (name, at, scope) => scope.Declare(new FlowInput { Name = name }, at),
            ];

            foreach (Action<string, ScriptToken, ScriptScope> declareFirst in kinds)
            {
                foreach (Action<string, ScriptToken, ScriptScope> declareSecond in kinds)
                {
                    ScriptScope scope = new ScriptScope(_diagnostics);
                    declareFirst("Browser", Above, scope);
                    declareSecond("browser", Here, scope);

                    ShouldHaveReported(DiagnosticCodeEnum.NAME_DUPLICATE, "\"browser\" is already used above. Steps, areas, points and inputs share one set of names, because the script refers to them by name.");
                }
            }
        }

        [Fact]
        public void The_first_of_two_keeps_the_name()
        {
            FlowArea first = new FlowArea { Name = "Browser" };
            _scope.Declare(first, Above);
            _scope.Declare(new FlowArea { Name = "Browser" }, Here);
            _scope.Declare(new FlowPoint { Name = "Browser" }, Here);
            _scope.Declare(new FlowStep { Name = "Browser" }, Here);

            _scope.Area("Browser", Here).ShouldBeSameAs(first);
            _scope.Point("Browser", Here).ShouldBeNull();
            _scope.Step("Browser", Here).ShouldBeNull();
        }

        // Most steps have no name in the script, and nothing can point at one of them.
        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void Rows_without_a_name_are_no_duplicates_and_never_found(string name)
        {
            _scope.Declare(new FlowStep { Name = name }, Above);
            _scope.Declare(new FlowStep { Name = name }, Above);
            _scope.Declare(new FlowArea { Name = name }, Above);
            _scope.Declare(new DiscordBotReference { Name = name }, Above);
            _scope.Declare(new DiscordBotReference { Name = name }, Above);
            _diagnostics.ShouldBeEmpty();

            _scope.Step(name, Here).ShouldBeNull();
            _scope.Area(name, Here).ShouldBeNull();
            _scope.DiscordBot(name, Here).ShouldBeNull();
        }

        // A template is a file and a bot is named in Settings, so neither takes a name from the flow.
        [Fact]
        public void Templates_and_bots_have_names_of_their_own()
        {
            _scope.Declare(new FlowArea { Name = "Alerts.png" }, Above);
            _scope.Declare(new FlowTemplate { Name = "Alerts.png" }, Above);
            _scope.Declare(new DiscordBotReference { Name = "Alerts.png" }, Above);

            _diagnostics.ShouldBeEmpty();
        }

        // ================================================================
        // Templates and Discord bots
        // ================================================================

        // Reported and still found, so the steps that name it are not reported as well.
        [Theory]
        [InlineData("logo.jpg")]
        [InlineData("logo.PNG")]
        [InlineData("logo")]
        [InlineData("")]
        public void A_template_that_is_no_png_in_lowercase_is_reported(string name)
        {
            FlowTemplate template = new FlowTemplate { Name = name };

            _scope.Declare(template, Here);

            ShouldHaveReported(DiagnosticCodeEnum.TEMPLATE_NOT_PNG, $"\"{name}\" is not a .png. A template is a PNG file named in lowercase, such as \"login-button.png\".");
            _scope.Template(name, Here).ShouldBeSameAs(template);
        }

        // Two files whose names differ only in case are one file on Windows.
        [Theory]
        [InlineData("login.png")]
        [InlineData("Login.png")]
        public void A_template_described_twice_is_reported_and_stays_as_it_was_first(string second)
        {
            FlowTemplate first = new FlowTemplate { Name = "login.png" };
            _scope.Declare(first, Above);

            _scope.Declare(new FlowTemplate { Name = second }, Here);

            ShouldHaveReported(DiagnosticCodeEnum.TEMPLATE_DUPLICATE, $"\"{second}\" is already described above.");
            _scope.Template(second, Here).ShouldBeSameAs(first);
        }

        [Theory]
        [InlineData("Alerts")]
        [InlineData("alerts")]
        public void A_bot_listed_twice_is_reported_and_stays_as_it_was_first(string second)
        {
            DiscordBotReference first = new DiscordBotReference { Name = "Alerts" };
            _scope.Declare(first, Above);

            _scope.Declare(new DiscordBotReference { Name = second }, Here);

            ShouldHaveReported(DiagnosticCodeEnum.DISCORD_BOT_DUPLICATE, $"\"{second}\" is already under Discord Bots above.");
            _scope.DiscordBot(second, Here).ShouldBeSameAs(first);
        }
    }
}
