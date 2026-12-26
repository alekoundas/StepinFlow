using Business.Ai.AiDocuments;
using Core.Enums;
using Core.Models.Database;
using Core.Paths;
using Tests.Shared;

namespace Business.Tests.Ai.AiDocuments
{
    /// <summary>
    /// The example nearest what a flow is for. Where there is too little to go by, the rule picks:
    /// the website's, except for a game.
    /// </summary>
    public sealed class FlowExampleIndexTests : IDisposable
    {
        private readonly PathService _paths;

        public FlowExampleIndexTests()
        {
            string folder = Directory.CreateTempSubdirectory("stepinflow-examples-").FullName;
            _paths = new PathService(folder, aiModelsPath: Path.Combine(folder, "AiModels"));
        }

        public void Dispose()
        {
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        private string DocumentFor(string description, FlowArea? mainArea, string name = "Every hour")
        {
            using OnnxEmbeddingService embedder = new OnnxEmbeddingService(_paths);
            FlowExampleIndex index = new FlowExampleIndex(embedder);
            Flow flow = new Flow { Name = name, Description = description };

            string document = index.DocumentFor(flow, mainArea);

            // The examples are kept from the first time on.
            index.DocumentFor(flow, mainArea).ShouldBe(document);
            return document;
        }

        [Fact]
        public void What_a_flow_is_for_picks_over_what_it_works_in()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "game", "notification", "website", "price", "browser");
            FlowArea browser = new FlowArea { Type = FlowAreaTypeEnum.BROWSER_TAB, TabAddress = "example.com" };
            FlowArea game = new FlowArea { Type = FlowAreaTypeEnum.APPLICATION, ScalesWith = ScalesWithEnum.AREA, ProcessName = "game.exe" };

            DocumentFor("Opens every notification in the game.", null).ShouldBe(FlowExamples.GAME);
            DocumentFor("Reads the price from a website, in the browser.", game).ShouldBe(FlowExamples.WEBSITE);
            DocumentFor("Reads the price every single hour.", browser, "Oil price").ShouldBe(FlowExamples.WEBSITE);
        }

        // The window is said in words the examples have: a website, a game, an application.
        [Theory]
        [InlineData("website", FlowAreaTypeEnum.BROWSER_TAB, ScalesWithEnum.AREA, "example-crude-oil-price.md")]
        [InlineData("game", FlowAreaTypeEnum.APPLICATION, ScalesWithEnum.AREA, "example-firestone.md")]
        [InlineData("pictures", FlowAreaTypeEnum.APPLICATION, ScalesWithEnum.DPI, "example-firestone.md")]
        public void What_it_works_in_counts_as_well(string word, FlowAreaTypeEnum type, ScalesWithEnum scalesWith, string document)
        {
            TestModelFiles.WriteTextEmbedder(_paths, word);
            FlowArea area = new FlowArea { Type = type, ScalesWith = scalesWith, ProcessName = "pictures.exe", TabAddress = "example.com" };

            DocumentFor("Does the same thing every hour.", area).ShouldBe(document);
        }

        // Firestone's steps are full of loops, but it is not about one.
        [Fact]
        public void What_an_example_is_about_counts_and_not_its_steps()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "loop");

            DocumentFor("Goes round in a loop all day.", null).ShouldBe(FlowExamples.WEBSITE);
        }

        // A word or two says nothing to match by.
        [Fact]
        public void With_too_little_to_go_on_the_rule_picks()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "game", "website");

            DocumentFor("The game.", null).ShouldBe(FlowExamples.WEBSITE);
            DocumentFor("In the game.", null).ShouldBe(FlowExamples.GAME);
        }

        [Fact]
        public void With_no_example_near_it_the_rule_picks()
        {
            TestModelFiles.WriteTextEmbedder(_paths, "game", "invoice");

            DocumentFor("Files every new invoice.", null).ShouldBe(FlowExamples.WEBSITE);
        }

        [Fact]
        public void Without_an_embedder_the_rule_picks()
        {
            FlowArea game = new FlowArea { Type = FlowAreaTypeEnum.APPLICATION, ScalesWith = ScalesWithEnum.AREA };

            DocumentFor("Reads the price from a website.", game).ShouldBe(FlowExamples.GAME);
            DocumentFor("Opens every notification in the game.", null).ShouldBe(FlowExamples.WEBSITE);
        }
    }
}
