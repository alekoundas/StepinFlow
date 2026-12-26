using Core.Enums.Business;
using Core.Ports;
using SharpHook.Providers;
using SharpHook.Simulation;

namespace Platform.Windows.Input
{
    /// <summary>The keyboard through SharpHook.</summary>
    internal sealed class KeyboardPlatform : IKeyboardPlatform, IDisposable
    {
        private readonly IEventSimulator _simulator;

        public KeyboardPlatform() : this(UioHookProvider.Instance)
        {
        }

        /// <summary>For a test, which takes the presses itself.</summary>
        public KeyboardPlatform(IEventSimulationProvider provider)
        {
            _simulator = EventSimulator.Create("StepinFlow", provider);
        }


        // ================================================================
        // Public methods
        // ================================================================

        public void KeyDown(KeyCodeEnum key)
        {
            _simulator.SimulateKeyPress(SharpHookMap.Key(key));
        }

        public void KeyUp(KeyCodeEnum key)
        {
            _simulator.SimulateKeyRelease(SharpHookMap.Key(key));
        }

        // Each character goes as itself, so the layout has no say.
        public string? TypeText(string text, CancellationToken ct)
        {
            _simulator.SimulateTextEntry(text);
            return null;
        }


        // ================================================================
        // Dispose
        // ================================================================
        public void Dispose()
        {
            _simulator.Dispose();
        }
    }
}
