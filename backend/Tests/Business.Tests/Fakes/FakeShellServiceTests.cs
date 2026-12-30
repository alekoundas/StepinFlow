using Core.Ports;
using Tests.Shared.Fakes;
using Tests.Shared.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The shell the other tests are given is cancelled as each system's is.</summary>
    public sealed class FakeShellServiceTests : BaseShellServiceTests
    {
        protected override IShellService Shell { get; } = new FakeShellService { NeverExits = true };

        protected override string LongCommand
        {
            get { return "wait for a minute"; }
        }
    }
}
