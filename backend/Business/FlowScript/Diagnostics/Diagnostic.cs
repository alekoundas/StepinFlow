using Core.Enums;

namespace Business.FlowScript.Diagnostics
{
    /// <summary>
    /// Hold the errors and warnings occurred during import.
    /// </summary>
    public sealed class Diagnostic
    {
        public DiagnosticCodeEnum Code { get; }
        public DiagnosticSeverityEnum Severity { get; }
        public int Line { get; }
        public int Column { get; }
        public string Message { get; }

        private Diagnostic(DiagnosticCodeEnum code, DiagnosticSeverityEnum severity, int line, int column, string message)
        {
            Code = code;
            Severity = severity;
            Line = line;
            Column = column;
            Message = message;
        }

        public static Diagnostic Error(DiagnosticCodeEnum code, int line, int column, string message)
        {
            return new Diagnostic(code, DiagnosticSeverityEnum.ERROR, line, column, message);
        }

        public static Diagnostic Warning(DiagnosticCodeEnum code, int line, int column, string message)
        {
            return new Diagnostic(code, DiagnosticSeverityEnum.WARNING, line, column, message);
        }

        // What a test that expected none prints.
        public override string ToString()
        {
            return $"{Severity} {Code} at line {Line}, column {Column}: {Message}";
        }
    }
}
