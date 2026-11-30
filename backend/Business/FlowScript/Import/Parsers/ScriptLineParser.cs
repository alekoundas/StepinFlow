using Business.FlowScript.Catalogs;
using Business.FlowScript.Diagnostics;
using Business.FlowScript.Import.Lexing;
using Business.FlowScript.Import.Parsers.Header;
using Business.FlowScript.Import.Parsers.Steps;
using Business.FlowScript.Import.Parsers.Structure;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Helpers;
using Core.Models.Database;

namespace Business.FlowScript.Import.Parsers
{
    /// <summary>
    /// Which parser choosen to read a line is based on
    /// the current section of the script(header,steps,etc) 
    /// and the first token of the line
    /// </summary>
    internal sealed class ScriptLineParser
    {
        private readonly FlowScriptSchema _flowScriptSchema;
        private readonly ScriptScope _scope; // What the lines above declared, for the parsers to resolve names against.
        private readonly Dictionary<ScriptToken, string> _comments = new Dictionary<ScriptToken, string>(); // Comments for the step below, by their # token.
        private ScriptSymbolEnum? _section; // Null until the first header fields of flow are read.
        private readonly List<string> _descriptionLines = new List<string>(); // The # lines under Description:.
        private readonly List<(FlowStep Step, int LeadingSpaces)> _openSteps = new List<(FlowStep Step, int LeadingSpaces)>(); // Keep parents and last step by indent.

        public ScriptLineParser(FlowScriptSchema flowScriptSchema)
        {
            _flowScriptSchema = flowScriptSchema;
            _scope = new ScriptScope(flowScriptSchema.Diagnostics);
        }

        /// <summary>
        /// Read the line and add changes to FlowScriptSchema.
        /// </summary>
        public void Parse(ScriptLine line)
        {
            // Skip empty lines.
            if (line.Tokens[0].Kind == ScriptTokenKindEnum.END_OF_LINE)
                return;

            // Read first token to decide the parsers: a comment, a section or a flow field (FLOWFIELD_XXXX).
            // null if FLOWFIELD_XXXX.
            ScriptSymbolEnum? symbol = SymbolOf(line.Tokens[0]);

            // Under Description: a comment is a line of it. Anywhere else it waits for the next FlowStep.
            if (symbol == ScriptSymbolEnum.COMMENT)
            {
                string comment = new CommentParser(line.Tokens).Parse();

                if (_section == ScriptSymbolEnum.FLOWFIELD_DESCRIPTION)
                    AddDescriptionLine(comment);
                else
                    _comments.Add(line.Tokens[0], comment);

                return;
            }

            // Only a step takes a comment.
            if (_section != ScriptSymbolEnum.STEPS || IsSection(symbol))
                ReportUnattachedComments();

            // Change section if symbol == DESCRIPTION,AREAS,POINTS,INPUTS,DISCORD_BOTS,TEMPLATES,STEPS
            if (IsSection(symbol))
            {
                _section = new SectionParser(line.Tokens).Parse();
                return;
            }

            // Choose actual line parser.
            switch (_section)
            {
                case null:
                    AddFlowField(symbol, line);
                    break;

                // Only comments are read under Description: and they returned above.
                case ScriptSymbolEnum.FLOWFIELD_DESCRIPTION:
                    throw ScriptSyntaxException.Unexpected(line.Tokens[0], [$"\"{ScriptKeywordCatalog.GetTextOfKeyword(ScriptSymbolEnum.COMMENT)}\""]);

                case ScriptSymbolEnum.AREAS:
                    AddArea(line);
                    break;

                case ScriptSymbolEnum.POINTS:
                    AddPoint(line);
                    break;

                case ScriptSymbolEnum.INPUTS:
                    AddInput(line);
                    break;

                case ScriptSymbolEnum.DISCORD_BOTS:
                    AddDiscordBot(line);
                    break;

                case ScriptSymbolEnum.TEMPLATES:
                    AddTemplate(line);
                    break;

                case ScriptSymbolEnum.STEPS:
                    AddStep(line);
                    break;
            }
        }


        /// <summary>
        /// The end of the file. Check for any leftover comments.
        /// </summary>
        public void Finish()
        {
            ReportUnattachedComments();
        }


        // ================================================================
        // Private methods - comments
        // ================================================================

        // Comments no step came to take. They belong to nothing, so they are dropped with a warning
        // rather than handed to a step further down that they were not written above.
        private void ReportUnattachedComments()
        {
            if (_comments.Count == 0)
                return;

            ScriptToken first = _comments.Keys.First();
            _flowScriptSchema.Diagnostics.Add(Diagnostic.Warning(DiagnosticCodeEnum.COMMENT_UNATTACHED, first.Line, first.Column,
                "A comment belongs to the step below it, and nothing below this one is a step, so it was left out."));

            _comments.Clear();
        }


        // ================================================================
        // Private methods - header
        // ================================================================

        private void AddFlowField(ScriptSymbolEnum? symbol, ScriptLine line)
        {
            switch (symbol)
            {
                case ScriptSymbolEnum.FLOWFIELD_SCRIPT_LANGUAGE:
                    _flowScriptSchema.ScriptLanguageVersion = new ScriptLanguageParser(line.Tokens).Parse();
                    break;

                case ScriptSymbolEnum.FLOWFIELD_NAME:
                    _flowScriptSchema.Flow.Name = new FlowNameParser(line.Tokens).Parse();
                    break;

                case ScriptSymbolEnum.FLOWFIELD_ID:
                    _flowScriptSchema.Flow.PublicId = new FlowIdParser(line.Tokens).Parse();
                    break;

                case ScriptSymbolEnum.FLOWFIELD_KIND:
                    Flow kind = new FlowKindParser(line.Tokens).Parse();
                    _flowScriptSchema.Flow.IsQaTest = kind.IsQaTest;
                    _flowScriptSchema.Flow.IsSubFlow = kind.IsSubFlow;
                    _flowScriptSchema.HasKind = true;
                    break;

                default:
                    throw ScriptSyntaxException.Unexpected(line.Tokens[0], []);
            }
        }

        // One line of the description, the way a code comment of several lines is one # per line.
        private void AddDescriptionLine(string text)
        {
            _descriptionLines.Add(text);
            _flowScriptSchema.Flow.Description = string.Join("\n", _descriptionLines);
        }

        private void AddArea(ScriptLine line)
        {
            FlowArea area = new AreaParser(line.Tokens, _scope).Parse();

            FlowArea? main = _flowScriptSchema.Areas.FirstOrDefault(x => x.IsMain);
            if (area.IsMain && main != null)
            {
                ScriptToken at = line.Tokens.First(x => x.Kind == ScriptTokenKindEnum.KEYWORD && x.Value == ScriptKeywordCatalog.GetTextOfKeyword(ScriptSymbolEnum.MAIN));
                _flowScriptSchema.Diagnostics.Add(Diagnostic.Error(DiagnosticCodeEnum.AREA_MAIN_DUPLICATE, at.Line, at.Column,
                    $"\"{main.Name}\" is already the main area, and a flow works in one window."));
            }

            _flowScriptSchema.Areas.Add(area);
            _scope.Declare(area, TokenOf(area.Name, line.Tokens));
        }

        private void AddPoint(ScriptLine line)
        {
            FlowPoint point = new PointParser(line.Tokens, _scope).Parse();

            _flowScriptSchema.Points.Add(point);
            _scope.Declare(point, TokenOf(point.Name, line.Tokens));
        }

        private void AddInput(ScriptLine line)
        {
            FlowInput input = new InputParser(line.Tokens).Parse();
            input.OrderNumber = _flowScriptSchema.Inputs.Count;

            _flowScriptSchema.Inputs.Add(input);
            _scope.Declare(input, TokenOf(input.Name, line.Tokens));
        }

        // Kept with its line, so a bot this machine does not have is warned about where it is listed.
        private void AddDiscordBot(ScriptLine line)
        {
            DiscordBotReference bot = new DiscordBotParser(line.Tokens).Parse();
            bot.Line = line.Number;

            _scope.Declare(bot, TokenOf(bot.Name, line.Tokens));
        }

        private void AddTemplate(ScriptLine line)
        {
            FlowTemplate template = new TemplateParser(line.Tokens).Parse();

            _scope.Declare(template, line.Tokens[0]);
        }


        // ================================================================
        // Private methods - steps
        // ================================================================

        private void AddStep(ScriptLine line)
        {
            // Disabled  <the step's line, as it is written anyway>
            IReadOnlyList<ScriptToken> tokens = line.Tokens;
            bool isDisabled = SymbolOf(tokens[0]) == ScriptSymbolEnum.DISABLED;
            if (isDisabled)
                tokens = tokens.Skip(1).ToList();

            // Read first token to choose the actual parser.
            FlowStepTypeEnum? type = null;
            if (tokens[0].Kind == ScriptTokenKindEnum.KEYWORD)
                type = ScriptKeywordCatalog.Get<FlowStepTypeEnum>(tokens[0].Value)?.As<FlowStepTypeEnum>();

            if (type == null || (isDisabled && !TreeStepHelper.CanBeDisabled(type.Value)))
                throw ScriptSyntaxException.Unexpected(tokens[0], []);

            FlowStep step;
            try
            {
                step = ParseStep(type.Value, tokens);
            }
            catch (ScriptSyntaxException)
            {
                // Still add in tree, so the lines under it find their parent.
                AddToTree(line, new FlowStep() { FlowStepType = type.Value });
                throw;
            }

            // A sub-flow is another flow, which nothing in this file declares, so what the line names
            // is kept for the import to find.
            if (step.SubFlow != null)
            {
                SubFlowReference subFlow = new SubFlowReference { Name = step.SubFlow.Name, Line = line.Number };
                if (step.SubFlow.PublicId != Guid.Empty)
                    subFlow.PublicId = step.SubFlow.PublicId;

                _flowScriptSchema.SubFlows[step] = subFlow;
                step.SubFlow = null;
            }

            // A bot is this machine's, so the header's line for it is kept for the import to find it by.
            if (step.DiscordBot != null)
            {
                _flowScriptSchema.DiscordBots[step] = _scope.DeclaredDiscordBot(step.DiscordBot.Name);
                step.DiscordBot = null;
            }

            step.IsDisabled = isDisabled;

            // Attach any comments.
            step.CodeComment = string.Join("\n", _comments.Values);
            _comments.Clear();

            AddToTree(line, step);

            // Declared after its line is read, so a step cannot name itself.
            _scope.Declare(step, TokenOf(step.Name, line.Tokens));
        }

        private FlowStep ParseStep(FlowStepTypeEnum type, IReadOnlyList<ScriptToken> tokens)
        {
            switch (type)
            {
                case FlowStepTypeEnum.SEARCH_IMAGE:
                    return new SearchImageParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.SEARCH_TEXT:
                    return new SearchTextParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.CHECK_VALUE:
                    return new CheckValueParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.CURSOR_CLICK:
                    return new CursorClickParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.CURSOR_RELOCATE:
                    return new CursorRelocateParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.CURSOR_DRAG:
                    return new CursorDragParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.CURSOR_SCROLL:
                    return new CursorScrollParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.KEYBOARD_INPUT:
                    return new KeyboardInputParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.WAIT:
                    return new WaitParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.LOOP:
                    return new LoopParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.BREAK:
                    return new BreakParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.SUB_FLOW:
                    return new SubFlowParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.NOTIFY:
                    return new NotifyParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.END_EXECUTION:
                    return new EndExecutionParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.SYSTEM_ACTION:
                    return new SystemActionParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.SYSTEM_COMMAND:
                    return new SystemCommandParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.WINDOW_FOCUS:
                    return new WindowFocusParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.WINDOW_RESIZE:
                    return new WindowResizeParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.WINDOW_RELOCATE:
                    return new WindowRelocateParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.WINDOW_CLOSE:
                    return new WindowCloseParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.STAGE_MARKER:
                    return new StageMarkerParser(tokens, _scope).Parse();

                case FlowStepTypeEnum.SUCCESS:
                case FlowStepTypeEnum.FAILURE:
                    return new BranchParser(tokens, _scope).Parse();

                default:
                    throw new InvalidOperationException($"No parser reads a {type} step.");
            }
        }

        // Places a step in the tree using only its leading spaces
        // The parent is the nearest open step written less deep than this line.
        // Too deep is reported but the step is kept, so the lines below still find their parent.
        private void AddToTree(ScriptLine line, FlowStep step)
        {
            // Remove the last step if last steo was deeper.
            while (_openSteps.Count > 0 && _openSteps[^1].LeadingSpaces >= line.LeadingSpaces)
                _openSteps.RemoveAt(_openSteps.Count - 1);

            FlowStep? parent = null;
            int maxLeadingSpaces = 0;
            if (_openSteps.Count > 0)
            {
                parent = _openSteps[^1].Step;
                maxLeadingSpaces = _openSteps[^1].LeadingSpaces + 1;
            }

            if (line.LeadingSpaces > maxLeadingSpaces)
            {
                _flowScriptSchema.Diagnostics.Add(Diagnostic.Error(DiagnosticCodeEnum.LEADING_SPACES_UNEXPECTED, line.Number, line.Tokens[0].Column,
                    $"Indented too far. Each level is one space, so this line can have at most {maxLeadingSpaces}."));
            }

            step.ParentFlowStep = parent; // Null for the first children of the flow.
            step.OrderNumber = _flowScriptSchema.Steps.Count(x => x.ParentFlowStep == parent);

            _flowScriptSchema.Steps.Add(step);
            _openSteps.Add((step, line.LeadingSpaces));
        }


        // ================================================================
        // Private methods - names
        // ================================================================

        // Where a line's own name was written, for a duplicate to be reported at.
        private static ScriptToken TokenOf(string name, IReadOnlyList<ScriptToken> tokens)
        {
            ScriptToken? token = tokens.FirstOrDefault(x => x.Kind == ScriptTokenKindEnum.QUOTE && x.Value == name);

            return token ?? tokens[0];
        }


        // ================================================================
        // Private methods - first keyword
        // ================================================================

        // The symbol a line opens with, when it opens with one: a comment, a section, a flow field.
        private static ScriptSymbolEnum? SymbolOf(ScriptToken token)
        {
            if (token.Kind != ScriptTokenKindEnum.KEYWORD)
                return null;

            return ScriptKeywordCatalog.Get<ScriptSymbolEnum>(token.Value)?.As<ScriptSymbolEnum>();
        }

        private static bool IsSection(ScriptSymbolEnum? symbol)
        {
            return symbol == ScriptSymbolEnum.FLOWFIELD_DESCRIPTION
                || symbol == ScriptSymbolEnum.AREAS
                || symbol == ScriptSymbolEnum.POINTS
                || symbol == ScriptSymbolEnum.INPUTS
                || symbol == ScriptSymbolEnum.DISCORD_BOTS
                || symbol == ScriptSymbolEnum.TEMPLATES
                || symbol == ScriptSymbolEnum.STEPS;
        }
    }
}
