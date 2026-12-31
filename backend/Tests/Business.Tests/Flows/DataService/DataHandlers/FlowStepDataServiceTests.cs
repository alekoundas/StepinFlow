using System.Reflection;
using Business.Flows.DataService;
using Business.Flows.DataService.DataHandlers;
using Business.Repository;
using Business.Tests.Fakes;
using Business.Tests.FlowScript;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Tests.Shared;
using static Business.Tests.Flows.FlowTree;
using static Tests.Shared.TestToken;

namespace Business.Tests.Flows
{
    /// <summary>
    /// Every change to a flow's steps: their names, their places, their branches and their template images.
    /// </summary>
    public sealed class FlowStepDataServiceTests : IDisposable
    {
        private const string NOT_THERE = "Entity doesnt exist in the Database!";
        private const string FLOW_GONE = "The flow to save into no longer exists.";

        private readonly TestDatabase _database = new TestDatabase();
        private readonly FlowChangeQueue _changes = new FlowChangeQueue();
        private readonly DataService _dataService;
        private readonly FlowStepDataService _steps;

        public FlowStepDataServiceTests()
        {
            _dataService = TestDataService.For(_database, _changes);
            _steps = _dataService.FlowStep;
        }

        public void Dispose()
        {
            _database.Dispose();
        }

        private static FlowTemplate Picture(string name, params byte[] image)
        {
            return new FlowTemplate { Name = name, TemplateImage = image };
        }

        private static FlowStepTemplate LinkTo(FlowTemplate picture, int orderNumber = 0)
        {
            return new FlowStepTemplate { FlowTemplate = picture, OrderNumber = orderNumber };
        }

        // The step's form as its page sends it back.
        private static FlowStepDto FormOf(FlowStep step)
        {
            FlowStepDto form = Copy<FlowStepDto>(step);
            form.FlowStepTemplates = step.FlowStepTemplates.OrderBy(x => x.OrderNumber).Select(FormOf).ToList();

            return form;
        }

        private static FlowStepTemplateDto FormOf(FlowStepTemplate link)
        {
            FlowStepTemplateDto form = Copy<FlowStepTemplateDto>(link);
            form.FlowTemplate = Copy<FlowTemplateDto>(link.FlowTemplate);

            return form;
        }

        private static T Copy<T>(object row) where T : new()
        {
            T form = new T();
            foreach (PropertyInfo field in typeof(T).GetProperties())
            {
                PropertyInfo? saved = row.GetType().GetProperty(field.Name);
                if (saved != null && saved.PropertyType == field.PropertyType)
                    field.SetValue(form, saved.GetValue(row));
            }

            return form;
        }

        private List<FlowStep> Saved(int flowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowSteps
                .Include(x => x.FlowStepTemplates)
                .ThenInclude(x => x.FlowTemplate)
                .Where(x => x.RootId == flowId)
                .OrderBy(x => x.Id)
                .ToList();
        }

        private FlowStep Saved(int flowId, int id)
        {
            return Saved(flowId).Single(x => x.Id == id);
        }

        private List<FlowTemplate> Pictures(int flowId)
        {
            using AppDbContext db = _database.CreateDbContext();

            return db.FlowTemplates.Where(x => x.FlowId == flowId).OrderBy(x => x.Id).ToList();
        }

        // template-, five of 0-9a-z, then .png.
        private static bool IsDrawnName(string name)
        {
            return name.StartsWith("template-", StringComparison.Ordinal)
                && name.EndsWith(".png", StringComparison.Ordinal)
                && name.Length == 18
                && name[9..14].All(x => char.IsAsciiDigit(x) || char.IsAsciiLetterLower(x));
        }

        // ================================================================
        // A new step
        // ================================================================

        // The id it comes with is another's, and that one stays as it is.
        [Fact]
        public async Task A_new_step_is_saved_whole_in_a_row_of_its_own()
        {
            FlowStep retry = Loop("Retry");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, retry);
            FlowStep read = new FlowStep { RootId = flowId, ParentFlowStepId = retry.Id };
            FormFields.ChangeAll(read);
            (read.Id, read.FlowStepType) = (retry.Id, FlowStepTypeEnum.SUB_FLOW);
            List<string> sent = FormFields.Of(read);

            ResultDto<int> created = await _steps.CreateAsync(read, [], Ct);

            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);
            Saved(flowId).Select(x => x.Id).ShouldBe([retry.Id, created.Data]);
            FormFields.Of(Saved(flowId, created.Data)).ShouldBe(sent);
            Saved(flowId, retry.Id).Name.ShouldBe("Retry");
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Fact]
        public async Task A_new_check_gets_its_branches()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" });

            await _steps.CreateAsync(new FlowStep { RootId = flowId, FlowId = flowId, FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" }, [], Ct);
            await _steps.CreateAsync(new FlowStep { RootId = flowId, FlowId = flowId, FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry", OrderNumber = 1 }, [], Ct);

            Tree(_database, flowId).ShouldBe(["0 Find", "  0 Success", "  1 Failure", "1 Retry"]);
        }

        // Only a step someone names keeps the name it came with, numbered when it is taken: a new
        // step's first name, "Image Search", cannot be told from a typed one.
        [Theory]
        [InlineData(FlowStepTypeEnum.WAIT, "Typed", "Wait 2s (2)")]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "", "Focus window 2")]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "focus window", "Focus window 2")]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "Bring it up", "Bring it up 2")]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "Look at it", "Look at it")]
        [InlineData(FlowStepTypeEnum.WINDOW_RESIZE, "", "Resize window to 1280x720")]
        [InlineData(FlowStepTypeEnum.LOOP, "BROWSER", "BROWSER 2")]
        [InlineData(FlowStepTypeEnum.LOOP, "  Retry  ", "Retry")]
        [InlineData(FlowStepTypeEnum.LOOP, "Success", "Success")]
        [InlineData(FlowStepTypeEnum.LOOP, "", "")]
        public async Task A_new_step_is_called_what_its_settings_say_or_what_it_came_with(FlowStepTypeEnum type, string name, string saved)
        {
            FlowStep focus = Step(FlowStepTypeEnum.WINDOW_FOCUS, "Focus window");
            FlowStep success = Step(FlowStepTypeEnum.SUCCESS, "Success", focus);
            FlowStep bringUp = Step(FlowStepTypeEnum.WINDOW_FOCUS, "Bring it up", success);
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [new FlowArea { Name = "Browser" }] }, focus, success, bringUp, Step(FlowStepTypeEnum.WAIT, "Wait 2s"));

            FlowStep step = new FlowStep { RootId = flowId, FlowId = flowId, FlowStepType = type, Name = name, WaitForMilliseconds = 2000, WindowWidth = 1280, WindowHeight = 720 };
            int id = (await _steps.CreateAsync(step, [], Ct)).Data;

            Saved(flowId, id).Name.ShouldBe(saved);
        }

        // One the flow has, and a new one. Another flow's is left out, and so is a link that names none.
        [Fact]
        public async Task A_new_step_links_the_flows_template_images_and_brings_new_ones()
        {
            FlowTemplate elsewhere = Picture("template-a1b2c.png", 1);
            _database.SaveFlow(new Flow { Name = "Other", FlowTemplates = [elsewhere] });
            FlowTemplate shared = Picture("template-u9d3n.png", 1, 2, 3);
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [shared] });

            int id = (await _steps.CreateAsync(
                new FlowStep { RootId = flowId, FlowId = flowId, FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" },
                [
                    new FlowStepTemplateDto { FlowTemplateId = elsewhere.Id },
                    new FlowStepTemplateDto { FlowTemplateId = shared.Id, Accuracy = 0.9f, OrderNumber = 7 },
                    new FlowStepTemplateDto(),
                    new FlowStepTemplateDto { Accuracy = 0.7f, FlowTemplate = new FlowTemplateDto { Name = "mine.png", TemplateImage = [9], ClickOffsetX = 4 } },
                    new FlowStepTemplateDto { FlowTemplate = new FlowTemplateDto() },
                ],
                Ct)).Data;

            List<FlowTemplate> pictures = Pictures(flowId);
            pictures.Count.ShouldBe(3);
            pictures[0].TemplateImage.ShouldBe([1, 2, 3]);
            pictures[1].TemplateImage.ShouldBe([9]);
            pictures[1].ClickOffsetX.ShouldBe(4);
            pictures.Skip(1).ShouldAllBe(x => IsDrawnName(x.Name));
            pictures.Select(x => x.Name).Distinct().Count().ShouldBe(3);
            Saved(flowId, id).FlowStepTemplates.OrderBy(x => x.OrderNumber).Select(x => (x.OrderNumber, x.FlowTemplateId, x.Accuracy))
                .ShouldBe([(0, shared.Id, 0.9f), (1, pictures[1].Id, 0.7f), (2, pictures[2].Id, 0.8f)]);
        }

        // Deleting a flow only marks it: its rows stay until the cleanup, and no page shows them.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task No_new_step_is_saved_into_a_flow_that_is_gone(bool isMarkedDeleted)
        {
            int flowId = 99;
            if (isMarkedDeleted)
                flowId = _database.SaveFlow(new Flow { Name = "Shop", IsDeleted = true });

            List<ResultDto<int>> refused =
            [
                await _steps.CreateAsync(new FlowStep { RootId = flowId, FlowId = flowId, FlowStepType = FlowStepTypeEnum.LOOP }, [], Ct),
                await _steps.CreateTreeAsync(flowId, null, 0, [Loop("Retry")], [new FlowInput { Name = "email" }], Ct),
            ];

            refused.Select(x => (x.IsSuccess, x.ErrorMessage)).ShouldBe([(false, FLOW_GONE), (false, FLOW_GONE)]);
            Saved(flowId).ShouldBeEmpty();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task Nor_is_one_under_a_step_of_it()
        {
            FlowStep retry = Loop("Retry");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", IsDeleted = true }, retry);

            List<ResultDto<int>> refused =
            [
                await _steps.CreateTreeAsync(null, retry.Id, 0, [Loop("Again")], [], Ct),
                await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = retry.Id, TargetFlowId = flowId, TargetIndex = 1 }, Ct),
            ];

            refused.Select(x => (x.IsSuccess, x.ErrorMessage)).ShouldBe([(false, FLOW_GONE), (false, FLOW_GONE)]);
            Tree(_database, flowId).ShouldBe(["0 Retry"]);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // As a flow made for a recording gets its first steps.
        [Fact]
        public async Task A_new_step_in_the_callers_transaction_ends_with_it()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" });

            await using (AppDbContext db = _database.CreateDbContext())
            {
                await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(Ct);
                FlowStep find = new FlowStep { RootId = flowId, FlowId = flowId, FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find" };
                (await FlowStepDataService.CreateAsync(db, find, [], Ct)).Data.ShouldBe(find.Id);
                await transaction.RollbackAsync(Ct);
            }

            Saved(flowId).ShouldBeEmpty();
        }

        // ================================================================
        // A saved form
        // ================================================================

        // The sample has a step of every kind, with all that one can point at.
        [Fact]
        public async Task A_form_saved_as_it_was_opened_changes_nothing()
        {
            int flowId = (await _dataService.Flow.ReplaceAsync(SampleFlow.Build(), Ct)).Data.FlowId;
            List<string> before = _database.EveryRow();

            foreach (FlowStep step in Saved(flowId))
                (await _steps.UpdateAsync(FormOf(step), Ct)).IsSuccess.ShouldBeTrue(step.Name);

            _database.EveryRow().ShouldBe(before);
        }

        // Disabled is the tree's to say: a form open since before that click holds the old answer.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Every_value_of_the_form_is_saved_but_whether_the_step_is_disabled(bool isDisabled)
        {
            int subFlowId = _database.SaveFlow(new Flow { Name = "Sign in", IsSubFlow = true });
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowPoint menu = new FlowPoint { Name = "Menu" };
            FlowPoint origin = new FlowPoint { Name = "Origin" };
            FlowStep first = Loop("First");
            FlowStep second = Loop("Second");
            FlowStep find = Step(FlowStepTypeEnum.SUB_FLOW, "Find");
            find.IsDisabled = isDisabled;
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser], FlowPoints = [menu, origin] }, first, second, find);
            DiscordBot alerts = new DiscordBot { Name = "Alerts" };
            using (AppDbContext db = _database.CreateDbContext())
            {
                db.DiscordBots.Add(alerts);
                db.SaveChanges();
            }

            FlowStepDto form = FormOf(Saved(flowId, find.Id));
            FormFields.ChangeAll(form);
            form.FlowStepType = FlowStepTypeEnum.CHECK_VALUE;
            (form.FlowId, form.ParentFlowStepId) = (null, first.Id);
            (form.SubFlowId, form.DiscordBotId, form.FlowAreaId) = (subFlowId, alerts.Id, browser.Id);
            (form.FlowPointId, form.FlowPointEndId) = (menu.Id, origin.Id);
            (form.FlowStepReferenceId, form.FlowStepReferenceEndId) = (first.Id, second.Id);

            ResultDto<FlowStep> updated = await _steps.UpdateAsync(form, Ct);

            updated.IsSuccess.ShouldBeTrue(updated.ErrorMessage);
            form.IsDisabled = isDisabled;
            FormFields.Of(updated.Data!).ShouldBe(FormFields.Of(form), ignoreOrder: true);
            FormFields.Of(Saved(flowId, find.Id)).ShouldBe(FormFields.Of(form), ignoreOrder: true);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Fact]
        public async Task A_change_to_a_step_that_is_not_there_is_refused()
        {
            ResultDto<FlowStep> refused = await _steps.UpdateAsync(new FlowStepDto { Id = 99, Name = "Find" }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, NOT_THERE));
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // Theirs to change: the script refers to steps by name, and a file with two of one does not
        // read back. A window step someone named is held to it like any other.
        [Theory]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE, "Retry", "Retry")]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE, "  RETRY  ", "RETRY")]
        [InlineData(FlowStepTypeEnum.SEARCH_IMAGE, "browser", "browser")]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "Origin", "Origin")]
        [InlineData(FlowStepTypeEnum.WINDOW_FOCUS, "email", "email")]
        public async Task A_typed_name_that_something_else_in_the_flow_has_is_refused(FlowStepTypeEnum type, string name, string told)
        {
            FlowStep step = Step(type, "Mine");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [new FlowArea { Name = "Browser" }], FlowPoints = [new FlowPoint { Name = "Origin" }], FlowInputs = [new FlowInput { Name = "email" }] }, step, Loop("Retry"));
            FlowStepDto form = FormOf(Saved(flowId, step.Id));
            (form.Name, form.CodeComment) = (name, "Changed.");

            ResultDto<FlowStep> refused = await _steps.UpdateAsync(form, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, $"\"{told}\" is already used in this flow. Steps, areas, points and inputs share one set of names, because the script refers to them by name."));
            FlowStep saved = Saved(flowId, step.Id);
            (saved.Name, saved.CodeComment).ShouldBe(("Mine", string.Empty));
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // Its own, one another flow has, and a branch's: every check has a Success.
        [Theory]
        [InlineData("Mine")]
        [InlineData("MINE")]
        [InlineData("Elsewhere")]
        [InlineData("Success")]
        [InlineData("")]
        public async Task A_typed_name_nothing_else_in_the_flow_has_is_saved(string name)
        {
            _database.SaveFlow(new Flow { Name = "Other" }, Loop("Elsewhere"));
            FlowStep[] mine = Search("Mine");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, [.. mine, Loop("")]);
            FlowStepDto form = FormOf(Saved(flowId, mine[0].Id));
            form.Name = name;

            ResultDto<FlowStep> updated = await _steps.UpdateAsync(form, Ct);

            updated.IsSuccess.ShouldBeTrue(updated.ErrorMessage);
            Saved(flowId, mine[0].Id).Name.ShouldBe(name);
        }

        [Fact]
        public async Task A_branch_beside_a_step_of_its_name_is_saved()
        {
            FlowStep[] find = Search("Success");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, find);
            FlowStepDto form = FormOf(Saved(flowId, find[1].Id));
            form.CodeComment = "The field was there.";

            (await _steps.UpdateAsync(form, Ct)).IsSuccess.ShouldBeTrue();

            FlowStep saved = Saved(flowId, find[1].Id);
            (saved.Name, saved.CodeComment).ShouldBe(("Success", "The field was there."));
        }

        // Whatever name the form sends. Saved unchanged, a step keeps its number.
        [Theory]
        [InlineData(2000, "Wait 2s", "Wait 2s (2)")]
        [InlineData(2000, "Typed", "Wait 2s (2)")]
        [InlineData(1500, "Wait 2s (2)", "Wait 1s 500ms")]
        public async Task A_step_named_by_its_settings_is_renamed_when_they_change(int milliseconds, string name, string saved)
        {
            FlowStep first = Step(FlowStepTypeEnum.WAIT, "Wait 2s");
            FlowStep second = Step(FlowStepTypeEnum.WAIT, "Wait 2s (2)");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, first, second);
            FlowStepDto form = FormOf(Saved(flowId, second.Id));
            (form.WaitForMilliseconds, form.Name) = (milliseconds, name);

            (await _steps.UpdateAsync(form, Ct)).Data!.Name.ShouldBe(saved);

            Saved(flowId).Select(x => x.Name).ShouldBe(["Wait 2s", saved]);
        }

        // Filled in by the form, so a clash is nobody's mistake. One someone typed stays, whatever
        // the settings do.
        [Theory]
        [InlineData("Resize window to 800x600", "Resize window to 800x600 (2)")]
        [InlineData("resize window to 800x600", "Resize window to 800x600 (2)")]
        [InlineData("Resize window to 800x600 (2)", "Resize window to 800x600 (2)")]
        [InlineData("", "Resize window to 800x600 (2)")]
        [InlineData("Size for the login page", "Size for the login page")]
        public async Task A_window_steps_filled_in_name_is_numbered_and_a_typed_one_stays(string name, string saved)
        {
            FlowStep first = Step(FlowStepTypeEnum.WINDOW_RESIZE, "Resize window to 800x600");
            FlowStep second = Step(FlowStepTypeEnum.WINDOW_RESIZE, "Resize window to 640x480");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, first, second);
            FlowStepDto form = FormOf(Saved(flowId, second.Id));
            (form.Name, form.WindowWidth, form.WindowHeight) = (name, 800, 600);

            (await _steps.UpdateAsync(form, Ct)).IsSuccess.ShouldBeTrue();

            Saved(flowId, second.Id).Name.ShouldBe(saved);
        }

        // ================================================================
        // A saved form's template images
        // ================================================================

        // Turned round with one between them, the first less strict than it was, and the last taken off.
        [Fact]
        public async Task A_steps_template_images_are_put_in_the_forms_order_added_and_taken_off()
        {
            FlowTemplate button = Picture("template-a1b2c.png", 1);
            FlowTemplate badge = Picture("template-d3e4f.png", 2);
            FlowTemplate old = Picture("template-g5h6j.png", 3);
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates = [LinkTo(button), LinkTo(badge, 1), LinkTo(old, 2)];
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [button, badge, old] }, find);
            List<FlowStepTemplate> links = find.FlowStepTemplates.ToList();
            FlowStepDto form = FormOf(Saved(flowId, find.Id));
            List<FlowStepTemplateDto> sent = form.FlowStepTemplates.ToList();
            sent[1].Accuracy = 0.6f;
            form.FlowStepTemplates = [sent[1], new FlowStepTemplateDto { FlowTemplate = new FlowTemplateDto { TemplateImage = [4] } }, sent[0]];

            (await _steps.UpdateAsync(form, Ct)).IsSuccess.ShouldBeTrue();

            List<FlowTemplate> pictures = Pictures(flowId);
            pictures.Select(x => x.Id).Take(2).ShouldBe([button.Id, badge.Id]);
            FlowTemplate added = pictures[2];
            added.TemplateImage.ShouldBe([4]);
            pictures.Count.ShouldBe(3);
            List<FlowStepTemplate> saved = Saved(flowId, find.Id).FlowStepTemplates.OrderBy(x => x.OrderNumber).ToList();
            saved.Select(x => (x.OrderNumber, x.FlowTemplateId, x.Accuracy)).ShouldBe([(0, badge.Id, 0.6f), (1, added.Id, 0.8f), (2, button.Id, 0.8f)]);
            (saved[0].Id, saved[2].Id).ShouldBe((links[1].Id, links[0].Id));
        }

        // One picture, many steps, and a fix to it made once.
        [Fact]
        public async Task An_edit_to_a_picture_through_one_step_reaches_every_step_that_links_to_it()
        {
            FlowTemplate button = Picture("template-a1b2c.png", 1, 2, 3);
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates = [LinkTo(button)];
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find again");
            again.FlowStepTemplates = [LinkTo(button)];
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [button] }, find, again);
            FlowStepDto form = FormOf(Saved(flowId, again.Id));
            FlowStepTemplateDto link = form.FlowStepTemplates.Single();
            link.Accuracy = 0.95f;
            link.FlowTemplate!.ClickOffsetX = 40;

            await _steps.UpdateAsync(form, Ct);

            Pictures(flowId).ShouldHaveSingleItem().ClickOffsetX.ShouldBe(40);
            Saved(flowId).SelectMany(x => x.FlowStepTemplates).Select(x => (x.FlowTemplateId, x.Accuracy)).ShouldBe([(button.Id, 0.8f), (button.Id, 0.95f)]);
        }

        // Its link names no picture any more and brings one, so one step can change what it looks for
        // without the others noticing.
        [Fact]
        public async Task A_step_can_get_a_picture_of_its_own_in_place_of_a_shared_one()
        {
            FlowTemplate button = Picture("template-a1b2c.png", 1, 2, 3);
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates = [LinkTo(button)];
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find again");
            again.FlowStepTemplates = [LinkTo(button)];
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [button] }, find, again);
            int linkId = again.FlowStepTemplates.Single().Id;
            FlowStepDto form = FormOf(Saved(flowId, again.Id));
            form.FlowStepTemplates = [new FlowStepTemplateDto { Id = linkId, FlowTemplate = new FlowTemplateDto { TemplateImage = [9, 9] } }];

            await _steps.UpdateAsync(form, Ct);

            Saved(flowId, find.Id).FlowStepTemplates.Single().FlowTemplate.TemplateImage.ShouldBe([1, 2, 3]);
            FlowStepTemplate own = Saved(flowId, again.Id).FlowStepTemplates.Single();
            own.Id.ShouldBe(linkId);
            own.FlowTemplate.TemplateImage.ShouldBe([9, 9]);
        }

        [Fact]
        public async Task A_link_of_another_step_stays_where_it_is()
        {
            FlowTemplate button = Picture("template-a1b2c.png", 1);
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates = [LinkTo(button)];
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find again");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [button] }, find, again);
            int linkId = find.FlowStepTemplates.Single().Id;
            FlowStepDto form = FormOf(Saved(flowId, again.Id));
            form.FlowStepTemplates = [new FlowStepTemplateDto { Id = linkId, FlowTemplateId = button.Id }];

            await _steps.UpdateAsync(form, Ct);

            Saved(flowId, find.Id).FlowStepTemplates.Single().Id.ShouldBe(linkId);
            Saved(flowId, again.Id).FlowStepTemplates.Single().FlowTemplateId.ShouldBe(button.Id);
        }

        // So the flow, its script and its folder hold the same pictures.
        [Fact]
        public async Task A_picture_goes_when_the_last_step_stops_using_it()
        {
            FlowTemplate button = Picture("template-a1b2c.png", 1);
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates = [LinkTo(button)];
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find again");
            again.FlowStepTemplates = [LinkTo(button)];
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [button] }, find, again);

            FlowStepDto form = FormOf(Saved(flowId, find.Id));
            form.FlowStepTemplates = [];
            await _steps.UpdateAsync(form, Ct);
            Pictures(flowId).ShouldHaveSingleItem().Id.ShouldBe(button.Id);

            await _steps.DeleteAsync(again.Id, Ct);
            Pictures(flowId).ShouldBeEmpty();
        }

        // ================================================================
        // Disabled
        // ================================================================

        [Fact]
        public async Task A_step_is_disabled_and_enabled_again_without_touching_anything_else()
        {
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, find, Loop("Retry"));
            ScriptRows before = await ScriptRows.LoadAsync(_database, flowId);

            (await _steps.SetDisabledAsync(new FlowStepDisabledDto { FlowStepId = find.Id, IsDisabled = true }, Ct)).Data.ShouldBeTrue();
            ScriptRows.RowsThatChanged(before, await ScriptRows.LoadAsync(_database, flowId)).ShouldBe(["0 Find: IsDisabled: False -> True"]);

            (await _steps.SetDisabledAsync(new FlowStepDisabledDto { FlowStepId = find.Id, IsDisabled = false }, Ct)).Data.ShouldBeTrue();
            ScriptRows.RowsThatChanged(before, await ScriptRows.LoadAsync(_database, flowId)).ShouldBeEmpty();
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId, flowId]);
        }

        [Theory]
        [InlineData(FlowStepTypeEnum.SUCCESS)]
        [InlineData(FlowStepTypeEnum.FAILURE)]
        [InlineData(FlowStepTypeEnum.STAGE_MARKER)]
        public async Task What_executes_nothing_of_its_own_cannot_be_disabled(FlowStepTypeEnum type)
        {
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            FlowStep row = Step(type, "Sign in", find);
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, find, row);

            ResultDto<bool> refused = await _steps.SetDisabledAsync(new FlowStepDisabledDto { FlowStepId = row.Id, IsDisabled = true }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, "\"Sign in\" executes nothing of its own, so there is nothing to disable."));
            Saved(flowId).ShouldAllBe(x => !x.IsDisabled);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_step_that_is_not_there_is_neither_disabled_nor_deleted_nor_moved()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, Loop("Retry"));

            List<ResultDto<bool>> refused =
            [
                await _steps.SetDisabledAsync(new FlowStepDisabledDto { FlowStepId = 99, IsDisabled = true }, Ct),
                await _steps.DeleteAsync(99, Ct),
                await _steps.MoveAsync(new FlowStepMoveDto { FlowStepId = 99, TargetFlowId = flowId }, Ct),
            ];

            refused.ShouldAllBe(x => !x.IsSuccess && x.ErrorMessage == NOT_THERE);
            Tree(_database, flowId).ShouldBe(["0 Retry"]);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // ================================================================
        // Deleted
        // ================================================================

        [Fact]
        public async Task Deleting_a_step_takes_everything_under_it_and_the_pictures_only_that_used()
        {
            FlowTemplate button = Picture("template-a1b2c.png", 1);
            FlowTemplate badge = Picture("template-d3e4f.png", 2);
            FlowStep[] find = Search("Find");
            FlowStep retry = Loop("Retry", find[1]);
            FlowStep under = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find under it", retry);
            under.FlowStepTemplates = [LinkTo(button), LinkTo(badge, 1)];
            FlowStep last = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find last");
            last.FlowStepTemplates = [LinkTo(badge)];
            last.FlowStepReference = find[0];
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [button, badge] }, [Loop("First"), .. find, retry, under, last]);

            ResultDto<bool> deleted = await _steps.DeleteAsync(find[0].Id, Ct);

            (deleted.IsSuccess, deleted.Data).ShouldBe((true, true));
            Tree(_database, flowId).ShouldBe(["0 First", "2 Find last"]);
            Pictures(flowId).ShouldHaveSingleItem().Id.ShouldBe(badge.Id);
            Saved(flowId, last.Id).FlowStepReferenceId.ShouldBeNull();
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        // ================================================================
        // Moved
        // ================================================================

        // The index is its place once it is there. One past the end is the end.
        [Theory]
        [InlineData(-1, "BACD")]
        [InlineData(0, "BACD")]
        [InlineData(1, "ABCD")]
        [InlineData(2, "ACBD")]
        [InlineData(3, "ACDB")]
        [InlineData(99, "ACDB")]
        public async Task A_step_moves_up_and_down_among_the_ones_beside_it(int index, string order)
        {
            FlowStep moved = Loop("B");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, Loop("A"), moved, Loop("C"), Loop("D"));
            NumberAsThePage(_database);

            ResultDto<bool> done = await _steps.MoveAsync(new FlowStepMoveDto { FlowStepId = moved.Id, TargetFlowId = flowId, TargetIndex = index }, Ct);

            (done.IsSuccess, done.Data).ShouldBe((true, true));
            List<FlowStep> steps = Saved(flowId).OrderBy(x => x.OrderNumber).ToList();
            string.Concat(steps.Select(x => x.Name)).ShouldBe(order);
            steps.Select(x => x.OrderNumber).ShouldBe([0, 1, 2, 3]);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        // Both sides are renumbered, the one it left and the one it joined.
        [Fact]
        public async Task A_step_moves_under_another_and_out_again_with_all_that_is_under_it()
        {
            FlowStep first = Loop("First");
            FlowStep inside = Loop("Inside", first);
            FlowStep retry = Loop("Retry");
            FlowStep one = Loop("One", retry);
            FlowStep two = Loop("Two", retry);
            FlowStep other = Loop("Other");
            FlowStep three = Loop("Three", other);
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, first, inside, retry, one, two, other, three);

            await _steps.MoveAsync(new FlowStepMoveDto { FlowStepId = first.Id, TargetParentFlowStepId = retry.Id, TargetIndex = 1 }, Ct);
            Tree(_database, flowId).ShouldBe(["0 Retry", "  0 One", "  1 First", "    0 Inside", "  2 Two", "1 Other", "  0 Three"]);

            await _steps.MoveAsync(new FlowStepMoveDto { FlowStepId = one.Id, TargetParentFlowStepId = other.Id, TargetIndex = 1 }, Ct);
            Tree(_database, flowId).ShouldBe(["0 Retry", "  0 First", "    0 Inside", "  1 Two", "1 Other", "  0 Three", "  1 One"]);

            await _steps.MoveAsync(new FlowStepMoveDto { FlowStepId = first.Id, TargetFlowId = flowId, TargetIndex = 0 }, Ct);
            Tree(_database, flowId).ShouldBe(["0 First", "  0 Inside", "1 Retry", "  0 Two", "2 Other", "  0 Three", "  1 One"]);
        }

        // A drag from where one search found something to where the other did, under both.
        private (int FlowId, FlowStep Outer, FlowStep OuterSuccess, FlowStep Inner, FlowStep Drag) SaveDragUnderTwoSearches()
        {
            FlowStep[] outer = Search("Outer");
            FlowStep[] inner = Search("Inner", outer[1]);
            FlowStep drag = Step(FlowStepTypeEnum.CURSOR_DRAG, "Drag", inner[1]);
            (drag.FlowStepReference, drag.FlowStepReferenceEnd) = (outer[0], inner[0]);
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, [.. outer, .. inner, drag]);

            return (flowId, outer[0], outer[1], inner[0], drag);
        }

        [Fact]
        public async Task A_moved_step_lets_go_of_the_results_it_can_no_longer_read()
        {
            (int flowId, FlowStep outer, FlowStep outerSuccess, _, FlowStep drag) = SaveDragUnderTwoSearches();

            await _steps.MoveAsync(new FlowStepMoveDto { FlowStepId = drag.Id, TargetParentFlowStepId = outerSuccess.Id, TargetIndex = 0 }, Ct);

            FlowStep saved = Saved(flowId, drag.Id);
            (saved.FlowStepReferenceId, saved.FlowStepReferenceEndId).ShouldBe((outer.Id, null));
        }

        // The move takes it along, away from what it read.
        [Fact]
        public async Task So_does_a_step_under_the_moved_one()
        {
            (int flowId, _, _, FlowStep inner, FlowStep drag) = SaveDragUnderTwoSearches();

            await _steps.MoveAsync(new FlowStepMoveDto { FlowStepId = inner.Id, TargetFlowId = flowId, TargetIndex = 1 }, Ct);

            FlowStep saved = Saved(flowId, drag.Id);
            (saved.FlowStepReferenceId, saved.FlowStepReferenceEndId).ShouldBe((null, inner.Id));
        }

        [Fact]
        public async Task A_refused_move_changes_nothing()
        {
            FlowStep retry = Loop("Retry");
            FlowStep inside = Loop("Inside", retry);
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, retry, inside);

            ResultDto<bool> refused = await _steps.MoveAsync(new FlowStepMoveDto { FlowStepId = retry.Id, TargetParentFlowStepId = inside.Id }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, "A step cannot be dropped inside one of its own children."));
            Tree(_database, flowId).ShouldBe(["0 Retry", "  0 Inside"]);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // ================================================================
        // New steps at once - a recording
        // ================================================================

        // Linked as the draft links them: a move under the search's Success reading the search.
        // Each name counts for the next, the new ones too. The numbers they come with do not.
        [Fact]
        public async Task New_steps_are_linked_and_named_apart_from_the_flow_and_from_each_other()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, Loop("Find"), Step(FlowStepTypeEnum.CURSOR_RELOCATE, "Move cursor"));
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            FlowStep success = Step(FlowStepTypeEnum.SUCCESS, "", find);
            FlowStep move = Step(FlowStepTypeEnum.CURSOR_RELOCATE, "", success);
            move.FlowStepReference = find;
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "find", success);
            FlowStep back = Step(FlowStepTypeEnum.CURSOR_RELOCATE, "Typed");
            FlowStep[] steps = [find, success, move, again, back];
            foreach (FlowStep step in steps)
                step.OrderNumber = 7;

            ResultDto<int> created = await _steps.CreateTreeAsync(flowId, null, 2, steps, [], Ct);

            (created.IsSuccess, created.Data).ShouldBe((true, flowId));
            Tree(_database, flowId).ShouldBe(
            [
                "0 Find",
                "1 Move cursor",
                "2 Find 2",
                "  0 Success",
                "    0 Move cursor 2",
                "    1 find 3",
                "      0 Success",
                "      1 Failure",
                "  1 Failure",
                "3 Move cursor 3",
            ]);
            Saved(flowId, move.Id).FlowStepReferenceId.ShouldBe(find.Id);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        // Together and in the order given. An index past either end is that end.
        [Theory]
        [InlineData(-3, "XYAB")]
        [InlineData(0, "XYAB")]
        [InlineData(1, "AXYB")]
        [InlineData(2, "ABXY")]
        [InlineData(99, "ABXY")]
        public async Task New_steps_go_in_at_their_index(int index, string order)
        {
            FlowStep parent = Loop("Parent");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, Loop("A"), Loop("B"));
            int otherId = _database.SaveFlow(new Flow { Name = "Other" }, parent, Loop("A", parent), Loop("B", parent));
            NumberAsThePage(_database);

            (await _steps.CreateTreeAsync(flowId, null, index, [Loop("X"), Loop("Y")], [], Ct)).Data.ShouldBe(flowId);
            (await _steps.CreateTreeAsync(null, parent.Id, index, [Loop("X"), Loop("Y")], [], Ct)).Data.ShouldBe(otherId);

            Tree(_database, flowId).ShouldBe(order.Select((x, i) => $"{i} {x}"));
            Tree(_database, otherId).ShouldBe(order.Select((x, i) => $"  {i} {x}").Prepend("1 Parent"));
        }

        // The ids they come with are others', and so is the flow: what counts is where they go.
        [Fact]
        public async Task New_steps_are_rows_of_their_own_where_they_were_sent()
        {
            FlowStep first = Loop("First");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, first);
            FlowStep find = new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW };
            FormFields.ChangeAll(find);
            (find.FlowStepType, find.OrderNumber) = (FlowStepTypeEnum.SUB_FLOW, 0);
            List<string> sent = FormFields.Of(find, "RootId", "FlowId", "ParentFlowStepId");
            (find.Id, find.RootId, find.FlowId, find.ParentFlowStepId) = (first.Id, 50, 60, 70);

            await _steps.CreateTreeAsync(flowId, first.Id, 0, [find], [], Ct);

            FlowStep saved = Saved(flowId).Single(x => x.Id != first.Id);
            FormFields.Of(saved, "RootId", "FlowId", "ParentFlowStepId").ShouldBe(sent);
            (saved.FlowId, saved.ParentFlowStepId).ShouldBe((null, first.Id));
            Saved(flowId, first.Id).Name.ShouldBe("First");
        }

        // Success first, whichever way round they came, with the steps given in their order.
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public async Task A_new_check_has_both_branches_whichever_came_with_it(bool hasFailure, bool hasSuccess)
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" });
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            List<FlowStep> steps = [find];
            if (hasFailure)
                steps.Add(new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, ParentFlowStep = find, CodeComment = "came with it" });
            if (hasSuccess)
                steps.Add(new FlowStep { FlowStepType = FlowStepTypeEnum.SUCCESS, ParentFlowStep = find, CodeComment = "came with it" });

            await _steps.CreateTreeAsync(flowId, null, 0, steps, [], Ct);

            Tree(_database, flowId).ShouldBe(["0 Find", "  0 Success", "  1 Failure"]);
            List<FlowStep> branches = Saved(flowId).Where(x => x.ParentFlowStepId != null).OrderBy(x => x.OrderNumber).ToList();
            branches.Select(x => x.CodeComment.Length > 0).ShouldBe([hasSuccess, hasFailure]);
        }

        // What is new is saved and named apart. What the flow has is linked, or it would be saved again.
        [Fact]
        public async Task New_steps_bring_their_areas_and_locations_and_link_the_ones_the_flow_has()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser] });
            FlowStep read = Step(FlowStepTypeEnum.SEARCH_TEXT, "Read");
            read.FlowArea = new FlowArea { Name = "Browser", ParentFlowArea = browser, Width = 40 };
            FlowStep look = Step(FlowStepTypeEnum.SEARCH_TEXT, "Look");
            look.FlowArea = new FlowArea { Name = "Whole screen" };
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowArea = browser;
            FlowStep drag = Step(FlowStepTypeEnum.CURSOR_DRAG, "Drag");
            drag.FlowPoint = new FlowPoint { Name = "browser", FlowArea = browser, LocationX = 7 };
            drag.FlowPointEnd = new FlowPoint { Name = "Read" };

            ResultDto<int> created = await _steps.CreateTreeAsync(flowId, null, 0, [read, look, find, drag], [], Ct);

            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);
            using AppDbContext db = _database.CreateDbContext();
            List<FlowArea> areas = db.FlowAreas.OrderBy(x => x.Name).ToList();
            areas.Select(x => (x.FlowId, x.Name, x.ParentFlowAreaId, x.Width)).ShouldBe([(flowId, "Browser", null, 0), (flowId, "Browser 2", browser.Id, 40), (flowId, "Whole screen", null, 0)]);
            List<FlowPoint> points = db.FlowPoints.OrderBy(x => x.Name).ToList();
            points.Select(x => (x.FlowId, x.Name, x.FlowAreaId, x.LocationX)).ShouldBe([(flowId, "Read 2", null, 0), (flowId, "browser 3", browser.Id, 7)], ignoreOrder: true);

            List<FlowStep> steps = Saved(flowId).Where(x => x.ParentFlowStepId == null).OrderBy(x => x.OrderNumber).ToList();
            steps.Select(x => x.FlowAreaId).ShouldBe([areas[1].Id, areas[2].Id, browser.Id, null]);
            (steps[3].FlowPointId, steps[3].FlowPointEndId).ShouldBe((points.Single(x => x.Name == "browser 3").Id, points.Single(x => x.Name == "Read 2").Id));
        }

        // Clicks on one element share its picture, so a recording hands over one for both. A new one
        // keeps the name it came with while the flow has none by it.
        [Fact]
        public async Task New_steps_bring_their_pictures_once_and_link_the_ones_the_flow_has()
        {
            FlowTemplate saved = Picture("template-a1b2c.png", 1);
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [saved] });
            FlowTemplate shared = Picture("template-d3e4f.png", 2);
            FlowTemplate sameName = Picture("TEMPLATE-A1B2C.png", 3);
            FlowTemplate unnamed = Picture("", 4);
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates = [new FlowStepTemplate { Id = 50, FlowTemplate = saved, OrderNumber = 9, Accuracy = 0.7f }, LinkTo(shared), LinkTo(sameName)];
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find again");
            again.FlowStepTemplates = [LinkTo(shared), LinkTo(unnamed)];

            ResultDto<int> created = await _steps.CreateTreeAsync(flowId, null, 0, [find, again], [], Ct);

            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);
            List<FlowTemplate> pictures = Pictures(flowId);
            pictures.Select(x => (int)x.TemplateImage![0]).Order().ShouldBe([1, 2, 3, 4]);
            pictures.Single(x => x.TemplateImage![0] == 1).Id.ShouldBe(saved.Id);
            pictures.Single(x => x.TemplateImage![0] == 2).Name.ShouldBe("template-d3e4f.png");
            pictures.Where(x => x.TemplateImage![0] > 2).ShouldAllBe(x => IsDrawnName(x.Name) && x.Name != "template-a1b2c.png");
            Saved(flowId, find.Id).FlowStepTemplates.OrderBy(x => x.OrderNumber).Select(x => (x.OrderNumber, x.FlowTemplate.TemplateImage![0], x.Accuracy)).ShouldBe([(0, 1, 0.7f), (1, 2, 0.8f), (2, 3, 0.8f)]);
            Saved(flowId, again.Id).FlowStepTemplates.OrderBy(x => x.OrderNumber).Select(x => (x.OrderNumber, x.FlowTemplate.TemplateImage![0])).ShouldBe([(0, 2), (1, 4)]);
        }

        [Fact]
        public async Task New_steps_bring_the_inputs_they_type()
        {
            FlowInput login = new FlowInput { Name = "login" };
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [login] });

            await _steps.CreateTreeAsync(flowId, null, 0, [Loop("Retry")], [new FlowInput { Id = login.Id, Name = "email", DefaultValue = "ops@example.com", OrderNumber = 1 }], Ct);

            using AppDbContext db = _database.CreateDbContext();
            db.FlowInputs.OrderBy(x => x.OrderNumber).ToList().Select(x => (x.FlowId, x.Name, x.DefaultValue)).ShouldBe([(flowId, "login", ""), (flowId, "email", "ops@example.com")]);
        }

        [Fact]
        public async Task New_steps_refused_for_the_step_they_go_under_write_nothing()
        {
            FlowStep[] find = Search("Find");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, find);
            FlowInput[] inputs = [new FlowInput { Name = "email" }];

            ResultDto<int> gone = await _steps.CreateTreeAsync(flowId, 99, 0, [Loop("Retry")], inputs, Ct);
            ResultDto<int> check = await _steps.CreateTreeAsync(null, find[0].Id, 0, [Loop("Retry")], inputs, Ct);

            (gone.IsSuccess, gone.ErrorMessage).ShouldBe((false, "The step to save under no longer exists."));
            (check.IsSuccess, check.ErrorMessage).ShouldBe((false, "\"Find\" holds steps in its branches, not directly."));
            Tree(_database, flowId).ShouldBe(["0 Find", "  0 Success", "  1 Failure"]);
            using AppDbContext db = _database.CreateDbContext();
            db.FlowInputs.ShouldBeEmpty();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // ================================================================
        // Copy and paste
        // ================================================================

        // A disabled step's copy is disabled too.
        [Fact]
        public async Task A_pasted_step_is_a_copy_of_everything_but_its_name_and_its_place()
        {
            FlowTemplate button = Picture("template-a1b2c.png", 1);
            FlowTemplate badge = Picture("template-d3e4f.png", 2);
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowPoint menu = new FlowPoint { Name = "Menu" };
            FlowPoint origin = new FlowPoint { Name = "Origin" };
            FlowStep find = new FlowStep();
            FormFields.ChangeAll(find);
            (find.FlowStepType, find.Name, find.IsDisabled) = (FlowStepTypeEnum.LOOP, "Find", true);
            (find.FlowArea, find.FlowPoint, find.FlowPointEnd) = (browser, menu, origin);
            find.FlowStepTemplates = [new FlowStepTemplate { FlowTemplate = badge, Accuracy = 0.6f }, new FlowStepTemplate { FlowTemplate = button, OrderNumber = 1, Accuracy = 0.9f }];
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [button, badge], FlowAreas = [browser], FlowPoints = [menu, origin] }, find);

            ResultDto<int> pasted = await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = find.Id, TargetFlowId = flowId, TargetIndex = 1 }, Ct);

            pasted.IsSuccess.ShouldBeTrue(pasted.ErrorMessage);
            FlowStep copy = Saved(flowId, pasted.Data);
            ScriptRows.Differences(Saved(flowId, find.Id), copy).ShouldBe(["Name: Find -> Find 2", "OrderNumber: 0 -> 1"], ignoreOrder: true);
            (copy.FlowAreaId, copy.FlowPointId, copy.FlowPointEndId).ShouldBe((browser.Id, menu.Id, origin.Id));

            // Linked to the pictures rather than copying them: fixing one fixes both.
            copy.FlowStepTemplates.OrderBy(x => x.OrderNumber).Select(x => (x.OrderNumber, x.FlowTemplateId, x.Accuracy)).ShouldBe([(0, badge.Id, 0.6f), (1, button.Id, 0.9f)]);
            Pictures(flowId).Count.ShouldBe(2);
            TestDataService.ChangedFlowIds(_changes).ShouldBe([flowId]);
        }

        [Fact]
        public async Task A_pasted_step_brings_everything_under_it_in_order_and_named_apart()
        {
            FlowStep retry = Loop("Retry");
            FlowStep[] find = Search("Find", retry);
            FlowStep click = Step(FlowStepTypeEnum.CURSOR_CLICK, "Click", find[1]);
            FlowStep again = Step(FlowStepTypeEnum.CURSOR_CLICK, "Click 2", find[1]);
            FlowStep last = Loop("Last", retry);
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, [retry, .. find, click, again, last, Loop("After")]);

            int id = (await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = retry.Id, TargetFlowId = flowId, TargetIndex = 1 }, Ct)).Data;

            Saved(flowId, id).Name.ShouldBe("Retry 2");
            Tree(_database, flowId).ShouldBe(
            [
                "0 Retry",
                "  0 Find",
                "    0 Success",
                "      0 Click",
                "      1 Click 2",
                "    1 Failure",
                "  1 Last",
                "1 Retry 2",
                "  0 Find 2",
                "    0 Success",
                "      0 Click 3",
                "      1 Click 4",
                "    1 Failure",
                "  1 Last 2",
                "2 After",
            ]);
        }

        // From under one step to the top of the flow. An index past either end is that end.
        [Theory]
        [InlineData(-1, "X 2, A, B")]
        [InlineData(0, "X 2, A, B")]
        [InlineData(1, "A, X 2, B")]
        [InlineData(2, "A, B, X 2")]
        [InlineData(99, "A, B, X 2")]
        public async Task A_pasted_step_goes_in_at_its_index(int index, string order)
        {
            FlowStep parent = Loop("A");
            FlowStep copied = Loop("X", parent);
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, parent, Loop("C", parent), copied, Loop("B"));
            NumberAsThePage(_database);

            await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = copied.Id, TargetFlowId = flowId, TargetIndex = index }, Ct);

            List<string> tree = Tree(_database, flowId);
            tree.Where(x => !x.StartsWith(' ')).ShouldBe(order.Split(", ").Select((x, i) => $"{i} {x}"));
            tree.Where(x => x.StartsWith(' ')).ShouldBe(["  1 C", "  3 X"]);
        }

        // A drag's start and end each on their own: one read inside the copy, one outside it.
        [Fact]
        public async Task A_pasted_step_reads_the_copy_of_what_was_copied_with_it_and_keeps_the_rest()
        {
            (int flowId, FlowStep outer, FlowStep outerSuccess, FlowStep inner, FlowStep drag) = SaveDragUnderTwoSearches();

            ResultDto<int> beside = await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = inner.Id, TargetParentFlowStepId = outerSuccess.Id, TargetIndex = 1 }, Ct);
            ResultDto<int> whole = await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = outer.Id, TargetFlowId = flowId, TargetIndex = 1 }, Ct);

            List<FlowStep> steps = Saved(flowId);
            FlowStep besides = steps.Single(x => x.Name == "Drag 2");
            (besides.FlowStepReferenceId, besides.FlowStepReferenceEndId).ShouldBe((outer.Id, beside.Data));
            FlowStep wholes = steps.Single(x => x.Name == "Drag 3");
            (wholes.FlowStepReferenceId, wholes.FlowStepReferenceEndId).ShouldBe((whole.Data, steps.Single(x => x.Name == "Inner 3").Id));
            FlowStep original = steps.Single(x => x.Id == drag.Id);
            (original.FlowStepReferenceId, original.FlowStepReferenceEndId).ShouldBe((outer.Id, inner.Id));
        }

        // As a move clears it. The validator says the step needs one, and its line still reads back.
        [Fact]
        public async Task A_pasted_step_lets_go_of_what_the_place_it_lands_cannot_reach()
        {
            (int flowId, FlowStep outer, FlowStep outerSuccess, _, FlowStep drag) = SaveDragUnderTwoSearches();

            int half = (await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = drag.Id, TargetParentFlowStepId = outerSuccess.Id, TargetIndex = 0 }, Ct)).Data;
            int none = (await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = drag.Id, TargetFlowId = flowId, TargetIndex = 0 }, Ct)).Data;

            (Saved(flowId, half).FlowStepReferenceId, Saved(flowId, half).FlowStepReferenceEndId).ShouldBe((outer.Id, null));
            (Saved(flowId, none).FlowStepReferenceId, Saved(flowId, none).FlowStepReferenceEndId).ShouldBe((null, null));
        }

        // Pasted inside the step it was copied from, whose rows stay where they were. The copy sits
        // inside the loop above them both, so a Break in it can still leave that loop.
        [Fact]
        public async Task A_step_can_be_pasted_inside_itself()
        {
            FlowStep outer = Loop("Outer");
            FlowStep inner = Loop("Inner", outer);
            FlowStep leave = Step(FlowStepTypeEnum.BREAK, "Break", inner);
            leave.FlowStepReference = outer;
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, outer, inner, leave);

            await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = inner.Id, TargetParentFlowStepId = inner.Id, TargetIndex = 1 }, Ct);

            Tree(_database, flowId).ShouldBe(["0 Outer", "  0 Inner", "    0 Break", "    1 Inner 2", "      0 Break 2"]);
            Saved(flowId).Single(x => x.Name == "Break 2").FlowStepReferenceId.ShouldBe(outer.Id);
        }

        [Fact]
        public async Task A_step_that_is_gone_is_not_pasted()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" });

            ResultDto<int> refused = await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = 99, TargetFlowId = flowId }, Ct);

            (refused.IsSuccess, refused.ErrorMessage).ShouldBe((false, "The copied step no longer exists."));
        }

        // Another flow, a step of it, a step that is gone and no place at all.
        [Fact]
        public async Task A_step_is_pasted_only_into_the_flow_it_was_copied_from()
        {
            FlowStep retry = Loop("Retry");
            FlowStep elsewhere = Loop("Elsewhere");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, retry);
            int otherId = _database.SaveFlow(new Flow { Name = "Other" }, elsewhere);

            List<ResultDto<int>> refused =
            [
                await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = retry.Id, TargetFlowId = otherId }, Ct),
                await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = retry.Id, TargetParentFlowStepId = elsewhere.Id }, Ct),
                await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = retry.Id, TargetParentFlowStepId = 99 }, Ct),
                await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = retry.Id }, Ct),
            ];

            refused.ShouldAllBe(x => !x.IsSuccess && x.ErrorMessage == "A copy goes into the flow it was copied from: its areas, points and inputs are that flow's.");
            (Tree(_database, flowId).Count, Tree(_database, otherId).Count).ShouldBe((1, 1));
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_branch_is_not_pasted_without_its_step_nor_a_step_straight_into_a_check()
        {
            FlowStep[] find = Search("Find");
            FlowStep retry = Loop("Retry");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, [.. find, retry]);

            ResultDto<int> success = await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = find[1].Id, TargetFlowId = flowId }, Ct);
            ResultDto<int> failure = await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = find[2].Id, TargetParentFlowStepId = retry.Id }, Ct);
            ResultDto<int> intoCheck = await _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = retry.Id, TargetParentFlowStepId = find[0].Id }, Ct);

            (success.IsSuccess, success.ErrorMessage).ShouldBe((false, "A Success or Failure branch belongs to its step, so it is copied with it."));
            (failure.IsSuccess, failure.ErrorMessage).ShouldBe((success.IsSuccess, success.ErrorMessage));
            (intoCheck.IsSuccess, intoCheck.ErrorMessage).ShouldBe((false, "\"Find\" holds steps in its branches, not directly."));
            Tree(_database, flowId).ShouldBe(["0 Find", "  0 Success", "  1 Failure", "1 Retry"]);
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        // ================================================================
        // From a script
        // ================================================================

        // The file names no branch and no step its settings name, and leaves an empty branch out.
        // Both written keep the file's order, and a picture two steps search for is one row.
        [Fact]
        public async Task A_scripts_steps_are_named_and_get_the_branches_it_left_out()
        {
            Flow flow = new Flow { Name = "Shop" };
            int flowId = _database.SaveFlow(flow);
            FlowTemplate button = Picture("template-a1b2c.png", 1);
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates = [LinkTo(button)];
            FlowStep missed = Step(FlowStepTypeEnum.FAILURE, "", find);
            FlowStep wait = Step(FlowStepTypeEnum.WAIT, "", missed);
            wait.WaitForMilliseconds = 800;
            FlowStep again = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find again");
            (again.OrderNumber, again.FlowStepTemplates) = (1, [LinkTo(button)]);
            FlowStep missedAgain = Step(FlowStepTypeEnum.FAILURE, "", again);
            FlowStep found = Step(FlowStepTypeEnum.SUCCESS, "", again);
            found.OrderNumber = 1;
            FlowStep waitAgain = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 800, OrderNumber = 2 };
            HashSet<string> taken = ["Find", "Find again", "Wait 800ms"];

            await using (AppDbContext db = _database.CreateDbContext())
            {
                FlowStepDataService.AddTree(db, flow, [find, missed, wait, again, missedAgain, found, waitAgain], taken);
                await db.SaveChangesAsync(Ct);
            }

            Tree(_database, flowId).ShouldBe(
            [
                "0 Find",
                "  0 Success",
                "  1 Failure",
                "    0 Wait 800ms (2)",
                "1 Find again",
                "  0 Failure",
                "  1 Success",
                "2 Wait 800ms (3)",
            ]);
            Pictures(flowId).ShouldHaveSingleItem().Name.ShouldBe("template-a1b2c.png");
            taken.Order().ShouldBe(["Find", "Find again", "Wait 800ms", "Wait 800ms (2)", "Wait 800ms (3)"]);
        }

        // ================================================================
        // A change that does not end
        // ================================================================

        // The sub-flow is one cleaned up since the form was opened.
        [Fact]
        public async Task A_change_that_cannot_be_saved_leaves_the_flow_as_it_was()
        {
            FlowTemplate button = Picture("template-a1b2c.png", 1);
            FlowStep find = Step(FlowStepTypeEnum.SEARCH_IMAGE, "Find");
            find.FlowStepTemplates = [LinkTo(button)];
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowTemplates = [button] }, find, Loop("Retry"));
            ScriptRows before = await ScriptRows.LoadAsync(_database, flowId);
            FlowStepDto form = FormOf(Saved(flowId, find.Id));
            (form.Name, form.SubFlowId, form.FlowStepTemplates) = ("Pay", 99, []);
            FlowStep pay = new FlowStep { RootId = flowId, FlowId = flowId, FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlowId = 99 };

            await Should.ThrowAsync<DbUpdateException>(() => _steps.CreateAsync(pay, [new FlowStepTemplateDto { FlowTemplate = new FlowTemplateDto() }], Ct));
            await Should.ThrowAsync<DbUpdateException>(() => _steps.UpdateAsync(form, Ct));
            await Should.ThrowAsync<DbUpdateException>(() => _steps.CreateTreeAsync(flowId, null, 0, [Loop("First"), pay], [new FlowInput { Name = "email" }], Ct));

            ScriptRows.RowsThatChanged(before, await ScriptRows.LoadAsync(_database, flowId)).ShouldBeEmpty();
            Pictures(flowId).ShouldHaveSingleItem();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }

        [Fact]
        public async Task A_cancelled_change_saves_nothing()
        {
            FlowStep retry = Loop("Retry");
            int flowId = _database.SaveFlow(new Flow { Name = "Shop" }, retry, Loop("Last"));
            ScriptRows before = await ScriptRows.LoadAsync(_database, flowId);
            FlowStepDto form = FormOf(Saved(flowId, retry.Id));
            form.Name = "Again";
            CancellationToken cancelled = new CancellationToken(canceled: true);

            await Should.ThrowAsync<OperationCanceledException>(() => _steps.CreateAsync(new FlowStep { RootId = flowId, FlowId = flowId, FlowStepType = FlowStepTypeEnum.LOOP }, [], cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _steps.UpdateAsync(form, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _steps.SetDisabledAsync(new FlowStepDisabledDto { FlowStepId = retry.Id, IsDisabled = true }, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _steps.DeleteAsync(retry.Id, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _steps.CreateTreeAsync(flowId, null, 0, [Loop("First")], [], cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _steps.PasteAsync(new FlowStepPasteDto { FlowStepId = retry.Id, TargetFlowId = flowId }, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _steps.MoveAsync(new FlowStepMoveDto { FlowStepId = retry.Id, TargetFlowId = flowId, TargetIndex = 1 }, cancelled));

            ScriptRows.RowsThatChanged(before, await ScriptRows.LoadAsync(_database, flowId)).ShouldBeEmpty();
            TestDataService.ChangedFlowIds(_changes).ShouldBeEmpty();
        }
    }
}
