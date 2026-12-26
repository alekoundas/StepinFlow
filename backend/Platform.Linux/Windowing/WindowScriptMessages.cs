using Platform.Linux.Models;
using Platform.Linux.Windowing.Models;
using System.Text.Json;

namespace Platform.Linux.Windowing
{
    /// <summary>What StepinFlow and its script write to each other, the same on both desktops.</summary>
    internal static class WindowScriptMessages
    {
        private static readonly JsonSerializerOptions JSON = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        public static string Write(WindowRequest request)
        {
            return JsonSerializer.Serialize(request, JSON);
        }

        /// <summary>The windows of an answer. Throws when it says why there are none.</summary>
        public static List<DesktopWindow> ReadWindows(string text)
        {
            WindowAnswer answer = JsonSerializer.Deserialize<WindowAnswer>(text, JSON) ?? new WindowAnswer();
            if (answer.Error.Length > 0)
                throw Failure(answer.Error);

            return answer.Windows;
        }

        /// <summary>Ends an execution with why, in a sentence for the person.</summary>
        public static InvalidOperationException Failure(string why)
        {
            return new InvalidOperationException("Windows cannot be found or changed: " + why);
        }
    }
}
