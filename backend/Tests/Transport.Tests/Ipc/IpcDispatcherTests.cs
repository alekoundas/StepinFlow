using System.Collections.Concurrent;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Transport.Ipc;
using Transport.Ipc.Models;
using Transport.Ipc.Protobuf;
using static Tests.Shared.TestToken;

namespace Transport.Tests.Ipc
{
    /// <summary>What every call shares: the lane it takes, the JSON it is written in, and what comes back when it fails.</summary>
    public sealed class IpcDispatcherTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        private IpcCall Prepare(string action, string payload = "{}")
        {
            IpcRequest request = new IpcRequest { Action = action, CorrelationId = "7", Payload = Encoding.UTF8.GetBytes(payload) };

            return _app.Service<IIpcDispatcher>().Prepare(request, Ct);
        }

        private async Task<string> AnswerAsync(string action, string payload = "{}")
        {
            IpcResponse response = await Prepare(action, payload).Answer();

            return Encoding.UTF8.GetString(response.Payload);
        }

        [Fact]
        public void A_write_the_execution_and_what_nobody_wrote_a_route_for_wait_their_turn()
        {
            string[] actions =
            [
                "Flow.update", "FlowStep.move", "Settings.set", "Execution.start", "Execution.stop", "Repository.switchBranch",
                "System.startInputCapture", "System.stopInputCapture",
                "SystemPermission.requestDesktop", "SystemPermission.stopDesktop", "SystemPermission.requestInput", "SystemPermission.stopInput",
                "SystemPermission.requestWindow", "SystemPermission.stopWindow", "SystemPermission.requestBrowserTabs", "SystemPermission.stopBrowserTabs",
                "No.suchAction",
            ];

            actions.ShouldAllBe(x => Prepare(x).WaitsItsTurn);
        }

        [Fact]
        public void What_changes_nothing_goes_side_by_side()
        {
            string[] actions = ["Flow.get", "FlowArea.getPreview", "Repository.push", "Ai.getStatus", "Cleanup.getStatus", "SystemPermission.getStatus"];

            actions.ShouldAllBe(x => !Prepare(x).WaitsItsTurn);
        }

        [Fact]
        public async Task A_call_and_its_answer_are_JSON_as_the_frontend_writes_it()
        {
            await AnswerAsync("Settings.set", """{"key":"AI_OLLAMA_MODEL","value":"gemma3:4b"}""");

            string answer = await AnswerAsync("Ai.getLocalModelStatus");

            answer.ShouldBe("""{"isSuccess":true,"data":{"state":"NOT_ANSWERING","model":"gemma3:4b","memoryBytes":0,"cloudModel":""},"errorMessage":null,"errors":[]}""");
        }

        [Fact]
        public async Task A_refusal_is_an_answer_with_its_reason()
        {
            (await AnswerAsync("Flow.get", "99")).ShouldBe("""{"isSuccess":false,"data":null,"errorMessage":"Entity doesnt exist in the Database!","errors":[]}""");
        }

        [Theory]
        [InlineData("No.suchAction", "{}", "Unknown action: No.suchAction")]
        [InlineData("Flow.get", "\"seven\"", "The JSON value could not be converted to System.Int32. Path: $ | LineNumber: 0 | BytePositionInLine: 7.")]
        public async Task A_call_that_cannot_be_answered_says_why_and_gives_nothing(string action, string payload, string error)
        {
            IpcResponse response = await Prepare(action, payload).Answer();

            (response.Action, response.CorrelationId, response.Error, response.Payload.Length).ShouldBe((action, "7", error, 0));
        }

        // What it was sent may be a password or a webhook's address, and a log is a file people share.
        [Theory]
        [InlineData("FlowInput.create", """{"flowId":99,"name":"password","isSecret":true,"newSecretValue":"hunter2"}""", "An error occurred while saving the entity changes. See the inner exception for details.")]
        [InlineData("DiscordBot.create", """{"webhookUrl":"https://discord.com/api/webhooks/1/hunter2","rateLimitSeconds":"often"}""", "The JSON value could not be converted to System.Int32. Path: $.rateLimitSeconds | LineNumber: 0 | BytePositionInLine: 85.")]
        public async Task A_failed_call_is_logged_without_what_it_was_sent(string action, string payload, string error)
        {
            LogLines log = new LogLines();
            TextWriter before = Console.Error;
            Console.SetError(log);
            try
            {
                await AnswerAsync(action, payload);
            }
            finally
            {
                Console.SetError(before);
            }

            log.Lines.Where(x => x.Contains(action, StringComparison.Ordinal)).ShouldBe([$"[.NET Dispatcher] '{action}' failed: {error}"]);
            log.Lines.ShouldAllBe(x => !x.Contains("hunter2", StringComparison.Ordinal));
        }

        // All but the static ones, which need nothing.
        [Fact]
        public void Every_handler_can_be_built_from_the_apps_services()
        {
            IServiceProvider services = _app.Service<IServiceProvider>();
            List<Type> handlers = typeof(IpcDispatcher).Assembly.GetTypes()
                .Where(x => x.IsClass && !x.IsAbstract && x.Name.EndsWith("Handler", StringComparison.Ordinal))
                .ToList();

            handlers.ShouldNotBeEmpty();
            foreach (Type handler in handlers)
                services.GetRequiredService(handler).ShouldBeOfType(handler);
        }


        // ================================================================
        // Private types
        // ================================================================

        // Console.Error is the whole process's, so another test's call may write here too.
        private sealed class LogLines : TextWriter
        {
            public ConcurrentQueue<string> Lines { get; } = new ConcurrentQueue<string>();

            public override Encoding Encoding { get; } = Encoding.UTF8;

            public override void WriteLine(string? value)
            {
                Lines.Enqueue(value ?? string.Empty);
            }
        }
    }
}
