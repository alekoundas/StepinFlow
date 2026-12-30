using System.Text;

using Business.FlowScript.Files;
using Business.FlowScript.Models;
using Core.Models.Database;
using Core.Models.Dtos.FlowScript;
using static Tests.Shared.TestToken;

namespace Business.Tests.FlowScript.Files
{
    /// <summary>
    /// A script and its images in a real folder.
    /// </summary>
    public sealed class ScriptFilesTests : IDisposable
    {
        private static readonly DateTime LongAgo = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-files-").FullName;
        private readonly string _script;
        private readonly string _images;

        public ScriptFilesTests()
        {
            _script = Path.Combine(_folder, "Shop.sflw");
            _images = Path.Combine(_folder, "Shop");
        }

        public void Dispose()
        {
            Directory.Delete(_folder, recursive: true);
        }

        private static FlowTemplate Picture(string name, byte number)
        {
            return new FlowTemplate { Name = name, TemplateImage = TestPng.Of(number) };
        }

        // Every file under the folder, as its path from there.
        private List<string> Files()
        {
            return Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories)
                .Select(x => Path.GetRelativePath(_folder, x).Replace('\\', '/'))
                .Order(StringComparer.Ordinal)
                .ToList();
        }

        private void Put(string path, byte[] bytes)
        {
            string full = Path.Combine(_folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, bytes);
        }

        // ================================================================
        // Reading
        // ================================================================

        [Fact]
        public async Task A_script_is_read_with_the_images_in_the_folder_of_its_name()
        {
            Put("Shop.sflw", [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("Flow: Κατάστημα\r\n")]);
            Put("Shop/login.png", TestPng.Of(1));
            Put("Shop/Logo.PNG", TestPng.Of(2));
            Put("Other/cart.png", TestPng.Of(3));

            FlowScriptFile file = await ScriptFiles.ReadAsync(_script, Ct);

            (file.Script, file.TemplateFolderPath).ShouldBe(("Flow: Κατάστημα\r\n", _images));
            file.Templates.Keys.ShouldBe(["login.png", "Logo.PNG"], ignoreOrder: true);
            file.Templates["login.png"].ShouldBe(TestPng.Of(1));
        }

        // As Windows and macOS find a file.
        [Fact]
        public async Task An_image_is_found_by_its_name_in_any_case()
        {
            Put("Shop.sflw", []);
            Put("Shop/Logo.PNG", TestPng.Of(2));

            (await ScriptFiles.ReadAsync(_script, Ct)).Templates["logo.png"].ShouldBe(TestPng.Of(2));
        }

        // By its bytes as well as its name: a JPEG renamed is still one.
        [Fact]
        public async Task Only_a_png_is_an_image()
        {
            Put("Shop.sflw", []);
            Put("Shop/renamed.png", [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0]);
            Put("Shop/cut short.png", TestPng.Of(1)[..7]);
            Put("Shop/empty.png", []);
            Put("Shop/photo.jpg", TestPng.Of(1));
            Put("Shop/deeper/login.png", TestPng.Of(1));

            (await ScriptFiles.ReadAsync(_script, Ct)).Templates.ShouldBeEmpty();
        }

        [Fact]
        public async Task A_script_without_a_folder_has_no_images_and_still_says_where_they_would_be()
        {
            Put("Shop.sflw", []);

            FlowScriptFile file = await ScriptFiles.ReadAsync(_script, Ct);

            file.Templates.ShouldBeEmpty();
            file.TemplateFolderPath.ShouldBe(_images);
        }

        // ================================================================
        // Writing
        // ================================================================

        // The same bytes on every system, so git shows no change between two of them.
        [Fact]
        public async Task A_script_is_written_in_utf8_with_one_kind_of_line_ending_and_its_images_beside_it()
        {
            string script = Path.Combine(_folder, "new", "deeper", "Shop.sflw");

            int count = await ScriptFiles.WriteAsync(script, "Flow: Κατάστημα\r\nSteps:\n", [Picture("login.png", 1), Picture("Logo.png", 2)], Ct);

            count.ShouldBe(2);
            Files().ShouldBe(["new/deeper/Shop.sflw", "new/deeper/Shop/Logo.png", "new/deeper/Shop/login.png"]);
            File.ReadAllBytes(script).ShouldBe(Encoding.UTF8.GetBytes("Flow: Κατάστημα\nSteps:\n"));
            File.ReadAllBytes(Path.Combine(_folder, "new", "deeper", "Shop", "login.png")).ShouldBe(TestPng.Of(1));
        }

        [Fact]
        public async Task A_script_without_images_has_no_folder()
        {
            (await ScriptFiles.WriteAsync(_script, "Flow: Shop", [], Ct)).ShouldBe(0);

            Files().ShouldBe(["Shop.sflw"]);
            Directory.Exists(_images).ShouldBeFalse();
        }

        // Git looks at a file whose time has changed.
        [Fact]
        public async Task Only_what_changed_is_written_again()
        {
            await ScriptFiles.WriteAsync(_script, "Flow: Shop\nWait 1ms", [Picture("login.png", 1), Picture("Logo.png", 2)], Ct);
            foreach (string name in Files())
                File.SetLastWriteTimeUtc(Path.Combine(_folder, name), LongAgo);

            await ScriptFiles.WriteAsync(_script, "Flow: Shop\r\nWait 1ms", [Picture("login.png", 1), Picture("Logo.png", 3)], Ct);

            File.GetLastWriteTimeUtc(_script).ShouldBe(LongAgo);
            File.GetLastWriteTimeUtc(Path.Combine(_images, "login.png")).ShouldBe(LongAgo);
            File.ReadAllBytes(Path.Combine(_images, "Logo.png")).ShouldBe(TestPng.Of(3));

            await ScriptFiles.WriteAsync(_script, "Flow: Shop\nWait 2ms", [Picture("login.png", 1), Picture("Logo.png", 3)], Ct);

            File.ReadAllText(_script).ShouldBe("Flow: Shop\nWait 2ms");
        }

        // A template that came without its image is still the flow's: a file put there by hand is then
        // the only copy.
        [Fact]
        public async Task Images_the_flow_no_longer_has_are_removed_and_nothing_else_is()
        {
            foreach (string name in new[] { "Shop/login.png", "Shop/gone.png", "Shop/Gone too.PNG", "Shop/By Hand.png", "Shop/README.md", "Shop/deeper/old.png", "old.png" })
                Put(name, TestPng.Of(9));

            int count = await ScriptFiles.WriteAsync(_script, "Flow: Shop", [Picture("login.png", 1), new FlowTemplate { Name = "by hand.png" }], Ct);

            count.ShouldBe(1);
            Files().ShouldBe(["Shop.sflw", "Shop/By Hand.png", "Shop/README.md", "Shop/deeper/old.png", "Shop/login.png", "old.png"]);
        }

        [Fact]
        public async Task A_folder_left_with_nothing_in_it_goes_with_its_last_image()
        {
            Put("Shop/gone.png", TestPng.Of(1));

            await ScriptFiles.WriteAsync(_script, "Flow: Shop", [], Ct);

            Directory.Exists(_images).ShouldBeFalse();
        }

        [Fact]
        public async Task Cancelled_it_neither_reads_nor_writes()
        {
            Put("Shop.sflw", [1]);
            CancellationToken cancelled = new CancellationToken(canceled: true);

            await Should.ThrowAsync<OperationCanceledException>(() => ScriptFiles.ReadAsync(_script, cancelled));
            await Should.ThrowAsync<OperationCanceledException>(() => ScriptFiles.WriteAsync(_script, "Flow: Shop", [Picture("login.png", 1)], cancelled));

            File.ReadAllBytes(_script).ShouldBe([1]);
        }

        // ================================================================
        // The scripts in a folder
        // ================================================================

        [Fact]
        public void A_folders_scripts_are_listed_newest_first_with_how_many_images_each_has()
        {
            Put("Old.sflw", []);
            Put("Shop.sflw", []);
            Put("Shop/login.png", TestPng.Of(1));
            Put("Shop/Logo.PNG", TestPng.Of(1));
            Put("Shop/README.md", []);
            Put("Notes.txt", []);
            Put("deeper/Hidden.sflw", []);
            File.SetLastWriteTimeUtc(Path.Combine(_folder, "Old.sflw"), LongAgo);
            File.SetLastWriteTimeUtc(_script, LongAgo.AddDays(1));

            List<FlowScriptFileDto> scripts = ScriptFiles.List(_folder);

            scripts.Select(x => (x.Path, x.FileName, x.TemplateCount)).ShouldBe([(_script, "Shop.sflw", 2), (Path.Combine(_folder, "Old.sflw"), "Old.sflw", 0)]);
            scripts[0].ModifiedAt.ToUniversalTime().ShouldBe(LongAgo.AddDays(1));
        }

        [Fact]
        public void A_folder_that_is_not_there_has_no_scripts()
        {
            ScriptFiles.List(Path.Combine(_folder, "nowhere")).ShouldBeEmpty();
        }

        [Fact]
        public void The_images_folder_has_the_scripts_name_up_to_its_last_dot()
        {
            ScriptFiles.TemplateFolderOf(Path.Combine(_folder, "Shop v1.2.sflw")).ShouldBe(Path.Combine(_folder, "Shop v1.2"));
            ScriptFiles.TemplateFolderOf("Shop.sflw").ShouldBe("Shop");
        }
    }
}
