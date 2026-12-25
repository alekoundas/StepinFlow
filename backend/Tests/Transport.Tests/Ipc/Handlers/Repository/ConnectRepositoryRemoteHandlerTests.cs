using Core.Models.Dtos.Repository;
using System.Net;
using System.Net.Sockets;
using static Tests.Shared.TestToken;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>
    /// The remote's address in Settings. It takes HTTPS only, which no server of a test's can answer, so
    /// what connecting then does is GitRepositoryService's to test.
    /// </summary>
    public sealed class ConnectRepositoryRemoteHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();
        private readonly TestRepository _repository;

        public ConnectRepositoryRemoteHandlerTests()
        {
            _repository = new TestRepository(_app);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        [Theory]
        [InlineData("git@github.com:you/flows.git", "An SSH address is refused: the app reaches a remote over HTTPS, with a token. Copy the HTTPS address from the provider's page.")]
        [InlineData("http://github.com/you/flows.git", "The address has to start with https://, as https://github.com/you/flows.git does.")]
        [InlineData("https://you:made-up@github.com/you/flows.git", "Put the token in its own field, not in the address.")]
        public async Task An_address_it_cannot_use_says_which_one_to_give(string address, string refusal)
        {
            await _repository.StartAsync();

            (await _app.RefusedAsync("Repository.connect", new RepositoryConnectRequestDto { Url = address })).ShouldBe(refusal);
        }

        [Fact]
        public async Task An_address_where_no_git_answers_is_not_kept()
        {
            await _repository.StartAsync();
            using TcpListener nobody = new TcpListener(IPAddress.Loopback, 0);
            nobody.Start();
            _ = HangUpAsync(nobody);

            string address = $"https://{nobody.LocalEndpoint}/flows.git";
            string refusal = await _app.RefusedAsync("Repository.connect", new RepositoryConnectRequestDto { Url = address, Token = "made-up" });

            refusal.ShouldStartWith("The remote could not be reached: ");
            (await _app.CallAsync<RepositoryStatusDto>("Repository.getStatus")).RemoteUrl.ShouldBeNull();
        }

        [Fact]
        public async Task Until_the_app_has_made_the_repository_it_is_refused()
        {
            (await _app.RefusedAsync("Repository.connect", new RepositoryConnectRequestDto { Url = "https://localhost/flows.git" })).ShouldContain("valid Git repository");
        }

        private static async Task HangUpAsync(TcpListener listener)
        {
            while (!Ct.IsCancellationRequested)
            {
                using TcpClient caller = await listener.AcceptTcpClientAsync(Ct);
            }
        }
    }
}
