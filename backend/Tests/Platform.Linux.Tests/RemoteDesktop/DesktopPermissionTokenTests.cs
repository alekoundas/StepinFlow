using Core.Paths;
using Platform.Linux.RemoteDesktop;
using System.Runtime.Versioning;

namespace Platform.Linux.Tests.RemoteDesktop
{
    /// <summary>The desktop's answer, kept from one launch to the next. Each launch reads it anew.</summary>
    public sealed class DesktopPermissionTokenTests : IDisposable
    {
        private readonly PathService _paths = new PathService(Directory.CreateTempSubdirectory("stepinflow-token-").FullName);
        private readonly string _file;

        public DesktopPermissionTokenTests()
        {
            _file = Path.Combine(_paths.GetAppDataPath(), "remote-desktop-token");
        }

        public void Dispose()
        {
            Directory.Delete(_paths.GetAppDataPath(), recursive: true);
        }

        private DesktopPermissionToken Token()
        {
            return new DesktopPermissionToken(_paths);
        }

        [Fact]
        public void Before_the_first_answer_there_is_none()
        {
            Token().Read().ShouldBeEmpty();
        }

        [Fact]
        public void The_newest_is_the_one_kept()
        {
            Token().Save("the first");
            Token().Save("the second");

            Token().Read().ShouldBe("the second");
        }

        // Or an update would have the desktop ask again.
        [Fact]
        public void One_that_the_last_version_saved_is_found()
        {
            File.WriteAllText(_file, "kept\n");

            Token().Read().ShouldBe("kept");
        }

        [Fact]
        public void An_empty_one_leaves_no_file()
        {
            Token().Save("a token");

            Token().Save(string.Empty);

            Token().Read().ShouldBeEmpty();
            File.Exists(_file).ShouldBeFalse();
        }

        // The desktop asks again then, which is no reason to fail.
        [Fact]
        public void A_file_that_cannot_be_opened_is_none_and_stays_as_it_is()
        {
            Token().Save("a token");

            using (new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Token().Read().ShouldBeEmpty();
                Should.NotThrow(() => Token().Save("another"));
            }

            Token().Read().ShouldBe("a token");
        }

        // As one that StepinFlow left there while it was started as root.
        [Fact]
        [UnsupportedOSPlatform("windows")]
        public void So_is_one_the_person_may_not_read()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "Only where a file can be kept from the tests, as on Linux.");
            Token().Save("a token");

            File.SetUnixFileMode(_file, UnixFileMode.None);
            Token().Read().ShouldBeEmpty();
            Should.NotThrow(() => Token().Save("another"));

            File.SetUnixFileMode(_file, UnixFileMode.UserRead);
            Token().Read().ShouldBe("a token");
        }
    }
}
