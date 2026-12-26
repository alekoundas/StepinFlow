using Business.Ai.AiModels;
using Core.Enums;
using Core.Models.Dtos;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai.AiModels
{
    /// <summary>
    /// Which models can be chosen and what they can do, and what the Home page says of the local one:
    /// whether Ollama answers, a model is chosen, it is downloaded, and it is in memory.
    /// </summary>
    public sealed class AiModelServiceTests : IAsyncDisposable
    {
        private const string LOCAL_MODEL = TestServices.LOCAL_MODEL;
        private const string CLOUD_MODEL = TestServices.CLOUD_MODEL;

        private readonly TestServices _services = new TestServices();
        private readonly IAiModelService _models;

        public AiModelServiceTests()
        {
            _models = _services.Service<IAiModelService>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        // ================================================================
        // The models to choose from
        // ================================================================

        [Fact]
        public async Task The_downloaded_models_and_the_cloud_s_are_there_to_choose()
        {
            _services.Ollama.Has("qwen3.5:9b", "completion", "tools", "vision").Has(LOCAL_MODEL, "completion", "tools", "vision", "thinking");

            AiModelsDto models = await _models.GetModelsAsync(Ct);

            models.Models.Select(x => (x.Name, x.UnusableReason)).ShouldBe([(LOCAL_MODEL, ""), ("qwen3.5:9b", "")]);
            models.CloudModels.ShouldAllBe(x => x.Supports("tools") && x.Supports("vision") && x.ContextLength >= 128_000);
            models.CloudModels.Select(x => x.Name).ShouldContain(CLOUD_MODEL);
            models.Error.ShouldBeEmpty();
        }

        [Theory]
        [InlineData(new[] { "completion", "tools" }, "Cannot see images, so it would never be shown a screenshot.")]
        [InlineData(new[] { "completion", "vision" }, "Cannot call tools, so it could not read your flows.")]
        [InlineData(new[] { "embedding" }, "Cannot call tools or see images.")]
        [InlineData(new string[] { }, "Ollama did not say what it can do.")]
        public async Task A_downloaded_model_short_of_tools_or_vision_says_why(string[] capabilities, string reason)
        {
            _services.Ollama.Has(LOCAL_MODEL, capabilities);

            AiModelsDto models = await _models.GetModelsAsync(Ct);

            models.Models.ShouldHaveSingleItem().UnusableReason.ShouldBe(reason);
        }

        [Fact]
        public async Task With_Ollama_stopped_it_says_so_and_the_cloud_s_are_still_there()
        {
            _services.Ollama.IsRunning = false;

            AiModelsDto models = await _models.GetModelsAsync(Ct);

            models.Models.ShouldBeEmpty();
            models.CloudModels.ShouldNotBeEmpty();
            models.Error.ShouldBe("Ollama did not answer. Check that it is installed and running, and that the address is right.");
            _services.Log.Entries.ShouldHaveSingleItem().ShouldBe($"Warning: Could not list Ollama models at {FakeOllama.ADDRESS}.");
        }

        // ================================================================
        // The models to download
        // ================================================================

        // The tag is the model: qwen3.5:4b and qwen3.5:9b are two downloads.
        [Fact]
        public async Task A_suggested_model_is_marked_as_there_by_its_whole_name()
        {
            _services.Ollama.Has("qwen3.5:9b", "tools", "vision");

            IReadOnlyList<AiModelSuggestionDto> suggestions = await _models.GetModelSuggestionsAsync(Ct);

            suggestions.Where(x => x.IsInstalled).ShouldHaveSingleItem().Name.ShouldBe("qwen3.5:9b");
            suggestions.ShouldAllBe(x => x.Size.Length > 0 && x.Description.Length > 0 && x.Capabilities.Count == 2);
        }

        [Fact]
        public async Task With_Ollama_stopped_every_suggestion_is_one_to_download()
        {
            _services.Ollama.IsRunning = false;

            (await _models.GetModelSuggestionsAsync(Ct)).ShouldAllBe(x => !x.IsInstalled);
        }

        [Fact]
        public async Task A_download_is_asked_for_at_the_address_in_Settings()
        {
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_URL, "http://other:1234");

            (await _models.StartModelDownloadAsync(LOCAL_MODEL, Ct)).ShouldBeTrue();

            await _services.Broadcasts.SentAsync(x => x is AiModelDownloadEventDto { IsDone: true });
            _services.Web.Requests.ShouldHaveSingleItem().ShouldStartWith("POST http://other:1234/api/pull ");
        }

        // ================================================================
        // The local model's state
        // ================================================================

        // Each call to an Ollama that is not there waits for the connection to be refused, so one is enough.
        [Fact]
        public async Task Ollama_not_answering_comes_before_everything_else()
        {
            _services.ChooseLocalModel();
            _services.Ollama.IsRunning = false;

            AiLocalModelStatusDto status = await _models.GetLocalModelStatusAsync(Ct);

            (status.State, status.Model).ShouldBe((AiLocalModelStateEnum.NOT_ANSWERING, LOCAL_MODEL));
            _services.Web.Requests.ShouldHaveSingleItem();
        }

        [Fact]
        public async Task Ollama_stopped_half_way_is_not_answering_either()
        {
            _services.ChooseLocalModel();
            _services.Web.AnswersWith($"{FakeOllama.ADDRESS}/api/ps", _ => throw new HttpRequestException("Gone."));

            (await _models.GetLocalModelStatusAsync(Ct)).State.ShouldBe(AiLocalModelStateEnum.NOT_ANSWERING);
        }

        [Fact]
        public async Task No_model_chosen_is_said_once_Ollama_answers()
        {
            _services.Ollama.Has(LOCAL_MODEL);

            (await _models.GetLocalModelStatusAsync(Ct)).State.ShouldBe(AiLocalModelStateEnum.NOT_CHOSEN);
        }

        [Fact]
        public async Task A_model_Ollama_no_longer_has_is_not_downloaded()
        {
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, LOCAL_MODEL);
            _services.Ollama.Has("qwen3.5:9b");

            (await _models.GetLocalModelStatusAsync(Ct)).State.ShouldBe(AiLocalModelStateEnum.NOT_DOWNLOADED);
        }

        [Fact]
        public async Task Nor_is_one_of_Ollamas_cloud_models_chosen_earlier()
        {
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, "gpt-oss:120b-cloud");
            _services.Ollama.HasFromItsCloud("gpt-oss:120b-cloud", "completion", "tools");

            (await _models.GetLocalModelStatusAsync(Ct)).State.ShouldBe(AiLocalModelStateEnum.NOT_DOWNLOADED);
        }

        [Fact]
        public async Task A_downloaded_model_nothing_has_asked_is_not_in_memory()
        {
            _services.ChooseLocalModel();
            _services.Ollama.Has("qwen3.5:9b").InMemory["qwen3.5:9b"] = 9_000;

            AiLocalModelStatusDto status = await _models.GetLocalModelStatusAsync(Ct);

            (status.State, status.MemoryBytes).ShouldBe((AiLocalModelStateEnum.NOT_IN_MEMORY, 0));
        }

        [Fact]
        public async Task A_model_in_memory_says_how_much_it_takes()
        {
            _services.ChooseLocalModel();
            _services.Ollama.InMemory[LOCAL_MODEL] = 5_200_000_000;

            AiLocalModelStatusDto status = await _models.GetLocalModelStatusAsync(Ct);

            (status.State, status.MemoryBytes, status.CloudModel).ShouldBe((AiLocalModelStateEnum.IN_MEMORY, 5_200_000_000, ""));
        }

        [Fact]
        public async Task A_name_with_no_tag_is_the_same_model_as_latest()
        {
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, "mistral");
            _services.Ollama.Has("mistral:latest").InMemory["mistral:latest"] = 1;

            (await _models.GetLocalModelStatusAsync(Ct)).State.ShouldBe(AiLocalModelStateEnum.IN_MEMORY);
        }

        [Fact]
        public async Task A_cloud_model_is_named_beside_it_and_the_state_stays_the_local_one_s()
        {
            _services.ChooseLocalModel();
            _services.ChooseCloudModel(canSeeTheScreen: false);
            _services.Ollama.InMemory[LOCAL_MODEL] = 7;

            AiLocalModelStatusDto status = await _models.GetLocalModelStatusAsync(Ct);

            (status.State, status.Model, status.CloudModel).ShouldBe((AiLocalModelStateEnum.IN_MEMORY, LOCAL_MODEL, CLOUD_MODEL));
        }

        [Fact]
        public async Task A_cloud_model_with_no_key_is_not_named()
        {
            _services.ChooseLocalModel();
            _services.ChooseCloudModel(canSeeTheScreen: false);
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_API_KEY, string.Empty);

            (await _models.GetLocalModelStatusAsync(Ct)).CloudModel.ShouldBeEmpty();
        }

        // ================================================================
        // Free memory
        // ================================================================

        [Fact]
        public async Task Free_memory_lets_go_of_the_local_model_whatever_the_cloud_one_is()
        {
            _services.ChooseLocalModel();
            _services.ChooseCloudModel(canSeeTheScreen: false);
            _services.Ollama.InMemory[LOCAL_MODEL] = 7;
            _services.Ollama.InMemory["qwen3.5:9b"] = 9;

            (await _models.FreeLocalModelAsync(Ct)).ShouldBeTrue();

            _services.Ollama.InMemory.Keys.ShouldBe(["qwen3.5:9b"]);
        }

        [Fact]
        public async Task Free_memory_has_nothing_to_let_go_of_with_no_model_chosen()
        {
            (await _models.FreeLocalModelAsync(Ct)).ShouldBeFalse();

            _services.Web.Requests.ShouldBeEmpty();
        }

        [Fact]
        public async Task Free_memory_says_so_when_Ollama_does_not_answer()
        {
            _services.ChooseLocalModel();
            _services.Ollama.IsRunning = false;

            (await _models.FreeLocalModelAsync(Ct)).ShouldBeFalse();
        }

        // ================================================================
        // What the model that answers can do
        // ================================================================

        [Theory]
        [InlineData(new[] { "completion", "tools" }, true, false)]
        [InlineData(new[] { "completion", "vision" }, false, true)]
        [InlineData(new string[] { }, false, false)]
        public async Task The_local_model_can_do_what_Ollama_says(string[] capabilities, bool canCallTools, bool canSee)
        {
            _services.ChooseLocalModel(capabilities);

            (await _models.SupportsToolsAsync(Ct)).ShouldBe(canCallTools);
            (await _models.SupportsVisionAsync(Ct)).ShouldBe(canSee);
        }

        [Fact]
        public async Task A_cloud_model_can_do_what_the_list_says_whatever_the_local_one_can()
        {
            _services.ChooseLocalModel();
            _services.ChooseCloudModel(canSeeTheScreen: false);

            (await _models.SupportsToolsAsync(Ct)).ShouldBeTrue();
            (await _models.SupportsVisionAsync(Ct)).ShouldBeTrue();

            _services.Database.SaveSetting(AppSettingKeyEnum.AI_CLOUD_MODEL, "one-not-in-the-list");
            (await _models.SupportsToolsAsync(Ct)).ShouldBeFalse();
        }

        [Fact]
        public async Task With_no_model_chosen_nothing_can_be_done_and_Ollama_is_not_asked()
        {
            (await _models.SupportsToolsAsync(Ct)).ShouldBeFalse();
            (await _models.SupportsVisionAsync(Ct)).ShouldBeFalse();

            _services.Web.Requests.ShouldBeEmpty();
        }
    }
}
