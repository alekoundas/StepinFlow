using System.Net;
using Business.Ai.Providers;
using Core.Models.Dtos;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai.Providers
{
    /// <summary>What Ollama is asked besides questions. It not answering is an ordinary state, never an error.</summary>
    public sealed class OllamaServiceTests : IAsyncDisposable
    {
        private const string ADDRESS = FakeOllama.ADDRESS;
        private const string MODEL = TestServices.LOCAL_MODEL;

        private readonly TestServices _services = new TestServices();
        private readonly IOllamaService _ollama;

        public OllamaServiceTests()
        {
            _ollama = _services.Service<IOllamaService>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        // ================================================================
        // What is downloaded
        // ================================================================

        [Fact]
        public async Task The_downloaded_models_are_listed_by_name()
        {
            (await _ollama.ListModelsAsync(ADDRESS, Ct)).ShouldNotBeNull().ShouldBeEmpty();

            _services.Ollama.Has("qwen3.5:4b").Has("mistral").Has("gemma4:12b");

            (await _ollama.ListModelsAsync(ADDRESS, Ct)).ShouldBe(["gemma4:12b", "mistral:latest", "qwen3.5:4b"]);
        }

        // Asked at this machine's address, Ollama passes the question on to its own servers.
        [Fact]
        public async Task One_of_Ollamas_cloud_models_is_not_among_them()
        {
            _services.Ollama.HasFromItsCloud("gpt-oss:120b-cloud").Has(MODEL);

            (await _ollama.ListModelsAsync(ADDRESS, Ct)).ShouldBe([MODEL]);
            (await _ollama.HasModelAsync(ADDRESS, "gpt-oss:120b-cloud", Ct)).ShouldBeFalse();
        }

        [Theory]
        [InlineData("qwen3.5:4b", true)]
        [InlineData(" QWEN3.5:4B ", true)]
        [InlineData("qwen3.5:9b", false)]
        [InlineData("qwen3.5", false)]
        [InlineData("mistral", true)]
        [InlineData("mistral:latest", true)]
        [InlineData("mistral:7b", false)]
        public async Task A_model_is_there_by_its_whole_name_and_no_tag_means_the_latest(string wanted, bool isThere)
        {
            _services.Ollama.Has("qwen3.5:4b").Has("mistral");

            (await _ollama.HasModelAsync(ADDRESS, wanted, Ct)).ShouldBe(isThere);
        }

        // ================================================================
        // What a model can do
        // ================================================================

        [Fact]
        public async Task A_model_says_what_it_can_do()
        {
            _services.Ollama.Has(MODEL, "completion", "tools", "vision");

            AiModelDto model = await _ollama.DescribeAsync(ADDRESS, MODEL, Ct);

            model.Name.ShouldBe(MODEL);
            model.Capabilities.ShouldBe(["completion", "tools", "vision"]);
            model.ContextLength.ShouldBe(262_144);
        }

        [Fact]
        public async Task A_model_Ollama_does_not_know_can_do_nothing()
        {
            AiModelDto model = await _ollama.DescribeAsync(ADDRESS, "gone:1b", Ct);

            (model.Name, model.Capabilities.Count, model.ContextLength).ShouldBe(("gone:1b", 0, 0));
            _services.Log.Entries.ShouldHaveSingleItem().ShouldStartWith("Warning: Could not read the capabilities of gone:1b.");
        }

        [Theory]
        [InlineData("""{"capabilities":["tools"]}""", "tools")]
        [InlineData("""{"details":{"format":"gguf"}}""", "")]
        [InlineData("""{"capabilities":["tools"],"model_info":{"general.architecture":"llama","llama.embedding_length":4096}}""", "tools")]
        [InlineData("""{"capabilities":["tools"],"model_info":{"llama.context_length":"a lot"}}""", "tools")]
        [InlineData("null", "")]
        public async Task An_older_Ollama_that_says_less_is_still_understood(string answer, string capabilities)
        {
            _services.Web.Answers($"{ADDRESS}/api/show", HttpStatusCode.OK, answer);

            AiModelDto model = await _ollama.DescribeAsync(ADDRESS, MODEL, Ct);

            (string.Join(',', model.Capabilities), model.ContextLength).ShouldBe((capabilities, 0));
            _services.Log.Entries.ShouldBeEmpty();
        }

        // ================================================================
        // What is in memory
        // ================================================================

        [Fact]
        public async Task The_models_in_memory_are_listed_with_what_they_take()
        {
            (await _ollama.ListLoadedModelsAsync(ADDRESS, Ct)).ShouldNotBeNull().ShouldBeEmpty();

            _services.Ollama.InMemory[MODEL] = 5_200_000_000;

            AiLoadedModelDto loaded = (await _ollama.ListLoadedModelsAsync(ADDRESS, Ct)).ShouldNotBeNull().ShouldHaveSingleItem();
            (loaded.Name, loaded.MemoryBytes).ShouldBe((MODEL, 5_200_000_000));
        }

        // Without a prompt and with a keep_alive of 0, which is what makes it an unload.
        [Fact]
        public async Task A_model_is_let_go_of_its_memory()
        {
            _services.Ollama.Has(MODEL).InMemory[MODEL] = 5_200_000_000;

            (await _ollama.UnloadAsync(ADDRESS, MODEL, Ct)).ShouldBeTrue();

            _services.Ollama.InMemory.ShouldBeEmpty();
            _services.Web.Requests.ShouldHaveSingleItem().ShouldBe($$"""POST {{ADDRESS}}/api/generate {"model":"{{MODEL}}","keep_alive":0}""");
        }

        [Fact]
        public async Task A_model_Ollama_does_not_know_is_not_let_go()
        {
            (await _ollama.UnloadAsync(ADDRESS, "gone:1b", Ct)).ShouldBeFalse();
        }

        // ================================================================
        // Ollama not answering
        // ================================================================

        // Asked on every page, so a list that does not come is not logged.
        [Fact]
        public async Task With_Ollama_stopped_nothing_is_known()
        {
            _services.Ollama.Has(MODEL, "tools").IsRunning = false;

            (await _ollama.ListModelsAsync(ADDRESS, Ct)).ShouldBeNull();
            (await _ollama.HasModelAsync(ADDRESS, MODEL, Ct)).ShouldBeFalse();
            (await _ollama.ListLoadedModelsAsync(ADDRESS, Ct)).ShouldBeNull();
            _services.Log.Entries.ShouldBeEmpty();

            (await _ollama.DescribeAsync(ADDRESS, MODEL, Ct)).Capabilities.ShouldBeEmpty();
            (await _ollama.UnloadAsync(ADDRESS, MODEL, Ct)).ShouldBeFalse();
            _services.Log.Entries.Count.ShouldBe(2);
        }

        [Theory]
        [InlineData(HttpStatusCode.InternalServerError, "")]
        [InlineData(HttpStatusCode.OK, "<html>Another program</html>")]
        [InlineData(HttpStatusCode.OK, "null")]
        public async Task An_answer_that_is_no_list_gives_no_models(HttpStatusCode status, string answer)
        {
            _services.Web.Answers($"{ADDRESS}/api/tags", status, answer);
            _services.Web.Answers($"{ADDRESS}/api/ps", status, answer);

            (await _ollama.ListModelsAsync(ADDRESS, Ct) ?? []).ShouldBeEmpty();
            (await _ollama.ListLoadedModelsAsync(ADDRESS, Ct) ?? []).ShouldBeEmpty();
        }

        // An empty list would say that no model is downloaded, or none in memory.
        [Fact]
        public async Task A_list_it_refuses_to_give_is_not_an_empty_one()
        {
            _services.Web.Answers($"{ADDRESS}/api/tags", HttpStatusCode.InternalServerError, """{"error":"something went wrong"}""");
            _services.Web.Answers($"{ADDRESS}/api/ps", HttpStatusCode.InternalServerError, """{"error":"something went wrong"}""");

            (await _ollama.ListModelsAsync(ADDRESS, Ct)).ShouldBeNull();
            (await _ollama.ListLoadedModelsAsync(ADDRESS, Ct)).ShouldBeNull();
        }

        // Giving up is not Ollama's doing, so it must not read as an empty or a stopped one.
        [Fact]
        public async Task Giving_up_is_passed_on()
        {
            using CancellationTokenSource given = new CancellationTokenSource();
            await given.CancelAsync();

            await Should.ThrowAsync<OperationCanceledException>(() => _ollama.ListModelsAsync(ADDRESS, given.Token));
            await Should.ThrowAsync<OperationCanceledException>(() => _ollama.HasModelAsync(ADDRESS, MODEL, given.Token));
            await Should.ThrowAsync<OperationCanceledException>(() => _ollama.DescribeAsync(ADDRESS, MODEL, given.Token));
            await Should.ThrowAsync<OperationCanceledException>(() => _ollama.ListLoadedModelsAsync(ADDRESS, given.Token));
            await Should.ThrowAsync<OperationCanceledException>(() => _ollama.UnloadAsync(ADDRESS, MODEL, given.Token));
            _services.Log.Entries.ShouldBeEmpty();
        }

        [Theory]
        [InlineData("http://localhost:11434/")]
        [InlineData(" http://localhost:11434/v1/ ")]
        public async Task An_address_typed_with_something_more_still_reaches_it(string address)
        {
            _services.Ollama.Has(MODEL, "tools").InMemory[MODEL] = 1;

            (await _ollama.HasModelAsync(address, MODEL, Ct)).ShouldBeTrue();
            (await _ollama.DescribeAsync(address, MODEL, Ct)).Capabilities.ShouldBe(["tools"]);
            (await _ollama.ListLoadedModelsAsync(address, Ct)).ShouldNotBeNull().ShouldHaveSingleItem();
            (await _ollama.UnloadAsync(address, MODEL, Ct)).ShouldBeTrue();
        }
    }
}
