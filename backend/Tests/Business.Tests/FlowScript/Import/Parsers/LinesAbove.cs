using Business.FlowScript.Diagnostics;
using Business.FlowScript.Import.Parsers;
using Business.FlowScript.Models;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Import.Parsers
{
    /// <summary>
    /// What the lines above the one being read declared: a row of each kind a line can name.
    /// </summary>
    internal sealed class LinesAbove
    {
        public FlowArea Browser { get; } = new FlowArea { Name = "Browser" };
        public FlowArea Badge { get; }
        public FlowPoint Origin { get; } = new FlowPoint { Name = "Origin" };
        public FlowStep Total { get; } = new FlowStep { Name = "Read the total" };
        public FlowTemplate Button { get; } = new FlowTemplate { Name = "login-button.png", ClickOffsetX = 20, ClickOffsetY = 6 };
        public DiscordBotReference Alerts { get; } = new DiscordBotReference { Name = "Alerts" };

        /// <summary>What the scope reported, which is nothing for a name declared here.</summary>
        public List<Diagnostic> Diagnostics { get; } = new List<Diagnostic>();

        public ScriptScope Scope { get; }

        public LinesAbove()
        {
            Badge = new FlowArea { Name = "Cart badge", ParentFlowArea = Browser };
            Scope = new ScriptScope(Diagnostics);

            ScriptToken above = TestLine.Tokens("above")[0];
            Scope.Declare(Browser, above);
            Scope.Declare(Badge, above);
            Scope.Declare(Origin, above);
            Scope.Declare(Total, above);
            Scope.Declare(Button, above);
            Scope.Declare(Alerts, above);
        }
    }
}
