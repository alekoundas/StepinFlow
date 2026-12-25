using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>Tells what each key types from what a test says, by the system's own code for the key.</summary>
    public sealed class FakeKeyTextService : IKeyTextService
    {
        public Dictionary<int, string> TextByKey { get; } = new Dictionary<int, string>();

        public List<string> Calls { get; } = new List<string>();

        /// <summary>Why what the keys type cannot be told. Null when it can.</summary>
        public string? WhyNot { get; set; }

        public string? Start()
        {
            Calls.Add("start");
            return WhyNot;
        }

        public void Stop()
        {
            Calls.Add("stop");
        }

        public string? Press(int systemKeyCode)
        {
            Calls.Add($"press {systemKeyCode}");
            return TextByKey.GetValueOrDefault(systemKeyCode);
        }

        public void Release(int systemKeyCode)
        {
            Calls.Add($"release {systemKeyCode}");
        }

        public void Click()
        {
            Calls.Add("click");
        }
    }
}
