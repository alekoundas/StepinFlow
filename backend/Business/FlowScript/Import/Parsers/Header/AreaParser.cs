using System.Drawing;

using Business.FlowScript.Enums;
using Business.FlowScript.Models;
using Core.Enums;
using Core.Models.Database;

namespace Business.FlowScript.Import.Parsers.Header
{
    internal sealed class AreaParser : BaseParser<FlowArea>
    {
        private readonly ScriptScope _scope;

        public AreaParser(IReadOnlyList<ScriptToken> tokens, ScriptScope scope) : base(tokens)
        {
            _scope = scope;
        }

        public override FlowArea Parse()
        {
            // <[ name ]>   [main]   window process <[ x ]> [tab <[ address ]> | [title is <[ y ]>] [with frame]] [started by <[ command ]>] | monitor primary | monitor <[ device ]> | on screen placement | inside <[ area ]> placement   [scales with dpi | scales with area 16:9]   [at 120dpi]
            ExpectKeyword(ScriptSymbolEnum.QUOTE_OPEN);
            string name = ExtractText();
            ExpectKeyword(ScriptSymbolEnum.QUOTE_CLOSE);

            FlowArea area = new FlowArea() { Name = name };
            area.IsMain = ExpectOptionalKeyword(ScriptSymbolEnum.MAIN);

            if (ExpectOptionalKeyword(ScriptSymbolEnum.WINDOW))
            {
                area.Type = FlowAreaTypeEnum.APPLICATION;

                ExpectKeyword(ScriptSymbolEnum.PROCESS);
                ExpectKeyword(ScriptSymbolEnum.QUOTE_OPEN);
                area.ProcessName = ExtractText();
                ExpectKeyword(ScriptSymbolEnum.QUOTE_CLOSE);

                // The window above is the browser, and this picks the tab in it, by its address. A
                // browser's title is its front tab's, so a tab names none.
                if (ExpectOptionalKeyword(ScriptSymbolEnum.TAB))
                {
                    area.Type = FlowAreaTypeEnum.BROWSER_TAB;

                    ExpectKeyword(ScriptSymbolEnum.QUOTE_OPEN);
                    area.TabAddress = ExtractText();
                    ExpectKeyword(ScriptSymbolEnum.QUOTE_CLOSE);
                }
                else
                {
                    if (ExpectOptionalKeyword(ScriptSymbolEnum.TITLE))
                    {
                        area.TitleMatchMode = ExtractKeyword<TitleMatchModeEnum>();
                        ExpectKeyword(ScriptSymbolEnum.QUOTE_OPEN);
                        area.TitlePattern = ExtractText();
                        ExpectKeyword(ScriptSymbolEnum.QUOTE_CLOSE);
                    }

                    area.IgnoreWindowBorders = !ExpectOptionalKeyword(ScriptSymbolEnum.WITH_FRAME);
                }

                // What a launch of it starts when it is not open.
                if (ExpectOptionalKeyword(ScriptSymbolEnum.STARTED_BY))
                {
                    ExpectKeyword(ScriptSymbolEnum.QUOTE_OPEN);
                    area.LaunchCommand = ExtractText();
                    ExpectKeyword(ScriptSymbolEnum.QUOTE_CLOSE);
                }
            }
            // Empty is the primary monitor. A device is quoted, so one called primary is not mistaken for it.
            else if (ExpectOptionalKeyword(ScriptSymbolEnum.MONITOR))
            {
                area.Type = FlowAreaTypeEnum.MONITOR;

                if (!ExpectOptionalKeyword(ScriptSymbolEnum.PRIMARY))
                {
                    ExpectKeyword(ScriptSymbolEnum.QUOTE_OPEN);
                    area.MonitorDeviceName = ExtractText();
                    ExpectKeyword(ScriptSymbolEnum.QUOTE_CLOSE);
                }
            }
            // Screen coordinates: right on the machine it was made on and nowhere else.
            else if (ExpectOptionalKeyword(ScriptSymbolEnum.ON_SCREEN))
            {
                area.Type = FlowAreaTypeEnum.CUSTOM;
                ExpectPlacement(area);
            }
            // The main area is the window itself, never a region inside another, so only the forms
            // above can follow it - and this fails naming them.
            else if (area.IsMain)
            {
                ExpectKeyword(ScriptSymbolEnum.WINDOW);
            }
            else
            {
                ExpectKeyword(ScriptSymbolEnum.INSIDE);
                area.Type = FlowAreaTypeEnum.CUSTOM;

                ExpectKeyword(ScriptSymbolEnum.QUOTE_OPEN);
                ScriptToken at = CurrentToken;
                area.ParentFlowArea = _scope.ParentArea(ExtractText(), at);
                ExpectKeyword(ScriptSymbolEnum.QUOTE_CLOSE);

                ExpectPlacement(area);
            }

            // Both optional: no setting inherits the parent's, and no DPI leaves pixels as they are.
            // Area size names the shape of the game's picture.
            if (ExpectOptionalKeyword(ScriptSymbolEnum.SCALES_WITH))
            {
                area.ScalesWith = ExtractKeyword<ScalesWithEnum>();

                if (area.ScalesWith == ScalesWithEnum.AREA)
                {
                    Size aspectRatio = ExtractAspectRatio();
                    area.AspectRatioWidth = aspectRatio.Width;
                    area.AspectRatioHeight = aspectRatio.Height;
                }
            }

            if (ExpectOptionalKeyword(ScriptSymbolEnum.AT))
                area.AuthoredDpi = ExtractDpi();

            ExpectEnd();

            return area;
        }


        // ================================================================
        // Private methods
        // ================================================================

        // ratio x y size w h | offset x y size w h
        private void ExpectPlacement(FlowArea area)
        {
            if (ExpectOptionalKeyword(ScriptSymbolEnum.RATIO))
            {
                area.SizingMode = AreaSizingModeEnum.RATIO;
                area.RatioX = ExtractFloat();
                area.RatioY = ExtractFloat();

                ExpectKeyword(ScriptSymbolEnum.SIZE);
                area.RatioWidth = ExtractFloat();
                area.RatioHeight = ExtractFloat();
                return;
            }

            ExpectKeyword(ScriptSymbolEnum.OFFSET);
            area.SizingMode = AreaSizingModeEnum.ABSOLUTE_PX;
            area.LocationX = ExtractInteger();
            area.LocationY = ExtractInteger();

            ExpectKeyword(ScriptSymbolEnum.SIZE);
            area.Width = ExtractInteger();
            area.Height = ExtractInteger();
        }
    }
}
