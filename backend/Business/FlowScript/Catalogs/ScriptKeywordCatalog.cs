using Core.Enums;
using Business.FlowScript.Enums;
using Business.FlowScript.Models;

namespace Business.FlowScript.Catalogs
{
    /// <summary>
    /// Every word the grammar knows, once.
    /// </summary>
    internal static class ScriptKeywordCatalog
    {
        public static IReadOnlyList<ScriptKeyword> All { get; } =
        [
            // Quotes - The quotes around a name or any other text. 
            new ScriptKeyword("<[", ScriptSymbolEnum.QUOTE_OPEN),
            new ScriptKeyword("]>", ScriptSymbolEnum.QUOTE_CLOSE),

            // CodeComment and StageMarker
            new ScriptKeyword("#", ScriptSymbolEnum.COMMENT) { TakesRestOfLine = true },
            new ScriptKeyword("##", FlowStepTypeEnum.STAGE_MARKER) { TakesRestOfLine = true },

            // Steps.
            new ScriptKeyword("Wait For Still Image", FlowStepTypeEnum.SEARCH_IMAGE, SearchModeEnum.WAIT_UNTIL_STILL),
            new ScriptKeyword("Wait Until No Image", FlowStepTypeEnum.SEARCH_IMAGE, SearchModeEnum.WAIT_UNTIL_NOT_FOUND),
            new ScriptKeyword("Wait Until No Text", FlowStepTypeEnum.SEARCH_TEXT, SearchModeEnum.WAIT_UNTIL_NOT_FOUND),
            new ScriptKeyword("Find All Images", FlowStepTypeEnum.SEARCH_IMAGE, SearchModeEnum.FIND_ALL),
            new ScriptKeyword("Wait For Image", FlowStepTypeEnum.SEARCH_IMAGE, SearchModeEnum.WAIT_UNTIL_FOUND),
            new ScriptKeyword("Wait For Text", FlowStepTypeEnum.SEARCH_TEXT, SearchModeEnum.WAIT_UNTIL_FOUND),
            new ScriptKeyword("End Execution", FlowStepTypeEnum.END_EXECUTION),
            new ScriptKeyword("Resize Window", FlowStepTypeEnum.WINDOW_RESIZE),
            new ScriptKeyword("Focus Window", FlowStepTypeEnum.WINDOW_FOCUS),
            new ScriptKeyword("Move Window", FlowStepTypeEnum.WINDOW_RELOCATE),
            new ScriptKeyword("Close Window", FlowStepTypeEnum.WINDOW_CLOSE),
            new ScriptKeyword("Check Value", FlowStepTypeEnum.CHECK_VALUE),
            new ScriptKeyword("Find Image", FlowStepTypeEnum.SEARCH_IMAGE, SearchModeEnum.FIND_BEST),
            new ScriptKeyword("Check Text", FlowStepTypeEnum.SEARCH_TEXT, SearchModeEnum.FIND_BEST),
            new ScriptKeyword("Sub Flow", FlowStepTypeEnum.SUB_FLOW),
            new ScriptKeyword("Break", FlowStepTypeEnum.BREAK),
            new ScriptKeyword("Notify", FlowStepTypeEnum.NOTIFY),
            new ScriptKeyword("Scroll", FlowStepTypeEnum.CURSOR_SCROLL),
            new ScriptKeyword("System", FlowStepTypeEnum.SYSTEM_ACTION),
            new ScriptKeyword("Launch", FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandModeEnum.LAUNCH_APP),
            new ScriptKeyword("Click", FlowStepTypeEnum.CURSOR_CLICK),
            new ScriptKeyword("Press", FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputTypeEnum.COMBINATION),
            new ScriptKeyword("Shell", FlowStepTypeEnum.SYSTEM_COMMAND, ShellCommandModeEnum.CUSTOM),
            new ScriptKeyword("Drag", FlowStepTypeEnum.CURSOR_DRAG),
            new ScriptKeyword("Move", FlowStepTypeEnum.CURSOR_RELOCATE),
            new ScriptKeyword("Loop", FlowStepTypeEnum.LOOP),
            new ScriptKeyword("Type", FlowStepTypeEnum.KEYBOARD_INPUT, KeyboardInputTypeEnum.TEXT),
            new ScriptKeyword("Wait", FlowStepTypeEnum.WAIT),
            new ScriptKeyword("Success:", FlowStepTypeEnum.SUCCESS),
            new ScriptKeyword("Failure:", FlowStepTypeEnum.FAILURE),

            // Flow
            new ScriptKeyword("Script Language:", ScriptSymbolEnum.FLOWFIELD_SCRIPT_LANGUAGE),
            new ScriptKeyword("Flow:", ScriptSymbolEnum.FLOWFIELD_NAME) { TakesRestOfLine = true },
            new ScriptKeyword("Id:", ScriptSymbolEnum.FLOWFIELD_ID) { TakesRestOfLine = true },
            new ScriptKeyword("Kind:", ScriptSymbolEnum.FLOWFIELD_KIND),
            new ScriptKeyword("Description:", ScriptSymbolEnum.FLOWFIELD_DESCRIPTION),
            new ScriptKeyword("Areas:", ScriptSymbolEnum.AREAS),
            new ScriptKeyword("Points:", ScriptSymbolEnum.POINTS),
            new ScriptKeyword("Inputs:", ScriptSymbolEnum.INPUTS),
            new ScriptKeyword("Discord Bots:", ScriptSymbolEnum.DISCORD_BOTS),
            new ScriptKeyword("Templates:", ScriptSymbolEnum.TEMPLATES),
            new ScriptKeyword("Steps:", ScriptSymbolEnum.STEPS),

            // FlowArea
            new ScriptKeyword("main", ScriptSymbolEnum.MAIN),
            new ScriptKeyword("inside", ScriptSymbolEnum.INSIDE),
            new ScriptKeyword("on screen", ScriptSymbolEnum.ON_SCREEN),
            new ScriptKeyword("ratio", ScriptSymbolEnum.RATIO),
            new ScriptKeyword("offset", ScriptSymbolEnum.OFFSET),
            new ScriptKeyword("at", ScriptSymbolEnum.AT),
            new ScriptKeyword("window", ScriptSymbolEnum.WINDOW),
            new ScriptKeyword("monitor", ScriptSymbolEnum.MONITOR),
            new ScriptKeyword("primary", ScriptSymbolEnum.PRIMARY),
            new ScriptKeyword("process", ScriptSymbolEnum.PROCESS),
            new ScriptKeyword("title", ScriptSymbolEnum.TITLE),
            new ScriptKeyword("size", ScriptSymbolEnum.SIZE),
            new ScriptKeyword("scales with", ScriptSymbolEnum.SCALES_WITH),
            new ScriptKeyword("tab", ScriptSymbolEnum.TAB),
            new ScriptKeyword("with frame", ScriptSymbolEnum.WITH_FRAME),
            new ScriptKeyword("started by", ScriptSymbolEnum.STARTED_BY),

            // FlowInput
            new ScriptKeyword("default", ScriptSymbolEnum.DEFAULT),
            new ScriptKeyword("secret", ScriptSymbolEnum.SECRET),

            // FlowStepTemplate
            new ScriptKeyword("click", ScriptSymbolEnum.CLICK),
            new ScriptKeyword("captured", ScriptSymbolEnum.CAPTURED),

            // FlowStep - modifiers
            new ScriptKeyword("Disabled", ScriptSymbolEnum.DISABLED),
            new ScriptKeyword("to", ScriptSymbolEnum.TO),
            new ScriptKeyword("out of", ScriptSymbolEnum.OUT_OF),
            new ScriptKeyword("point", ScriptSymbolEnum.POINT),
            new ScriptKeyword("match", ScriptSymbolEnum.MATCH),
            new ScriptKeyword("template", ScriptSymbolEnum.TEMPLATE),
            new ScriptKeyword("accuracy", ScriptSymbolEnum.ACCURACY),
            new ScriptKeyword("in", ScriptSymbolEnum.IN),
            new ScriptKeyword("opens", ScriptSymbolEnum.OPENS),
            new ScriptKeyword("with", ScriptSymbolEnum.WITH),
            new ScriptKeyword("with result of", ScriptSymbolEnum.WITH_RESULT_OF),
            new ScriptKeyword("through", ScriptSymbolEnum.THROUGH),
            new ScriptKeyword("keep", ScriptSymbolEnum.KEEP),
            new ScriptKeyword("timeout", ScriptSymbolEnum.TIMEOUT),
            new ScriptKeyword("no timeout", ScriptSymbolEnum.NO_TIMEOUT),
            new ScriptKeyword("then force", ScriptSymbolEnum.THEN_FORCE),
            new ScriptKeyword("and", ScriptSymbolEnum.AND),
            new ScriptKeyword("times", ScriptSymbolEnum.TIMES),
            new ScriptKeyword("forever", ScriptSymbolEnum.FOREVER),
            new ScriptKeyword("passed", ScriptSymbolEnum.PASSED),
            new ScriptKeyword("failed", ScriptSymbolEnum.FAILED),
            new ScriptKeyword("id", ScriptSymbolEnum.ID),

            // Flow kind
            new ScriptKeyword("automation", FlowKindEnum.AUTOMATION),
            new ScriptKeyword("qa test", FlowKindEnum.QA_TEST),
            new ScriptKeyword("sub-flow", FlowKindEnum.SUB_FLOW),

            // Numbers
            new ScriptKeyword("ms", ScriptSymbolEnum.MILLISECONDS),
            new ScriptKeyword("dpi", ScriptSymbolEnum.DPI),
            new ScriptKeyword("x", ScriptSymbolEnum.SIZE_SEPARATOR),
            new ScriptKeyword(":", ScriptSymbolEnum.ASPECT_RATIO_SEPARATOR),

            // Condition
            new ScriptKeyword("is not empty", ConditionTypeEnum.IS_NOT_EMPTY),
            new ScriptKeyword("is empty", ConditionTypeEnum.IS_EMPTY),
            new ScriptKeyword("is not", ConditionTypeEnum.NOT_EQUALS),
            new ScriptKeyword("is", ConditionTypeEnum.EQUALS),
            new ScriptKeyword("does not contain", ConditionTypeEnum.NOT_CONTAINS),
            new ScriptKeyword("contains", ConditionTypeEnum.CONTAINS),
            new ScriptKeyword("matches", ConditionTypeEnum.MATCHES_REGEX),
            new ScriptKeyword("between", ConditionTypeEnum.BETWEEN),
            new ScriptKeyword(">", ConditionTypeEnum.GREATER_THAN),
            new ScriptKeyword("<", ConditionTypeEnum.LESS_THAN),
            new ScriptKeyword("has length", ConditionTypeEnum.LENGTH_EQUALS),
            new ScriptKeyword("longer than", ConditionTypeEnum.LENGTH_GREATER_THAN),
            new ScriptKeyword("shorter than", ConditionTypeEnum.LENGTH_LESS_THAN),

            // Window title Condition
            new ScriptKeyword("starts with", TitleMatchModeEnum.STARTS_WITH),
            new ScriptKeyword("contains", TitleMatchModeEnum.CONTAINS),
            new ScriptKeyword("matches", TitleMatchModeEnum.REGEX),
            new ScriptKeyword("is", TitleMatchModeEnum.EQUALS),

            // FlowStepTemplate condition.
            new ScriptKeyword("shape and colour", TemplateMatchModeEnum.SHAPE_AND_COLOUR),
            new ScriptKeyword("shape", TemplateMatchModeEnum.SHAPE),

            // Cursor
            new ScriptKeyword("right", CursorButtonTypeEnum.RIGHT_BUTTON),
            new ScriptKeyword("middle", CursorButtonTypeEnum.MIDDLE_BUTTON),
            new ScriptKeyword("double", CursorButtonActionTypeEnum.DOUBLE_CLICK),
            new ScriptKeyword("hold", CursorButtonActionTypeEnum.HOLD_CLICK),
            new ScriptKeyword("release", CursorButtonActionTypeEnum.RELEASE_CLICK),
            new ScriptKeyword("up", CursorScrollDirectionTypeEnum.UP),
            new ScriptKeyword("down", CursorScrollDirectionTypeEnum.DOWN),
            new ScriptKeyword("left", CursorScrollDirectionTypeEnum.LEFT),
            new ScriptKeyword("right", CursorScrollDirectionTypeEnum.RIGHT),

            // Keyboard
            new ScriptKeyword("hold", KeyboardKeyActionTypeEnum.HOLD),
            new ScriptKeyword("release", KeyboardKeyActionTypeEnum.RELEASE),

            // System
            new ScriptKeyword("LOCK_WORKSTATION", SystemActionTypeEnum.LOCK_WORKSTATION),
            new ScriptKeyword("SLEEP_PC", SystemActionTypeEnum.SLEEP_PC),
            new ScriptKeyword("MONITOR_OFF", SystemActionTypeEnum.MONITOR_OFF),
            new ScriptKeyword("MONITOR_ON", SystemActionTypeEnum.MONITOR_ON),

            // Command 
            new ScriptKeyword("KILL_PROCESS", ShellCommandModeEnum.KILL_PROCESS),
            new ScriptKeyword("IS_PROCESS_RUNNING", ShellCommandModeEnum.IS_PROCESS_RUNNING),
            new ScriptKeyword("READ_CLIPBOARD", ShellCommandModeEnum.READ_CLIPBOARD),
            new ScriptKeyword("WRITE_CLIPBOARD", ShellCommandModeEnum.WRITE_CLIPBOARD),
            new ScriptKeyword("CHECK_INTERNET", ShellCommandModeEnum.CHECK_INTERNET),
            new ScriptKeyword("SHUTDOWN_IN", ShellCommandModeEnum.SHUTDOWN_IN),
            new ScriptKeyword("CANCEL_SHUTDOWN", ShellCommandModeEnum.CANCEL_SHUTDOWN),

            // FlowArea
            new ScriptKeyword("dpi", ScalesWithEnum.DPI),
            new ScriptKeyword("area", ScalesWithEnum.AREA),
        ];

        /// <summary>
        /// Get the Keyword based on the Type and text given.
        /// </summary>
        public static ScriptKeyword? Get<TEnum>(string text) where TEnum : struct, Enum
        {
            foreach (ScriptKeyword keyword in All)
            {
                if (keyword.Type is TEnum && string.Equals(keyword.Text, text, StringComparison.Ordinal))
                    return keyword;
            }

            return null;
        }

        /// <summary>
        /// Get the Keyword based on the Type given.
        /// </summary>
        public static ScriptKeyword? Get(Enum type)
        {
            foreach (ScriptKeyword keyword in All)
            {
                if (keyword.Type.Equals(type))
                    return keyword;
            }

            return null;
        }


        /// <summary>
        /// Get the Keyword based on the Type and Modifier given.
        /// </summary>
        public static ScriptKeyword? Get(Enum type, Enum modifier)
        {
            foreach (ScriptKeyword keyword in All)
            {
                if (keyword.Type.Equals(type) && modifier.Equals(keyword.Modifier))
                    return keyword;
            }

            return null;
        }

        /// <summary>
        /// Get the Keyword Text value based on the Type given.
        /// </summary>
        public static string GetTextOfKeyword(Enum value)
        {
            ScriptKeyword? keyword = Get(value);
            if (keyword == null)
                throw new InvalidOperationException($"No keyword in the catalog writes {value.GetType().Name}.{value}.");

            return keyword.Text;
        }

        /// <summary>
        /// Get the Keyword Text value based on the Type and Modifier given.
        /// </summary>
        public static string GetTextOfKeyword(Enum value, Enum modifier)
        {
            ScriptKeyword? keyword = Get(value, modifier);
            if (keyword == null)
                throw new InvalidOperationException($"No keyword in the catalog writes {value.GetType().Name}.{value} with {modifier.GetType().Name}.{modifier}.");

            return keyword.Text;
        }

        /// <summary>
        /// Get the Keyword Type value based on the text given.
        /// </summary>
        public static TEnum? GetTypeOfKeyword<TEnum>(string text) where TEnum : struct, Enum
        {
            ScriptKeyword? keyword = Get<TEnum>(text);
            if (keyword == null)
                return null;

            return (TEnum)keyword.Type;
        }
    }
}
