using Business.FlowScript.Export.Writers.Header;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Header
{
    public sealed class InputWriterTests
    {
        // A secret's value never reaches a file, even one its row still holds.
        [Theory]
        [InlineData("", false, "<[ email ]>")]
        [InlineData("ops@example.com", false, "<[ email ]>         default <[ ops@example.com ]>")]
        [InlineData("5", false, "<[ email ]>         default <[ 5 ]>")]
        [InlineData("", true, "<[ email ]>         secret")]
        [InlineData("ops@example.com", true, "<[ email ]>         secret")]
        public void An_input_has_a_default_or_is_a_secret(string defaultValue, bool isSecret, string line)
        {
            new InputWriter(new FlowInput { Name = "email", DefaultValue = defaultValue, IsSecret = isSecret }).Write().ShouldBe(line);
        }
    }
}
