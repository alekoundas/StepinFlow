using System.Windows.Forms;
using Core.Models.Business;
using Platform.Windows.Tests.Native;

namespace Platform.Windows.Tests.Desktops
{
    /// <summary>A window on the hidden desktop, on a thread of its own that answers for it as a program does.</summary>
    public sealed class HiddenWindow : IDisposable
    {
        private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(30);

        private readonly ManualResetEventSlim _isShown = new ManualResetEventSlim();
        private readonly Thread _thread;
        private HiddenForm? _form;
        private uint _threadId;
        private Exception? _failed;

        public HiddenWindow(HiddenDesktop desktop, Func<HiddenForm> make)
        {
            _thread = new Thread(() => Show(desktop, make)) { IsBackground = true };
            _thread.Start();

            _isShown.Wait(PATIENCE).ShouldBeTrue("The window did not open.");
            if (_failed != null)
                throw new InvalidOperationException("The window did not open.", _failed);

            Handle = new WindowHandle(Ask(() => _form!.Handle));
        }

        public WindowHandle Handle { get; }

        /// <summary>Closes it whatever it answers to being asked, and waits until it has gone.</summary>
        public void Dispose()
        {
            NativeDesktop.EndMessageLoop(_threadId);
            _thread.Join(PATIENCE).ShouldBeTrue("The window did not close.");
            _isShown.Dispose();
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>Asks on the window's own thread, where its controls may be touched.</summary>
        public T Ask<T>(Func<T> question)
        {
            return _form!.Invoke(question);
        }


        // ================================================================
        // Private methods
        // ================================================================

        private void Show(HiddenDesktop desktop, Func<HiddenForm> make)
        {
            try
            {
                // Windows Forms wants an STA thread. One that starts as such has a window of COM's
                // already, and Windows puts no thread with a window on another desktop.
                desktop.Enter();
                Thread.CurrentThread.SetApartmentState(ApartmentState.Unknown);
                Thread.CurrentThread.SetApartmentState(ApartmentState.STA);
                NativeDesktop.LeaveOutInputMethods();

                _threadId = NativeDesktop.CurrentThread();
                _form = make();
                _form.Shown += (sender, e) => _isShown.Set();
                Application.Run(_form);
            }
            catch (Exception ex)
            {
                _failed = ex;
                _isShown.Set();
            }
        }
    }
}
