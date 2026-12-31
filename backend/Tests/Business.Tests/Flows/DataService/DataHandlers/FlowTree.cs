using Core.Enums;
using Core.Models.Database;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Tests.Shared;

namespace Business.Tests.Flows
{
    /// <summary>Steps to save with a flow, and a saved flow as its tree shows it.</summary>
    internal static class FlowTree
    {
        public static FlowStep Step(FlowStepTypeEnum type, string name, FlowStep? parent = null)
        {
            return new FlowStep { FlowStepType = type, Name = name, ParentFlowStep = parent };
        }

        public static FlowStep Loop(string name, FlowStep? parent = null)
        {
            return Step(FlowStepTypeEnum.LOOP, name, parent);
        }

        /// <summary>A search, its Success and its Failure, as every saved one has them.</summary>
        public static FlowStep[] Search(string name, FlowStep? parent = null)
        {
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, name, parent);

            return [find, Step(FlowStepTypeEnum.SUCCESS, "Success", find), Step(FlowStepTypeEnum.FAILURE, "Failure", find)];
        }

        /// <summary>Gives the saved steps the numbers the page leaves: a list begins at 1, and a deleted step's is missing.</summary>
        public static void NumberAsThePage(TestDatabase database)
        {
            using AppDbContext db = database.CreateDbContext();
            db.FlowSteps.ExecuteUpdate(x => x.SetProperty(step => step.OrderNumber, step => (step.OrderNumber * 2) + 1));
        }

        /// <summary>"  1 Failure" is the second step under the one above it.</summary>
        public static List<string> Tree(TestDatabase database, int flowId)
        {
            using AppDbContext db = database.CreateDbContext();
            List<FlowStep> steps = db.FlowSteps.AsNoTracking().Where(x => x.RootId == flowId).OrderByDescending(x => x.OrderNumber).ToList();
            steps.ShouldAllBe(x => (x.ParentFlowStepId == null) == (x.FlowId == flowId), "a step stands in its flow or under another step, never both");

            ILookup<int?, FlowStep> children = steps.ToLookup(x => x.ParentFlowStepId);
            Stack<(FlowStep Step, string Indent)> pending = new Stack<(FlowStep, string)>(children[null].Select(x => (x, string.Empty)));
            List<string> lines = [];

            while (pending.TryPop(out (FlowStep Step, string Indent) next))
            {
                lines.Add($"{next.Indent}{next.Step.OrderNumber} {next.Step.Name}");
                foreach (FlowStep child in children[next.Step.Id])
                    pending.Push((child, next.Indent + "  "));
            }

            return lines;
        }
    }
}
