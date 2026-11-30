namespace Core.Enums
{
    public enum DiagnosticCodeEnum
    {
        // Any line: the message and the column say which token and what could have stood there.
        TOKEN_UNEXPECTED,

        // Header: a newer script language than this app reads, no flow line, or a name that cannot be the file the flow exports to.
        SCRIPT_LANGUAGE_NEWER,
        FLOW_LINE_MISSING,
        FLOW_NAME_INVALID,

        // Templates: one a step names with no line above it, one described twice, one not named .png.
        TEMPLATE_UNKNOWN,
        TEMPLATE_DUPLICATE,
        TEMPLATE_NOT_PNG,

        // Steps
        LEADING_SPACES_UNEXPECTED,

        // Comments: one with no step below it.
        COMMENT_UNATTACHED,

        // Names: one used before anything above declares it, one declared twice.
        NAME_UNKNOWN,
        NAME_DUPLICATE,

        // Areas: one inside an area that is already inside another, a second one marked main.
        AREA_TOO_DEEP,
        AREA_MAIN_DUPLICATE,

        // Outside the file: no file at the path, or another flow already has its name.
        FILE_MISSING,
        FLOW_NAME_TAKEN,

        // Sub-flows, found as the file is imported: none by that Id or name, or a flow that is not a sub-flow.
        SUB_FLOW_UNKNOWN,
        SUB_FLOW_NOT_CALLABLE,

        // Discord bots: one a Notify names that Discord Bots above does not list, one listed twice,
        // and, found as the file is imported, one no bot on this machine is called.
        DISCORD_BOT_UNDECLARED,
        DISCORD_BOT_DUPLICATE,
        DISCORD_BOT_UNKNOWN,

        // A model's answer: not the JSON asked for, a flow line or id it changed, a template the
        // draft did not cut, an input it did not rename through the map, a bot the draft did not name.
        ANSWER_UNREADABLE,
        FLOW_CHANGED,
        TEMPLATE_NOT_CUT,
        INPUT_NOT_RENAMED,
        DISCORD_BOT_NOT_GIVEN,
    }
}
