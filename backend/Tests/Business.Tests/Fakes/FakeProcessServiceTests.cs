using Core.Ports;
using Tests.Shared.Fakes;
using Tests.Shared.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The programs the other tests are given do what those of each system do.</summary>
    public sealed class FakeProcessServiceTests : BaseProcessServiceTests
    {
        private readonly FakeProcessService _processes = new FakeProcessService();

        public FakeProcessServiceTests()
        {
            _processes.MissingPrograms.Add(NoSuchProgram);
        }

        protected override IProcessService Processes
        {
            get { return _processes; }
        }

        protected override string NoSuchProgram
        {
            get { return @"C:\Programs\no-such-program.exe"; }
        }

        protected override string Install(string name)
        {
            return $@"C:\Programs\{name}.exe";
        }

        protected override int Start(string program)
        {
            int processId = _processes.Running.Count + 1;
            _processes.Running[processId] = program;
            return processId;
        }
    }
}
