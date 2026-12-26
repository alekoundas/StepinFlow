using System.Collections.Concurrent;
using System.Net;

namespace Tests.Shared.Fakes
{
    /// <summary>The network: each address answers what a test says. Nothing is at any other, as with no connection.</summary>
    public sealed class FakeWeb : HttpMessageHandler
    {
        private readonly ConcurrentDictionary<string, Func<HttpRequestMessage, Task<HttpResponseMessage>>> _answers = new ConcurrentDictionary<string, Func<HttpRequestMessage, Task<HttpResponseMessage>>>();

        /// <summary>Each request, as "POST https://… body".</summary>
        public List<string> Requests { get; } = new List<string>();

        /// <summary>Those nobody waited for until their answer came, as "POST https://…".</summary>
        public List<string> GivenUp { get; } = new List<string>();

        public FakeWeb Answers(string address, HttpStatusCode status, string body = "")
        {
            return AnswersWith(address, _ => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) }));
        }

        /// <summary>Answers by what it is sent, and as late as a test likes.</summary>
        public FakeWeb Answers(string address, Func<string, Task<string>> bodyFor)
        {
            return AnswersWith(address, async request =>
            {
                string body = await bodyFor(await SentAsync(request));
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
            });
        }

        /// <summary>Answers as a whole program does, such as FakeOllama.</summary>
        public FakeWeb AnswersWith(string address, Func<HttpRequestMessage, Task<HttpResponseMessage>> answer)
        {
            _answers[address] = answer;
            return this;
        }

        /// <summary>The body of a request, empty for one without.</summary>
        public static async Task<string> SentAsync(HttpRequestMessage request)
        {
            if (request.Content == null)
                return string.Empty;

            return await request.Content.ReadAsStringAsync();
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Uri address = request.RequestUri!;
            string sent = await SentAsync(request);

            lock (Requests)
                Requests.Add($"{request.Method} {address} {sent}".TrimEnd());

            if (!_answers.TryGetValue(address.ToString(), out Func<HttpRequestMessage, Task<HttpResponseMessage>>? answer))
                throw new HttpRequestException($"Nothing answered at {address.Host}:{address.Port}.");

            try
            {
                HttpResponseMessage response = await answer(request).WaitAsync(cancellationToken);
                response.RequestMessage = request;

                return response;
            }
            catch (OperationCanceledException)
            {
                lock (GivenUp)
                    GivenUp.Add($"{request.Method} {address}");

                throw;
            }
        }
    }
}
