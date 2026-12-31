using System.Data.Common;
using Business.FlowScript.Diagnostics;
using Business.FlowScript.Import;
using Business.FlowScript.Models;
using Business.Flows.DataService.DataHandlers;
using Business.Flows.FlowValidationService;
using Business.Repository;
using Business.Tests.Fakes;
using Business.Tests.FlowScript;
using Core.Enums;
using Core.Models;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.FlowScript;
using DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Tests.Shared;
using Tests.Shared.Fakes;
using static Business.Tests.Flows.FlowTree;
using static Tests.Shared.TestToken;

namespace Business.Tests.Flows
{
    /// <summary>
    /// A flow as a whole: made, copied, deleted, replaced by its script, and a part of it made a sub-flow.
    /// </summary>
    public sealed class FlowDataServiceTests : IDisposable
    {
        private static readonly Guid SHOP_ID = Guid.Parse("9a1e2f3b-4c5d-4e6f-8a9b-0c1d2e3f4a5b");
        private static readonly Guid CHECKOUT_ID = Guid.Parse("3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d");
        private static readonly DateTime CHANGED_ON = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        private readonly FullDisk _disk = new FullDisk();
        private readonly TestDatabase _database;
        private readonly FlowChangeQueue _changes = new FlowChangeQueue();
        private readonly FlowDataService _flows;

        public FlowDataServiceTests()
        {
            _database = new TestDatabase(null, _disk);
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

        // A step's extraction, with its place as the tree sends it.
        private static ExtractSubFlowDto Extract(FlowStep step, string name)
        {
            return new ExtractSubFlowDto
            {
                FlowStepId = step.Id,
                Name = name,
                SourceRootId = step.RootId,
                SourceFlowId = step.FlowId,
                SourceParentFlowStepId = step.ParentFlowStepId,
                SourceOrderNumber = step.OrderNumber,
            };
        }

        // ================================================================
        // A name
        // ================================================================

        // The name is the file it exports to, and on Windows and macOS these would be one file.
        [Fact]
        public async Task No_flow_gets_a_name_another_one_has_whatever_the_case()
        {
            _database.SaveFlow(new Flow { Name = "Login" });
            FlowStep retry = Loop("Retry");
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID }, retry);
            FlowScriptSchema script = Script("Steps:\nWait 800ms");
            script.Flow.Name = "LogIn";
            List<string> before = _database.EveryRow();

            List<string?> refused =
            [
                (await _flows.CreateAsync(new Flow { Name = "LOGIN" }, Ct)).ErrorMessage,
                (await _flows.CreateForRecordingAsync(new Flow { Name = "login" }, new FlowArea { Name = "Browser" }, [], Ct)).ErrorMessage,
                (await _flows.CloneAsync(new CloneFlowDto { FlowId = shop, Name = "Login" }, Ct)).ErrorMessage,
                (await _flows.UpdateAsync(new FlowDto { Id = shop, Name = "LOGIN" }, Ct)).ErrorMessage,
                (await _flows.ReplaceAsync(script, Ct)).ErrorMessage,
                (await _flows.ExtractSubFlowAsync(Extract(retry, " login "), Ct)).ErrorMessage,
            ];

            refused.ShouldAllBe(x => x == "Another flow is already called \"Login\". A flow's name is its file name, and Windows and macOS ignore case.");
            _database.EveryRow().ShouldBe(before);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // Of another branch, or deleted: neither has a file here.
        [Fact]
        public async Task A_name_only_a_hidden_flow_has_is_free()
        {
            _database.SaveFlow(new Flow { Name = "Login", IsHidden = true });
            _database.SaveFlow(new Flow { Name = "Checkout", IsHidden = true, IsDeleted = true });

            (await _flows.CreateAsync(new Flow { Name = "Login" }, Ct)).IsSuccess.ShouldBeTrue();
            (await _flows.CreateAsync(new Flow { Name = "Checkout" }, Ct)).IsSuccess.ShouldBeTrue();
        }

        // ================================================================
        // A new flow
        // ================================================================

        // The form sends no Id, and the one another flow has is that flow's.
        [Theory]
        [InlineData("00000000-0000-0000-0000-000000000000")]
        [InlineData("9a1e2f3b-4c5d-4e6f-8a9b-0c1d2e3f4a5b")]
        public async Task A_new_flow_is_a_row_with_an_Id_of_its_own_whatever_it_came_with(string publicId)
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID });

            ResultDto<int> created = await _flows.CreateAsync(new Flow { Id = shop, PublicId = Guid.Parse(publicId), Name = "Checkout", Description = "Pays.", IsSubFlow = true, IsQaTest = true }, Ct);

            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);
            created.Data.ShouldNotBe(shop);
            Saved(shop).Name.ShouldBe("Shop");
            Flow checkout = Saved(created.Data);
            (checkout.Name, checkout.Description, checkout.IsSubFlow, checkout.IsQaTest).ShouldBe(("Checkout", "Pays.", true, true));
            new[] { SHOP_ID, Guid.Empty }.ShouldNotContain(checkout.PublicId);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([created.Data]);
        }

        // ================================================================
        // A recording's flow
        // ================================================================

        // The ids they come with are another flow's.
        [Fact]
        public async Task A_recordings_flow_is_saved_with_its_main_area_and_its_first_steps()
        {
            int other = _database.SaveFlow(new Flow { Name = "Other", FlowAreas = [new FlowArea { Name = "Browser" }] });
            FlowArea browser = new FlowArea { Id = 1, Name = "Browser", ProcessName = "chrome.exe" };
            FlowStep launch = Step(FlowStepTypeEnum.SYSTEM_COMMAND, "Open the shop");
            launch.FlowArea = browser;
            FlowStep resize = new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_RESIZE, WindowWidth = 1280, WindowHeight = 720, FlowArea = browser };

            ResultDto<int> created = await _flows.CreateForRecordingAsync(new Flow { Id = other, Name = "Shop", IsQaTest = true }, browser, [launch, resize], Ct);

            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);
            (Saved(created.Data).Name, Saved(created.Data).IsQaTest, Saved(other).Name).ShouldBe(("Shop", true, "Other"));
            Tree(_database, created.Data).ShouldBe(["0 Open the shop", "  0 Success", "  1 Failure", "1 Resize window to 1280x720", "  0 Success", "  1 Failure"]);
            ScriptRows shop = await ScriptRows.LoadAsync(_database, created.Data);
            FlowArea area = shop.Areas.ShouldHaveSingleItem();
            (area.Name, area.ProcessName, area.IsMain).ShouldBe(("Browser", "chrome.exe", true));
            shop.Steps.Where(x => x.ParentFlowStepId == null).ShouldAllBe(x => x.FlowAreaId == area.Id);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([created.Data]);
        }

        // Anything more than what the setup writes is work. The branches of its two steps are not.
        [Theory]
        [InlineData(true)]
        [InlineData(true, "launch")]
        [InlineData(true, "resize")]
        [InlineData(true, "launch", "resize")]
        [InlineData(false, "launch", "launch")]
        [InlineData(false, "resize", "resize")]
        [InlineData(false, "command")]
        [InlineData(false, "launch", "resize", "wait")]
        public async Task A_recordings_flow_is_discarded_while_it_holds_only_what_the_setup_wrote(bool isDiscarded, params string[] steps)
        {
            Dictionary<string, FlowStep> kinds = new Dictionary<string, FlowStep>
            {
                ["launch"] = new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandMode = ShellCommandModeEnum.LAUNCH_APP },
                ["command"] = new FlowStep { FlowStepType = FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandMode = ShellCommandModeEnum.KILL_PROCESS },
                ["resize"] = new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_RESIZE },
                ["wait"] = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT },
            };
            _database.SaveFlow(new Flow { Name = "Other" }, Loop("Retry"));
            List<string> before = _database.EveryRow();
            List<FlowStep> first = steps.Select(x => new FlowStep { FlowStepType = kinds[x].FlowStepType, ShellCommandMode = kinds[x].ShellCommandMode }).ToList();
            int shop = (await _flows.CreateForRecordingAsync(new Flow { Name = "Shop" }, new FlowArea { Name = "Browser" }, first, Ct)).Data;
            List<string> recorded = _database.EveryRow();
            TestDataService.ChangedFlowIds(_changes).ShouldBe([shop]);

            ResultDto<bool> discarded = await _flows.DeleteRecordingSetupAsync(shop, Ct);

            (discarded.IsSuccess, discarded.Data).ShouldBe((true, isDiscarded));
            _database.EveryRow().ShouldBe(isDiscarded ? before : recorded);
            TestDataService.ChangedFlowIds(_changes).ShouldBe(isDiscarded ? [shop] : []);
        }

        // ================================================================
        // A clone
        // ================================================================

        // The sample, and what it lacks: a drag between two search results, a picture two steps
        // share, a secret with a value, a sub-flow it calls and a bot. The last two are not the
        // flow's, so the copy uses the same ones.
        [Fact]
        public async Task A_clone_has_a_copy_of_everything_the_flow_has()
        {
            int checkout = _database.SaveFlow(new Flow { Name = "Checkout", IsSubFlow = true });
            DiscordBot alerts = new DiscordBot { Name = "Alerts" };
            using (AppDbContext db = _database.CreateDbContext())
            {
                db.DiscordBots.Add(alerts);
                db.SaveChanges();
            }

            FlowScriptSchema schema = Sample("Shop", SHOP_ID);
            schema.Inputs.Single(x => x.IsSecret).SecretValue = "secret_sauce";
            schema.Steps.Single(x => x.FlowStepType == FlowStepTypeEnum.NOTIFY).DiscordBotId = alerts.Id;
            FlowStep find = schema.Steps.First(x => x.FlowStepType == FlowStepTypeEnum.SEARCH_IMAGE);
            FlowStep found = schema.Steps.Single(x => x.ParentFlowStep == find && x.FlowStepType == FlowStepTypeEnum.SUCCESS);
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find again", found);
            (again.OrderNumber, again.FlowStepTemplates) = (3, [new FlowStepTemplate { FlowTemplate = find.FlowStepTemplates.First().FlowTemplate, Accuracy = 0.5f }]);
            FlowStep foundAgain = Step(FlowStepTypeEnum.SUCCESS, "", again);
            FlowStep drag = Step(FlowStepTypeEnum.CURSOR_DRAG, "", foundAgain);
            (drag.FlowStepReference, drag.FlowStepReferenceEnd) = (find, again);
            schema.Steps.AddRange([again, foundAgain, drag, new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlowId = checkout, OrderNumber = 50 }]);
            List<BaseDbModel> rows = [schema.Flow, .. schema.Areas, .. schema.Points, .. schema.Inputs, .. schema.Steps, .. find.FlowStepTemplates, .. find.FlowStepTemplates.Select(x => x.FlowTemplate)];
            foreach (BaseDbModel row in rows)
                row.UpdatedOn = CHANGED_ON;

            int shop = (await _flows.ReplaceAsync(schema, Ct)).Data.FlowId;
            using (AppDbContext db = _database.CreateDbContext())
                db.Flows.Where(x => x.Id == shop).ExecuteUpdate(x => x.SetProperty(flow => flow.IsHidden, true).SetProperty(flow => flow.IsSubFlow, true).SetProperty(flow => flow.IsQaTest, true));

            ScriptRows before = await ScriptRows.LoadAsync(_database, shop);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([shop]);

            ResultDto<int> cloned = await _flows.CloneAsync(new CloneFlowDto { FlowId = shop, Name = "Shop copy", Description = "A second one." }, Ct);

            cloned.IsSuccess.ShouldBeTrue(cloned.ErrorMessage);
            ScriptRows copy = await ScriptRows.LoadAsync(_database, cloned.Data);
            ScriptRows.RowsThatChanged(before, copy).ShouldBe(["Name: Shop -> Shop copy", $"Description: {before.Flow.Description} -> A second one.", "IsHidden: True -> False"], ignoreOrder: true);
            ScriptRows.RowsThatChanged(before, await ScriptRows.LoadAsync(_database, shop)).ShouldBeEmpty();
            copy.Flow.PublicId.ShouldNotBe(SHOP_ID);
            Tree(_database, cloned.Data).ShouldBe(Tree(_database, shop));

            List<BaseDbModel> copies = [copy.Flow, .. copy.Areas, .. copy.Points, .. copy.Inputs, .. copy.Steps, .. copy.Templates, .. copy.Templates.Select(x => x.FlowTemplate)];
            copies.ShouldAllBe(x => x.UpdatedOn == null);

            // One copy a picture, whatever the number of links to it.
            using AppDbContext after = _database.CreateDbContext();
            after.FlowTemplates.Count(x => x.FlowId == cloned.Data).ShouldBe(2);
            copy.Templates.Count.ShouldBe(3);
            copy.Templates.ShouldAllBe(x => x.FlowTemplate.FlowId == cloned.Data);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([cloned.Data]);
        }

        // ================================================================
        // The flow's form
        // ================================================================

        // Its areas, points and inputs have tabs of their own, and what it is changes elsewhere.
        [Fact]
        public async Task The_flows_form_saves_its_name_and_its_description_alone()
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID, FlowAreas = [new FlowArea { Name = "Browser" }] }, Loop("Retry"));
            ScriptRows before = await ScriptRows.LoadAsync(_database, shop);
            FlowDto form = new FlowDto();
            FormFields.ChangeAll(form);
            (form.Id, form.PublicId, form.Name, form.Description) = (shop, CHECKOUT_ID, "Web shop", "Buys one thing.");

            ResultDto<Flow> updated = await _flows.UpdateAsync(form, Ct);

            (updated.Data!.Id, updated.Data.Name, updated.Data.Description).ShouldBe((shop, "Web shop", "Buys one thing."));
            ScriptRows.RowsThatChanged(before, await ScriptRows.LoadAsync(_database, shop)).ShouldBe(["Name: Shop -> Web shop", "Description:  -> Buys one thing."]);
            Saved(shop).PublicId.ShouldBe(SHOP_ID);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([shop]);
        }

        [Fact]
        public async Task A_flow_can_keep_its_name_and_change_its_case()
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop" });

            (await _flows.UpdateAsync(new FlowDto { Id = shop, Name = "Shop" }, Ct)).IsSuccess.ShouldBeTrue();
            (await _flows.UpdateAsync(new FlowDto { Id = shop, Name = "SHOP" }, Ct)).IsSuccess.ShouldBeTrue();

            Saved(shop).Name.ShouldBe("SHOP");
        }

        [Fact]
        public async Task A_flow_is_made_a_sub_flow()
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop" });
            int other = _database.SaveFlow(new Flow { Name = "Other" });

            (await _flows.PromoteToSubFlowAsync(shop, Ct)).Data.ShouldBeTrue();

            (Saved(shop).IsSubFlow, Saved(other).IsSubFlow).ShouldBe((true, false));
            TestDataService.ChangedFlowIds(_changes).ShouldBe([shop]);
        }

        // ================================================================
        // Deleted
        // ================================================================

        // Its rows stay for the cleanup on Home.
        [Fact]
        public async Task A_deleted_flow_is_hidden_for_good_with_its_executions_and_its_callers_lose_it()
        {
            int checkout = _database.SaveFlow(new Flow { Name = "Checkout", IsSubFlow = true }, Loop("Retry"));
            int returns = _database.SaveFlow(new Flow { Name = "Returns", IsSubFlow = true });
            FlowStep[] calls =
            [
                new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlowId = checkout },
                new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay again", SubFlowId = checkout },
                new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Send back", SubFlowId = returns },
            ];
            int shop = _database.SaveFlow(new Flow { Name = "Shop" }, calls);
            int office = _database.SaveFlow(new Flow { Name = "Office" }, new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlowId = checkout });
            _database.SaveExecution(new Execution { FlowId = checkout });
            _database.SaveExecution(new Execution { FlowId = shop });

            ResultDto<bool> deleted = await _flows.DeleteAsync(checkout, Ct);

            (deleted.IsSuccess, deleted.Data).ShouldBe((true, true));
            using AppDbContext db = _database.CreateDbContext();
            db.Flows.OrderBy(x => x.Id).ToList().Select(x => (x.Id, x.IsDeleted, x.IsHidden)).ShouldBe([(checkout, true, true), (returns, false, false), (shop, false, false), (office, false, false)]);
            db.Executions.OrderBy(x => x.Id).ToList().Select(x => (x.FlowId, x.IsDeleted)).ShouldBe([(checkout, true), (shop, false)]);
            db.FlowSteps.Where(x => x.RootId != checkout).OrderBy(x => x.Id).Select(x => x.SubFlowId).ToList().ShouldBe([null, null, returns, null]);
            Tree(_database, checkout).ShouldBe(["0 Retry"]);

            List<int> changed = TestDataService.ChangedFlowIds(_changes);
            changed[0].ShouldBe(checkout);
            changed.Skip(1).Order().ShouldBe([shop, office]);
        }

        [Fact]
        public async Task A_flow_that_is_gone_is_neither_deleted_nor_copied_nor_changed()
        {
            int deleted = _database.SaveFlow(new Flow { Name = "Shop", IsHidden = true, IsDeleted = true });
            List<string> before = _database.EveryRow();

            List<string?> refused =
            [
                (await _flows.DeleteAsync(99, Ct)).ErrorMessage,
                (await _flows.DeleteAsync(deleted, Ct)).ErrorMessage,
                (await _flows.CloneAsync(new CloneFlowDto { FlowId = 99, Name = "Copy" }, Ct)).ErrorMessage,
                (await _flows.CloneAsync(new CloneFlowDto { FlowId = deleted, Name = "Copy" }, Ct)).ErrorMessage,
                (await _flows.PromoteToSubFlowAsync(99, Ct)).ErrorMessage,
                (await _flows.UpdateAsync(new FlowDto { Id = 99, Name = "Copy" }, Ct)).ErrorMessage,
            ];

            refused.ShouldBe(
            [
                "Entity doesnt exist in the Database!",
                "Entity doesnt exist in the Database!",
                "That flow no longer exists.",
                "That flow no longer exists.",
                "That flow no longer exists.",
                "Flow not found",
            ]);
            _database.EveryRow().ShouldBe(before);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // ================================================================
        // On a branch switch
        // ================================================================

        [Fact]
        public async Task The_flows_a_branch_does_not_have_are_hidden()
        {
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID });
            int checkout = _database.SaveFlow(new Flow { Name = "Checkout", PublicId = CHECKOUT_ID });
            int other = _database.SaveFlow(new Flow { Name = "Other" });

            await using (AppDbContext db = _database.CreateDbContext())
                await FlowDataService.HideAsync(db, [SHOP_ID, CHECKOUT_ID], Ct);

            (Saved(shop).IsHidden, Saved(checkout).IsHidden, Saved(other).IsHidden).ShouldBe((true, true, false));
        }

        // Two whose names the branch swapped would refuse each other. A deleted flow's name is in
        // nobody's way, so it keeps it.
        [Fact]
        public async Task The_flows_a_branch_brings_hold_no_name_until_it_gives_them_theirs()
        {
            int deleted = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID, IsHidden = true, IsDeleted = true });
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID });
            int checkout = _database.SaveFlow(new Flow { Name = "Checkout", PublicId = CHECKOUT_ID });
            int other = _database.SaveFlow(new Flow { Name = "Other" });

            await using AppDbContext db = _database.CreateDbContext();
            await FlowDataService.ReleaseNamesAsync(db, [SHOP_ID, CHECKOUT_ID], Ct);

            (Saved(deleted).Name, Saved(shop).Name, Saved(checkout).Name, Saved(other).Name).ShouldBe(("Shop", SHOP_ID.ToString(), CHECKOUT_ID.ToString(), "Other"));
            (await _flows.ReplaceAsync(db, Sample("Checkout", SHOP_ID), Ct)).IsSuccess.ShouldBeTrue();
            (await _flows.ReplaceAsync(db, Sample("Shop", CHECKOUT_ID), Ct)).IsSuccess.ShouldBeTrue();
            (Saved(shop).Name, Saved(checkout).Name).ShouldBe(("Checkout", "Shop"));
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
            TestDataService.ChangedFlowIds(_changes).ShouldBe([shop, shop]);
        }

        // The file names no step its settings name, so each is named apart from all it does name:
        // an area, a point, an input and a step further down.
        [Fact]
        public async Task A_scripts_unnamed_steps_are_named_apart_from_everything_it_names()
        {
            FlowScriptSchema schema = new FlowScriptSchema { Flow = new Flow { Name = "Shop", PublicId = SHOP_ID } };
            schema.Areas.Add(new FlowArea { Name = "click" });
            schema.Points.Add(new FlowPoint { Name = "Drag" });
            schema.Inputs.Add(new FlowInput { Name = "NOTIFY" });
            schema.Steps.AddRange(
            [
                new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_CLICK },
                new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, OrderNumber = 1 },
                new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, OrderNumber = 2 },
                new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 800, OrderNumber = 3 },
                new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "wait 800ms", OrderNumber = 4 },
            ]);

            int shop = (await _flows.ReplaceAsync(schema, Ct)).Data.FlowId;

            Tree(_database, shop).ShouldBe(["0 Click 2", "1 Drag 2", "2 Notify 2", "3 Wait 800ms (2)", "4 wait 800ms"]);
        }

        // As the script of an unfinished flow has them. A window step's name is the user's own, so one
        // without a name gets none.
        [Fact]
        public async Task A_flow_with_errors_is_saved_and_says_what_they_are()
        {
            ResultDto<(int FlowId, FlowValidationResultDto Validation)> replaced = await _flows.ReplaceAsync(Script("Steps:\nBreak out of <[  ]>\nMove to <[  ]>\nFocus Window <[ Focus window 2 ]> <[  ]>\nFocus Window <[  ]> <[  ]>"), Ct);

            Tree(_database, replaced.Data.FlowId).ShouldBe(["0 Break", "1 Move cursor", "2 Focus window 2", "  0 Success", "  1 Failure", "3 ", "  0 Success", "  1 Failure"]);
            FlowValidationCodeEnum[] errors =
            [
                FlowValidationCodeEnum.BREAK_TARGET_MISSING,
                FlowValidationCodeEnum.POINT_MISSING,
                FlowValidationCodeEnum.AREA_MISSING,
                FlowValidationCodeEnum.AREA_MISSING,
            ];
            List<FlowValidationIssueDto> issues = replaced.Data.Validation.Issues;
            issues.Where(x => x.Severity == ValidationSeverityEnum.ERROR).Select(x => x.Code).ShouldBe(errors, ignoreOrder: true);
            issues.Count(x => x.Code == FlowValidationCodeEnum.NAME_MISSING).ShouldBe(1);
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

        // ================================================================
        // A part of it made a sub-flow
        // ================================================================

        // The rows are moved, so they keep their ids and what they read.
        [Fact]
        public async Task An_extracted_step_moves_with_all_that_is_under_it_and_a_call_takes_its_place()
        {
            FlowStep retry = Loop("Retry");
            FlowStep buy = Loop("Buy it", retry);
            FlowStep[] find = Search("Find", buy);
            FlowStep drag = Step(FlowStepTypeEnum.CURSOR_DRAG, "Drag", find[1]);
            (drag.FlowStepReference, drag.FlowStepReferenceEnd) = (find[0], find[0]);
            int shop = _database.SaveFlow(new Flow { Name = "Shop" }, [Loop("First"), retry, Loop("One", retry), buy, .. find, drag, Loop("Two", retry), Loop("Last")]);

            ResultDto<ExtractSubFlowResultDto> extracted = await _flows.ExtractSubFlowAsync(Extract(buy, "  Pay now  "), Ct);

            extracted.IsSuccess.ShouldBeTrue(extracted.ErrorMessage);
            ExtractSubFlowResultDto result = extracted.Data!;
            Tree(_database, shop).ShouldBe(["0 First", "1 Retry", "  0 One", "  1 Pay now", "  2 Two", "2 Last"]);
            Tree(_database, result.SubFlowId).ShouldBe(["0 Buy it", "  0 Find", "    0 Success", "      0 Drag", "    1 Failure"]);
            result.MovedCount.ShouldBe(5);
            Flow subFlow = Saved(result.SubFlowId);
            (subFlow.Name, subFlow.IsSubFlow, subFlow.Description).ShouldBe(("Pay now", true, "Extracted from Shop."));

            using AppDbContext db = _database.CreateDbContext();
            FlowStep call = db.FlowSteps.Single(x => x.Id == result.FlowStepId);
            (call.FlowStepType, call.Name, call.SubFlowId, call.ParentFlowStepId).ShouldBe((FlowStepTypeEnum.SUB_FLOW, "Pay now", result.SubFlowId, retry.Id));
            FlowStep moved = db.FlowSteps.Single(x => x.Id == drag.Id);
            (moved.FlowStepReferenceId, moved.FlowStepReferenceEndId, moved.ParentFlowStepId).ShouldBe((find[0].Id, find[0].Id, find[1].Id));
            TestDataService.ChangedFlowIds(_changes).ShouldBe([shop, result.SubFlowId]);
        }

        // At the root of the flow and under another step.
        [Theory]
        [InlineData(0, "XBC")]
        [InlineData(1, "AXC")]
        [InlineData(2, "ABX")]
        public async Task The_call_stands_where_the_extracted_step_stood(int index, string order)
        {
            FlowStep[] steps = [Loop("A"), Loop("B"), Loop("C")];
            int shop = _database.SaveFlow(new Flow { Name = "Shop" }, steps);
            FlowStep parent = Loop("Parent");
            FlowStep[] inner = [Loop("A", parent), Loop("B", parent), Loop("C", parent)];
            int other = _database.SaveFlow(new Flow { Name = "Other" }, [parent, .. inner]);

            await _flows.ExtractSubFlowAsync(Extract(steps[index], "X"), Ct);
            int again = (await _flows.ExtractSubFlowAsync(Extract(inner[index], "X again"), Ct)).Data!.FlowStepId;

            Tree(_database, shop).ShouldBe(order.Select((x, i) => $"{i} {x}"));
            Tree(_database, other).ShouldBe(order.Select((x, i) => $"  {i} {x}{(x == 'X' ? " again" : "")}").Prepend("0 Parent"));
            again.ShouldNotBe(inner[index].Id);
        }

        // The step that left no longer holds its name, and what stays does.
        [Theory]
        [InlineData("Buy it", "Buy it")]
        [InlineData("retry", "retry 2")]
        [InlineData("Browser", "Browser 2")]
        public async Task The_call_is_named_after_the_sub_flow_and_apart_from_what_stays(string name, string call)
        {
            FlowStep retry = Loop("Retry");
            FlowStep buy = Loop("Buy it", retry);
            int shop = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [new FlowArea { Name = "Browser" }] }, retry, buy);

            int subFlow = (await _flows.ExtractSubFlowAsync(Extract(buy, name), Ct)).Data!.SubFlowId;

            Saved(subFlow).Name.ShouldBe(name);
            Tree(_database, shop).ShouldBe(["0 Retry", $"  0 {call}"]);
        }

        [Fact]
        public async Task A_step_that_is_gone_and_a_branch_are_not_extracted()
        {
            FlowStep[] find = Search("Find");
            _database.SaveFlow(new Flow { Name = "Shop" }, find);
            List<string> before = _database.EveryRow();

            List<string?> refused =
            [
                (await _flows.ExtractSubFlowAsync(new ExtractSubFlowDto { FlowStepId = 99, Name = "Pay now" }, Ct)).ErrorMessage,
                (await _flows.ExtractSubFlowAsync(Extract(find[1], "Pay now"), Ct)).ErrorMessage,
                (await _flows.ExtractSubFlowAsync(Extract(find[2], "Pay now"), Ct)).ErrorMessage,
            ];

            refused.ShouldBe(
            [
                "That step no longer exists.",
                "Success and Failure belong to the step above them and cannot be extracted on their own.",
                "Success and Failure belong to the step above them and cannot be extracted on their own.",
            ]);
            _database.EveryRow().ShouldBe(before);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // Either end of a drag. One beside the search it reads is a mistake the flow already had.
        [Theory]
        [InlineData(false, true, "is staying behind")]
        [InlineData(true, true, "is staying behind")]
        [InlineData(false, false, "is being extracted")]
        [InlineData(true, false, "is being extracted")]
        public async Task An_extraction_that_parts_a_step_from_the_result_it_reads_is_refused(bool isEnd, bool isReaderExtracted, string where)
        {
            FlowStep[] find = Search("Find");
            FlowStep drag = Step(FlowStepTypeEnum.CURSOR_DRAG, "Drag");
            if (isReaderExtracted)
                drag.ParentFlowStep = find[1];

            if (isEnd)
                drag.FlowStepReferenceEnd = find[0];
            else
                drag.FlowStepReference = find[0];

            _database.SaveFlow(new Flow { Name = "Shop" }, [.. find, drag]);
            List<string> before = _database.EveryRow();

            ResultDto<ExtractSubFlowResultDto> refused = await _flows.ExtractSubFlowAsync(Extract(isReaderExtracted ? drag : find[0], "Pay now"), Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, $"\"Drag\" reads the result of \"Find\", which {where}. Move it in, or point that step somewhere else, then extract again."));
            _database.EveryRow().ShouldBe(before);
        }

        // A sub-flow gives its caller no value and is given none but its inputs, so either way round
        // nothing could fill it in.
        [Theory]
        [InlineData(true, "Read the total", "read the TOTAL", "is staying behind")]
        [InlineData(false, "Read the total", "read the TOTAL", "is being extracted")]
        [InlineData(true, "X", "x", "is staying behind")]
        public async Task An_extraction_that_parts_a_step_from_the_value_it_types_is_refused(bool isTypistExtracted, string name, string typed, string where)
        {
            FlowStep read = Step(FlowStepTypeEnum.SEARCH_TEXT, name);
            FlowStep type = new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, Name = "Type it", KeyboardInputText = "{{Success}} {{ " + typed + " }}" };
            _database.SaveFlow(new Flow { Name = "Shop" }, read, Step(FlowStepTypeEnum.SUCCESS, "Success", read), type);
            List<string> before = _database.EveryRow();

            ResultDto<ExtractSubFlowResultDto> refused = await _flows.ExtractSubFlowAsync(Extract(isTypistExtracted ? type : read, "Pay now"), Ct);

            string written = "{{" + typed + "}}";
            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, $"\"Type it\" uses {written}, the value of \"{name}\", which {where}. Move it in, or take {written} out of that step, then extract again."));
            _database.EveryRow().ShouldBe(before);
        }

        // Neither a step's value that comes along nor a name that is no step's is in the way.
        [Fact]
        public async Task A_step_and_the_one_under_it_that_types_its_value_are_extracted_together()
        {
            FlowStep read = Step(FlowStepTypeEnum.SEARCH_TEXT, "Read the total");
            FlowStep success = Step(FlowStepTypeEnum.SUCCESS, "Success", read);
            FlowStep type = new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, Name = "Type it", KeyboardInputText = "{{Read the total}} {{Success}} {{}}", ParentFlowStep = success };
            int shop = _database.SaveFlow(new Flow { Name = "Shop" }, read, success, type, Loop(""), Step(FlowStepTypeEnum.FAILURE, "Failure", read));

            ResultDto<ExtractSubFlowResultDto> extracted = await _flows.ExtractSubFlowAsync(Extract(read, "Read it"), Ct);

            extracted.IsSuccess.ShouldBeTrue(extracted.ErrorMessage);
            extracted.Data!.MovedCount.ShouldBe(4);
            Tree(_database, shop).ShouldBe(["0 Read it", "1 "]);
        }

        // The point's area and every area above it come along, though no step searches in them, or
        // the copy would be measured from nothing. The flow keeps its own.
        [Fact]
        public async Task An_extracted_step_takes_copies_of_its_locations_and_areas_and_of_every_area_above_them()
        {
            FlowArea browser = new FlowArea();
            FlowArea header = new FlowArea { ParentFlowArea = browser };
            FlowArea badge = new FlowArea { ParentFlowArea = header };
            FlowArea menu = new FlowArea();
            FlowArea unused = new FlowArea { Name = "Unused", ParentFlowArea = browser };
            FlowPoint start = new FlowPoint { FlowArea = badge };
            FlowPoint end = new FlowPoint();
            foreach (BaseDbModel row in new BaseDbModel[] { browser, header, badge, menu, start, end })
            {
                FormFields.ChangeAll(row);
                row.UpdatedOn = CHANGED_ON;
            }

            (browser.Name, header.Name, badge.Name, menu.Name, start.Name, end.Name) = ("Browser", "Header", "Badge", "Menu", "Start", "End");
            FlowStep retry = Loop("Retry");
            FlowStep drag = Step(FlowStepTypeEnum.CURSOR_DRAG, "Drag", retry);
            (drag.FlowPoint, drag.FlowPointEnd) = (start, end);
            FlowStep read = Step(FlowStepTypeEnum.SEARCH_TEXT, "Read", retry);
            read.FlowArea = menu;
            FlowStep readAgain = Step(FlowStepTypeEnum.SEARCH_TEXT, "Read again", retry);
            readAgain.FlowArea = menu;
            FlowStep readAll = Step(FlowStepTypeEnum.SEARCH_TEXT, "Read all", retry);
            readAll.FlowArea = browser;
            Flow flow = new Flow { Name = "Shop", FlowAreas = [browser, header, badge, menu, unused], FlowPoints = [start, end, new FlowPoint { Name = "Other" }] };
            int shop = _database.SaveFlow(flow, retry, drag, read, readAgain, readAll);
            List<string> before = _database.EveryRow().Where(x => x.StartsWith("FlowAreas", StringComparison.Ordinal) || x.StartsWith("FlowPoints", StringComparison.Ordinal)).ToList();

            int subFlow = (await _flows.ExtractSubFlowAsync(Extract(retry, "Pay now"), Ct)).Data!.SubFlowId;

            ScriptRows copies = await ScriptRows.LoadAsync(_database, subFlow);
            copies.Areas.Select(x => x.Name).Order().ShouldBe(["Badge", "Browser", "Header", "Menu"]);
            copies.Points.Select(x => x.Name).Order().ShouldBe(["End", "Start"]);
            copies.Areas.ShouldAllBe(x => x.UpdatedOn == null);
            copies.Points.ShouldAllBe(x => x.UpdatedOn == null);
            Dictionary<string, FlowArea> areas = copies.Areas.ToDictionary(x => x.Name);
            Dictionary<string, FlowPoint> points = copies.Points.ToDictionary(x => x.Name);
            foreach (FlowArea original in new[] { browser, header, badge, menu })
                ScriptRows.Differences(original, areas[original.Name]).ShouldBeEmpty(original.Name);

            foreach (FlowPoint original in new[] { start, end })
                ScriptRows.Differences(original, points[original.Name]).ShouldBeEmpty(original.Name);

            (areas["Badge"].ParentFlowAreaId, areas["Header"].ParentFlowAreaId, areas["Browser"].ParentFlowAreaId).ShouldBe((areas["Header"].Id, areas["Browser"].Id, null));
            (points["Start"].FlowAreaId, points["End"].FlowAreaId).ShouldBe((areas["Badge"].Id, null));
            Dictionary<string, FlowStep> steps = copies.Steps.ToDictionary(x => x.Name);
            (steps["Drag"].FlowPointId, steps["Drag"].FlowPointEndId, steps["Drag"].FlowAreaId).ShouldBe((points["Start"].Id, points["End"].Id, null));
            (steps["Read"].FlowAreaId, steps["Read again"].FlowAreaId, steps["Read all"].FlowAreaId).ShouldBe((areas["Menu"].Id, areas["Menu"].Id, areas["Browser"].Id));
            before.ShouldBeSubsetOf(_database.EveryRow());
            (await ScriptRows.LoadAsync(_database, shop)).Areas.Count.ShouldBe(5);
        }

        // One the flow still uses stays there too. One only the extracted steps used leaves with them.
        [Fact]
        public async Task An_extracted_step_takes_copies_of_its_pictures()
        {
            FlowTemplate shared = new FlowTemplate { TemplateImage = [1, 2, 3], ClickOffsetX = 5, AuthoredDpi = 120, Name = "template-a1b2c.png", UpdatedOn = CHANGED_ON };
            FlowTemplate own = new FlowTemplate { TemplateImage = [8], Name = "template-d3e4f.png", UpdatedOn = CHANGED_ON };
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = shared }];
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find again");
            again.FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = shared, Accuracy = 0.9f }, new FlowStepTemplate { FlowTemplate = own, OrderNumber = 1 }];
            int shop = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [shared, own] }, find, again);

            int subFlow = (await _flows.ExtractSubFlowAsync(Extract(again, "Look again"), Ct)).Data!.SubFlowId;

            List<FlowStepTemplate> links = (await ScriptRows.LoadAsync(_database, subFlow)).Templates.OrderBy(x => x.OrderNumber).ToList();
            links.Select(x => (x.OrderNumber, x.Accuracy, x.FlowTemplate.FlowId, x.FlowTemplate.UpdatedOn)).ShouldBe([(0, 0.9f, subFlow, null), (1, 0.8f, subFlow, null)]);
            ScriptRows.Differences(shared, links[0].FlowTemplate).ShouldBeEmpty();
            ScriptRows.Differences(own, links[1].FlowTemplate).ShouldBeEmpty();
            (await ScriptRows.LoadAsync(_database, shop)).Templates.ShouldHaveSingleItem().FlowTemplateId.ShouldBe(shared.Id);
            using AppDbContext db = _database.CreateDbContext();
            db.FlowTemplates.Where(x => x.FlowId == shop).ToList().ShouldHaveSingleItem().Id.ShouldBe(shared.Id);
        }

        // A secret's saved value too, since it is the same value on the same machine. Only what the
        // moved steps type goes, and the flow keeps all of its own.
        [Fact]
        public async Task An_extracted_step_takes_copies_of_the_inputs_it_types()
        {
            FlowInput[] inputs =
            [
                new FlowInput { Name = "password", IsSecret = true, SecretValue = "secret_sauce", OrderNumber = 2 },
                new FlowInput { Name = "username", DefaultValue = "standard_user", UpdatedOn = CHANGED_ON },
                new FlowInput { Name = "coupon", DefaultValue = "SAVE10", OrderNumber = 1 },
            ];
            FlowStep signIn = new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, Name = "Sign in", KeyboardInputText = "{{ Username }}{{password}}" };
            int shop = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = inputs }, signIn, new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, Name = "Type it", KeyboardInputText = "{{coupon}}" });

            int subFlow = (await _flows.ExtractSubFlowAsync(Extract(signIn, "Sign in to the shop"), Ct)).Data!.SubFlowId;

            List<FlowInput> copies = (await ScriptRows.LoadAsync(_database, subFlow)).Inputs.OrderBy(x => x.OrderNumber).ToList();
            copies.Select(x => (x.OrderNumber, x.Name, x.IsSecret, x.DefaultValue, x.SecretValue)).ShouldBe([(0, "username", false, "standard_user", ""), (1, "password", true, "", "secret_sauce")]);
            copies.ShouldAllBe(x => x.UpdatedOn == null);
            (await ScriptRows.LoadAsync(_database, shop)).Inputs.Count.ShouldBe(3);

            await using AppDbContext db = _database.CreateDbContext();
            FlowValidationService validation = new FlowValidationService(new FakeOcrService(), new FakeProcessService(), new FakeScreenService(), new FakeSystemPermissionService());
            (await validation.ValidateAsync(db, subFlow, Ct)).Issues.ShouldBeEmpty();
        }

        // ================================================================
        // A change that does not end
        // ================================================================

        // Each saves many times over. The disk is full at the first write, then at the second, and
        // so on, until none is left to fail.
        [Theory]
        [InlineData("recording")]
        [InlineData("clone")]
        [InlineData("import")]
        [InlineData("extraction")]
        [InlineData("deletion")]
        public async Task A_change_is_saved_whole_or_not_at_all(string kind)
        {
            int checkout = _database.SaveFlow(new Flow { Name = "Checkout", IsSubFlow = true });
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowPoint menu = new FlowPoint { Name = "Menu", FlowArea = browser };
            FlowTemplate button = new FlowTemplate { Name = "template-a1b2c.png", TemplateImage = [1] };
            FlowStep retry = Loop("Retry");
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find", retry);
            (find.FlowArea, find.FlowStepTemplates) = (browser, [new FlowStepTemplate { FlowTemplate = button }]);
            FlowStep move = Step(FlowStepTypeEnum.CURSOR_RELOCATE, "Move cursor", retry);
            move.FlowPoint = menu;
            FlowStep type = new FlowStep { FlowStepType = FlowStepTypeEnum.KEYBOARD_INPUT, Name = "Type {{email}}", KeyboardInputText = "{{email}}", ParentFlowStep = retry };
            FlowStep pay = new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlowId = checkout };
            Flow flow = new Flow { Name = "Shop", PublicId = SHOP_ID, FlowAreas = [browser], FlowPoints = [menu], FlowInputs = [new FlowInput { Name = "email" }], FlowTemplates = [button] };
            int shop = _database.SaveFlow(flow, retry, find, move, type, pay);
            _database.SaveExecution(new Execution { FlowId = checkout });
            List<string> before = _database.EveryRow();

            Dictionary<string, Func<Task>> changes = new Dictionary<string, Func<Task>>
            {
                ["recording"] = () => _flows.CreateForRecordingAsync(new Flow { Name = "Recorded" }, new FlowArea { Name = "Browser" }, [new FlowStep { FlowStepType = FlowStepTypeEnum.WINDOW_RESIZE }], Ct),
                ["clone"] = () => _flows.CloneAsync(new CloneFlowDto { FlowId = shop, Name = "Shop copy" }, Ct),
                ["import"] = () => _flows.ReplaceAsync(Script("Inputs:\n  <[ email ]>\nSteps:\nFind Image <[ Look ]>"), Ct),
                ["extraction"] = () => _flows.ExtractSubFlowAsync(Extract(retry, "Look for it"), Ct),
                ["deletion"] = () => _flows.DeleteAsync(checkout, Ct),
            };

            int writes = 0;
            while (await FailsAtWriteAsync(writes, changes[kind]))
            {
                _database.EveryRow().ShouldBe(before, $"after {writes} writes");
                TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
                writes++;
            }

            writes.ShouldBeGreaterThan(1);
            _database.EveryRow().ShouldNotBe(before);
            TestDataService.ChangedFlowIds(_changes).ShouldNotBeEmpty();
        }

        private async Task<bool> FailsAtWriteAsync(int write, Func<Task> change)
        {
            _disk.WritesLeft = write;
            try
            {
                await change();
                return false;
            }
            catch (Exception ex) when (ex.GetBaseException() is SqliteException { SqliteErrorCode: FullDisk.ERROR_CODE })
            {
                return true;
            }
            finally
            {
                _disk.WritesLeft = null;
            }
        }

        [Fact]
        public async Task A_cancelled_change_saves_nothing()
        {
            FlowStep retry = Loop("Retry");
            int shop = _database.SaveFlow(new Flow { Name = "Shop", PublicId = SHOP_ID }, retry);
            List<string> before = _database.EveryRow();
            CancellationToken cancelled = new CancellationToken(canceled: true);
            Func<Task>[] changes =
            [
                () => _flows.CreateAsync(new Flow { Name = "New" }, cancelled),
                () => _flows.CreateForRecordingAsync(new Flow { Name = "New" }, new FlowArea { Name = "Browser" }, [], cancelled),
                () => _flows.CloneAsync(new CloneFlowDto { FlowId = shop, Name = "New" }, cancelled),
                () => _flows.DeleteRecordingSetupAsync(shop, cancelled),
                () => _flows.UpdateAsync(new FlowDto { Id = shop, Name = "New" }, cancelled),
                () => _flows.DeleteAsync(shop, cancelled),
                () => _flows.PromoteToSubFlowAsync(shop, cancelled),
                () => _flows.ReplaceAsync(Script("Steps:\nWait 800ms"), cancelled),
                () => _flows.ExtractSubFlowAsync(Extract(retry, "New"), cancelled),
            ];

            foreach (Func<Task> change in changes)
                await Should.ThrowAsync<OperationCanceledException>(change);

            _database.EveryRow().ShouldBe(before);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // ================================================================
        // Private types
        // ================================================================

        // Stands in for a disk that is full once the writes it has left are done.
        private sealed class FullDisk : DbCommandInterceptor
        {
            public const int ERROR_CODE = 13;

            private static readonly string[] WRITES = ["INSERT", "UPDATE", "DELETE"];

            // Null while the disk has room.
            public int? WritesLeft { get; set; }

            public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
            {
                Count(command);
                return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
            }

            public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
            {
                Count(command);
                return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
            }

            private void Count(DbCommand command)
            {
                if (WritesLeft == null || !WRITES.Any(x => command.CommandText.StartsWith(x, StringComparison.Ordinal)))
                    return;

                if (WritesLeft == 0)
                    throw new SqliteException("database or disk is full", ERROR_CODE);

                WritesLeft--;
            }
        }
    }
}
