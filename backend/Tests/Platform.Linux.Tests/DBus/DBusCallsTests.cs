using Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace Platform.Linux.Tests.DBus
{
    public sealed class DBusCallsTests
    {
        [Fact]
        public void An_answer_is_waited_for()
        {
            DBusCalls.WaitFor(AnswerAsync(7)).ShouldBe(7);
        }

        // At once, not after the five seconds.
        [Fact]
        public void A_refused_call_throws_what_it_was_refused_with()
        {
            long began = TimeProvider.System.GetTimestamp();

            Should.Throw<DBusErrorReplyException>(() => DBusCalls.WaitFor(RefuseAsync())).ErrorName.ShouldBe("org.freedesktop.DBus.Error.UnknownMethod");

            TimeProvider.System.GetElapsedTime(began).ShouldBeLessThan(TimeSpan.FromSeconds(5));
        }

        // Waits for as long as StepinFlow does, five seconds.
        [Fact]
        public void A_call_nobody_answers_times_out()
        {
            Should.Throw<TimeoutException>(() => DBusCalls.WaitFor(new TaskCompletionSource<int>().Task));
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static async Task<int> AnswerAsync(int answer)
        {
            await Task.Yield();
            return answer;
        }

        private static async Task<int> RefuseAsync()
        {
            await Task.Yield();
            throw new DBusErrorReplyException("org.freedesktop.DBus.Error.UnknownMethod", "No such method.");
        }
    }
}
