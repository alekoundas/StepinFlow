using Business.FlowScript.Export.Writers.Steps;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class StageMarkerWriterTests
    {
        [Fact]
        public void A_stage_is_a_heading_with_its_name_as_it_is()
        {
            new StageMarkerWriter(new FlowStep { Name = "Sign in, then <[ wait ]>" }).Write().ShouldBe("## Sign in, then <[ wait ]>");
        }
    }
}
