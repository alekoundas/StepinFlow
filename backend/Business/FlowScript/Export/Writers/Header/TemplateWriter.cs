using Business.FlowScript.Catalogs;
using Business.FlowScript.Enums;
using Core.Models.Database;
using System.Globalization;

namespace Business.FlowScript.Export.Writers.Header
{
    internal sealed class TemplateWriter : BaseWriter
    {
        private readonly FlowTemplate _template;

        public TemplateWriter(FlowTemplate template)
        {
            _template = template;
        }

        protected override void Compose()
        {
            // <[ a.png ]>   click 120 40   [captured 800x600] [at 120dpi]
            WriteQuote(_template.Name);
            WriteGapUntil(TEMPLATE_GAP_UNTIL);

            WriteKeyword(ScriptSymbolEnum.CLICK);
            WriteNumber(_template.ClickOffsetX);
            WriteNumber(_template.ClickOffsetY);

            // "captured 800x600 at 120dpi" reads as one phrase, so it is one clause apart from the click.
            bool isCaptured = _template.AuthoredFlowAreaWidth > 0 && _template.AuthoredFlowAreaHeight > 0;
            bool hasDpi = _template.AuthoredDpi > 0;

            if (isCaptured || hasDpi)
                WriteGap();

            if (isCaptured)
            {
                WriteKeyword(ScriptSymbolEnum.CAPTURED);

                string separator = ScriptKeywordCatalog.GetTextOfKeyword(ScriptSymbolEnum.SIZE_SEPARATOR);
                string widthText = _template.AuthoredFlowAreaWidth.ToString(CultureInfo.InvariantCulture);
                string heightText = _template.AuthoredFlowAreaHeight.ToString(CultureInfo.InvariantCulture);

                WriteText(widthText + separator + heightText);
            }

            if (hasDpi)
            {
                WriteKeyword(ScriptSymbolEnum.AT);
                WriteDpi(_template.AuthoredDpi);
            }
        }
    }
}
