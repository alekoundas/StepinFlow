using Business.FlowScript.Diagnostics;
using Core.Enums;
using Core.Models.Dtos.FlowScript;

namespace Business.Tests.FlowScript.Diagnostics
{
    public sealed class DiagnosticMapperTests
    {
        [Fact]
        public void A_page_gets_the_ones_of_one_severity_in_the_order_they_were_found()
        {
            Diagnostic[] diagnostics =
            [
                Diagnostic.Warning(DiagnosticCodeEnum.COMMENT_UNATTACHED, 9, 1, "Left out."),
                Diagnostic.Error(DiagnosticCodeEnum.NAME_UNKNOWN, 7, 3, "Nobody is called that."),
                Diagnostic.Error(DiagnosticCodeEnum.FLOW_LINE_MISSING, 1, 2, "No flow."),
            ];

            DiagnosticMapper.ToDtos(diagnostics, DiagnosticSeverityEnum.ERROR).ShouldBeEquivalentTo(new List<FlowScriptErrorDto>
            {
                new FlowScriptErrorDto { Line = 7, Column = 3, Message = "Nobody is called that.", Code = "NAME_UNKNOWN", Severity = "ERROR" },
                new FlowScriptErrorDto { Line = 1, Column = 2, Message = "No flow.", Code = "FLOW_LINE_MISSING", Severity = "ERROR" },
            });
            DiagnosticMapper.ToDtos(diagnostics, DiagnosticSeverityEnum.WARNING).ShouldBeEquivalentTo(new List<FlowScriptErrorDto>
            {
                new FlowScriptErrorDto { Line = 9, Column = 1, Message = "Left out.", Code = "COMMENT_UNATTACHED", Severity = "WARNING" },
            });
            DiagnosticMapper.ToDtos([], DiagnosticSeverityEnum.ERROR).ShouldBeEmpty();
        }
    }
}
