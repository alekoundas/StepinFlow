using Business.FlowScript.Diagnostics;
using Business.FlowScript.Import;
using Business.FlowScript.Models;
using Business.Flows.DataService.DataHandlers;
using Business.Repository;
using Business.Tests.Fakes;
using Business.Tests.FlowScript;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace Business.Tests.Flows
{
    /// <summary>
    /// A flow as a whole: the ones a script calls found, and the one it is replaced by what it holds.
    /// </summary>
    public sealed class FlowDataServiceTests : IDisposable
    {
        private static readonly Guid SHOP_ID = Guid.Parse("9a1e2f3b-4c5d-4e6f-8a9b-0c1d2e3f4a5b");
        private static readonly Guid CHECKOUT_ID = Guid.Parse("3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d");

        private readonly TestDatabase _database = new TestDatabase();
        private readonly FlowChangeQueue _changes = new FlowChangeQueue();
        private readonly FlowDataService _flows;

        public FlowDataServiceTests()
        {
            _flows = TestDataService.For(_database, _changes).Flow;
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        // The flow Shop, as an import reads its script.
        private static FlowScriptSchema Script(string lines)
        {
            FlowScriptSchema schema = Scanner.Read($"Flow: Shop\nId: {SHOP_ID}\n{lines}");
            schema.Diagnostics.ShouldBeEmpty();

            return schema;
        }

        private static FlowScriptSchema Sample(string name, Guid publicId)
        {
            FlowScriptSchema schema = SampleFlow.Build();
            schema.Flow.Name = name;
            schema.Flow.PublicId = publicId;

            return schema;
        }

        private Flow Saved(int flowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.Flows.Single(x => x.Id == flowId);
        }

        // What the repository will write again.
        private List<int> ChangedFlowIds()
        {
            List<int> flowIds = [];
            while (_changes.Reader.TryRead(out int flowId))
                flowIds.Add(flowId);

            return flowIds;
        }

        // ================================================================
        // The sub-flows a script calls
        // ================================================================

        // Either side may have renamed it since.
        [Fact]
        public async Task A_sub_flow_is_found_by_its_Id_before_its_name()
        {
            int checkout = _database.SaveFlow(new Flow { Name = "Checkout", PublicId = CHECKOUT_ID, IsSubFlow = true });
            _database.SaveFlow(new Flow { Name = "Pay", IsSubFlow = true });
            FlowScriptSchema schema = Script($"Steps:\nSub Flow <[ Pay now ]> <[ Pay ]> id <[ {CHECKOUT_ID} ]>");

            (await _flows.LinkSubFlowsAsync(schema, Ct)).ShouldBeEmpty();

            schema.Steps.Single().SubFlowId.ShouldBe(checkout);
        }

        [Theory]
        [InlineData("<[ Checkout ]>")]
        [InlineData("<[ CHECKOUT ]>")]
        [InlineData("<[ checkout ]> id <[ 5b1f0b57-3f0e-4b61-9d7a-2f6c8e4d1a90 ]>")]
        public async Task A_sub_flow_whose_Id_is_not_here_is_found_by_its_name_in_any_case(string subFlow)
        {
            _database.SaveFlow(new Flow { Name = "Pay", IsSubFlow = true });
            int checkout = _database.SaveFlow(new Flow { Name = "Checkout", PublicId = CHECKOUT_ID, IsSubFlow = true });
            FlowScriptSchema schema = Script("Steps:\nSub Flow <[ Pay now ]> " + subFlow);

            (await _flows.LinkSubFlowsAsync(schema, Ct)).ShouldBeEmpty();

            schema.Steps.Single().SubFlowId.ShouldBe(checkout);
        }

        // Each step on its own: one that finds nothing does not keep the next from its sub-flow. And
        // making a flow a sub-flow is one way, so a file's word is not enough to do it.
        [Fact]
        public async Task A_step_whose_sub_flow_cannot_be_called_is_left_without_one_and_warned_about()
        {
            int shipping = _database.SaveFlow(new Flow { Name = "Shipping" });
            int checkout = _database.SaveFlow(new Flow { Name = "Checkout", IsSubFlow = true });
            FlowScriptSchema schema = Script("Steps:\nSub Flow <[ One ]> <[ Gone ]>\nSub Flow <[ Two ]> <[ shipping ]>\nSub Flow <[ Three ]> <[ Checkout ]>");

            List<Diagnostic> warnings = await _flows.LinkSubFlowsAsync(schema, Ct);

            schema.Steps.Select(x => x.SubFlowId).ShouldBe([null, null, checkout]);
            Saved(shipping).IsSubFlow.ShouldBeFalse();
            warnings.Select(x => (x.Code, x.Severity, x.Line, x.Column, x.Message)).ShouldBe(
            [
                (DiagnosticCodeEnum.SUB_FLOW_UNKNOWN, DiagnosticSeverityEnum.WARNING, 4, 1, """No flow here is "Gone", so this step has nothing to execute until that flow is imported or another is picked."""),
                (DiagnosticCodeEnum.SUB_FLOW_NOT_CALLABLE, DiagnosticSeverityEnum.WARNING, 5, 1, "\"Shipping\" is a flow, not a sub-flow, so this step has nothing to execute until it is made one and picked."),
            ]);
        }

        // Of another branch, or deleted.
        [Fact]
        public async Task A_hidden_sub_flow_is_not_found()
        {
            _database.SaveFlow(new Flow { Name = "Checkout", PublicId = CHECKOUT_ID, IsSubFlow = true, IsHidden = true });
            FlowScriptSchema schema = Script($"Steps:\nSub Flow <[ Pay ]> <[ Checkout ]> id <[ {CHECKOUT_ID} ]>");

            (await _flows.LinkSubFlowsAsync(schema, Ct)).ShouldHaveSingleItem().Code.ShouldBe(DiagnosticCodeEnum.SUB_FLOW_UNKNOWN);

            schema.Steps.Single().SubFlowId.ShouldBeNull();
        }

        // ================================================================
        // What an import would meet
        // ================================================================

        [Fact]
        public async Task An_import_meets_the_flow_with_its_Id_and_counts_the_executions_that_are_left()
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID });
            int other = _database.SaveFlow(new Flow { Name = "Other" });
            _database.SaveExecution(new Execution { FlowId = shop });
            _database.SaveExecution(new Execution { FlowId = shop });
            _database.SaveExecution(new Execution { FlowId = shop, IsDeleted = true });
            _database.SaveExecution(new Execution { FlowId = other });

            FlowScriptImportTargetDto target = await _flows.GetImportTargetAsync(SHOP_ID, "Web shop", Ct);

            (target.FlowId, target.FlowName, target.ExecutionCount, target.NameTaken).ShouldBe((shop, "Shop", 2, null));
        }

        // Its own name is not in its way, and one on another branch has no file here.
        [Theory]
        [InlineData("shop", null)]
        [InlineData("Hidden", null)]
        [InlineData("Free", null)]
        [InlineData("OTHER", """Another flow is already called "Other". A flow's name is its file name, and Windows and macOS ignore case.""")]
        public async Task An_import_meets_the_flow_that_has_its_name(string name, string? taken)
        {
            _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID });
            _database.SaveFlow(new Flow { Name = "Other" });
            _database.SaveFlow(new Flow { Name = "Hidden", IsHidden = true });

            (await _flows.GetImportTargetAsync(SHOP_ID, name, Ct)).NameTaken.ShouldBe(taken);
        }

        [Fact]
        public async Task An_import_does_not_meet_a_deleted_flow()
        {
            await _flows.DeleteAsync(_database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID }), Ct);

            FlowScriptImportTargetDto target = await _flows.GetImportTargetAsync(SHOP_ID, "Shop", Ct);

            (target.FlowId, target.FlowName, target.ExecutionCount, target.NameTaken).ShouldBe((null, "", 0, null));
        }

        // ================================================================
        // A flow replaced by its script
        // ================================================================

        [Fact]
        public async Task A_flow_that_is_not_here_is_added_and_one_that_is_keeps_its_row()
        {
            int shop = (await _flows.ReplaceAsync(Script("Steps:\nWait 800ms"), Ct)).Data.FlowId;
            int executionId = _database.SaveExecution(new Execution { FlowId = shop });

            ResultDto<(int FlowId, FlowValidationResultDto Validation)> replaced = await _flows.ReplaceAsync(Script("Description:\n  # Buys one thing.\nSteps:\nSub Flow <[ Pay ]> <[  ]>"), Ct);

            replaced.Data.FlowId.ShouldBe(shop);
            replaced.Data.Validation.Issues.Select(x => x.Code).ShouldBe([FlowValidationCodeEnum.SUB_FLOW_MISSING]);
            using AppDbContext db = _database.CreateDbContext();
            Flow flow = db.Flows.ShouldHaveSingleItem();
            (flow.Name, flow.PublicId, flow.Description).ShouldBe(("Shop", SHOP_ID, "Buys one thing."));
            db.FlowSteps.Select(x => x.Name).ShouldBe(["Pay"]);
            db.Executions.Single().Id.ShouldBe(executionId);
            ChangedFlowIds().ShouldBe([shop, shop]);
        }

        // The sample has a row of every kind, and the other flow is a copy of it.
        [Fact]
        public async Task A_replaced_flow_loses_its_old_rows_and_every_other_flow_keeps_its_own()
        {
            int shop = (await _flows.ReplaceAsync(Sample("Shop", SHOP_ID), Ct)).Data.FlowId;
            int other = (await _flows.ReplaceAsync(Sample("Other", CHECKOUT_ID), Ct)).Data.FlowId;
            ScriptRows before = await ScriptRows.LoadAsync(_database, other);

            await _flows.ReplaceAsync(Script("Steps:\nWait 800ms"), Ct);

            ScriptRows.RowsThatChanged(before, await ScriptRows.LoadAsync(_database, other)).ShouldBeEmpty();
            ScriptRows after = await ScriptRows.LoadAsync(_database, shop);
            after.Steps.ShouldHaveSingleItem();
            (after.Areas.Count, after.Points.Count, after.Inputs.Count, after.Templates.Count).ShouldBe((0, 0, 0, 0));
            using AppDbContext db = _database.CreateDbContext();
            db.FlowTemplates.Count(x => x.FlowId == shop).ShouldBe(0);
        }

        // Its callers point at a sub-flow, so making one is one way. A file with no Kind line says
        // nothing of either.
        [Theory]
        [InlineData(false, false, "", false, false)]
        [InlineData(false, false, "Kind: qa test   sub-flow\n", true, true)]
        [InlineData(true, true, "", true, true)]
        [InlineData(true, true, "Kind: automation\n", false, true)]
        [InlineData(true, false, "Kind: automation   sub-flow\n", false, true)]
        public async Task A_flow_is_what_its_kind_line_says_and_stays_a_sub_flow(bool wasQaTest, bool wasSubFlow, string kind, bool isQaTest, bool isSubFlow)
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID, IsQaTest = wasQaTest, IsSubFlow = wasSubFlow });

            await _flows.ReplaceAsync(Script(kind + "Steps:\nWait 800ms"), Ct);

            (Saved(shop).IsQaTest, Saved(shop).IsSubFlow).ShouldBe((isQaTest, isSubFlow));
        }

        [Fact]
        public async Task A_new_flow_is_what_its_kind_line_says()
        {
            int shop = (await _flows.ReplaceAsync(Script("Kind: qa test   sub-flow\nSteps:\nWait 800ms"), Ct)).Data.FlowId;

            (Saved(shop).IsQaTest, Saved(shop).IsSubFlow).ShouldBe((true, true));
        }

        [Fact]
        public async Task A_hidden_flow_is_shown_again()
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID, IsHidden = true });

            (await _flows.ReplaceAsync(Script("Steps:\nWait 800ms"), Ct)).Data.FlowId.ShouldBe(shop);

            Saved(shop).IsHidden.ShouldBeFalse();
        }

        // The deleted row keeps its Id until the cleanup, so only the flows that are left share none.
        [Fact]
        public async Task A_deleted_flows_script_comes_back_as_a_new_flow()
        {
            int deleted = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID }, new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry" });
            await _flows.DeleteAsync(deleted, Ct);

            int shop = (await _flows.ReplaceAsync(Script("Steps:\nWait 800ms"), Ct)).Data.FlowId;

            shop.ShouldNotBe(deleted);
            (Saved(deleted).PublicId, Saved(deleted).IsDeleted).ShouldBe((SHOP_ID, true));
            (Saved(shop).PublicId, Saved(shop).IsDeleted, Saved(shop).IsHidden).ShouldBe((SHOP_ID, false, false));
        }

        [Fact]
        public async Task A_name_another_flow_has_is_refused_and_nothing_changes()
        {
            int shop = _database.SaveFlow(new Flow { Name = "Web shop", PublicId = SHOP_ID }, new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry" });
            _database.SaveFlow(new Flow { Name = "SHOP" });
            ScriptRows before = await ScriptRows.LoadAsync(_database, shop);

            ResultDto<(int FlowId, FlowValidationResultDto Validation)> refused = await _flows.ReplaceAsync(Script("Steps:\nWait 800ms"), Ct);

            refused.IsSuccess.ShouldBeFalse();
            refused.ErrorMessage.ShouldBe("""Another flow is already called "SHOP". A flow's name is its file name, and Windows and macOS ignore case.""");
            ScriptRows.RowsThatChanged(before, await ScriptRows.LoadAsync(_database, shop)).ShouldBeEmpty();
            ChangedFlowIds().ShouldBeEmpty();
        }

        // A script never holds the value, so without this a branch switch would lose it.
        [Theory]
        [InlineData("<[ password ]> secret", "hunter2")]
        [InlineData("<[ Password ]> secret", "hunter2")]
        [InlineData("<[ passphrase ]> secret", "")]
        [InlineData("<[ password ]>", "")]
        public async Task A_secret_still_called_the_same_keeps_its_value(string input, string value)
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID, FlowInputs = [new FlowInput { Name = "password", IsSecret = true, SecretValue = "hunter2" }] });

            await _flows.ReplaceAsync(Script($"Inputs:\n  {input}\nSteps:\nWait 800ms"), Ct);

            (await ScriptRows.LoadAsync(_database, shop)).Inputs.ShouldHaveSingleItem().SecretValue.ShouldBe(value);
        }

        // A new secret has no value until someone types one, whatever another flow calls the same.
        [Fact]
        public async Task A_secret_never_gets_another_flows_value()
        {
            _database.SaveFlow(new Flow { Name = "Other", FlowInputs = [new FlowInput { Name = "password", IsSecret = true, SecretValue = "hunter2" }] });
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID, FlowInputs = [new FlowInput { Name = "password", IsSecret = true }] });

            await _flows.ReplaceAsync(Script("Inputs:\n  <[ password ]> secret\nSteps:\nWait 800ms"), Ct);

            (await ScriptRows.LoadAsync(_database, shop)).Inputs.ShouldHaveSingleItem().SecretValue.ShouldBeEmpty();
        }

        // The old rows go before the new ones are saved. The sub-flow is one cleaned up meanwhile.
        [Fact]
        public async Task A_replacement_that_fails_part_way_leaves_the_flow_as_it_was()
        {
            int shop = (await _flows.ReplaceAsync(SampleFlow.Build(), Ct)).Data.FlowId;
            ChangedFlowIds().ShouldBe([shop]);
            ScriptRows before = await ScriptRows.LoadAsync(_database, shop);
            FlowScriptSchema schema = new FlowScriptSchema { Flow = new Flow { Name = "Shop", PublicId = before.Flow.PublicId } };
            schema.Steps.Add(new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlowId = 99 });

            await Should.ThrowAsync<DbUpdateException>(() => _flows.ReplaceAsync(schema, Ct));

            ScriptRows.RowsThatChanged(before, await ScriptRows.LoadAsync(_database, shop)).ShouldBeEmpty();
            ChangedFlowIds().ShouldBeEmpty();
        }
    }
}
