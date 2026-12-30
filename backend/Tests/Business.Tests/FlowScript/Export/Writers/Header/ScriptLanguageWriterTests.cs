using Business.FlowScript.Export.Writers.Header;

namespace Business.Tests.FlowScript.Export.Writers.Header
{
    public sealed class ScriptLanguageWriterTests
    {
        [Fact]
        public void A_file_says_which_version_of_the_language_it_is_in()
        {
            new ScriptLanguageWriter().Write().ShouldBe("Script Language: v1");
        }
    }
}
