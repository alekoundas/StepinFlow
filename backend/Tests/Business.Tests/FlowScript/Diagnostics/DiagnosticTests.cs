using Business.FlowScript.Diagnostics;
using Core.Enums;

namespace Business.Tests.FlowScript.Diagnostics
{
    public sealed class DiagnosticTests
    {
        [Fact]
        public void An_error_and_a_warning_keep_what_they_are_given()
        {
            Diagnostic error = Diagnostic.Error(DiagnosticCodeEnum.NAME_UNKNOWN, 3, 7, "Nobody is called that.");
            Diagnostic warning = Diagnostic.Warning(DiagnosticCodeEnum.COMMENT_UNATTACHED, 9, 1, "Left out.");

            (error.Code, error.Severity, error.Line, error.Column, error.Message).ShouldBe((DiagnosticCodeEnum.NAME_UNKNOWN, DiagnosticSeverityEnum.ERROR, 3, 7, "Nobody is called that."));
            (warning.Code, warning.Severity, warning.Line, warning.Column, warning.Message).ShouldBe((DiagnosticCodeEnum.COMMENT_UNATTACHED, DiagnosticSeverityEnum.WARNING, 9, 1, "Left out."));
        }

        [Fact]
        public void Written_out_it_says_all_of_it()
        {
            Diagnostic.Error(DiagnosticCodeEnum.NAME_UNKNOWN, 3, 7, "Nobody is called that.").ToString().ShouldBe("ERROR NAME_UNKNOWN at line 3, column 7: Nobody is called that.");
        }
    }
}
