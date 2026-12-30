using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using Platform.Linux.Shell;
using Platform.Linux.SystemPermission;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Platform.Linux.Tests.SystemPermission
{
    /// <summary>
    /// Input monitoring's row on Home's card, with <see cref="FakePkexec"/> where pkexec stands. No rule reaches
    /// udev, so the keyboard stays closed and the row off.
    /// </summary>
    [Collection(NonParallelCollection.NAME)]
    public sealed class InputPermissionTests : IDisposable
    {
        private const string RULE_FILE = "70-stepinflow-input.rules";

        // Its arguments are /bin/sh, -c, the script, sh and the rule. The script writes into its own folder.
        private const string EXECUTES_IT_HERE = """
            here=${0%/*}
            script=$(printf '%s' "$3" | /bin/sed "s#/etc/udev/rules.d#$here#")
            case "$script" in */etc/*) exit 99 ;; esac
            exec /bin/sh -c "$script" sh "$5"
            """;

        private static readonly TimeSpan LONG_ENOUGH = TimeSpan.FromSeconds(10);

        private readonly TestEnvironment _environment = new TestEnvironment();
        private readonly FakeInputListenerPlatform _listener = new FakeInputListenerPlatform();
        private int _timesSaid;

        public InputPermissionTests()
        {
            Assert.SkipUnless(OperatingSystem.IsLinux(), "Executes a stand-in for pkexec, as on Linux.");
            Assert.SkipWhen(InputDevices.KeyboardOpens(), "Only where the keyboard does not open, as before StepinFlow's rule.");

            _environment.SetDesktop("wayland", "KDE");
        }

        public void Dispose()
        {
            _environment.Dispose();
        }

        [Fact]
        public void A_request_has_udev_open_the_keyboard_the_mouse_and_the_touchpad()
        {
            using FakePkexec pkexec = new FakePkexec(_environment, EXECUTES_IT_HERE);
            pkexec.AddProgram("udevadm", "echo \"$*\" >> \"${0%/*}/udevadm.txt\"");
            InputPermission permission = Permission();

            permission.Request().ShouldBeTrue();
            Settled(permission).Message.ShouldBe("The rule is in place, but the keyboard does not open yet. Signing out and back in applies it.");

            string rule = File.ReadAllText(Path.Combine(pkexec.Folder, RULE_FILE));
            foreach (string kind in new[] { "KEY", "MOUSE", "TOUCHPAD" })
                rule.ShouldContain($"SUBSYSTEM==\"input\", KERNEL==\"event*\", ENV{{ID_INPUT_{kind}}}==\"1\", TAG+=\"uaccess\"\n", Case.Sensitive);

            File.ReadAllLines(Path.Combine(pkexec.Folder, "udevadm.txt")).ShouldBe(["control --reload", "trigger --subsystem-match=input --action=change", "settle --timeout=10"]);
        }

        [Fact]
        public async Task The_rule_is_written_as_udev_reads_it()
        {
            ShellOutput help = await new ShellService().ExecuteAsync("udevadm verify --help", string.Empty, Ct);
            Assert.SkipUnless(help.ExitCode == 0, "Only where udevadm checks rules, as from systemd 254.");

            using FakePkexec pkexec = new FakePkexec(_environment, EXECUTES_IT_HERE);
            InputPermission permission = Permission();
            permission.Request();
            Settled(permission);

            ShellOutput check = await new ShellService().ExecuteAsync($"/usr/bin/udevadm verify --resolve-names=never '{pkexec.Folder}/{RULE_FILE}'", string.Empty, Ct);
            check.ExitCode.ShouldBe(0, check.StandardOutput + check.StandardError);
        }

        [Fact]
        public void A_request_waits_for_the_password()
        {
            using FakePkexec pkexec = new FakePkexec(_environment, "while [ ! -e \"${0%/*}/closed\" ]; do /bin/sleep 0.02; done; exit 126");
            InputPermission permission = Permission();

            permission.Request().ShouldBeTrue();
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.WAITING);
            permission.Request().ShouldBeFalse();
            permission.Stop().ShouldBeFalse();

            File.WriteAllText(Path.Combine(pkexec.Folder, "closed"), string.Empty);
            Settled(permission).Message.ShouldBe("The password dialog was closed, so nothing changed.");
            SpinWait.SpinUntil(() => _timesSaid == 2, LONG_ENOUGH).ShouldBeTrue();

            permission.Request().ShouldBeTrue();
            Settled(permission);
        }

        [Fact]
        public void While_it_is_off_nothing_is_listened_to_and_nothing_can_be_stopped()
        {
            InputPermission permission = Permission();

            permission.GetStatus().State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
            permission.GetStatus().Message.ShouldBeEmpty();
            permission.Stop().ShouldBeFalse();
            permission.ListenIfGranted();
            permission.StopListening();

            _listener.TimesHooked.ShouldBe(0);
            _timesSaid.ShouldBe(0);
        }

        [Fact]
        public void Where_it_is_unsupported_it_says_why_and_asks_for_no_password()
        {
            _environment.SetDesktop("x11", "KDE");
            InputPermission permission = Permission();

            permission.GetStatus().State.ShouldBe(PermissionStateEnum.UNSUPPORTED);
            permission.GetStatus().Message.ShouldContain("this session is x11");
            permission.Request().ShouldBeFalse();
            _timesSaid.ShouldBe(0);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private InputPermission Permission()
        {
            return new InputPermission(_listener, () => _timesSaid++);
        }

        // Once the password dialog is answered, whatever the answer.
        private static PermissionStatusDto Settled(InputPermission permission)
        {
            SpinWait.SpinUntil(() => permission.GetStatus().State != PermissionStateEnum.WAITING, LONG_ENOUGH).ShouldBeTrue();
            permission.GetStatus().State.ShouldBe(PermissionStateEnum.NOT_GRANTED);
            return permission.GetStatus();
        }
    }
}
