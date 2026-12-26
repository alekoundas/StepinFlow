using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Tmds.DBus.Protocol;

namespace Platform.Linux.DBus
{
    /// <summary>What calls have in common, whichever service they go to.</summary>
    internal static class DBusCalls
    {
        // ================================================================
        // Public methods
        // ================================================================

        public static MessageBuffer WithoutArguments(DBusConnection connection, string service, string path, string @interface, string method)
        {
            using MessageWriter writer = connection.GetMessageWriter();
            writer.WriteMethodCallHeader(service, path, @interface, method);
            return writer.CreateMessage();
        }

        /// <summary>
        /// Waits on this thread for the answer, for the ports that are not async. Throws what the call
        /// threw, or a TimeoutException after five seconds, as a program that takes longer is stuck.
        /// </summary>
        public static T WaitFor<T>(Task<T> asking)
        {
            // Its own, so an answer that comes too late reaches nobody.
            BlockingCollection<T> answers = new BlockingCollection<T>();
            _ = HearAsync(asking, answers);

            if (answers.TryTake(out T? answer, 5_000))
                return answer;

            if (asking.Exception?.InnerException is Exception failure)
                ExceptionDispatchInfo.Throw(failure);

            throw new TimeoutException();
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Never throws. A call that failed ends the wait at once.
        private static async Task HearAsync<T>(Task<T> asking, BlockingCollection<T> answers)
        {
            try
            {
                answers.Add(await asking);
            }
            catch (Exception)
            {
                answers.CompleteAdding();
            }
        }
    }
}
