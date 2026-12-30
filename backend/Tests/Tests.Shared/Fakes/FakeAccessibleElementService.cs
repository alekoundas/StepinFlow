using System.Drawing;
using Core.Models.Business;
using Core.Ports;

namespace Tests.Shared.Fakes
{
    /// <summary>The elements a test puts on the screen, and none until then.</summary>
    public sealed class FakeAccessibleElementService : IAccessibleElementService
    {
        /// <summary>Each where its edges are, the last one on top.</summary>
        public List<AccessibleElement> OnScreen { get; } = new List<AccessibleElement>();

        /// <summary>How long a busy application takes to answer.</summary>
        public int AnswerMilliseconds { get; set; }

        public List<Point> Asked { get; } = new List<Point>();

        public AccessibleElement? ElementAt(Point point)
        {
            lock (Asked)
                Asked.Add(point);

            Thread.Sleep(AnswerMilliseconds);
            return OnScreen.LastOrDefault(x => x.Bounds.Contains(point));
        }
    }
}
