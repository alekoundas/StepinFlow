using Core.Enums;
using Core.Models.Dtos;

namespace Core.Catalogs
{
    /// <summary>
    /// The one definition of every mode. The form fetches this to draw the picker and say what a
    /// step does, and the executor reads it to say what it did.
    ///
    /// Only Custom is a command, executed in the system's shell. The rest are done by StepinFlow
    /// itself, exiting 0 when they did what they say and 1 when not, so a step branches on them as
    /// on a command.
    /// </summary>
    public static class ShellCommandModeCatalog
    {
        public static IReadOnlyList<ShellCommandModeDto> All { get; } =
        [
            new ShellCommandModeDto
            {
                Mode = ShellCommandModeEnum.CUSTOM,
                Label = "Custom",
                Description = "Write your own command, executed by PowerShell on Windows and bash on Linux. Chain several with ;.",
                SummaryTemplate = "{0}",
                IsEditable = true,
            },
            new ShellCommandModeDto
            {
                Mode = ShellCommandModeEnum.KILL_PROCESS,
                Label = "Kill a process",
                Description = "Force closes every process of a program, nothing saved. Fails when none is running.",
                SummaryTemplate = "Ends every process named {0}",
                HasParameter = true,
                ParameterLabel = "Process name",
                ParameterPlaceholder = "chrome.exe",
                IsConfirmationRequired = true,
            },
            new ShellCommandModeDto
            {
                Mode = ShellCommandModeEnum.IS_PROCESS_RUNNING,
                Label = "Is a process running",
                Description = "Succeeds when the program is running, fails when it is not.",
                SummaryTemplate = "Looks for a process named {0}",
                HasParameter = true,
                ParameterLabel = "Process name",
                ParameterPlaceholder = "chrome.exe",
            },
            new ShellCommandModeDto
            {
                Mode = ShellCommandModeEnum.CHECK_INTERNET,
                Label = "Check internet",
                Description = "Succeeds when the host answers a ping within 5 seconds, or the step's own time.",
                SummaryTemplate = "Pings {0}",
                HasParameter = true,
                ParameterLabel = "Host",
                ParameterPlaceholder = "1.1.1.1",
                ParameterDefault = "1.1.1.1",
            },
            new ShellCommandModeDto
            {
                Mode = ShellCommandModeEnum.SHUTDOWN_IN,
                Label = "Shut down in",
                Description = "Schedules a shutdown. Cancel shutdown calls it off.",
                SummaryTemplate = "Shuts the PC down in {0} seconds",
                HasParameter = true,
                ParameterLabel = "Seconds",
                ParameterPlaceholder = "60",
                ParameterDefault = "60",
                IsConfirmationRequired = true,
            },
            new ShellCommandModeDto
            {
                Mode = ShellCommandModeEnum.CANCEL_SHUTDOWN,
                Label = "Cancel shutdown",
                Description = "Calls off a shutdown that has not happened yet.",
                SummaryTemplate = "Calls off a scheduled shutdown",
            },
            // Started by its step rather than executed here: see SystemCommandStepWorker.
            new ShellCommandModeDto
            {
                Mode = ShellCommandModeEnum.LAUNCH_APP,
                Label = "Launch an app",
                Description = "Starts the app it opens, or a program, a file or a URL, and carries on without waiting for it to close. The app is left alone when it is already open, and waited for when it is not.",
                SummaryTemplate = "{0}",
                HasParameter = true,
                ParameterLabel = "Program and arguments",
                ParameterPlaceholder = "\"C:\\Program Files\\App\\app.exe\" --flag",
            },
        ];

        public static ShellCommandModeDto Get(ShellCommandModeEnum mode)
        {
            return All.First(x => x.Mode == mode);
        }

        /// <summary>What a step does, its parameter filled in: Custom's command itself.</summary>
        public static string Describe(ShellCommandModeEnum mode, string value)
        {
            return Get(mode).SummaryTemplate.Replace("{0}", value, StringComparison.Ordinal);
        }
    }
}
