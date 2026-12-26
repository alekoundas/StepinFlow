using Core.Enums;
using Core.Models.Dtos.FlowScript;

namespace Business.FlowScript.Diagnostics
{
    /// <summary>
    /// Diagnostics as the pages get them.
    /// </summary>
    internal static class DiagnosticMapper
    {
        /// <summary>The diagnostics of one severity, in the order they were found.</summary>
        public static List<FlowScriptErrorDto> ToDtos(IReadOnlyList<Diagnostic> diagnostics, DiagnosticSeverityEnum severity)
        {
            return diagnostics
                .Where(x => x.Severity == severity)
                .Select(x => new FlowScriptErrorDto
                {
                    Line = x.Line,
                    Column = x.Column,
                    Message = x.Message,
                    Code = x.Code.ToString(),
                    Severity = x.Severity.ToString(),
                })
                .ToList();
        }
    }
}
