namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>What starts the application whose window was picked. A game's Steam link is LaunchCommandHelper's to test.</summary>
    public sealed class GetLookupLaunchCommandHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Fact]
        public async Task A_path_with_a_space_comes_in_quotes()
        {
            string program = Path.Combine(_app.Paths.GetAppDataPath(), "My game", "game");
            _app.Processes.Launchers[7] = program;

            (await _app.CallAsync<string>("Lookup.launchCommand", 7)).ShouldBe($"\"{program}\"");
        }

        [Fact]
        public async Task A_program_that_cannot_be_read_leaves_the_field_empty()
        {
            (await _app.CallAsync<string>("Lookup.launchCommand", 8)).ShouldBeEmpty();
        }
    }
}
