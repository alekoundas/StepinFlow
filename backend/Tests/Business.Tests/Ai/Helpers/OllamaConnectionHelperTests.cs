using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Business.Ai.Helpers;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai.Helpers
{
    /// <summary>How a connection to Ollama is opened, on real ports of this machine.</summary>
    public sealed class OllamaConnectionHelperTests
    {
        // Windows takes two seconds to give up on each refused address, which is what these tests rule out.
        private static readonly TimeSpan QUICK_ENOUGH = TimeSpan.FromSeconds(1.9);

        [Fact]
        public async Task Localhost_reaches_a_port_on_IPv4_without_waiting_on_IPv6()
        {
            using TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            Stopwatch watch = Stopwatch.StartNew();
            await using Stream stream = await OllamaConnectionHelper.ConnectAsync(new DnsEndPoint("localhost", port), Ct);

            watch.Elapsed.ShouldBeLessThan(QUICK_ENOUGH);
        }

        [Fact]
        public async Task Where_both_answer_it_is_IPv4_that_is_reached()
        {
            using TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            using TcpListener other = new TcpListener(IPAddress.IPv6Loopback, port);
            Assert.SkipUnless(CanStart(other), "nothing can listen on that port of IPv6");

            await using Stream stream = await OllamaConnectionHelper.ConnectAsync(new DnsEndPoint("localhost", port), Ct);

            NetworkStream reached = stream.ShouldBeOfType<NetworkStream>();
            reached.Socket.RemoteEndPoint.ShouldBeOfType<IPEndPoint>().Address.ShouldBe(IPAddress.Loopback);
        }

        [Fact]
        public async Task A_local_port_nothing_listens_on_is_given_up_on_quickly()
        {
            int port = FreePort();

            Stopwatch watch = Stopwatch.StartNew();
            HttpRequestException refused = await Should.ThrowAsync<HttpRequestException>(async () => await OllamaConnectionHelper.ConnectAsync(new DnsEndPoint("localhost", port), Ct));

            watch.Elapsed.ShouldBeLessThan(QUICK_ENOUGH);
            refused.Message.ShouldBe($"Nothing answered at localhost:{port}.");
            refused.InnerException.ShouldNotBeNull();
        }

        // This machine by its address on the network, as another PC knows it. Nothing leaves it.
        [Fact]
        public async Task An_address_elsewhere_that_answers_is_reached()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "its firewall asks about a program that listens on the network");
            Assert.SkipWhen(OwnAddress() == null, "this machine is on no network");
            using TcpListener listener = new TcpListener(OwnAddress()!, 0);
            listener.Start();
            IPEndPoint elsewhere = (IPEndPoint)listener.LocalEndpoint;

            await using Stream stream = await OllamaConnectionHelper.ConnectAsync(new DnsEndPoint(elsewhere.Address.ToString(), elsewhere.Port), Ct);

            using TcpClient reached = await listener.AcceptTcpClientAsync(Ct);
            reached.Connected.ShouldBeTrue();
        }

        // No system opens a connection to this address, so nothing leaves the machine.
        [Fact]
        public async Task An_address_elsewhere_that_cannot_be_reached_says_which()
        {
            HttpRequestException refused = await Should.ThrowAsync<HttpRequestException>(async () => await OllamaConnectionHelper.ConnectAsync(new DnsEndPoint("255.255.255.255", 11434), Ct));

            refused.Message.ShouldBe("Nothing answered at 255.255.255.255:11434.");
        }

        [Fact]
        public async Task Giving_up_is_passed_on()
        {
            using CancellationTokenSource given = new CancellationTokenSource();
            await given.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(async () => await OllamaConnectionHelper.ConnectAsync(new DnsEndPoint("localhost", FreePort()), given.Token));
        }

        [Fact]
        public async Task An_HttpClient_made_with_it_gets_its_answer()
        {
            using TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Task answering = AnswerOnceAsync(listener);

            using HttpClient client = new HttpClient(OllamaConnectionHelper.CreateHandler());
            string answer = await client.GetStringAsync(new Uri($"http://localhost:{port}/api/version"), Ct);

            answer.ShouldBe("here");
            await answering;
        }

        [Fact]
        public async Task An_HttpClient_made_with_it_gives_up_as_quickly()
        {
            int port = FreePort();
            using HttpClient client = new HttpClient(OllamaConnectionHelper.CreateHandler());

            Stopwatch watch = Stopwatch.StartNew();
            HttpRequestException refused = await Should.ThrowAsync<HttpRequestException>(() => client.GetStringAsync(new Uri($"http://localhost:{port}/api/version"), Ct));

            watch.Elapsed.ShouldBeLessThan(QUICK_ENOUGH);
            refused.Message.ShouldStartWith($"Nothing answered at localhost:{port}.");
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static async Task AnswerOnceAsync(TcpListener listener)
        {
            using TcpClient client = await listener.AcceptTcpClientAsync(Ct);
            await using NetworkStream stream = client.GetStream();

            byte[] request = new byte[1024];
            (await stream.ReadAsync(request, Ct)).ShouldBeGreaterThan(0);
            await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 4\r\nConnection: close\r\n\r\nhere"u8.ToArray(), Ct);
        }

        // Not where a machine has no IPv6, or another program is there.
        private static bool CanStart(TcpListener listener)
        {
            try
            {
                listener.Start();
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        private static IPAddress? OwnAddress()
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .SelectMany(x => x.GetIPProperties().UnicastAddresses)
                .Select(x => x.Address)
                .FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(x));
        }

        private static int FreePort()
        {
            using TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();

            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
    }
}
