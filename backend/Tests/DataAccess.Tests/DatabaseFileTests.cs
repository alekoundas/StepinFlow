using Microsoft.Extensions.DependencyInjection;

namespace DataAccess.Tests
{
    /// <summary>The file every launch opens: made once, and never again over what is in it.</summary>
    public sealed class DatabaseFileTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("sflw-launch-").FullName;
        private readonly string _file;

        public DatabaseFileTests()
        {
            _file = Path.Combine(_folder, "StepinFlowSQLite.db");
        }

        public void Dispose()
        {
            Directory.Delete(_folder, recursive: true);
        }

        [Fact]
        public void The_first_launch_makes_it()
        {
            AppDbContextInitialize.AddCustomDbContextFactory(new ServiceCollection(), _file);

            File.ReadAllBytes(_file).ShouldBeEmpty();
        }

        [Fact]
        public void A_later_launch_leaves_it_as_it_is()
        {
            AppDbContextInitialize.AddCustomDbContextFactory(new ServiceCollection(), _file);
            File.WriteAllBytes(_file, [1, 2, 3]);

            AppDbContextInitialize.AddCustomDbContextFactory(new ServiceCollection(), _file);

            File.ReadAllBytes(_file).ShouldBe([1, 2, 3]);
        }
    }
}
