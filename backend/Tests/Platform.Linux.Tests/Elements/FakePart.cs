using System.Drawing;

namespace Platform.Linux.Tests.Elements
{
    /// <summary>One thing in a fake program's window, with what is in it, the last drawn on top.</summary>
    public sealed class FakePart
    {
        /// <summary>One of AT-SPI's numbers.</summary>
        public uint Role { get; set; }

        public string Name { get; set; } = string.Empty;

        /// <summary>From its window's corner, in the desktop's pixels.</summary>
        public Rectangle Place { get; set; }

        /// <summary>AT-SPI's numbers for them: enabled and showing, but for what a test sets.</summary>
        public List<int> States { get; set; } = [8, 25];

        /// <summary>What is typed in it. Null for one that has no text of its own.</summary>
        public string? Text { get; set; }

        /// <summary>Its program drops it as it is asked about.</summary>
        public bool IsGone { get; set; }

        public List<FakePart> Parts { get; set; } = new List<FakePart>();

        /// <summary>What it is in, which the program fills in.</summary>
        public FakePart? Parent { get; set; }
    }
}
