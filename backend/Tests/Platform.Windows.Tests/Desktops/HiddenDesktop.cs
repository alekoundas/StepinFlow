using System.Reflection;
using System.Runtime.ExceptionServices;
using Platform.Windows.Native;
using Platform.Windows.Tests.Native;

namespace Platform.Windows.Tests.Desktops
{
    /// <summary>
    /// A desktop of the test's own, beside the person's, which no monitor shows. Its windows cover nothing
    /// and take no keys, and only a thread put on it finds them.
    /// Nothing there is ever in front, the cursor is not on it, and there is no picture of it to take.
    /// </summary>
    public sealed class HiddenDesktop : IDisposable
    {
        private readonly IntPtr _desktop = NativeDesktop.Create("sflw-" + Guid.NewGuid().ToString("N"));

        // Each window of Windows Forms uses UI Automation too, and a program's first question to it
        // fails while another thread does.
        static HiddenDesktop()
        {
            _ = NativeUiAutomation.Automation?.ControlViewWalker;
        }

        // Win32 reports physical pixels only to a per-monitor aware process, as the app is.
        public HiddenDesktop()
        {
            // As a service, which has no screen for a window to be anywhere on.
            Assert.SkipUnless(Environment.UserInteractive && _desktop != IntPtr.Zero, "No one can be at the screen of this session.");
            NativeScreenMetrics.EnablePerMonitorDpiAwareness();
        }

        public void Dispose()
        {
            NativeDesktop.Close(_desktop);
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Opens a window there, and returns once it shows.</summary>
        public HiddenWindow Open(Func<HiddenForm> make)
        {
            return new HiddenWindow(this, make);
        }

        /// <summary>The service as asked from there: each call to it is made on a thread put on this desktop.</summary>
        public T Reach<T>(T service) where T : class
        {
            T reached = DispatchProxy.Create<T, ReachedService>();
            ReachedService proxy = (ReachedService)(object)reached;
            proxy.Desktop = this;
            proxy.Service = service;

            return reached;
        }

        /// <summary>Asks on a thread of its own, put on this desktop.</summary>
        public T Ask<T>(Func<T> question)
        {
            T? answer = default;
            ExceptionDispatchInfo? failed = null;

            Thread thread = new Thread(() =>
            {
                try
                {
                    Enter();
                    answer = question();
                }
                catch (Exception ex)
                {
                    failed = ExceptionDispatchInfo.Capture(ex);
                }
            });

            thread.Start();
            thread.Join();
            failed?.Throw();

            return answer!;
        }

        /// <summary>Puts the calling thread there, or throws: what it opened next would show on the person's.</summary>
        public void Enter()
        {
            if (!NativeDesktop.Enter(_desktop))
                throw new InvalidOperationException("The thread could not be put on the hidden desktop.");
        }
    }
}
