using Business.Ai.Providers;
using Core.Enums;
using Core.Models.Business;
using static Tests.Shared.TestToken;

namespace Business.Tests.Ai.Providers
{
    /// <summary>
    /// The local model is the base: nothing is on until Ollama answers with the model chosen, and a
    /// cloud model only ever answers in its place.
    /// </summary>
    public sealed class AiProviderServiceTests : IAsyncDisposable
    {
        private const string LOCAL_MODEL = TestServices.LOCAL_MODEL;
        private const string CLOUD_MODEL = TestServices.CLOUD_MODEL;

        private readonly TestServices _services = new TestServices();
        private readonly IAiProviderService _provider;

        public AiProviderServiceTests()
        {
            _provider = _services.Service<IAiProviderService>();
        }

        public ValueTask DisposeAsync()
        {
            return _services.DisposeAsync();
        }

        // ================================================================
        // Whether AI is on
        // ================================================================

        [Fact]
        public async Task Nothing_is_on_until_a_local_model_is_chosen()
        {
            _services.Ollama.Has(LOCAL_MODEL);

            (await _provider.IsConfiguredAsync(Ct)).ShouldBeFalse();
            (await _provider.ReadAsync(Ct)).ShouldBeNull();
        }

        [Fact]
        public async Task Nothing_is_on_while_Ollama_does_not_answer()
        {
            _services.ChooseLocalModel();
            _services.Ollama.IsRunning = false;

            (await _provider.IsConfiguredAsync(Ct)).ShouldBeFalse();
        }

        [Fact]
        public async Task Nothing_is_on_when_Ollama_does_not_have_the_model_chosen()
        {
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, LOCAL_MODEL);
            _services.Ollama.Has("qwen3.5:9b");

            (await _provider.IsConfiguredAsync(Ct)).ShouldBeFalse();
        }

        // It would count as the local model, which sees the screen whatever the setting says.
        [Fact]
        public async Task Nothing_is_on_with_one_of_Ollamas_cloud_models_chosen()
        {
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_MODEL, "gpt-oss:120b-cloud");
            _services.Ollama.HasFromItsCloud("gpt-oss:120b-cloud", "completion", "tools", "vision");

            (await _provider.IsConfiguredAsync(Ct)).ShouldBeFalse();
        }

        [Fact]
        public async Task A_cloud_model_does_not_stand_in_for_a_local_one_Ollama_cannot_run()
        {
            _services.ChooseLocalModel();
            _services.ChooseCloudModel(canSeeTheScreen: true);
            _services.Ollama.IsRunning = false;

            (await _provider.IsConfiguredAsync(Ct)).ShouldBeFalse();
        }

        // Ollama is asked every time: it can be stopped, and a model deleted, without a word.
        [Fact]
        public async Task It_goes_off_once_the_model_is_deleted()
        {
            _services.ChooseLocalModel();
            (await _provider.IsConfiguredAsync(Ct)).ShouldBeTrue();

            _services.Ollama.IsRunning = false;
            (await _provider.IsConfiguredAsync(Ct)).ShouldBeFalse();
        }

        // ================================================================
        // Who answers
        // ================================================================

        [Fact]
        public async Task The_local_model_answers_and_may_see_the_screen()
        {
            _services.ChooseLocalModel();

            AiSettings settings = (await _provider.ReadAsync(Ct)).ShouldNotBeNull();

            (settings.OllamaUrl, settings.OllamaModel).ShouldBe(("http://localhost:11434", LOCAL_MODEL));
            (settings.CloudProvider, settings.CloudModel, settings.ApiKey).ShouldBe((AiCloudProviderEnum.NONE, "", ""));
            (await _provider.GetModelAsync(Ct)).ShouldBe(LOCAL_MODEL);
            (await _provider.IsCloudModelInUseAsync(Ct)).ShouldBeFalse();
            (await _provider.CanSendScreenDataAsync(Ct)).ShouldBeTrue();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task A_cloud_model_answers_in_its_place_and_sees_the_screen_only_once_allowed(bool canSeeTheScreen)
        {
            _services.ChooseLocalModel();
            _services.ChooseCloudModel(canSeeTheScreen);

            AiSettings settings = (await _provider.ReadAsync(Ct)).ShouldNotBeNull();

            (settings.CloudProvider, settings.CloudModel, settings.ApiKey).ShouldBe((AiCloudProviderEnum.OPENAI, CLOUD_MODEL, "made-up"));
            settings.OllamaModel.ShouldBe(LOCAL_MODEL);
            (await _provider.GetModelAsync(Ct)).ShouldBe(CLOUD_MODEL);
            (await _provider.GetOllamaModelAsync(Ct)).ShouldBe(LOCAL_MODEL);
            (await _provider.IsCloudModelInUseAsync(Ct)).ShouldBeTrue();
            (await _provider.CanSendScreenDataAsync(Ct)).ShouldBe(canSeeTheScreen);
        }

        // Never asked about is not allowed.
        [Fact]
        public async Task A_cloud_model_does_not_see_the_screen_by_default()
        {
            _services.ChooseLocalModel();
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_CLOUD_PROVIDER, nameof(AiCloudProviderEnum.OPENAI));
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_CLOUD_MODEL, CLOUD_MODEL);
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_API_KEY, "made-up");

            (await _provider.IsCloudModelInUseAsync(Ct)).ShouldBeTrue();
            (await _provider.CanSendScreenDataAsync(Ct)).ShouldBeFalse();
        }

        [Theory]
        [InlineData(AppSettingKeyEnum.AI_CLOUD_PROVIDER, "NONE")]
        [InlineData(AppSettingKeyEnum.AI_CLOUD_PROVIDER, "ONE_DROPPED_SINCE")]
        [InlineData(AppSettingKeyEnum.AI_CLOUD_MODEL, "")]
        [InlineData(AppSettingKeyEnum.AI_API_KEY, " ")]
        public async Task A_cloud_model_missing_something_leaves_the_local_one_answering(AppSettingKeyEnum missing, string value)
        {
            _services.ChooseLocalModel();
            _services.ChooseCloudModel(canSeeTheScreen: false);
            _services.Database.SaveSetting(missing, value);

            AiSettings settings = (await _provider.ReadAsync(Ct)).ShouldNotBeNull();

            settings.CloudProvider.ShouldBe(AiCloudProviderEnum.NONE);
            (await _provider.GetModelAsync(Ct)).ShouldBe(LOCAL_MODEL);
            (await _provider.CanSendScreenDataAsync(Ct)).ShouldBeTrue();
        }

        // ================================================================
        // How Ollama is asked
        // ================================================================

        [Fact]
        public async Task The_address_and_the_context_window_are_the_settings_ones()
        {
            (await _provider.GetOllamaUrlAsync(Ct)).ShouldBe("http://localhost:11434");
            (await _provider.GetOllamaContextLengthAsync(Ct)).ShouldBe(32768);

            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_URL, "http://other:1234");
            _services.Database.SaveSetting(AppSettingKeyEnum.AI_OLLAMA_CONTEXT_LENGTH, "8192");

            (await _provider.GetOllamaUrlAsync(Ct)).ShouldBe("http://other:1234");
            (await _provider.GetOllamaContextLengthAsync(Ct)).ShouldBe(8192);
        }
    }
}
