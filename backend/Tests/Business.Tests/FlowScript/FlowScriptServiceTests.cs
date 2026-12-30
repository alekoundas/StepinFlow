using Business.Flows.DataService;
using Business.FlowScript;
using Business.FlowScript.Models;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models.Database;
using Core.Models.Dtos.FlowScript;
using Core.Paths;
using DataAccess;
using Tests.Shared;
using static Tests.Shared.TestToken;

namespace Business.Tests.FlowScript
{
    /// <summary>
    /// Flow scripts as the rest of the app uses them, with a real database and real files.
    /// </summary>
    public sealed class FlowScriptServiceTests : IDisposable
    {
        private const string SHOP_ID = "3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d";
        private const string OTHER_ID = "9a1e2f3b-4c5d-4e6f-8a9b-0c1d2e3f4a5b";

        // As an export writes it. Two images, one of them searched for twice.
        private static readonly string SHOP = $"""
            Script Language: v1
            Flow:    Shop
            Id:      {SHOP_ID}
            Kind:    automation
            Description:
              # Buys one thing.

            Inputs:
              <[ email ]>         default <[ ops@example.com ]>
              <[ password ]>      secret

            Templates:
              <[ login.png ]>             click 20 6
              <[ logo.png ]>              click 2 2

            Steps:

            Find Image      <[ Find login ]>   template <[ login.png ]> accuracy 0.9  template <[ logo.png ]> accuracy 0.8
             Success:
              Click

            Find Image      <[ Find it again ]>   template <[ login.png ]> accuracy 0.7

            """.ReplaceLineEndings("\n");

        // What it takes from outside the file: a flow and a bot, neither of them here.
        private static readonly string CALLER = $"""
            Flow:    Shop
            Id:      {SHOP_ID}

            Discord Bots:
              <[ Alerts ]>

            Steps:
            Sub Flow        <[ Pay ]>   <[ Checkout ]>
            Notify          <[ done ]>   through <[ Alerts ]>
            # nothing below
            """;

        private readonly TestDatabase _database = new TestDatabase();
        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-service-").FullName;
        private readonly DataService _data;
        private readonly FlowScriptService _service;

        public FlowScriptServiceTests()
        {
            _data = TestDataService.For(_database);
            _service = new FlowScriptService(_database, _data, new PathService(_folder));
        }

        public void Dispose()
        {
            _database.Dispose();
            Directory.Delete(_folder, recursive: true);
        }

        // Shop.sflw with its images in the folder beside it.
        private string Put(string script, params (string Name, byte[] Bytes)[] images)
        {
            string path = Path.Combine(_folder, "Shop.sflw");
            File.WriteAllText(path, script);

            foreach ((string name, byte[] bytes) in images)
            {
                Directory.CreateDirectory(Path.Combine(_folder, "Shop"));
                File.WriteAllBytes(Path.Combine(_folder, "Shop", name), bytes);
            }

            return path;
        }

        private async Task<int> ImportAsync(string script, params (string Name, byte[] Bytes)[] images)
        {
            FlowScriptImportResultDto imported = await _service.ImportTextAsync(script, images.ToDictionary(x => x.Name, x => x.Bytes), Ct);
            imported.IsSuccess.ShouldBeTrue(string.Join("; ", imported.Errors.Select(x => $"line {x.Line}: {x.Message}")));

            return imported.FlowId;
        }

        private async Task<string> RenderAsync(int flowId)
        {
            return (await _service.RenderAsync(flowId, Ct)).ReplaceLineEndings("\n");
        }

        // How many flows, steps and bots there are.
        private (int Flows, int Steps, int Bots) Saved()
        {
            using AppDbContext db = _database.CreateDbContext();

            return (db.Flows.Count(), db.FlowSteps.Count(), db.DiscordBots.Count());
        }

        // ================================================================
        // Importing
        // ================================================================

        [Fact]
        public async Task An_import_saves_the_flow_with_its_inputs_steps_and_images()
        {
            string path = Put(SHOP, ("login.png", TestPng.Of(1)), ("logo.png", TestPng.Of(2)));

            FlowScriptImportResultDto imported = await _service.ImportAsync(path, Ct);

            (imported.IsSuccess, imported.FlowName, imported.StepCount, imported.TemplateCount).ShouldBe((true, "Shop", 4, 2));
            imported.Errors.ShouldBeEmpty();
            imported.Warnings.ShouldBeEmpty();
            imported.MissingTemplates.ShouldBeEmpty();
            imported.Validation.ShouldNotBeNull();

            ScriptRows rows = await ScriptRows.LoadAsync(_database, imported.FlowId);
            (rows.Flow.Name, rows.Flow.PublicId, rows.Flow.Description).ShouldBe(("Shop", Guid.Parse(SHOP_ID), "Buys one thing."));
            rows.Inputs.Select(x => (x.Name, x.DefaultValue, x.IsSecret)).ShouldBe([("email", "ops@example.com", false), ("password", "", true)]);
            rows.Steps.Select(x => x.Name).ShouldBe(["Find login", "Success", "Failure", "Click", "Find it again", "Success", "Failure"], ignoreOrder: true);
            rows.Templates.Select(x => (x.FlowTemplate.Name, x.Accuracy)).ShouldBe([("login.png", 0.9f), ("logo.png", 0.8f), ("login.png", 0.7f)], ignoreOrder: true);
            rows.Templates.Single(x => x.FlowTemplate.Name == "logo.png").FlowTemplate.TemplateImage.ShouldBe(TestPng.Of(2));
        }

        // The header describes an image once, so what one step changes about it is changed for the other too.
        [Fact]
        public async Task Steps_that_name_one_image_share_it()
        {
            int flowId = await ImportAsync(SHOP, ("login.png", TestPng.Of(1)));

            List<FlowStepTemplate> logins = (await ScriptRows.LoadAsync(_database, flowId)).Templates.Where(x => x.FlowTemplate.Name == "login.png").ToList();

            logins.Count.ShouldBe(2);
            logins[1].FlowTemplateId.ShouldBe(logins[0].FlowTemplateId);
            logins[0].FlowTemplate.TemplateImage.ShouldBe(TestPng.Of(1));
        }

        [Fact]
        public async Task An_image_that_is_not_beside_the_file_is_named_and_its_template_kept_without_it()
        {
            string path = Put(SHOP, ("login.png", TestPng.Of(1)), ("logo.png", [0xFF, 0xD8, 0xFF, 0xE0]));

            FlowScriptImportResultDto imported = await _service.ImportAsync(path, Ct);

            (imported.IsSuccess, imported.TemplateCount).ShouldBe((true, 2));
            imported.MissingTemplates.ShouldBe(["logo.png"]);

            FlowTemplate logo = (await ScriptRows.LoadAsync(_database, imported.FlowId)).Templates.Single(x => x.FlowTemplate.Name == "logo.png").FlowTemplate;
            (logo.TemplateImage, logo.ClickOffsetX, logo.ClickOffsetY).ShouldBe((null, 2, 2));
        }

        [Fact]
        public async Task An_import_over_a_flow_replaces_it()
        {
            int flowId = await ImportAsync(SHOP);

            int again = await ImportAsync(SHOP.Replace("Flow:    Shop", "Flow:    Web shop", StringComparison.Ordinal).Replace("Find login", "Find the button", StringComparison.Ordinal));

            again.ShouldBe(flowId);
            Saved().ShouldBe((1, 7, 0));
            string script = await RenderAsync(flowId);
            script.ShouldContain("Flow:    Web shop\n");
            script.ShouldContain("<[ Find the button ]>");
        }

        [Fact]
        public async Task A_script_with_a_mistake_changes_nothing()
        {
            int flowId = await ImportAsync(SHOP);
            string typo = SHOP.Replace("  Click\n", "  Clikc\n", StringComparison.Ordinal) + "# nothing below\n";

            FlowScriptImportResultDto refused = await _service.ImportTextAsync(typo, new Dictionary<string, byte[]>(), Ct);

            (refused.IsSuccess, refused.FlowId, refused.Validation).ShouldBe((false, 0, null));
            refused.Errors.Select(x => (x.Line, x.Column, x.Message)).ShouldBe([(20, 3, """Unexpected "Clikc".""")]);
            refused.Warnings.Select(x => x.Code).ShouldBe([nameof(DiagnosticCodeEnum.COMMENT_UNATTACHED)]);
            (await RenderAsync(flowId)).ShouldBe(SHOP);
        }

        // The flow's name is its file's name, so two flows cannot share one.
        [Fact]
        public async Task A_name_another_flow_has_is_refused_and_nothing_of_the_file_is_kept()
        {
            _database.SaveFlow(new Flow { Name = "SHOP" });

            FlowScriptImportResultDto refused = await _service.ImportTextAsync(CALLER, new Dictionary<string, byte[]>(), Ct);

            refused.IsSuccess.ShouldBeFalse();
            FlowScriptErrorDto error = refused.Errors.ShouldHaveSingleItem();
            (error.Code, error.Severity, error.Line, error.Column).ShouldBe((nameof(DiagnosticCodeEnum.FLOW_NAME_TAKEN), nameof(DiagnosticSeverityEnum.ERROR), 1, 1));
            error.Message.ShouldBe("""Another flow is already called "SHOP". A flow's name is its file name, and Windows and macOS ignore case.""");
            Saved().ShouldBe((1, 0, 0));
        }

        // The flow is there all the same, for someone to pick a sub-flow and paste a webhook in.
        [Fact]
        public async Task What_an_import_could_not_find_comes_back_as_warnings()
        {
            FlowScriptImportResultDto imported = await _service.ImportTextAsync(CALLER, new Dictionary<string, byte[]>(), Ct);

            (imported.IsSuccess, imported.StepCount).ShouldBe((true, 2));
            imported.Errors.ShouldBeEmpty();
            imported.Warnings.Select(x => (x.Code, x.Line)).ShouldBe(
            [
                (nameof(DiagnosticCodeEnum.COMMENT_UNATTACHED), 10),
                (nameof(DiagnosticCodeEnum.SUB_FLOW_UNKNOWN), 8),
                (nameof(DiagnosticCodeEnum.DISCORD_BOT_UNKNOWN), 5),
            ]);
        }

        [Fact]
        public async Task What_an_import_finds_here_is_linked()
        {
            int checkoutId = _database.SaveFlow(new Flow { Name = "Checkout", IsSubFlow = true });
            int flowId = await ImportAsync(CALLER);

            // The first import added the bot, and the second finds it.
            FlowScriptImportResultDto again = await _service.ImportTextAsync(CALLER, new Dictionary<string, byte[]>(), Ct);

            again.Warnings.Select(x => x.Code).ShouldBe([nameof(DiagnosticCodeEnum.COMMENT_UNATTACHED)]);
            using AppDbContext db = _database.CreateDbContext();
            DiscordBot bot = db.DiscordBots.ShouldHaveSingleItem();
            (bot.Name, bot.WebhookUrl).ShouldBe(("Alerts", ""));
            db.FlowSteps.Where(x => x.RootId == flowId).OrderBy(x => x.OrderNumber).ToList()
                .Select(x => (x.SubFlowId, x.DiscordBotId)).ShouldBe([(checkoutId, null), (null, bot.Id)]);
        }

        // ================================================================
        // Exporting
        // ================================================================

        [Fact]
        public async Task An_export_writes_the_script_and_its_images_where_it_is_told_to()
        {
            int flowId = await ImportAsync(SHOP, ("login.png", TestPng.Of(1)), ("logo.png", TestPng.Of(2)));
            string folder = Path.Combine(_folder, "mine", "scripts");

            FlowScriptExportResultDto exported = await _service.ExportAsync(flowId, folder, Ct);

            (exported.ScriptPath, exported.TemplateFolderPath, exported.TemplateCount).ShouldBe((Path.Combine(folder, "Shop.sflw"), Path.Combine(folder, "Shop"), 2));
            exported.Script.ReplaceLineEndings("\n").ShouldBe(SHOP);
            File.ReadAllText(exported.ScriptPath).ShouldBe(SHOP);
            File.ReadAllBytes(Path.Combine(exported.TemplateFolderPath, "login.png")).ShouldBe(TestPng.Of(1));
            File.ReadAllBytes(Path.Combine(exported.TemplateFolderPath, "logo.png")).ShouldBe(TestPng.Of(2));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public async Task An_export_told_no_folder_goes_into_the_apps_own(string? folder)
        {
            int flowId = await ImportAsync(SHOP);

            FlowScriptExportResultDto exported = await _service.ExportAsync(flowId, folder, Ct);

            exported.ScriptPath.ShouldBe(Path.Combine(_folder, "Export", "Shop.sflw"));
            File.Exists(exported.ScriptPath).ShouldBeTrue();
        }

        [Theory]
        [InlineData("Shop: day 1", "Shop  day 1.sflw")]
        [InlineData("???", "flow.sflw")]
        [InlineData("con", "flow con.sflw")]
        public async Task The_file_is_named_after_the_flow_as_far_as_a_file_can_be(string name, string fileName)
        {
            int flowId = _database.SaveFlow(new Flow { Name = name });

            FlowScriptExportResultDto exported = await _service.ExportAsync(flowId, _folder, Ct);

            Path.GetFileName(exported.ScriptPath).ShouldBe(fileName);
            File.Exists(exported.ScriptPath).ShouldBeTrue();
        }

        [Fact]
        public async Task Only_the_images_that_are_here_are_written_and_counted()
        {
            int one = await ImportAsync(SHOP, ("logo.png", TestPng.Of(2)));
            FlowScriptExportResultDto withOne = await _service.ExportAsync(one, _folder, Ct);

            int none = await ImportAsync(SHOP);
            FlowScriptExportResultDto withNone = await _service.ExportAsync(none, Path.Combine(_folder, "none"), Ct);

            withOne.TemplateCount.ShouldBe(1);
            Directory.GetFiles(withOne.TemplateFolderPath).Select(Path.GetFileName).ShouldBe(["logo.png"]);
            (withNone.TemplateCount, withNone.TemplateFolderPath).ShouldBe((0, ""));
            Directory.GetDirectories(Path.Combine(_folder, "none")).ShouldBeEmpty();
        }

        // A script goes to files, to repositories and to models.
        [Fact]
        public async Task A_secrets_value_is_in_no_script()
        {
            int flowId = _database.SaveFlow(new Flow { Name = "Shop", FlowInputs = [new FlowInput { Name = "password", IsSecret = true, SecretValue = "hunter2" }] });

            FlowScriptExportResultDto exported = await _service.ExportAsync(flowId, _folder, Ct);

            exported.Script.ShouldContain("<[ password ]>      secret");
            exported.Script.ShouldNotContain("hunter2");
            (await _service.RenderAsync(flowId, Ct)).ShouldNotContain("hunter2");
            (await _service.LoadAsync(flowId, Ct)).Inputs.ShouldHaveSingleItem().SecretValue.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_render_is_the_exports_text_and_writes_nothing()
        {
            int flowId = await ImportAsync(SHOP, ("login.png", TestPng.Of(1)));

            (await RenderAsync(flowId)).ShouldBe(SHOP);

            Directory.EnumerateFileSystemEntries(_folder).ShouldBeEmpty();
        }

        // Each image once, whichever step it is reached from.
        [Fact]
        public async Task A_flow_is_loaded_with_its_images_and_the_names_of_what_it_calls()
        {
            int checkoutId = _database.SaveFlow(new Flow { Name = "Checkout", IsSubFlow = true });
            int shopId = await ImportAsync(SHOP, ("login.png", TestPng.Of(1)));
            FlowScriptSchema shop = await _service.LoadAsync(shopId, Ct);

            int callerId = await ImportAsync(CALLER.Replace("Shop", "Caller", StringComparison.Ordinal).Replace(SHOP_ID, OTHER_ID, StringComparison.Ordinal));
            FlowScriptSchema caller = await _service.LoadAsync(callerId, Ct);

            List<FlowTemplate> images = shop.Steps.SelectMany(x => x.FlowStepTemplates).Select(x => x.FlowTemplate).ToList();
            images.Count.ShouldBe(3);
            images.Distinct().Select(x => x.Name).ShouldBe(["login.png", "logo.png"], ignoreOrder: true);
            images.First(x => x.Name == "login.png").TemplateImage.ShouldBe(TestPng.Of(1));

            caller.SubFlows.ShouldHaveSingleItem().Value.Name.ShouldBe("Checkout");
            caller.SubFlows.Single().Key.SubFlowId.ShouldBe(checkoutId);
            caller.DiscordBots.ShouldHaveSingleItem().Value.Name.ShouldBe("Alerts");
        }

        [Fact]
        public async Task A_flow_that_is_not_there_cannot_be_exported_rendered_or_loaded()
        {
            const string MESSAGE = "There is no flow 99 to export.";

            (await Should.ThrowAsync<InvalidOperationException>(() => _service.ExportAsync(99, _folder, Ct))).Message.ShouldBe(MESSAGE);
            (await Should.ThrowAsync<InvalidOperationException>(() => _service.RenderAsync(99, Ct))).Message.ShouldBe(MESSAGE);
            (await Should.ThrowAsync<InvalidOperationException>(() => _service.LoadAsync(99, Ct))).Message.ShouldBe(MESSAGE);

            Directory.EnumerateFileSystemEntries(_folder).ShouldBeEmpty();
        }

        [Fact]
        public void The_scripts_in_a_folder_are_listed()
        {
            string path = Put(SHOP, ("login.png", TestPng.Of(1)));

            FlowScriptFileDto script = _service.ListScripts(_folder).ShouldHaveSingleItem();

            (script.Path, script.FileName, script.TemplateCount).ShouldBe((path, "Shop.sflw", 1));
        }

        // ================================================================
        // There and back
        // ================================================================

        // The rows as well as the text: a field nothing writes would be missing from both texts.
        [Fact]
        public async Task A_flow_exported_and_imported_over_itself_is_the_same_flow()
        {
            FlowScriptSchema sample = SampleFlow.Build();
            List<FlowTemplate> images = sample.Steps.SelectMany(x => x.FlowStepTemplates).Select(x => x.FlowTemplate).ToList();
            images[0].TemplateImage = TestPng.Of(1);
            images[1].TemplateImage = TestPng.Of(2);
            await _data.DiscordBot.LinkAsync(sample, Ct);
            int flowId = (await _data.Flow.ReplaceAsync(sample, Ct)).Data.FlowId;
            ScriptRows before = await ScriptRows.LoadAsync(_database, flowId);

            FlowScriptExportResultDto exported = await _service.ExportAsync(flowId, _folder, Ct);
            FlowScriptImportResultDto imported = await _service.ImportAsync(exported.ScriptPath, Ct);
            ScriptRows after = await ScriptRows.LoadAsync(_database, flowId);

            (imported.IsSuccess, imported.FlowId).ShouldBe((true, flowId));
            imported.Warnings.ShouldBeEmpty();
            (await _service.RenderAsync(flowId, Ct)).ShouldBe(exported.Script);

            // A cursor button left out of the text comes back as the left one, or as none for a drag.
            List<string> changed = ScriptRows.RowsThatChanged(before, after);
            changed.Where(x => !x.Contains("CursorButton", StringComparison.Ordinal)).ShouldBeEmpty();
        }

        [Fact]
        public void A_script_read_and_written_is_the_same_text()
        {
            FlowScriptSchema schema = _service.Read(SHOP);

            schema.Diagnostics.ShouldBeEmpty();
            _service.Write(schema).ReplaceLineEndings("\n").ShouldBe(SHOP);
        }

        [Fact]
        public void A_script_read_with_images_gives_each_template_its_own()
        {
            FlowScriptSchema schema = _service.Read(SHOP, new Dictionary<string, byte[]> { ["logo.png"] = TestPng.Of(2), ["other.png"] = TestPng.Of(3) });

            schema.Steps.SelectMany(x => x.FlowStepTemplates).Select(x => (x.FlowTemplate.Name, x.FlowTemplate.TemplateImage?.Last()))
                .ShouldBe([("login.png", null), ("logo.png", 2), ("login.png", null)]);
        }

        // ================================================================
        // The preview before an import
        // ================================================================

        [Fact]
        public async Task A_preview_of_a_new_flow_shows_what_is_in_the_file_and_saves_nothing()
        {
            string path = Put(SHOP, ("login.png", TestPng.Of(1)), ("logo.png", [0xFF, 0xD8, 0xFF, 0xE0]));

            FlowScriptPreviewDto preview = await _service.PreviewImportAsync(path, Ct);

            (preview.ScriptPath, preview.Script, preview.TemplateFolderPath).ShouldBe((path, SHOP, Path.Combine(_folder, "Shop")));
            preview.Errors.ShouldBeEmpty();
            preview.Warnings.ShouldBeEmpty();
            (preview.FlowName, preview.PublicId, preview.Description, preview.StepCount).ShouldBe(("Shop", Guid.Parse(SHOP_ID), "Buys one thing.", 3));
            preview.Inputs.Select(x => (x.Name, x.DefaultValue, x.IsSecret)).ShouldBe([("email", "ops@example.com", false), ("password", "", true)]);
            preview.TemplateNames.ShouldBe(["login.png", "logo.png"]);
            preview.MissingTemplates.ShouldBe(["logo.png"]);
            (preview.Target.FlowId, preview.Target.NameTaken, preview.ReplacedScript).ShouldBe((null, null, ""));
            Saved().ShouldBe((0, 0, 0));
        }

        [Fact]
        public async Task A_preview_of_a_flow_that_is_here_shows_what_it_would_replace()
        {
            int flowId = await ImportAsync(SHOP);
            _database.SaveExecution(new Execution { FlowId = flowId });
            string path = Put(SHOP.Replace("Flow:    Shop", "Flow:    Web shop", StringComparison.Ordinal));

            FlowScriptPreviewDto preview = await _service.PreviewImportAsync(path, Ct);

            preview.FlowName.ShouldBe("Web shop");
            (preview.Target.FlowId, preview.Target.FlowName, preview.Target.ExecutionCount, preview.Target.NameTaken).ShouldBe((flowId, "Shop", 1, null));
            preview.ReplacedScript.ReplaceLineEndings("\n").ShouldBe(SHOP);
            (await RenderAsync(flowId)).ShouldBe(SHOP);
        }

        [Fact]
        public async Task A_preview_says_when_another_flow_has_the_name()
        {
            _database.SaveFlow(new Flow { Name = "SHOP" });

            FlowScriptPreviewDto preview = await _service.PreviewImportAsync(Put(SHOP), Ct);

            preview.Target.FlowId.ShouldBeNull();
            preview.Target.NameTaken.ShouldNotBeNull().ShouldStartWith("""Another flow is already called "SHOP".""");
        }

        // What the import would warn of, before it is done.
        [Fact]
        public async Task A_preview_warns_of_what_the_import_then_warns_of()
        {
            string path = Put(CALLER);

            FlowScriptPreviewDto preview = await _service.PreviewImportAsync(path, Ct);
            Saved().ShouldBe((0, 0, 0));
            FlowScriptImportResultDto imported = await _service.ImportAsync(path, Ct);

            preview.Warnings.Count.ShouldBe(3);
            preview.Warnings.ShouldBeEquivalentTo(imported.Warnings);
        }

        [Fact]
        public async Task A_preview_of_a_script_with_mistakes_says_where_they_are()
        {
            int flowId = await ImportAsync(SHOP);
            string typo = SHOP.Replace("  Click\n", "  Clikc\n", StringComparison.Ordinal);

            FlowScriptPreviewDto preview = await _service.PreviewImportAsync(Put(typo), Ct);

            preview.Errors.Select(x => (x.Line, x.Column, x.Message)).ShouldBe([(20, 3, """Unexpected "Clikc".""")]);
            preview.Script.ShouldBe(typo);
            preview.Target.FlowId.ShouldBe(flowId);
        }

        // Its Id alone would show a flow it cannot replace.
        [Fact]
        public async Task A_preview_of_a_file_that_names_no_flow_meets_none()
        {
            await ImportAsync(SHOP);

            FlowScriptPreviewDto preview = await _service.PreviewImportAsync(Put($"Id: {SHOP_ID}\nSteps:\nWait 800ms"), Ct);

            preview.Errors.Select(x => x.Code).ShouldBe([nameof(DiagnosticCodeEnum.FLOW_LINE_MISSING)]);
            (preview.StepCount, preview.Target.FlowId, preview.ReplacedScript).ShouldBe((1, null, ""));
        }

        [Fact]
        public async Task A_file_that_is_not_there_is_the_one_error()
        {
            string path = Path.Combine(_folder, "gone.sflw");

            FlowScriptPreviewDto preview = await _service.PreviewImportAsync(path, Ct);
            FlowScriptImportResultDto imported = await _service.ImportAsync(path, Ct);

            FlowScriptErrorDto error = imported.Errors.ShouldHaveSingleItem();
            (error.Code, error.Severity, error.Line, error.Column).ShouldBe((nameof(DiagnosticCodeEnum.FILE_MISSING), nameof(DiagnosticSeverityEnum.ERROR), 1, 1));
            error.Message.ShouldBe($"There is no file at {path}.");
            imported.IsSuccess.ShouldBeFalse();
            preview.Errors.ShouldBeEquivalentTo(imported.Errors);
            preview.ScriptPath.ShouldBe(path);
        }

        [Fact]
        public async Task Cancelled_it_reads_writes_and_saves_nothing()
        {
            int flowId = await ImportAsync(SHOP);
            string changed = SHOP.Replace("Find login", "Find the button", StringComparison.Ordinal);
            string path = Put(changed);
            string folder = Path.Combine(_folder, "out");
            CancellationToken cancelled = new CancellationToken(canceled: true);

            await Should.ThrowAsync<OperationCanceledException>(() => _service.ImportAsync(path, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _service.ImportTextAsync(changed, new Dictionary<string, byte[]>(), cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _service.PreviewImportAsync(path, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _service.ExportAsync(flowId, folder, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _service.RenderAsync(flowId, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => _service.LoadAsync(flowId, cancelled));

            Directory.Exists(folder).ShouldBeFalse();
            (await RenderAsync(flowId)).ShouldBe(SHOP);
        }

        // ================================================================
        // The line a step's form shows
        // ================================================================

        private async Task<FlowStepScriptLineDto> LineOfAsync(FlowStep step)
        {
            return await _service.PreviewStepLineAsync(step, Ct);
        }

        // The form knows them by id, and the line names them.
        [Fact]
        public async Task A_steps_line_names_everything_it_points_at()
        {
            FlowArea browser = new FlowArea { Name = "Browser" };
            FlowPoint menu = new FlowPoint { Name = "Menu" };
            FlowPoint cart = new FlowPoint { Name = "Cart" };
            FlowStep find = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find the box" };
            FlowStep total = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_TEXT, Name = "Read the total" };
            _database.SaveFlow(new Flow { Name = "Shop", FlowAreas = [browser], FlowPoints = [menu, cart] }, find, total);
            Flow checkout = new Flow { Name = "Checkout", PublicId = Guid.Parse(OTHER_ID), IsSubFlow = true };
            _database.SaveFlow(checkout);
            DiscordBot alerts = new DiscordBot { Name = "Alerts" };
            using (AppDbContext db = _database.CreateDbContext())
            {
                db.DiscordBots.Add(alerts);
                db.SaveChanges();
            }

            FlowStepScriptLineDto search = await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find login", FlowAreaId = browser.Id });
            FlowStepScriptLineDto points = await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, FlowPointId = menu.Id, FlowPointEndId = cart.Id });
            FlowStepScriptLineDto matches = await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, FlowStepReferenceId = find.Id, FlowStepReferenceEndId = total.Id });
            FlowStepScriptLineDto subFlow = await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlowId = checkout.Id });
            FlowStepScriptLineDto notify = await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "done", DiscordBotId = alerts.Id });

            search.ShouldBeEquivalentTo(new FlowStepScriptLineDto { Script = "Find Image      <[ Find login ]>   in <[ Browser ]>", Name = "Find login", AreaName = "Browser" });
            points.ShouldBeEquivalentTo(new FlowStepScriptLineDto { Script = "Drag            at point <[ Menu ]> to point <[ Cart ]>", Name = "Drag", PointName = "Menu", PointEndName = "Cart" });
            matches.ShouldBeEquivalentTo(new FlowStepScriptLineDto { Script = "Drag            at <[ Find the box ]> to <[ Read the total ]>", Name = "Drag", ReferenceName = "Find the box", ReferenceEndName = "Read the total" });
            subFlow.ShouldBeEquivalentTo(new FlowStepScriptLineDto { Script = $"Sub Flow        <[ Pay ]>   <[ Checkout ]>   id <[ {OTHER_ID} ]>", Name = "Pay", SubFlowName = "Checkout" });
            notify.ShouldBeEquivalentTo(new FlowStepScriptLineDto { Script = "Notify          <[ done ]>   through <[ Alerts ]>", Name = "Notify" });
        }

        // Picked in the form and deleted since.
        [Fact]
        public async Task What_is_no_longer_there_has_no_name()
        {
            FlowStepScriptLineDto drag = await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.CURSOR_DRAG, FlowAreaId = 9, FlowPointId = 9, FlowPointEndId = 9 });
            FlowStepScriptLineDto subFlow = await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.SUB_FLOW, Name = "Pay", SubFlowId = 9 });
            FlowStepScriptLineDto notify = await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.NOTIFY, Message = "done", DiscordBotId = 9 });

            drag.ShouldBeEquivalentTo(new FlowStepScriptLineDto { Script = "Drag            at <[  ]> to <[  ]>", Name = "Drag" });
            subFlow.ShouldBeEquivalentTo(new FlowStepScriptLineDto { Script = "Sub Flow        <[ Pay ]>   <[  ]>", Name = "Pay" });
            notify.ShouldBeEquivalentTo(new FlowStepScriptLineDto { Script = "Notify          <[ done ]>", Name = "Notify" });
        }

        // The name it had before the change its form shows is not the one it will get.
        [Fact]
        public async Task A_step_named_by_its_settings_shows_the_name_they_give_and_any_other_its_own()
        {
            (await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait 1s", WaitForMilliseconds = 800 })).Name.ShouldBe("Wait 800ms");
            (await LineOfAsync(new FlowStep { FlowStepType = FlowStepTypeEnum.LOOP, Name = "Retry" })).Name.ShouldBe("Retry");
        }

        [Fact]
        public async Task A_steps_comment_stands_above_its_line_and_a_disabled_one_says_so()
        {
            FlowStep wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, WaitForMilliseconds = 800, IsDisabled = true, CodeComment = "Until the cart\nhas slid in." };
            FlowStep failure = new FlowStep { FlowStepType = FlowStepTypeEnum.FAILURE, Name = "Failure", CodeComment = "Behind the menu." };

            (await LineOfAsync(wait)).Script.ReplaceLineEndings("\n").ShouldBe("# Until the cart\n# has slid in.\nDisabled Wait            800ms");
            (await LineOfAsync(failure)).Script.ReplaceLineEndings("\n").ShouldBe("# Behind the menu.\nFailure:");
        }
    }
}
