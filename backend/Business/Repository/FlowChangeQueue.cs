using System.Threading.Channels;

namespace Business.Repository
{
    /// <summary>
    /// The flows saved since the repository last wrote them. Its own class, so the data services that
    /// say a flow changed need nothing of the repository, which writes it through the flow script,
    /// which saves through the data services.
    /// </summary>
    public sealed class FlowChangeQueue
    {
        private readonly Channel<int> _flowIds = Channel.CreateUnbounded<int>(new UnboundedChannelOptions { SingleReader = true });

        /// <summary>The flows changed, oldest first, for the repository's background service to write.</summary>
        public ChannelReader<int> Reader
        {
            get { return _flowIds.Reader; }
        }

        /// <summary>
        /// A save changed this flow, so its files are written again once the saves go quiet. Never
        /// waits and never throws, so a save cannot fail over it.
        /// </summary>
        public void Changed(int flowId)
        {
            _flowIds.Writer.TryWrite(flowId);
        }
    }
}
