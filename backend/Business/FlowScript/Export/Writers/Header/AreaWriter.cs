using Business.FlowScript.Catalogs;
using Business.FlowScript.Enums;
using Core.Enums;
using Core.Models.Database;
using System.Globalization;

namespace Business.FlowScript.Export.Writers.Header
{
    internal sealed class AreaWriter : BaseWriter
    {
        private readonly FlowArea _area;

        public AreaWriter(FlowArea area)
        {
            _area = area;
        }

        protected override void Compose()
        {
            // <[ name ]>   [main]   window process <[ x ]> [title is <[ y ]>] [tab url contains <[ z ]>] [with frame] | monitor primary | monitor <[ device ]> | on screen placement | inside <[ area ]> placement   [scales with dpi | scales with area 16:9]   [at 120dpi]
            WriteQuote(_area.Name);
            WriteGapUntil(NAME_GAP_UNTIL);

            if (_area.IsMain)
            {
                WriteKeyword(ScriptSymbolEnum.MAIN);
                WriteGap();
            }

            WriteLocation();

            // Both left out when unset: no setting inherits the parent's, and no DPI leaves pixels as they are.
            if (_area.ScalesWith != null)
            {
                WriteGap();
                WriteKeyword(ScriptSymbolEnum.SCALES_WITH);
                WriteKeyword(_area.ScalesWith.Value);

                if (_area.ScalesWith == ScalesWithEnum.AREA)
                {
                    string separator = ScriptKeywordCatalog.GetTextOfKeyword(ScriptSymbolEnum.ASPECT_RATIO_SEPARATOR);
                    string widthText = _area.AspectRatioWidth.ToString(CultureInfo.InvariantCulture);
                    string heightText = _area.AspectRatioHeight.ToString(CultureInfo.InvariantCulture);

                    WriteText(widthText + separator + heightText);
                }
            }

            if (_area.AuthoredDpi > 0)
            {
                WriteGap();
                WriteKeyword(ScriptSymbolEnum.AT);
                WriteDpi(_area.AuthoredDpi);
            }
        }


        // ================================================================
        // Private methods
        // ================================================================

        // A window, a monitor, the screen, or inside another area.
        private void WriteLocation()
        {
            if (_area.ParentFlowArea != null)
            {
                WriteKeyword(ScriptSymbolEnum.INSIDE);
                WriteQuote(_area.ParentFlowArea.Name);
                WriteGap();
                WritePlacement();
                return;
            }

            switch (_area.Type)
            {
                // Empty is the primary monitor, and "primary" is a bare word so a device cannot be mistaken for it.
                case FlowAreaTypeEnum.MONITOR:
                    WriteKeyword(ScriptSymbolEnum.MONITOR);

                    if (_area.MonitorDeviceName.Length == 0)
                        WriteKeyword(ScriptSymbolEnum.PRIMARY);
                    else
                        WriteQuote(_area.MonitorDeviceName);
                    break;

                case FlowAreaTypeEnum.CUSTOM:
                    WriteKeyword(ScriptSymbolEnum.ON_SCREEN);
                    WriteGap();
                    WritePlacement();
                    break;

                default:
                    WriteKeyword(ScriptSymbolEnum.WINDOW);
                    WriteKeyword(ScriptSymbolEnum.PROCESS);
                    WriteQuote(_area.ProcessName);

                    // The window above is the browser, and this picks the tab in it, by its address.
                    if (_area.Type == FlowAreaTypeEnum.BROWSER_TAB)
                    {
                        WriteGap();
                        WriteKeyword(ScriptSymbolEnum.TAB);
                        WriteQuote(_area.TabAddress);
                    }
                    else
                    {
                        if (!string.IsNullOrWhiteSpace(_area.TitlePattern))
                        {
                            WriteKeyword(ScriptSymbolEnum.TITLE);
                            WriteKeyword(_area.TitleMatchMode);
                            WriteQuote(_area.TitlePattern);
                        }

                        // Without it the area leaves out the title bar and borders, which is nearly always wanted.
                        if (!_area.IgnoreWindowBorders)
                        {
                            WriteGap();
                            WriteKeyword(ScriptSymbolEnum.WITH_FRAME);
                        }
                    }

                    if (_area.LaunchCommand.Length > 0)
                    {
                        WriteGap();
                        WriteKeyword(ScriptSymbolEnum.STARTED_BY);
                        WriteQuote(_area.LaunchCommand);
                    }
                    break;
            }
        }

        // ratio x y  size w h | offset x y  size w h
        private void WritePlacement()
        {
            if (_area.SizingMode == AreaSizingModeEnum.RATIO)
            {
                WriteKeyword(ScriptSymbolEnum.RATIO);
                WriteRatio(_area.RatioX);
                WriteRatio(_area.RatioY);
                WriteGap(2);
                WriteKeyword(ScriptSymbolEnum.SIZE);
                WriteRatio(_area.RatioWidth);
                WriteRatio(_area.RatioHeight);
                return;
            }

            WriteKeyword(ScriptSymbolEnum.OFFSET);
            WriteNumber(_area.LocationX);
            WriteNumber(_area.LocationY);
            WriteGap(2);
            WriteKeyword(ScriptSymbolEnum.SIZE);
            WriteNumber(_area.Width);
            WriteNumber(_area.Height);
        }
    }
}
