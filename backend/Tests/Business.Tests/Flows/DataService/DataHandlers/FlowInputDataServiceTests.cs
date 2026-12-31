using Business.Flows.DataService.DataHandlers;
using Business.Repository;
using Business.Tests.Fakes;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace Business.Tests.Flows
{
    /// <summary>The values a flow's steps type, and the secrets among them, which only the database holds.</summary>
    public sealed class FlowInputDataServiceTests : IDisposable
    {
        private const string NAME_MISSING = "An input needs a name: the steps type it as {{name}}.";
        private const string NOT_THERE = "Entity doesnt exist in the Database!";

        private readonly TestDatabase _database = new TestDatabase();
        private readonly FlowChangeQueue _changes = new FlowChangeQueue();
        private readonly FlowInputDataService _inputs;

        public FlowInputDataServiceTests()
        {
            _inputs = TestDataService.For(_database, _changes).FlowInput;
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private List<FlowInput> Saved()
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowInputs.OrderBy(x => x.Id).ToList();
        }

        private FlowInput Saved(int id)
        {
            return Saved().Single(x => x.Id == id);
        }

        // ================================================================
        // A new input
        // ================================================================

        // A secret has no default, and any other has no secret value, whatever the form held before
        // the box was ticked. The id it comes with is another's.
        [Theory]
        [InlineData(false, "standard_user", "")]
        [InlineData(true, "", "secret_sauce")]
        public async Task A_new_input_keeps_the_one_value_its_kind_has(bool isSecret, string value, string secretValue)
        {
            FlowInput coupon = new FlowInput { Name = "coupon" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [coupon] });

            ResultDto<int> created = await _inputs.CreateAsync(new FlowInput { Id = coupon.Id, FlowId = flowId, Name = "login", IsSecret = isSecret, DefaultValue = "standard_user", SecretValue = "secret_sauce" }, Ct);

            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);
            FlowInput saved = Saved(created.Data);
            (saved.FlowId, saved.Name, saved.IsSecret, saved.DefaultValue, saved.SecretValue).ShouldBe((flowId, "login", isSecret, value, secretValue));
            Saved(coupon.Id).Name.ShouldBe("coupon");
            Saved().Count.ShouldBe(2);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("\t")]
        public async Task An_input_without_a_name_is_refused(string name)
        {
            FlowInput login = new FlowInput { Name = "login" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [login] });

            ResultDto<int> created = await _inputs.CreateAsync(new FlowInput { FlowId = flowId, Name = name }, Ct);
            ResultDto<FlowInput> updated = await _inputs.UpdateAsync(new FlowInputDto { Id = login.Id, FlowId = flowId, Name = name, DefaultValue = "standard_user" }, Ct);

            (created.IsSuccess, created.ErrorMessage).ShouldBe((false, NAME_MISSING));
            (updated.IsSuccess, updated.ErrorMessage).ShouldBe((false, NAME_MISSING));
            FlowInput saved = Saved().ShouldHaveSingleItem();
            (saved.Name, saved.DefaultValue).ShouldBe(("login", string.Empty));
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_new_input_is_named_apart_from_everything_else_in_its_flow()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [new FlowArea { Name = "Login" }] });

            int id = (await _inputs.CreateAsync(new FlowInput { FlowId = flowId, Name = "login" }, Ct)).Data;

            Saved(id).Name.ShouldBe("login 2");
        }

        // Deleting a flow only marks it: its rows stay until the cleanup.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task An_input_for_a_flow_that_is_gone_is_refused(bool isMarkedDeleted)
        {
            int flowId = 99;
            if (isMarkedDeleted)
                flowId = _database.SaveFlow(new Flow { Name = "Shop", IsDeleted = true });

            ResultDto<int> refused = await _inputs.CreateAsync(new FlowInput { FlowId = flowId, Name = "login" }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, "The flow to save into no longer exists."));
            Saved().ShouldBeEmpty();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // After the last one there is, so a deleted one leaves a gap and no two share a place.
        [Fact]
        public async Task A_new_input_goes_last_in_its_flow()
        {
            _database.SaveFlow(new Flow { Name = "Other", FlowInputs = [new FlowInput { Name = "city", OrderNumber = 40 }] });
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" });

            int first = (await _inputs.CreateAsync(new FlowInput { FlowId = flowId, Name = "login", OrderNumber = 7 }, Ct)).Data;
            int second = (await _inputs.CreateAsync(new FlowInput { FlowId = flowId, Name = "password" }, Ct)).Data;
            await _inputs.DeleteAsync(first, Ct);
            int third = (await _inputs.CreateAsync(new FlowInput { FlowId = flowId, Name = "coupon" }, Ct)).Data;

            (Saved(second).OrderNumber, Saved(third).OrderNumber).ShouldBe((1, 2));
        }

        [Fact]
        public async Task The_first_input_of_a_flow_is_number_zero()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" });

            int id = (await _inputs.CreateAsync(new FlowInput { FlowId = flowId, Name = "login", OrderNumber = 7 }, Ct)).Data;

            Saved(id).OrderNumber.ShouldBe(0);
        }

        // ================================================================
        // A changed one
        // ================================================================

        // Its place and its flow are not the form's to change.
        [Fact]
        public async Task A_changed_input_keeps_its_place_and_its_flow()
        {
            FlowInput login = new FlowInput { Name = "login", DefaultValue = "standard_user", OrderNumber = 3 };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [login] });
            int otherId = _database.SaveFlow(new Flow { Name = "Other" });

            ResultDto<FlowInput> updated = await _inputs.UpdateAsync(new FlowInputDto { Id = login.Id, FlowId = otherId, Name = "  user name  ", DefaultValue = "problem_user", OrderNumber = 9 }, Ct);

            updated.IsSuccess.ShouldBeTrue(updated.ErrorMessage);
            FlowInput saved = Saved(login.Id);
            (saved.FlowId, saved.Name, saved.DefaultValue, saved.OrderNumber).ShouldBe((flowId, "user name", "problem_user", 3));
            (updated.Data!.Id, updated.Data.Name).ShouldBe((login.Id, "user name"));
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        // Its own name is not in its way, in other capitals either.
        [Theory]
        [InlineData("login", "login")]
        [InlineData("Login", "Login")]
        [InlineData("PASSWORD", "PASSWORD 2")]
        [InlineData("browser", "browser 2")]
        public async Task A_changed_input_is_named_apart_from_everything_but_itself(string name, string saved)
        {
            FlowInput login = new FlowInput { Name = "login" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [login, new FlowInput { Name = "password" }], FlowAreas = [new FlowArea { Name = "Browser" }] });

            (await _inputs.UpdateAsync(new FlowInputDto { Id = login.Id, FlowId = flowId, Name = name }, Ct)).IsSuccess.ShouldBeTrue();

            Saved(login.Id).Name.ShouldBe(saved);
        }

        // The form never holds the saved value, so an empty box means that it stays. No longer a
        // secret, it is forgotten, or the next export could not say what it was.
        [Theory]
        [InlineData(true, true, "", "", "secret_sauce")]
        [InlineData(true, true, "new_sauce", "", "new_sauce")]
        [InlineData(true, true, "1", "", "1")]
        [InlineData(true, false, "", "typed", "")]
        [InlineData(true, false, "new_sauce", "typed", "")]
        [InlineData(false, true, "new_sauce", "", "new_sauce")]
        [InlineData(false, true, "", "", "")]
        public async Task A_secrets_value_stays_until_another_is_typed(bool wasSecret, bool isSecret, string typedSecret, string value, string secretValue)
        {
            FlowInput password = new FlowInput { Name = "password", IsSecret = wasSecret };
            if (wasSecret)
                password.SecretValue = "secret_sauce";
            else
                password.DefaultValue = "plain";
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [password] });

            await _inputs.UpdateAsync(new FlowInputDto { Id = password.Id, FlowId = flowId, Name = "password", IsSecret = isSecret, DefaultValue = "typed", NewSecretValue = typedSecret }, Ct);

            FlowInput saved = Saved(password.Id);
            (saved.IsSecret, saved.DefaultValue, saved.SecretValue).ShouldBe((isSecret, value, secretValue));
        }

        [Fact]
        public async Task A_change_to_an_input_that_is_not_there_is_refused()
        {
            ResultDto<FlowInput> refused = await _inputs.UpdateAsync(new FlowInputDto { Id = 99, Name = "login" }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, NOT_THERE));
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // ================================================================
        // A deleted one
        // ================================================================

        [Fact]
        public async Task Deleting_an_input_leaves_the_others()
        {
            FlowInput login = new FlowInput { Name = "login" };
            FlowInput password = new FlowInput { Name = "password", OrderNumber = 1 };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [login, password] });

            ResultDto<bool> deleted = await _inputs.DeleteAsync(login.Id, Ct);

            (deleted.IsSuccess, deleted.Data).ShouldBe((true, true));
            Saved().ShouldHaveSingleItem().Id.ShouldBe(password.Id);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Fact]
        public async Task Deleting_an_input_that_is_not_there_is_refused()
        {
            _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [new FlowInput { Name = "login" }] });

            ResultDto<bool> refused = await _inputs.DeleteAsync(99, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, NOT_THERE));
            Saved().ShouldHaveSingleItem();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_cancelled_change_saves_nothing()
        {
            FlowInput login = new FlowInput { Name = "login" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [login] });
            CancellationToken cancelled = new CancellationToken(canceled: true);

            await Should.ThrowAsync<OperationCanceledException>(() => _inputs.CreateAsync(new FlowInput { FlowId = flowId, Name = "coupon" }, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _inputs.UpdateAsync(new FlowInputDto { Id = login.Id, FlowId = flowId, Name = "coupon" }, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _inputs.DeleteAsync(login.Id, cancelled));

            Saved().ShouldHaveSingleItem().Name.ShouldBe("login");
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }
    }
}
