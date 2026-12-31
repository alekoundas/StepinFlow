using Core.Enums;
using Core.Models.Database;

namespace Business.Tests.Flows
{
    /// <summary>A flow's steps in memory: each comes after the ones added before it, under the step it is given.</summary>
    internal sealed class StepTree
    {
        public List<FlowStep> Steps { get; } = [];

        public FlowStep Add(FlowStepTypeEnum type, string name, FlowStep? parent = null)
        {
            FlowStep step = new FlowStep { Id = Steps.Count + 1, FlowStepType = type, Name = name, ParentFlowStepId = parent?.Id, OrderNumber = Steps.Count };
            Steps.Add(step);

            return step;
        }

        /// <summary>A new Success of the step, to add others under.</summary>
        public FlowStep Success(FlowStep step)
        {
            return Add(FlowStepTypeEnum.SUCCESS, "Success", step);
        }

        /// <summary>A new Failure of the step, to add others under.</summary>
        public FlowStep Failure(FlowStep step)
        {
            return Add(FlowStepTypeEnum.FAILURE, "Failure", step);
        }

        public FlowStep Keys(string name, string keys, KeyboardKeyActionTypeEnum? keyAction, FlowStep? parent = null)
        {
            FlowStep step = Add(FlowStepTypeEnum.KEYBOARD_INPUT, name, parent);
            (step.KeyboardInputType, step.KeyboardInputText, step.KeyboardKeyActionType) = (KeyboardInputTypeEnum.COMBINATION, keys, keyAction);

            return step;
        }

        public FlowStep Typing(string name, string text, FlowStep? parent = null)
        {
            FlowStep step = Add(FlowStepTypeEnum.KEYBOARD_INPUT, name, parent);
            step.KeyboardInputText = text;

            return step;
        }
    }
}
