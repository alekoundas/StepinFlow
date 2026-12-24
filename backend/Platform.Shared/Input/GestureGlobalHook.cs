using System.Collections.Concurrent;
using Core.Catalogs;
using Core.Enums;
using Core.Models.Business;
using SharpHook;
using SharpHook.Data;
using SharpHook.Providers;

namespace Platform.Shared.Input
{
    /// <summary>
    /// SharpHook's event loop hook, with one thing decided on the hook's own thread before an input
    /// is queued: whether a press, of a button or of a key, is a recording gesture. One is held back
    /// from the application, and so is its release - a Ctrl + right click would open its menu, a
    /// Ctrl + click a link in a new tab. The handlers run on the loop's thread, too late to hold
    /// anything back, which is why this is not EventLoopGlobalHook itself: that one is sealed.
    ///
    /// Holding back works on Windows and macOS only. On Linux the press reaches the application too.
    /// </summary>
    internal sealed class GestureGlobalHook : GlobalHookBase
    {
        private static readonly (EventMask Mask, string Modifier)[] ModifierMasks =
        [
            (EventMask.Ctrl, KeyCatalog.CTRL),
            (EventMask.Alt, KeyCatalog.ALT),
            (EventMask.Shift, KeyCatalog.SHIFT),
            (EventMask.Meta, KeyCatalog.WIN),
        ];

        private readonly BlockingCollection<UioHookEvent> _queue = new BlockingCollection<UioHookEvent>();
        private readonly Thread _loop;

        private volatile IReadOnlyList<PressGesture> _gestures = [];

        // The buttons and keys whose press was held back, so their release is too. The hook's thread only.
        private readonly HashSet<string> _heldBack = new HashSet<string>();

        public GestureGlobalHook(IGlobalHookProvider provider) : base(provider)
        {
            _loop = new Thread(Loop) { IsBackground = true, Name = "Input hook handlers" };
        }


        // ================================================================
        // Public methods
        // ================================================================

        public void HoldBack(IReadOnlyList<PressGesture> gestures)
        {
            _gestures = gestures;
        }

        /// <summary>The gesture a press is, from the modifiers the hook saw held with it.</summary>
        public RecordingGestureEnum? GestureOf(UioHookEvent press)
        {
            // Asked at every press, and nothing is held back but while recording.
            IReadOnlyList<PressGesture> gestures = _gestures;
            if (gestures.Count == 0)
                return null;

            string name = NameOf(press);
            HashSet<string> held = ModifierMasks
                .Where(x => (press.Mask & x.Mask) != EventMask.None)
                .Select(x => x.Modifier)
                .ToHashSet();

            return gestures.FirstOrDefault(x => x.Matches(held, name))?.Gesture;
        }


        // ================================================================
        // Protected methods
        // ================================================================

        protected override void BeforeRun()
        {
            // A release while no hook ran was missed.
            _heldBack.Clear();

            if (_loop.ThreadState.HasFlag(ThreadState.Unstarted))
                _loop.Start();
        }

        // Marked before it is queued, so the handler sees it was held back.
        protected override void HandleHookEvent(ref UioHookEvent @event)
        {
            switch (@event.Type)
            {
                case EventType.MousePressed:
                case EventType.KeyPressed:
                    // A key held down repeats: held back as its first press was, and heard once.
                    if (_heldBack.Contains(NameOf(@event)))
                    {
                        @event.Mask |= EventMask.SuppressEvent;
                        return;
                    }

                    if (GestureOf(@event) != null)
                    {
                        @event.Mask |= EventMask.SuppressEvent;
                        _heldBack.Add(NameOf(@event));
                    }

                    break;

                case EventType.MouseReleased:
                case EventType.KeyReleased:
                    if (_heldBack.Remove(NameOf(@event)))
                        @event.Mask |= EventMask.SuppressEvent;

                    break;
            }

            if (ShouldDispatchEvent(ref @event) && !_queue.IsAddingCompleted)
                _queue.Add(@event);
        }

        protected override void Dispose(bool disposing)
        {
            _queue.CompleteAdding();
            base.Dispose(disposing);
        }


        // ================================================================
        // Private methods
        // ================================================================

        // The button or the key, by the name a gesture's setting stores. Empty for a side button, which is none.
        private static string NameOf(UioHookEvent input)
        {
            if (input.Type == EventType.KeyPressed || input.Type == EventType.KeyReleased)
                return input.Keyboard.KeyCode.ToString();

            return HookEventMap.Button(input.Mouse.Button)?.ToString() ?? string.Empty;
        }

        // One at a time, in the order they were raised. One handler throwing must not end the loop,
        // or every input after it would be lost.
        private void Loop()
        {
            foreach (UioHookEvent queued in _queue.GetConsumingEnumerable())
            {
                UioHookEvent e = queued;
                try
                {
                    DispatchEvent(ref e);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"[Input] A handler failed: {ex.Message}");
                }
            }
        }
    }
}
