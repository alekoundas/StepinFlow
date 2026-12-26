using Business.Engine.Memory;
using Core.Models.Database;
using Tests.Shared.Fakes;

namespace Business.Tests.Engine.Memory
{
    /// <summary>What an execution knows while it walks.</summary>
    public sealed class EngineMemoryTests
    {
        private const int SIGN_IN = 1;

        private readonly EngineMemory _memory = new EngineMemory(new FakeImageCodecService(), TimeProvider.System);

        private void Start()
        {
            Dictionary<int, FlowStep> stepsById = new Dictionary<int, FlowStep> { [SIGN_IN] = new FlowStep { Id = SIGN_IN, Name = "Sign in" } };

            _memory.Reset(stepsById, new Dictionary<string, string>(), keepsScreenshots: false);
        }

        [Fact]
        public void A_value_goes_with_its_step()
        {
            Start();
            _memory.RecordExecutionStep(SIGN_IN, new ExecutionStep { Value = "first" });
            _memory.RecordExecutionStep(SIGN_IN, new ExecutionStep { Value = "second" });
            _memory.TranslateVariables("{{Sign in}}").Text.ShouldBe("second");

            _memory.ForgetExecutionStep(SIGN_IN);
            _memory.GetExecutionStepFrom(SIGN_IN).ShouldBeNull();

            _memory.RecordExecutionStep(SIGN_IN, new ExecutionStep { Value = "third" });
            Start();
            _memory.GetExecutionStepFrom(SIGN_IN).ShouldBeNull();
        }
    }
}
