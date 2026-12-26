using Business.Engine.Memory;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Database;

namespace Business.Engine.Workers
{
    /// <summary>
    /// Tests what an earlier step produced.
    /// </summary>
    internal class CheckValueStepWorker : IStepWorker
    {
        public Task<ExecutionStep> ExecuteAsync(FlowStep step, IEngineMemory memory, CancellationToken ct)
        {
            // Validate.
            if (step.FlowStepReferenceId == null)
                return Task.FromResult(ExecutionStep.Failure("There is no step to read a value from."));

            ExecutionStep? source = memory.GetExecutionStepFrom(step.FlowStepReferenceId.Value);
            if (source == null)
                return Task.FromResult(ExecutionStep.Failure("The step this reads from has not executed."));

            // Execute.
            string value = source.Value ?? string.Empty;
            VariableTranslationResult expected = memory.TranslateVariables(step.ConditionText);
            VariableTranslationResult expectedEnd = memory.TranslateVariables(step.ConditionTextEnd);

            if (!expected.IsTranslated || !expectedEnd.IsTranslated)
                return Task.FromResult(ExecutionStep.Failure(VariableTranslator.DescribeUntranslated([.. expected.Untranslated, .. expectedEnd.Untranslated])));

            bool satisfied = ConditionEvaluatorHelper.IsSatisfied(value, step.ConditionType, expected.Text, expectedEnd.Text);

            if (!satisfied)
            {
                ExecutionStep unsatisfied = ExecutionStep.Failure($"\"{value}\" does not satisfy {ConditionEvaluatorHelper.Describe(step)}.");
                unsatisfied.Value = value;
                return Task.FromResult(unsatisfied);
            }

            // The value carries on down, so a chain of checks all read the step that produced it.
            ExecutionStep checkedValue = ExecutionStep.Success(source.Location);
            checkedValue.Value = value;
            return Task.FromResult(checkedValue);
        }


    }
}
