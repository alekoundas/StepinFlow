using Business.Flows.DataService.DataHandlers;
using Business.Repository;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace Business.Tests.Flows
{
    /// <summary>A flow's template images: what a form changes about one, its file name, and the ones no step uses.</summary>
    public sealed class FlowTemplateDataServiceTests : IDisposable
    {
        private readonly TestDatabase _database = new TestDatabase();
        private readonly FlowChangeQueue _changes = new FlowChangeQueue();
        private readonly FlowTemplateDataService _templates;

        public FlowTemplateDataServiceTests()
        {
            _templates = TestDataService.For(_database, _changes).FlowTemplate;
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        // Two searches, both for the one picture.
        private (int FlowId, FlowTemplate Picture) SaveSearches()
        {
            FlowTemplate picture = new FlowTemplate { Name = "template-u9d3n.png", TemplateImage = [1, 2, 3], ClickOffsetX = 5 };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" });
            picture.FlowId = flowId;

            using AppDbContext db = _database.CreateDbContext();
            for (int i = 0; i < 2; i++)
            {
                FlowStep find = new FlowStep { RootId = flowId, FlowId = flowId, OrderNumber = i, FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = $"Find {i}" };
                db.FlowStepTemplates.Add(new FlowStepTemplate { FlowStep = find, FlowTemplate = picture });
            }

            db.SaveChanges();
            return (flowId, picture);
        }

        private List<FlowTemplate> Saved()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowTemplates.OrderBy(x => x.Id).ToList();
        }

        // ================================================================
        // A changed picture
        // ================================================================

        // The name is its file's, so it stays.
        [Fact]
        public async Task A_changed_picture_keeps_its_name_and_is_every_steps_that_links_to_it()
        {
            (int flowId, FlowTemplate picture) = SaveSearches();
            FlowTemplateDto form = new FlowTemplateDto { Name = "template-u9d3n.png" };
            FormFields.ChangeAll(form);
            (form.Id, form.FlowId, form.TemplateImage) = (picture.Id, flowId, [7, 8]);

            ResultDto<FlowTemplate> updated = await _templates.UpdateAsync(form, Ct);

            updated.IsSuccess.ShouldBeTrue(updated.ErrorMessage);
            FlowTemplate saved = Saved().ShouldHaveSingleItem();
            FormFields.Of(saved, "Name").ShouldBe(FormFields.Of(form, "Name", "FlowStepsCount"), ignoreOrder: true);
            FormFields.Of(updated.Data!).ShouldBe(FormFields.Of(saved));
            saved.Name.ShouldBe("template-u9d3n.png");
            saved.TemplateImage.ShouldBe([7, 8]);
            using AppDbContext db = _database.CreateDbContext();
            db.FlowStepTemplates.Select(x => x.FlowTemplateId).ToList().ShouldBe([picture.Id, picture.Id]);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        // A list sends its templates back without them.
        [Theory]
        [InlineData(null)]
        [InlineData(new byte[0])]
        public async Task A_picture_the_form_did_not_send_stays(byte[]? sent)
        {
            (int flowId, FlowTemplate picture) = SaveSearches();

            await _templates.UpdateAsync(new FlowTemplateDto { Id = picture.Id, FlowId = flowId, TemplateImage = sent, ClickOffsetX = 9 }, Ct);

            FlowTemplate saved = Saved().ShouldHaveSingleItem();
            saved.TemplateImage.ShouldBe([1, 2, 3]);
            saved.ClickOffsetX.ShouldBe(9);
        }

        [Fact]
        public async Task A_change_to_a_picture_that_is_not_there_is_refused()
        {
            SaveSearches();

            ResultDto<FlowTemplate> refused = await _templates.UpdateAsync(new FlowTemplateDto { Id = 99, TemplateImage = [7] }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, "Entity doesnt exist in the Database!"));
            Saved().ShouldHaveSingleItem().TemplateImage.ShouldBe([1, 2, 3]);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_cancelled_change_saves_nothing()
        {
            (int flowId, FlowTemplate picture) = SaveSearches();

            await Should.ThrowAsync<OperationCanceledException>(() => _templates.UpdateAsync(new FlowTemplateDto { Id = picture.Id, FlowId = flowId, TemplateImage = [7] }, new CancellationToken(canceled: true)));

            Saved().ShouldHaveSingleItem().TemplateImage.ShouldBe([1, 2, 3]);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // ================================================================
        // File names
        // ================================================================

        [Fact]
        public async Task Only_the_flows_own_file_names_are_taken_in_any_case()
        {
            (int flowId, _) = SaveSearches();
            int otherId = _database.SaveFlow(new Flow { Name = "Other" });
            await using AppDbContext db = _database.CreateDbContext();
            db.FlowTemplates.Add(new FlowTemplate { Name = "template-w2h6r.png", FlowId = otherId });
            await db.SaveChangesAsync(Ct);

            HashSet<string> taken = await FlowTemplateDataService.TakenFileNamesAsync(db, flowId, Ct);

            taken.ShouldBe(["template-u9d3n.png"]);
            taken.Contains("TEMPLATE-U9D3N.PNG").ShouldBeTrue();
        }

        // Taken from then on, so the next one drawn is another.
        [Fact]
        public void A_new_name_joins_the_ones_taken()
        {
            HashSet<string> taken = ["template-u9d3n.png"];

            string first = FlowTemplateDataService.NewName(taken);
            string second = FlowTemplateDataService.NewName(taken);

            taken.ShouldBe(["template-u9d3n.png", first, second]);
        }

        // Two draws are never the same in a test, so the set says that the first one is there already.
        [Fact]
        public void A_name_that_is_taken_is_drawn_again()
        {
            FirstNameTaken first = new FirstNameTaken();
            HashSet<string> taken = new HashSet<string>(first) { "template-u9d3n.png" };

            string name = FlowTemplateDataService.NewName(taken);

            first.Name.ShouldNotBeNull();
            name.ShouldNotBe(first.Name);
            taken.ShouldBe(["template-u9d3n.png", name]);
        }

        // ================================================================
        // Pictures no step uses
        // ================================================================

        [Fact]
        public async Task The_flows_pictures_no_step_links_to_go()
        {
            (int flowId, FlowTemplate used) = SaveSearches();
            int otherId = _database.SaveFlow(new Flow { Name = "Other" });
            await using AppDbContext db = _database.CreateDbContext();
            FlowTemplate elsewhere = new FlowTemplate { Name = "template-w2h6r.png", FlowId = otherId };
            db.FlowTemplates.AddRange(elsewhere, new FlowTemplate { Name = "template-a1b2c.png", FlowId = flowId }, new FlowTemplate { Name = "template-d3e4f.png", FlowId = flowId });
            await db.SaveChangesAsync(Ct);

            (await FlowTemplateDataService.RemoveUnusedAsync(db, flowId, Ct)).ShouldBe(2);

            Saved().Select(x => x.Id).ShouldBe([used.Id, elsewhere.Id], ignoreOrder: true);
        }


        // Holds every name for its own, once.
        private sealed class FirstNameTaken : IEqualityComparer<string>
        {
            public string? Name { get; private set; }

            public bool Equals(string? x, string? y)
            {
                if (Name != null)
                    return false;

                Name = y;
                return true;
            }

            public int GetHashCode(string name)
            {
                return 0;
            }
        }
    }
}
