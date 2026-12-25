using Core.Enums;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What a command step can do. Each one's command is ShellCommandModeCatalog's to test.</summary>
    public sealed class GetLookupShellCommandModesHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task Every_mode_a_step_can_have_is_offered_in_words()
        {
            IReadOnlyList<ShellCommandModeDto> modes = await _app.CallAsync<IReadOnlyList<ShellCommandModeDto>>("Lookup.shellCommandModes");

            modes.Select(x => x.Mode).ShouldBe(Enum.GetValues<ShellCommandModeEnum>(), ignoreOrder: true);
            modes.ShouldAllBe(x => x.Label.Length > 0 && x.Description.Length > 0);
        }
    }
}
