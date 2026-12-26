using Core.Enums;
using Core.Helpers;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Catalogs;
using Core.Models.Business.Ocr;

namespace Business.Flows.FlowValidationService.Rules
{
    /// <summary>
    /// Whether each step is configured well enough to run, judged on its own fields.
    /// </summary>
    internal static class FlowStepValidator
    {
        private static readonly FlowStepTypeEnum[] WindowTypes =
        [
            FlowStepTypeEnum.WINDOW_FOCUS,
            FlowStepTypeEnum.WINDOW_RESIZE,
            FlowStepTypeEnum.WINDOW_RELOCATE,
            FlowStepTypeEnum.WINDOW_CLOSE,
        ];

        // ================================================================
        // Public methods
        // ================================================================

        // Validate each step on its own fields
        // 1. Check it has a name
        // 2. Check no text in it holds <[ or ]>
        // 3. Check a window step's window, size and point
        // 4. Check an image search's area and template images
        // 5. Check a text search's area, reader and text
        // 6. Check a System Command's command, or the program it launches
        // 7. Check a Wait's longest, when it has one, is longer than its shortest
        // 8. Check a Loop executes at least once
        // 9. Check a Sub-Flow names the flow it calls
        // 10. Check a Notify's bot, and that the bot has a webhook
        // 11. Check a Check Value's condition
        // 12. Check a keyboard step's keys
        public static void Validate(
            IReadOnlyList<FlowStep> authoredSteps,
            IReadOnlyDictionary<int, int> templateCountByStepId,
            IReadOnlyList<FlowArea> areas,
            IReadOnlySet<string> installedReaders,
            IReadOnlySet<string> missingPrograms,
            IReadOnlyDictionary<int, string> webhooklessBots,
            FlowValidationResultDto result)
        {
            Dictionary<int, FlowArea> areasById = areas.ToDictionary(x => x.Id);

            foreach (FlowStep step in authoredSteps)
            {
                // Check 1 Name
                if (string.IsNullOrWhiteSpace(step.Name))
                    result.Issues.Add(new FlowValidationIssueDto
                    {
                        FlowStepId = step.Id,
                        FlowStepName = step.Name,
                        Severity = ValidationSeverityEnum.WARNING,
                        Code = FlowValidationCodeEnum.NAME_MISSING,
                        Message = "This step has no name.",
                    });

                // Check 2 Quotes
                ValidateQuotes(result, step);

                // Check 3 Window step
                if (WindowTypes.Contains(step.FlowStepType))
                    ValidateWindow(result, step, areasById);

                switch (step.FlowStepType)
                {
                    // Check 4 Image search
                    case FlowStepTypeEnum.SEARCH_IMAGE:
                        ValidateArea(result, step);

                        if (!templateCountByStepId.TryGetValue(step.Id, out int templates) || templates == 0)
                            result.Issues.Add(new FlowValidationIssueDto
                            {
                                FlowStepId = step.Id,
                                FlowStepName = step.Name,
                                Severity = ValidationSeverityEnum.ERROR,
                                Code = FlowValidationCodeEnum.NO_TEMPLATES,
                                Message = "There is nothing to look for: add a template.",
                            });
                        break;

                    // Check 5 Text search
                    case FlowStepTypeEnum.SEARCH_TEXT:
                        ValidateArea(result, step);
                        ValidateReader(result, step, installedReaders);

                        if (NeedsValue(step.ConditionType) && string.IsNullOrWhiteSpace(step.ConditionText))
                            result.Issues.Add(new FlowValidationIssueDto
                            {
                                FlowStepId = step.Id,
                                FlowStepName = step.Name,
                                Severity = ValidationSeverityEnum.ERROR,
                                Code = FlowValidationCodeEnum.SEARCH_TEXT_MISSING,
                                Message = "There is no text to look for.",
                            });
                        break;

                    // Check 6 System Command
                    case FlowStepTypeEnum.SYSTEM_COMMAND:
                        ValidateCommand(result, step, areasById, missingPrograms);
                        break;

                    // Check 7 Wait range
                    case FlowStepTypeEnum.WAIT:
                        if (step.WaitForMillisecondsMax > 0 && step.WaitForMillisecondsMax <= step.WaitForMilliseconds)
                            result.Issues.Add(new FlowValidationIssueDto
                            {
                                FlowStepId = step.Id,
                                FlowStepName = step.Name,
                                Severity = ValidationSeverityEnum.ERROR,
                                Code = FlowValidationCodeEnum.WAIT_RANGE_INVALID,
                                Message = "The longest wait has to be longer than the shortest.",
                            });
                        break;

                    // Check 8 Loop count
                    case FlowStepTypeEnum.LOOP:
                        if (!step.IsLoopInfinite && step.LoopCount < 1)
                            result.Issues.Add(new FlowValidationIssueDto
                            {
                                FlowStepId = step.Id,
                                FlowStepName = step.Name,
                                Severity = ValidationSeverityEnum.ERROR,
                                Code = FlowValidationCodeEnum.LOOP_COUNT_MISSING,
                                Message = "A loop executes at least once, or for ever.",
                            });
                        break;

                    // Check 9 Flow to call
                    case FlowStepTypeEnum.SUB_FLOW:
                        if (step.SubFlowId == null)
                            result.Issues.Add(new FlowValidationIssueDto
                            {
                                FlowStepId = step.Id,
                                FlowStepName = step.Name,
                                Severity = ValidationSeverityEnum.ERROR,
                                Code = FlowValidationCodeEnum.SUB_FLOW_MISSING,
                                Message = "Pick the flow to call.",
                            });
                        break;

                    // Check 10 Bot and webhook
                    case FlowStepTypeEnum.NOTIFY:
                        if (step.DiscordBotId == null)
                            result.Issues.Add(new FlowValidationIssueDto
                            {
                                FlowStepId = step.Id,
                                FlowStepName = step.Name,
                                Severity = ValidationSeverityEnum.ERROR,
                                Code = FlowValidationCodeEnum.DISCORD_BOT_MISSING,
                                Message = "Pick the bot to send through.",
                            });
                        else if (webhooklessBots.TryGetValue(step.DiscordBotId.Value, out string? bot))
                            result.Issues.Add(new FlowValidationIssueDto
                            {
                                FlowStepId = step.Id,
                                FlowStepName = step.Name,
                                Severity = ValidationSeverityEnum.WARNING,
                                Code = FlowValidationCodeEnum.DISCORD_BOT_NO_WEBHOOK,
                                Message = $"\"{bot}\" has no webhook yet, so this sends nothing. Paste it in under Settings, Discord bots.",
                            });
                        break;

                    // Check 11 Condition
                    case FlowStepTypeEnum.CHECK_VALUE:
                        ValidateCondition(result, step);
                        break;

                    // Check 12 Keys
                    case FlowStepTypeEnum.KEYBOARD_INPUT:
                        ValidateKeys(result, step);
                        break;
                }
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // Validate keys
        // 1. Check a combination reads as keys, a press as one key after Ctrl, Alt, Shift or Win
        private static void ValidateKeys(FlowValidationResultDto result, FlowStep step)
        {
            // An empty text presses nothing, and a {{name}} is filled in only as the step executes.
            string text = step.KeyboardInputText;
            if (step.KeyboardInputType != KeyboardInputTypeEnum.COMBINATION || string.IsNullOrEmpty(text) || text.Contains("{{"))
                return;

            // Check 1 Keys read
            bool isRead;
            if ((step.KeyboardKeyActionType ?? KeyboardKeyActionTypeEnum.PRESS) == KeyboardKeyActionTypeEnum.PRESS)
                isRead = KeyCatalog.TryParse(text, out _, out _);
            else
                isRead = KeyCatalog.TryParseKeys(text, out _);

            if (isRead)
                return;

            string[] parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string? notAKey = parts.FirstOrDefault(x => !KeyCatalog.IsKeyName(x));

            string message;
            if (parts.Length == 0)
                message = "This names no key.";
            else if (notAKey != null)
                message = $"\"{notAKey}\" is not a key.";
            else
                message = $"A press is one key with Ctrl, Alt, Shift or Win before it, which \"{text}\" is not.";

            result.Issues.Add(new FlowValidationIssueDto
            {
                FlowStepId = step.Id,
                FlowStepName = step.Name,
                Severity = ValidationSeverityEnum.ERROR,
                Code = FlowValidationCodeEnum.KEYS_INVALID,
                Message = message,
            });
        }

        // Validate text reader
        // 1. Check it is a reader this app knows
        // 2. Check this machine has it: built in, or downloaded
        private static void ValidateReader(FlowValidationResultDto result, FlowStep step, IReadOnlySet<string> installedReaders)
        {
            // Check 1 Known reader
            OcrReader? reader = OcrReaderCatalog.Find(step.OcrLanguage);
            if (reader == null)
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.OCR_READER_NOT_DOWNLOADED,
                    Message = $"\"{step.OcrLanguage}\" is not a text reader this app knows. Pick one.",
                });
                return;
            }

            // Check 2 On this machine
            if (installedReaders.Contains(reader.Id))
                return;

            if (reader.IsBuiltIn)
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.OCR_READER_NOT_DOWNLOADED,
                    Message = $"The {reader.Name} text reader is missing from the app. Reinstall it.",
                });
            else
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.OCR_READER_NOT_DOWNLOADED,
                    Message = $"The {reader.Name} text reader is not downloaded on this machine. Download it in Settings, under Text recognition.",
                });
        }

        // Validate quotes
        // 1. Check no text in the step holds <[ or ]>, which the script reads as a quote's ends
        private static void ValidateQuotes(FlowValidationResultDto result, FlowStep step)
        {
            // Check 1 No <[ or ]>
            // A line each, so the end of one field and the start of the next never make a quote between them.
            string text = string.Join("\n",
                step.Name,
                step.Message,
                step.KeyboardInputText,
                step.ShellCommandValue,
                step.ShellWorkingDirectory,
                step.ShellArguments,
                step.ResultExtractPattern,
                step.ConditionText,
                step.ConditionTextEnd);

            if (!text.Contains("<[", StringComparison.Ordinal) && !text.Contains("]>", StringComparison.Ordinal))
                return;

            result.Issues.Add(new FlowValidationIssueDto
            {
                FlowStepId = step.Id,
                FlowStepName = step.Name,
                Severity = ValidationSeverityEnum.ERROR,
                Code = FlowValidationCodeEnum.QUOTE_INSIDE,
                Message = "Text in this step can't contain \"<[\" or \"]>\".",
            });
        }

        // Validate window step
        // 1. Check it acts on a window: an application or a browser tab
        // 2. Check a resize has a size
        // 3. Check a move has a point to move the window to
        // 4. Check a forced close is not of a browser tab, which would end the whole browser
        private static void ValidateWindow(FlowValidationResultDto result, FlowStep step, Dictionary<int, FlowArea> areasById)
        {
            // Check 1 A window
            if (step.FlowAreaId == null)
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.AREA_MISSING,
                    Message = "Pick the window this step acts on.",
                });
            else if (areasById.TryGetValue(step.FlowAreaId.Value, out FlowArea? area) && area.Type != FlowAreaTypeEnum.APPLICATION && area.Type != FlowAreaTypeEnum.BROWSER_TAB)
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.AREA_NOT_A_WINDOW,
                    Message = $"\"{area.Name}\" is not a window, so there is nothing to focus, resize, move or close. Pick an application or a browser tab.",
                });

            // Check 2 Size
            if (step.FlowStepType == FlowStepTypeEnum.WINDOW_RESIZE && (step.WindowWidth < 1 || step.WindowHeight < 1))
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.WINDOW_SIZE_MISSING,
                    Message = "Give the window a size to resize to.",
                });

            // Check 3 Point
            if (step.FlowStepType == FlowStepTypeEnum.WINDOW_RELOCATE && step.FlowPointId == null)
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.POINT_MISSING,
                    Message = "There is no point to move the window to.",
                });

            // Check 4 Forced close of a tab
            if (step.FlowStepType == FlowStepTypeEnum.WINDOW_CLOSE && step.IsCloseForced && step.FlowAreaId != null
                && areasById.TryGetValue(step.FlowAreaId.Value, out FlowArea? tab) && tab.Type == FlowAreaTypeEnum.BROWSER_TAB)
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.CLOSE_FORCED_ON_TAB,
                    Message = $"\"{tab.Name}\" is a browser tab, and forcing it would end the whole browser, every tab in it. A tab closes the way Ctrl+W closes it, or stays open.",
                });
        }

        // Validate area
        // 1. Check the search has an area to look in
        private static void ValidateArea(FlowValidationResultDto result, FlowStep step)
        {
            // Check 1 Area
            if (step.FlowAreaId == null)
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.AREA_MISSING,
                    Message = "There is no area to work in.",
                });
        }

        // Validate condition
        // 1. Check it says what to check for
        // 2. Check it has a value to compare with, unless it checks for empty or not empty
        // 3. Check a between has both ends
        private static void ValidateCondition(FlowValidationResultDto result, FlowStep step)
        {
            // Check 1 What to check for
            if (step.ConditionType == null)
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.CONDITION_TYPE_MISSING,
                    Message = "Pick what to check for.",
                });
                return;
            }

            // Check 2 Value to compare with
            if (NeedsValue(step.ConditionType) && string.IsNullOrWhiteSpace(step.ConditionText))
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.CONDITION_VALUE_MISSING,
                    Message = "There is nothing to check the result against.",
                });

            // Check 3 Both ends of a between
            if (step.ConditionType == ConditionTypeEnum.BETWEEN && string.IsNullOrWhiteSpace(step.ConditionTextEnd))
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.CONDITION_RANGE_INCOMPLETE,
                    Message = "A range needs both ends.",
                });
        }

        // Empty and not empty compare against nothing.
        private static bool NeedsValue(ConditionTypeEnum? condition)
        {
            return condition != ConditionTypeEnum.IS_EMPTY && condition != ConditionTypeEnum.IS_NOT_EMPTY;
        }

        // Validate command
        // 1. Check a custom command has a command to execute
        // 2. Check a launch of an area by what the area is started by
        // 3. Check any other mode has the parameter it takes
        // 4. Check the program a launch starts is on this machine
        private static void ValidateCommand(FlowValidationResultDto result, FlowStep step, Dictionary<int, FlowArea> areasById, IReadOnlySet<string> missingPrograms)
        {
            // Check 1 Custom command
            if (step.ShellCommandMode == ShellCommandModeEnum.CUSTOM)
            {
                if (string.IsNullOrWhiteSpace(step.ShellCommandValue))
                    result.Issues.Add(new FlowValidationIssueDto
                    {
                        FlowStepId = step.Id,
                        FlowStepName = step.Name,
                        Severity = ValidationSeverityEnum.ERROR,
                        Code = FlowValidationCodeEnum.COMMAND_MISSING,
                        Message = "There is no command to execute.",
                    });
                return;
            }

            // The catalog decides which modes take a parameter, so this stays right when a
            // mode is added or changed.
            ShellCommandModeDto mode = ShellCommandModeCatalog.Get(step.ShellCommandMode);

            // Check 2 Launch of an area
            FlowArea? opens = null;
            if (step.ShellCommandMode == ShellCommandModeEnum.LAUNCH_APP && step.FlowAreaId != null)
                areasById.TryGetValue(step.FlowAreaId.Value, out opens);

            if (opens != null)
            {
                ValidateLaunchOf(result, step, opens, missingPrograms);
                return;
            }

            // Check 3 Parameter
            if (mode.HasParameter && string.IsNullOrWhiteSpace(step.ShellCommandValue))
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING,
                    Message = $"\"{mode.Label}\" needs a {mode.ParameterLabel.ToLowerInvariant()}.",
                });

            // Check 4 Program on this machine
            if (step.ShellCommandMode != ShellCommandModeEnum.LAUNCH_APP)
                return;

            string program = CommandLineHelper.SplitProgram(step.ShellCommandValue, out _);
            if (missingPrograms.Contains(program))
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.LAUNCH_PROGRAM_NOT_FOUND,
                    Message = $"This launches {program}, which is not on this machine. Change the {mode.ParameterLabel.ToLowerInvariant()}.",
                });
        }

        // Validate launch of an area
        // 1. Check something starts the area
        // 2. Check a link that starts it is given no arguments, which would never reach the program
        // 3. Check the program that starts it is on this machine
        private static void ValidateLaunchOf(FlowValidationResultDto result, FlowStep step, FlowArea opens, IReadOnlySet<string> missingPrograms)
        {
            // Check 1 Started by
            if (string.IsNullOrWhiteSpace(opens.LaunchCommand))
            {
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.COMMAND_PARAMETER_MISSING,
                    Message = $"Nothing starts \"{opens.Name}\". Say what does on the Areas tab, under Started by.",
                });
                return;
            }

            // Check 2 No arguments on a link
            string program = CommandLineHelper.SplitProgram(opens.LaunchCommand, out _);
            if (!string.IsNullOrWhiteSpace(step.ShellArguments) && program.Contains("://", StringComparison.Ordinal))
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.LAUNCH_ARGUMENTS_ON_LINK,
                    Message = $"\"{opens.Name}\" is started by a link, and a link takes no arguments. A Steam game's are set in Steam, in its launch options.",
                });

            // Check 3 Program on this machine
            string picker = opens.Type == FlowAreaTypeEnum.BROWSER_TAB ? "Browser" : "Application";
            if (missingPrograms.Contains(program))
                result.Issues.Add(new FlowValidationIssueDto
                {
                    FlowStepId = step.Id,
                    FlowStepName = step.Name,
                    Severity = ValidationSeverityEnum.ERROR,
                    Code = FlowValidationCodeEnum.LAUNCH_PROGRAM_NOT_FOUND,
                    Message = $"\"{opens.Name}\" is started by {program}, which is not on this machine. On the Areas tab, pick it under {picker} while it is open, or change Started by.",
                });
        }
    }
}
