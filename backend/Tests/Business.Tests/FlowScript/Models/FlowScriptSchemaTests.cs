using Business.FlowScript.Diagnostics;
using Business.FlowScript.Models;
using Core.Enums;

namespace Business.Tests.FlowScript.Models
{
    public sealed class FlowScriptSchemaTests
    {
        // A Flow of its own takes a new id, which a file without one must not be read as having.
        [Fact]
        public void A_new_one_is_in_todays_language_and_its_flow_has_no_id()
        {
            FlowScriptSchema schema = new FlowScriptSchema();

            (schema.ScriptLanguageVersion, schema.HasKind, schema.Flow.PublicId).ShouldBe((1, false, Guid.Empty));
        }

        [Fact]
        public void Only_an_error_is_a_reason_to_refuse_a_file()
        {
            FlowScriptSchema schema = new FlowScriptSchema();
            schema.IsValid.ShouldBeTrue();

            schema.Diagnostics.Add(Diagnostic.Warning(DiagnosticCodeEnum.COMMENT_UNATTACHED, 1, 1, "left out"));
            schema.IsValid.ShouldBeTrue();

            schema.Diagnostics.Add(Diagnostic.Error(DiagnosticCodeEnum.TOKEN_UNEXPECTED, 2, 1, "refused"));
            schema.IsValid.ShouldBeFalse();
        }
    }
}
