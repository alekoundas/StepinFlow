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
    /// <summary>A flow's saved locations.</summary>
    public sealed class FlowPointDataServiceTests : IDisposable
    {
        private const string NOT_THERE = "Entity doesnt exist in the Database!";

        // Filled in for the lists, never saved.
        private static readonly string[] READ_ONLY = ["FlowStepsCount", "FlowAreaName"];

        private readonly TestDatabase _database = new TestDatabase();
        private readonly FlowChangeQueue _changes = new FlowChangeQueue();
        private readonly FlowPointDataService _points;

        public FlowPointDataServiceTests()
        {
            _points = TestDataService.For(_database, _changes).FlowPoint;
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private List<FlowPoint> Saved()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowPoints.OrderBy(x => x.Id).ToList();
        }

        private FlowPoint Saved(int id)
        {
            return Saved().Single(x => x.Id == id);
        }

        // The id it comes with is another's, and that one stays as it is.
        [Fact]
        public async Task A_new_point_is_saved_whole_in_a_row_of_its_own()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowPoint origin = new FlowPoint { Name = "Origin" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser], FlowPoints = [origin] });
            FlowPoint menu = new FlowPoint { FlowId = flowId };
            FormFields.ChangeAll(menu);
            (menu.Id, menu.FlowAreaId) = (origin.Id, browser.Id);
            List<string> sent = FormFields.Of(menu);

            ResultDto<int> created = await _points.CreateAsync(menu, Ct);

            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);
            Saved().Select(x => x.Id).ShouldBe([origin.Id, created.Data]);
            FormFields.Of(Saved(created.Data)).ShouldBe(sent);
            Saved(origin.Id).Name.ShouldBe("Origin");
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Fact]
        public async Task A_new_point_is_named_apart_from_everything_else_in_its_flow()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry" });

            int id = (await _points.CreateAsync(new FlowPoint { FlowId = flowId, Name = "retry" }, Ct)).Data;

            Saved(id).Name.ShouldBe("retry 2");
        }

        // Deleting a flow only marks it: its rows stay until the cleanup.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_point_for_a_flow_that_is_gone_is_refused(bool isMarkedDeleted)
        {
            int flowId = 99;
            if (isMarkedDeleted)
                flowId = _database.SaveFlow(new Flow { Name = "Shop", IsDeleted = true });

            ResultDto<int> refused = await _points.CreateAsync(new FlowPoint { FlowId = flowId, Name = "Menu" }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, "The flow to save into no longer exists."));
            Saved().ShouldBeEmpty();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task Every_value_of_the_form_is_saved()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowPoint menu = new FlowPoint { Name = "Menu" };
            FlowPoint origin = new FlowPoint { Name = "Origin" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser], FlowPoints = [menu, origin] });
            FlowPointDto form = new FlowPointDto { Name = "Menu" };
            FormFields.ChangeAll(form);
            (form.Id, form.FlowId, form.FlowAreaId) = (menu.Id, flowId, browser.Id);

            ResultDto<FlowPoint> updated = await _points.UpdateAsync(form, Ct);

            updated.IsSuccess.ShouldBeTrue(updated.ErrorMessage);
            FormFields.Of(updated.Data!).ShouldBe(FormFields.Of(form, READ_ONLY), ignoreOrder: true);
            FormFields.Of(Saved(menu.Id)).ShouldBe(FormFields.Of(form, READ_ONLY), ignoreOrder: true);
            Saved(origin.Id).Name.ShouldBe("Origin");
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Fact]
        public async Task A_change_to_a_point_that_is_not_there_is_refused()
        {
            ResultDto<FlowPoint> refused = await _points.UpdateAsync(new FlowPointDto { Id = 99, Name = "Menu" }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, NOT_THERE));
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task Deleting_a_point_leaves_the_steps_that_went_to_it_without_one()
        {
            FlowPoint others = new FlowPoint { Name = "Menu" };
            FlowPoint menu = new FlowPoint { Name = "Menu" };
            FlowPoint origin = new FlowPoint { Name = "Origin" };
            _database.SaveFlow(new Flow { Name = "Other", FlowPoints = [others] });
            FlowStep there = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "There", FlowPoint = origin, FlowPointEnd = menu };
            FlowStep back = new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, Name = "Back", FlowPoint = menu, FlowPointEnd = origin };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowPoints = [menu, origin] }, there, back);

            ResultDto<bool> deleted = await _points.DeleteAsync(menu.Id, Ct);

            (deleted.IsSuccess, deleted.Data).ShouldBe((true, true));
            Saved().Select(x => x.Id).ShouldBe([others.Id, origin.Id]);
            using AppDbContext db = _database.CreateDbContext();
            db.FlowSteps.OrderBy(x => x.OrderNumber).Select(x => new { x.FlowPointId, x.FlowPointEndId }).ToList()
                .Select(x => (x.FlowPointId, x.FlowPointEndId)).ShouldBe([(origin.Id, null), (null, origin.Id)]);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Fact]
        public async Task Deleting_a_point_that_is_not_there_is_refused()
        {
            _database.SaveFlow(new Flow { Name = "Shop", FlowPoints = [new FlowPoint { Name = "Menu" }] });

            ResultDto<bool> refused = await _points.DeleteAsync(99, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, NOT_THERE));
            Saved().ShouldHaveSingleItem();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_cancelled_change_saves_nothing()
        {
            FlowPoint menu = new FlowPoint { Name = "Menu" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowPoints = [menu] });
            CancellationToken cancelled = new CancellationToken(canceled: true);

            await Should.ThrowAsync<OperationCanceledException>(() => _points.CreateAsync(new FlowPoint { FlowId = flowId, Name = "Origin" }, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _points.UpdateAsync(new FlowPointDto { Id = menu.Id, FlowId = flowId, Name = "Origin" }, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _points.DeleteAsync(menu.Id, cancelled));

            Saved().ShouldHaveSingleItem().Name.ShouldBe("Menu");
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_scripts_points_join_the_flow_linked_to_the_areas_they_sit_in()
        {
            Flow flow = new Flow { Name = "Shop" };
            _database.SaveFlow(flow);
            FlowArea browser = new FlowArea { Name = "Browser", FlowId = flow.Id };

            await using (AppDbContext db = _database.CreateDbContext())
            {
                FlowPointDataService.Add(db, flow, [new FlowPoint { Name = "Menu", FlowArea = browser }, new FlowPoint { Name = "Origin" }]);
                await db.SaveChangesAsync(Ct);
            }

            Saved().Select(x => (x.FlowId, x.Name, x.FlowAreaId)).ShouldBe([(flow.Id, "Menu", browser.Id), (flow.Id, "Origin", null)], ignoreOrder: true);
        }
    }
}
