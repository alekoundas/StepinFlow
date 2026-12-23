using Core.Enums;
using Core.Models.Dtos;
using Platform.Linux.SystemPermission;

namespace Platform.Linux.Tests.SystemPermission
{
    public sealed class PermissionStateTests
    {
        private readonly List<string> _told = new List<string>();

        [Theory]
        [InlineData("", false, PermissionStateEnum.NOT_GRANTED)]
        [InlineData("", true, PermissionStateEnum.GRANTED)]
        [InlineData("Not on this desktop.", false, PermissionStateEnum.UNSUPPORTED)]
        public void It_starts_where_it_stands_and_tells_nobody(string unsupportedReason, bool isGranted, PermissionStateEnum expected)
        {
            PermissionState state = Create(unsupportedReason, isGranted);

            state.Get().State.ShouldBe(expected);
            state.Get().Message.ShouldBe(unsupportedReason);
            _told.ShouldBeEmpty();
        }

        [Fact]
        public void Each_change_is_told_once_it_is_made()
        {
            PermissionState state = Create(string.Empty, isGranted: false);

            state.Change(PermissionStateEnum.NOT_GRANTED, PermissionStateEnum.WAITING, string.Empty).ShouldBeTrue();
            state.Set(PermissionStateEnum.NOT_GRANTED, "The dialog was closed.");

            _told.ShouldBe(["WAITING ", "NOT_GRANTED The dialog was closed."]);
        }

        [Fact]
        public void Set_to_what_it_is_tells_nobody()
        {
            PermissionState state = Create(string.Empty, isGranted: true);

            state.Set(PermissionStateEnum.GRANTED, string.Empty);

            _told.ShouldBeEmpty();
        }

        [Fact]
        public void A_change_from_where_it_is_not_does_nothing()
        {
            PermissionState state = Create(string.Empty, isGranted: true);

            state.Change(PermissionStateEnum.NOT_GRANTED, PermissionStateEnum.WAITING, "Asked twice.").ShouldBeFalse();

            state.Get().State.ShouldBe(PermissionStateEnum.GRANTED);
            state.Get().Message.ShouldBeEmpty();
            _told.ShouldBeEmpty();
        }

        // Two presses of Request at once show one dialog.
        [Fact]
        public void Of_many_changes_from_the_same_state_at_once_one_goes_through()
        {
            PermissionState state = new PermissionState(string.Empty, isGranted: false, () => { });
            int changed = 0;

            Parallel.For(0, 200, (int _) =>
            {
                if (state.Change(PermissionStateEnum.NOT_GRANTED, PermissionStateEnum.WAITING, string.Empty))
                    Interlocked.Increment(ref changed);
            });

            changed.ShouldBe(1);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Writes down what Home's card would read each time it is told.
        private PermissionState Create(string unsupportedReason, bool isGranted)
        {
            PermissionState? state = null;
            state = new PermissionState(unsupportedReason, isGranted, () =>
            {
                PermissionStatusDto status = state!.Get();
                _told.Add(status.State + " " + status.Message);
            });

            return state;
        }
    }
}
