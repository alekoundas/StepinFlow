using System.Reflection;

using Core.Models.Database;

using DataAccess;

using Microsoft.EntityFrameworkCore;
using static Tests.Shared.TestToken;

namespace Business.Tests.FlowScript
{
    /// <summary>
    /// A flow's rows, loaded to be compared across an import. The ids change, so a step is matched by
    /// its place in the tree and the rest by name, and what a row points at by that row's place or name.
    /// </summary>
    public sealed class ScriptRows
    {
        // Ids and timestamps are the database's, not the flow's.
        private static readonly string[] NotFacts =
        [
            "Id", "CreatedOn", "UpdatedOn", "FlowId", "RootId", "ParentFlowAreaId", "FlowAreaId", "FlowStepId",
            "ParentFlowStepId", "FlowPointId", "FlowPointEndId", "FlowStepReferenceId", "FlowStepReferenceEndId", "SubFlowId",
            "FlowTemplateId",
        ];

        public Flow Flow { get; set; } = null!;
        public List<FlowArea> Areas { get; set; } = [];
        public List<FlowPoint> Points { get; set; } = [];
        public List<FlowStep> Steps { get; set; } = [];
        public List<FlowStepTemplate> Templates { get; set; } = [];
        public List<FlowInput> Inputs { get; set; } = [];

        public static async Task<ScriptRows> LoadAsync(IDbContextFactory<AppDbContext> factory, int flowId)
        {
            await using AppDbContext db = await factory.CreateDbContextAsync(Ct);

            return new ScriptRows
            {
                Flow = await db.Flows.AsNoTracking().SingleAsync(x => x.Id == flowId, Ct),
                Areas = await db.FlowAreas.AsNoTracking().Where(x => x.FlowId == flowId).ToListAsync(Ct),
                Points = await db.FlowPoints.AsNoTracking().Where(x => x.FlowId == flowId).ToListAsync(Ct),
                Steps = await db.FlowSteps.AsNoTracking().Where(x => x.RootId == flowId).ToListAsync(Ct),
                Templates = await db.FlowStepTemplates.AsNoTracking().Include(x => x.FlowTemplate).Where(x => x.FlowStep.RootId == flowId).ToListAsync(Ct),
                Inputs = await db.FlowInputs.AsNoTracking().Where(x => x.FlowId == flowId).ToListAsync(Ct),
            };
        }

        /// <summary>Every row that is new, gone or different.</summary>
        public static List<string> RowsThatChanged(ScriptRows before, ScriptRows after)
        {
            List<string> changed = new List<string>();
            changed.AddRange(Differences(before.Flow, after.Flow));

            // Each match is taken out, so what is left at the end is new.
            Dictionary<string, FlowStep> steps = after.Steps.ToDictionary(after.PlaceOf);
            Dictionary<string, FlowArea> areas = after.Areas.ToDictionary(x => x.Name);
            Dictionary<string, FlowPoint> points = after.Points.ToDictionary(x => x.Name);
            Dictionary<string, FlowInput> inputs = after.Inputs.ToDictionary(x => x.Name);
            Dictionary<string, FlowStepTemplate> templates = after.Templates.ToDictionary(after.PlaceOf);

            foreach (FlowStep step in before.Steps)
            {
                string place = before.PlaceOf(step);
                steps.Remove(place, out FlowStep? match);

                changed.AddRange(Differences(step, match).Select(x => $"{place} {step.Name}: {x}"));
                if (match == null)
                    continue;

                if (before.AreaName(step.FlowAreaId) != after.AreaName(match.FlowAreaId))
                    changed.Add($"{place} {step.Name}: area");

                if (before.PointName(step.FlowPointId) != after.PointName(match.FlowPointId) || before.PointName(step.FlowPointEndId) != after.PointName(match.FlowPointEndId))
                    changed.Add($"{place} {step.Name}: point");

                if (before.StepPlace(step.FlowStepReferenceId) != after.StepPlace(match.FlowStepReferenceId) || before.StepPlace(step.FlowStepReferenceEndId) != after.StepPlace(match.FlowStepReferenceEndId))
                    changed.Add($"{place} {step.Name}: reference");

                if (step.SubFlowId != match.SubFlowId)
                    changed.Add($"{place} {step.Name}: sub-flow");
            }

            foreach (FlowArea area in before.Areas)
            {
                areas.Remove(area.Name, out FlowArea? match);

                changed.AddRange(Differences(area, match).Select(x => $"{area.Name}: {x}"));
                if (before.AreaName(area.ParentFlowAreaId) != after.AreaName(match?.ParentFlowAreaId))
                    changed.Add($"{area.Name}: parent");
            }

            foreach (FlowPoint point in before.Points)
            {
                points.Remove(point.Name, out FlowPoint? match);

                changed.AddRange(Differences(point, match).Select(x => $"{point.Name}: {x}"));
                if (before.AreaName(point.FlowAreaId) != after.AreaName(match?.FlowAreaId))
                    changed.Add($"{point.Name}: area");
            }

            foreach (FlowInput input in before.Inputs)
            {
                inputs.Remove(input.Name, out FlowInput? match);

                changed.AddRange(Differences(input, match).Select(x => $"{input.Name}: {x}"));
            }

            foreach (FlowStepTemplate template in before.Templates)
            {
                string place = before.PlaceOf(template);
                templates.Remove(place, out FlowStepTemplate? match);

                changed.AddRange(Differences(template, match).Select(x => $"{place} {template.FlowTemplate.Name}: {x}"));
                changed.AddRange(Differences(template.FlowTemplate, match?.FlowTemplate).Select(x => $"{place} {template.FlowTemplate.Name}: {x}"));
            }

            IEnumerable<string> added = [.. steps.Keys, .. areas.Keys, .. points.Keys, .. inputs.Keys, .. templates.Keys];
            changed.AddRange(added.Select(x => $"{x}: new"));

            return changed;
        }

        /// <summary>Every scalar the two rows disagree on, as "Field: before -> after".</summary>
        public static List<string> Differences(object before, object? after)
        {
            if (after == null)
                return ["missing"];

            List<string> differences = new List<string>();

            foreach (PropertyInfo property in before.GetType().GetProperties())
            {
                Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                bool isScalar = type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(byte[]);

                if (!isScalar || NotFacts.Contains(property.Name))
                    continue;

                object? left = property.GetValue(before);
                object? right = property.GetValue(after);

                bool same;
                if (left is byte[] leftBytes && right is byte[] rightBytes)
                    same = leftBytes.SequenceEqual(rightBytes);
                else
                    same = Equals(left, right);

                if (!same)
                    differences.Add($"{property.Name}: {left} -> {right}");
            }

            return differences;
        }

        private string? AreaName(int? id)
        {
            return Areas.SingleOrDefault(x => x.Id == id)?.Name;
        }

        private string? PointName(int? id)
        {
            return Points.SingleOrDefault(x => x.Id == id)?.Name;
        }

        private string? StepPlace(int? id)
        {
            FlowStep? step = Steps.SingleOrDefault(x => x.Id == id);
            if (step == null)
                return null;

            return PlaceOf(step);
        }

        // 12.1.0: the first child of the second child of the thirteenth step.
        private string PlaceOf(FlowStep step)
        {
            string place = $"{step.OrderNumber}";
            FlowStep? parent = Steps.SingleOrDefault(x => x.Id == step.ParentFlowStepId);

            while (parent != null)
            {
                place = $"{parent.OrderNumber}.{place}";
                int? next = parent.ParentFlowStepId;
                parent = Steps.SingleOrDefault(x => x.Id == next);
            }

            return place;
        }

        // 12 template 0: the first template of the thirteenth step.
        private string PlaceOf(FlowStepTemplate template)
        {
            return $"{StepPlace(template.FlowStepId)} template {template.OrderNumber}";
        }
    }
}
