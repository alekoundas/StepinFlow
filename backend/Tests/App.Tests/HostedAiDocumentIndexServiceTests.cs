using Microsoft.Extensions.DependencyInjection;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace App.Tests
{
    /// <summary>The guide's index, made beside the start. Whatever comes of it the app goes on, and the log says which it was.</summary>
    public sealed class HostedAiDocumentIndexServiceTests : IAsyncDisposable
    {
        private readonly TestHost _host = new TestHost(x => x.AddHostedService<HostedAiDocumentIndexService>());

        public ValueTask DisposeAsync()
        {
            return _host.DisposeAsync();
        }

        private async Task<string> LoggedAsync()
        {
            await _host.StartAsync();
            await _host.HostedService<HostedAiDocumentIndexService>().ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(30), Ct);

            return _host.Log.Entries.ShouldHaveSingleItem();
        }

        [Fact]
        public async Task It_is_there_before_the_first_question()
        {
            TestModelFiles.WriteTextEmbedder(_host.Paths, "loop");

            (await LoggedAsync()).ShouldBe("Information: Ai document index is ready.");

            Directory.GetFiles(_host.Paths.GetAiDocumentsIndexDataPath()).ShouldHaveSingleItem();
        }

        [Fact]
        public async Task Closing_the_app_does_not_wait_for_it()
        {
            TestModelFiles.WriteTextEmbedder(_host.Paths, "loop");

            await _host.StartAsync();
            await _host.StopAsync();

            _host.Log.Entries.ShouldBeEmpty();
            Directory.GetFiles(_host.Paths.GetAiDocumentsIndexDataPath()).ShouldBeEmpty();
        }

        [Fact]
        public async Task Without_its_model_there_is_none()
        {
            (await LoggedAsync()).ShouldStartWith("Warning: Ai document index is unavailable");
        }

        [Fact]
        public async Task One_that_cannot_be_kept_does_not_stop_the_app()
        {
            TestModelFiles.WriteTextEmbedder(_host.Paths, "loop");
            string folder = _host.Paths.GetAiDocumentsIndexDataPath();
            Directory.Delete(folder);
            File.WriteAllText(folder, "A file where its folder goes.");

            (await LoggedAsync()).ShouldStartWith("Error: Building the ai document index failed.");

            _host.StoppedAsync().IsCompleted.ShouldBeFalse();
        }
    }
}
