using Business.FlowScript.Enums;
using Business.FlowScript.Export.Writers.Structure;

namespace Business.Tests.FlowScript.Export.Writers.Structure
{
    public sealed class SectionWriterTests
    {
        [Fact]
        public void A_section_is_its_heading_alone()
        {
            new SectionWriter(ScriptSymbolEnum.FLOWFIELD_DESCRIPTION).Write().ShouldBe("Description:");
            new SectionWriter(ScriptSymbolEnum.AREAS).Write().ShouldBe("Areas:");
            new SectionWriter(ScriptSymbolEnum.POINTS).Write().ShouldBe("Points:");
            new SectionWriter(ScriptSymbolEnum.INPUTS).Write().ShouldBe("Inputs:");
            new SectionWriter(ScriptSymbolEnum.DISCORD_BOTS).Write().ShouldBe("Discord Bots:");
            new SectionWriter(ScriptSymbolEnum.TEMPLATES).Write().ShouldBe("Templates:");
            new SectionWriter(ScriptSymbolEnum.STEPS).Write().ShouldBe("Steps:");
        }
    }
}
