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
    /// <summary>A flow's areas: one level deep, and at most one of them the main area.</summary>
    public sealed class FlowAreaDataServiceTests : IDisposable
    {
        private const string NOT_THERE = "Entity doesnt exist in the Database!";

        // Filled in for the lists, never saved.
        private static readonly string[] READ_ONLY = ["FlowStepsCount", "ParentName"];

        private readonly TestDatabase _database = new TestDatabase();
        private readonly FlowChangeQueue _changes = new FlowChangeQueue();
        private readonly FlowAreaDataService _areas;

        public FlowAreaDataServiceTests()
        {
            _areas = TestDataService.For(_database, _changes).FlowArea;
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private List<FlowArea> Saved()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowAreas.OrderBy(x => x.Id).ToList();
        }

        private FlowArea Saved(int id)
        {
            return Saved().Single(x => x.Id == id);
        }

        // ================================================================
        // A new area
        // ================================================================

        // The id it comes with is another's, and that one stays as it is.
        [Fact]
        public async Task A_new_area_is_saved_whole_in_a_row_of_its_own()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowArea menu = new FlowArea { Name = "Menu", ParentFlowArea = browser };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser, menu] });
            FlowArea header = new FlowArea { FlowId = flowId };
            FormFields.ChangeAll(header);
            (header.Id, header.ParentFlowAreaId, header.IsMain) = (browser.Id, browser.Id, false);
            List<string> sent = FormFields.Of(header);

            ResultDto<int> created = await _areas.CreateAsync(header, Ct);

            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);
            Saved().Select(x => x.Id).ShouldBe([browser.Id, menu.Id, created.Data]);
            FormFields.Of(Saved(created.Data)).ShouldBe(sent);
            Saved(browser.Id).Name.ShouldBe("Browser");
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        // Steps, areas, points and inputs share one set of names. A branch is called the same in every check.
        [Theory]
        [InlineData("Find", "Find 2")]
        [InlineData("RETRY", "RETRY 2")]
        [InlineData("browser", "browser 2")]
        [InlineData("Origin", "Origin 2")]
        [InlineData("  email  ", "email 2")]
        [InlineData("Success", "Success")]
        [InlineData("Failure", "Failure")]
        [InlineData("Elsewhere", "Elsewhere")]
        public async Task A_new_area_is_named_apart_from_everything_else_in_its_flow(string name, string saved)
        {
            FlowStep find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
            FlowStep success = new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, Name = "Success", ParentFlowStep = find };
            FlowStep failure = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, Name = "Failure", ParentFlowStep = find };
            FlowStep retry = new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry", ParentFlowStep = success };
            Flow shop = new Flow { Name = "Shop", FlowAreas = [new FlowArea { Name = "Browser" }], FlowPoints = [new FlowPoint { Name = "Origin" }], FlowInputs = [new FlowInput { Name = "email" }] };
            int flowId = _database.SaveFlow(shop, find, success, failure, retry);

            Flow other = new Flow { Name = "Other", FlowAreas = [new FlowArea { Name = "Elsewhere" }], FlowPoints = [new FlowPoint { Name = "Elsewhere" }], FlowInputs = [new FlowInput { Name = "Elsewhere" }] };
            _database.SaveFlow(other, new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Elsewhere" });

            int id = (await _areas.CreateAsync(new FlowArea { FlowId = flowId, Name = name }, Ct)).Data;

            Saved(id).Name.ShouldBe(saved);
        }

        // Deleting a flow only marks it: its rows stay until the cleanup.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task An_area_for_a_flow_that_is_gone_is_refused(bool isMarkedDeleted)
        {
            int flowId = 99;
            if (isMarkedDeleted)
                flowId = _database.SaveFlow(new Flow { Name = "Shop", IsDeleted = true });

            ResultDto<int> refused = await _areas.CreateAsync(new FlowArea { FlowId = flowId, Name = "Browser" }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, "The flow to save into no longer exists."));
            Saved().ShouldBeEmpty();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_new_area_cannot_go_inside_one_that_is_already_inside_another()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowArea header = new FlowArea { Name = "Header", ParentFlowArea = browser };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser, header] });

            ResultDto<int> refused = await _areas.CreateAsync(new FlowArea { FlowId = flowId, Name = "Logo", ParentFlowAreaId = header.Id }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, "\"Header\" is already inside \"Browser\". Areas go one level deep."));
            Saved().Select(x => x.Name).ShouldBe(["Browser", "Header"], ignoreOrder: true);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_flow_has_one_main_area_whatever_other_flows_have()
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [new FlowArea { Name = "Browser", IsMain = true }] });
            int other = _database.SaveFlow(new Flow { Name = "Other", FlowAreas = [new FlowArea { Name = "Screen" }] });

            ResultDto<int> second = await _areas.CreateAsync(new FlowArea { FlowId = shop, Name = "Editor", IsMain = true }, Ct);
            ResultDto<int> first = await _areas.CreateAsync(new FlowArea { FlowId = other, Name = "Game", IsMain = true }, Ct);

            (second.IsSuccess, second.ErrorMessage).ShouldBe((false, "\"Browser\" is already the main area. A flow works in one window."));
            Saved(first.Data).IsMain.ShouldBeTrue();
            Saved().Select(x => x.Name).ShouldBe(["Browser", "Screen", "Game"]);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([other]);
        }

        [Fact]
        public async Task A_new_area_inside_another_cannot_be_the_main_one()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser] });

            ResultDto<int> refused = await _areas.CreateAsync(new FlowArea { FlowId = flowId, Name = "Header", ParentFlowAreaId = browser.Id, IsMain = true }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, "An area inside another cannot be the main area. The main area is the window itself."));
            Saved().ShouldHaveSingleItem();
        }

        // ================================================================
        // A changed one
        // ================================================================

        [Fact]
        public async Task Every_value_of_the_form_is_saved()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowArea header = new FlowArea { Name = "Header" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser, header] });
            FlowAreaDto form = new FlowAreaDto { Name = "Header" };
            FormFields.ChangeAll(form);
            (form.Id, form.FlowId, form.ParentFlowAreaId, form.IsMain) = (header.Id, flowId, browser.Id, false);

            ResultDto<FlowArea> updated = await _areas.UpdateAsync(form, Ct);

            updated.IsSuccess.ShouldBeTrue(updated.ErrorMessage);
            FormFields.Of(updated.Data!).ShouldBe(FormFields.Of(form, READ_ONLY), ignoreOrder: true);
            FormFields.Of(Saved(header.Id)).ShouldBe(FormFields.Of(form, READ_ONLY), ignoreOrder: true);
            Saved(browser.Id).Name.ShouldBe("Browser");
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Fact]
        public async Task A_change_to_an_area_that_is_not_there_is_refused()
        {
            ResultDto<FlowArea> refused = await _areas.UpdateAsync(new FlowAreaDto { Id = 99, Name = "Browser" }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, NOT_THERE));
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task An_area_stays_one_level_deep()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowArea header = new FlowArea { Name = "Header", ParentFlowArea = browser };
            FlowArea screen = new FlowArea { Name = "Screen" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser, header, screen] });

            ResultDto<FlowArea> tooDeep = await _areas.UpdateAsync(new FlowAreaDto { Id = screen.Id, FlowId = flowId, Name = "Screen", ParentFlowAreaId = header.Id }, Ct);
            ResultDto<FlowArea> withChildren = await _areas.UpdateAsync(new FlowAreaDto { Id = browser.Id, FlowId = flowId, Name = "Browser", ParentFlowAreaId = screen.Id }, Ct);

            (tooDeep.IsSuccess, tooDeep.ErrorMessage).ShouldBe((false, "\"Header\" is already inside \"Browser\". Areas go one level deep."));
            (withChildren.IsSuccess, withChildren.ErrorMessage).ShouldBe((false, "Other areas sit inside this one, so it cannot go inside another. Areas go one level deep."));
            Saved().Select(x => (x.Name, x.ParentFlowAreaId)).ShouldBe([("Browser", null), ("Header", browser.Id), ("Screen", null)], ignoreOrder: true);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // The main area saved again is no second one.
        [Fact]
        public async Task An_area_is_made_the_main_one_only_when_none_is_and_never_inside_another()
        {
            FlowArea browser = new FlowArea { Name = "Browser", IsMain = true };
            FlowArea screen = new FlowArea { Name = "Screen" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser, screen] });
            _database.SaveFlow(new Flow { Name = "Other", FlowAreas = [new FlowArea { Name = "Game", IsMain = true }] });

            ResultDto<FlowArea> again = await _areas.UpdateAsync(new FlowAreaDto { Id = browser.Id, FlowId = flowId, Name = "Browser", IsMain = true, Width = 800 }, Ct);
            ResultDto<FlowArea> second = await _areas.UpdateAsync(new FlowAreaDto { Id = screen.Id, FlowId = flowId, Name = "Screen", IsMain = true }, Ct);
            ResultDto<FlowArea> inside = await _areas.UpdateAsync(new FlowAreaDto { Id = screen.Id, FlowId = flowId, Name = "Screen", IsMain = true, ParentFlowAreaId = browser.Id }, Ct);

            again.IsSuccess.ShouldBeTrue(again.ErrorMessage);
            (second.IsSuccess, second.ErrorMessage).ShouldBe((false, "\"Browser\" is already the main area. A flow works in one window."));
            (inside.IsSuccess, inside.ErrorMessage).ShouldBe((false, "An area inside another cannot be the main area. The main area is the window itself."));
            (Saved(browser.Id).IsMain, Saved(browser.Id).Width).ShouldBe((true, 800));
            (Saved(screen.Id).IsMain, Saved(screen.Id).ParentFlowAreaId).ShouldBe((false, null));
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        // ================================================================
        // A deleted one
        // ================================================================

        [Fact]
        public async Task Deleting_an_area_leaves_what_used_it_without_one()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowArea header = new FlowArea { Name = "Header", ParentFlowArea = browser };
            FlowPoint menu = new FlowPoint { Name = "Menu", FlowArea = browser };
            FlowStep find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find", FlowArea = browser };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser, header], FlowPoints = [menu] }, find);

            ResultDto<bool> deleted = await _areas.DeleteAsync(browser.Id, Ct);

            (deleted.IsSuccess, deleted.Data).ShouldBe((true, true));
            Saved().Select(x => (x.Id, x.ParentFlowAreaId)).ShouldBe([(header.Id, null)]);
            using AppDbContext db = _database.CreateDbContext();
            db.FlowPoints.Single().FlowAreaId.ShouldBeNull();
            db.FlowSteps.Single().FlowAreaId.ShouldBeNull();
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Fact]
        public async Task Deleting_an_area_that_is_not_there_is_refused()
        {
            _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [new FlowArea { Name = "Browser" }] });

            ResultDto<bool> refused = await _areas.DeleteAsync(99, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, NOT_THERE));
            Saved().ShouldHaveSingleItem();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_cancelled_change_saves_nothing()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser] });
            CancellationToken cancelled = new CancellationToken(canceled: true);

            await Should.ThrowAsync<OperationCanceledException>(() => _areas.CreateAsync(new FlowArea { FlowId = flowId, Name = "Header" }, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _areas.UpdateAsync(new FlowAreaDto { Id = browser.Id, FlowId = flowId, Name = "Header" }, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _areas.DeleteAsync(browser.Id, cancelled));

            Saved().ShouldHaveSingleItem().Name.ShouldBe("Browser");
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // ================================================================
        // From a script
        // ================================================================

        [Fact]
        public async Task A_scripts_areas_join_the_flow_linked_whatever_order_they_come_in()
        {
            Flow flow = new Flow { Name = "Shop" };
            _database.SaveFlow(flow);
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowArea header = new FlowArea { Name = "Header", ParentFlowArea = browser };

            await using (AppDbContext db = _database.CreateDbContext())
            {
                FlowAreaDataService.Add(db, flow, [header, browser]);
                await db.SaveChangesAsync(Ct);
            }

            Saved().Select(x => (x.FlowId, x.Name, x.ParentFlowAreaId)).ShouldBe([(flow.Id, "Browser", null), (flow.Id, "Header", browser.Id)]);
        }
    }
}
