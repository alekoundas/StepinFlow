using System.Collections.Concurrent;
using System.Net;

namespace Tests.Shared.Fakes
{
    /// <summary>The network: each address answers what a test says. Nothing is at any other, as with no connection.</summary>
    public sealed class FakeWeb : HttpMessageHandler
    {
        private readonly ConcurrentDictionary<string, Answer> _answers = new ConcurrentDictionary<string, Answer>();

        /// <summary>Each request, as "POST https://… body".</summary>
        public List<string> Requests { get; } = new List<string>();

        public FakeWeb Answers(string address, HttpStatusCode status, string body = "")
        {
            _answers[address] = new Answer(status, _ => Task.FromResult(body));
            return this;
        }

        /// <summary>Answers by what it is sent, and as late as a test likes.</summary>
        public FakeWeb Answers(string address, Func<string, Task<string>> bodyFor)
        {
            _answers[address] = new Answer(HttpStatusCode.OK, bodyFor);
            return this;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string address = request.RequestUri!.ToString();
            string sent = string.Empty;
            if (request.Content != null)
                sent = await request.Content.ReadAsStringAsync(cancellationToken);

            lock (Requests)
                Requests.Add($"{request.Method} {address} {sent}".TrimEnd());

            if (!_answers.TryGetValue(address, out Answer? answer))
                throw new HttpRequestException($"Nothing is at {address}.");

            string body = await answer.BodyFor(sent).WaitAsync(cancellationToken);
            return new HttpResponseMessage(answer.Status) { Content = new StringContent(body), RequestMessage = request };
        }

        private sealed record Answer(HttpStatusCode Status, Func<string, Task<string>> BodyFor);
    }
}
