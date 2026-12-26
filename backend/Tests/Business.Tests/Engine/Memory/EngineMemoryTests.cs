using Business.Engine.Memory;
using Core.Models.Database;
using Tests.Shared.Fakes;

namespace Business.Tests.Engine.Memory
{
    /// <summary>
    /// What an execution knows while it walks. A secret input's value is filled in where a step
    /// needs it, and written as its name again in whatever somebody reads.
    /// </summary>
    public sealed class EngineMemoryTests
    {
        private const int SIGN_IN = 1;

        private readonly EngineMemory _memory = new EngineMemory(new FakeImageCodecService(), TimeProvider.System);

        private void Start(params (string Name, string Value, bool IsSecret)[] inputs)
        {
            Dictionary<int, FlowStep> stepsById = new Dictionary<int, FlowStep> { [SIGN_IN] = new FlowStep { Id = SIGN_IN, Name = "Sign in" } };
            List<string> secretNames = inputs
                .Where(x => x.IsSecret)
                .Select(x => x.Name)
                .ToList();

            _memory.Reset(stepsById, inputs.ToDictionary(x => x.Name, x => x.Value), secretNames, keepsScreenshots: false);
        }

        [Theory]
        [InlineData("login --user anna --password hunter2", "login --user anna --password {{password}}")]
        [InlineData("hunter2,hunter2", "{{password}},{{password}}")]
        [InlineData("\"hunter2\" is not a key.", "\"{{password}}\" is not a key.")]
        [InlineData("Hunter2 is somebody else.", "Hunter2 is somebody else.")]
        [InlineData("login --user anna", "login --user anna")]
        [InlineData("", "")]
        [InlineData(null, null)]
        public void A_secret_is_written_as_its_name_and_any_other_input_stays(string? text, string? hidden)
        {
            Start(("user", "anna", false), ("password", "hunter2", true));

            _memory.HideSecrets(text).ShouldBe(hidden);
        }

        [Fact]
        public void One_secret_inside_another_leaves_nothing_of_the_longer_one()
        {
            Start(("old password", "hunter2", true), ("new password", "hunter2-hunter22", true));

            _memory.HideSecrets("From hunter2 to hunter2-hunter22.").ShouldBe("From {{old password}} to {{new password}}.");
        }

        [Fact]
        public void A_new_execution_hides_its_own_secrets_and_not_the_last_ones()
        {
            Start(("password", "hunter2", true));
            Start(("token", "abc123", true));

            _memory.HideSecrets("hunter2 abc123").ShouldBe("hunter2 {{token}}");
        }

        [Fact]
        public void A_step_below_reads_the_value_as_it_was_before_its_secrets_were_hidden()
        {
            Start(("password", "hunter2", true));
            ExecutionStep signIn = ExecutionStep.Success();
            signIn.Value = "Signed in with hunter2";

            _memory.RecordExecutionStep(SIGN_IN, signIn);
            signIn.Value = _memory.HideSecrets(signIn.Value);

            _memory.GetValueFrom(SIGN_IN).ShouldBe("Signed in with hunter2");
            _memory.TranslateVariables("{{Sign in}}.").Text.ShouldBe("Signed in with hunter2.");
            _memory.GetExecutionStepFrom(SIGN_IN).ShouldNotBeNull().Value.ShouldBe("Signed in with {{password}}");
        }

        [Fact]
        public void A_value_goes_with_its_step()
        {
            Start();
            _memory.RecordExecutionStep(SIGN_IN, new ExecutionStep { Value = "first" });
            _memory.RecordExecutionStep(SIGN_IN, new ExecutionStep { Value = "second" });
            _memory.GetValueFrom(SIGN_IN).ShouldBe("second");

            _memory.ForgetExecutionStep(SIGN_IN);
            _memory.GetValueFrom(SIGN_IN).ShouldBeNull();

            _memory.RecordExecutionStep(SIGN_IN, new ExecutionStep { Value = "third" });
            Start();
            _memory.GetValueFrom(SIGN_IN).ShouldBeNull();
        }
    }
}
