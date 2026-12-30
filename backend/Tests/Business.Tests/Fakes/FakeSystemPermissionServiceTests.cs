using Core.Ports;
using Tests.Shared.Fakes;
using Tests.Shared.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The permissions the other tests are given are requested and stopped as those of each system are.</summary>
    public sealed class FakeSystemPermissionServiceTests : BaseSystemPermissionServiceTests
    {
        protected override Task<ISystemPermissionService> OpenAsync()
        {
            return Task.FromResult<ISystemPermissionService>(new FakeSystemPermissionService());
        }
    }
}
