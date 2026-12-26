using Business.Ai.Helpers;

namespace Business.Tests.Ai.Helpers
{
    /// <summary>Where on Ollama's address each thing is asked, and when two names are one model.</summary>
    public sealed class OllamaUrlHelperTests
    {
        [Fact]
        public void Each_thing_is_asked_at_its_own_place()
        {
            OllamaUrlHelper.ToTagsEndpoint("http://localhost:11434").ShouldBe("http://localhost:11434/api/tags");
            OllamaUrlHelper.ToShowEndpoint("http://localhost:11434").ShouldBe("http://localhost:11434/api/show");
            OllamaUrlHelper.ToDownloadEndpoint("http://localhost:11434").ShouldBe("http://localhost:11434/api/pull");
            OllamaUrlHelper.ToRunningEndpoint("http://localhost:11434").ShouldBe("http://localhost:11434/api/ps");
            OllamaUrlHelper.ToGenerateEndpoint("http://localhost:11434").ShouldBe("http://localhost:11434/api/generate");
        }

        // An older version of the app asked for the address with a /v1.
        [Theory]
        [InlineData("http://localhost:11434/")]
        [InlineData("http://localhost:11434//")]
        [InlineData("  http://localhost:11434  ")]
        [InlineData("http://localhost:11434/v1")]
        [InlineData("http://localhost:11434/v1/")]
        [InlineData("http://localhost:11434/V1")]
        public void What_is_typed_after_the_address_is_left_out(string address)
        {
            OllamaUrlHelper.ToTagsEndpoint(address).ShouldBe("http://localhost:11434/api/tags");
            OllamaUrlHelper.ToBaseAddress(address).AbsoluteUri.ShouldBe("http://localhost:11434/");
        }

        [Theory]
        [InlineData("http://ai.example.com/ollama")]
        [InlineData("http://ai.example.com/v1x")]
        public void A_path_of_the_address_s_own_is_kept(string address)
        {
            OllamaUrlHelper.ToTagsEndpoint(address).ShouldBe($"{address}/api/tags");
            new Uri(OllamaUrlHelper.ToBaseAddress(address), "api/chat").AbsoluteUri.ShouldBe($"{address}/api/chat");
        }

        [Theory]
        [InlineData("qwen3.5:4b", "qwen3.5:4b")]
        [InlineData(" Qwen3.5:4B ", "qwen3.5:4b")]
        [InlineData("mistral", "mistral:latest")]
        [InlineData("Mistral:Latest", "mistral:latest")]
        [InlineData("hf.co/someone/model:Q4_K_M", "hf.co/someone/model:q4_k_m")]
        public void A_name_has_its_tag_spelled_out(string name, string whole)
        {
            OllamaUrlHelper.NormaliseModelName(name).ShouldBe(whole);
        }
    }
}
