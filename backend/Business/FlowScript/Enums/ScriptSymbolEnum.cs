namespace Business.FlowScript.Enums
{
    internal enum ScriptSymbolEnum
    {

        // <[ ]>
        QUOTE_OPEN,
        QUOTE_CLOSE,

        // #
        COMMENT,

        // Flow
        FLOWFIELD_SCRIPT_LANGUAGE,
        FLOWFIELD_NAME,
        FLOWFIELD_ID,
        FLOWFIELD_KIND,
        FLOWFIELD_DESCRIPTION,

        // Flow references
        AREAS,
        POINTS,
        INPUTS,
        DISCORD_BOTS,
        TEMPLATES,
        STEPS,

        // FlowArea
        MAIN,
        INSIDE,
        ON_SCREEN,
        RATIO,
        OFFSET,
        AT,
        WINDOW,
        MONITOR,
        PRIMARY,
        PROCESS,
        TITLE,
        SIZE,
        SCALES_WITH,
        TAB,
        WITH_FRAME,
        STARTED_BY,

        // FlowInput
        DEFAULT,
        SECRET,

        // FlowStepTemplate
        CLICK,
        CAPTURED,

        // FlowStep
        DISABLED,
        TO,
        OUT_OF,
        POINT,
        MATCH,
        TEMPLATE,
        ACCURACY,
        IN,
        OPENS,
        WITH,
        WITH_RESULT_OF,
        THROUGH,
        KEEP,
        TIMEOUT,
        NO_TIMEOUT,
        THEN_FORCE,
        AND,
        TIMES,
        FOREVER,
        PASSED,
        FAILED,
        ID,
        MILLISECONDS, // Written onto a number: 800ms, 120dpi, 1920x1080, 16:9
        DPI,
        SIZE_SEPARATOR,
        ASPECT_RATIO_SEPARATOR,
    }
}
