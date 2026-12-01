using Business.FlowScript.Models;
using Core.Models.Database;
using Core.Models.Dtos.FlowScript;

namespace Business.FlowScript
{
    public interface IFlowScriptService
    {
        /// <summary>
        /// Replaces a flow with what a .sflw file says it is. Parse, validate, then replace: a
        /// typo leaves the existing flow untouched rather than half written.
        /// </summary>
        Task<FlowScriptImportResultDto> ImportAsync(string scriptPath, CancellationToken ct = default);

        /// <summary>
        /// The same, from text that is not on disk yet - what a model hands back after editing a
        /// script. Each template's image is taken from <paramref name="templates"/> by its name.
        /// </summary>
        Task<FlowScriptImportResultDto> ImportTextAsync(string script, IReadOnlyDictionary<string, byte[]> templates, CancellationToken ct = default);

        /// <summary>Writes the script and its template images in the app's export path.</summary>
        Task<FlowScriptExportResultDto> ExportAsync(int flowId, string? folderPath = null, CancellationToken ct = default);

        /// <summary>A flow as script text, with nothing written to disk.</summary>
        Task<string> RenderAsync(int flowId, CancellationToken ct = default);

        /// <summary>A flow as the linked rows a script reads into, template images included: what a draft is built on.</summary>
        Task<FlowScriptSchema> LoadAsync(int flowId, CancellationToken ct = default);

        /// <summary>The .sflw files in a folder, newest first, each with the templates in the folder beside it.</summary>
        List<FlowScriptFileDto> ListScripts(string folderPath);

        /// <summary>Script text read into the linked rows it describes, with what is wrong with it. Nothing is saved.</summary>
        FlowScriptSchema Read(string script);

        /// <summary>
        /// A script read into the rows an import saves, each template given its image by its name,
        /// with nothing saved: for a caller that saves several flows in one transaction.
        /// </summary>
        FlowScriptSchema Read(string script, IReadOnlyDictionary<string, byte[]> templates);

        /// <summary>
        /// A flow as the text that goes in a repository. Deterministic: the same flow writes the
        /// same bytes, which is what makes a round trip testable.
        /// </summary>
        string Write(FlowScriptSchema schema);

        /// <summary>
        /// What importing a .sflw file would do, with nothing saved: read and scanned as an import
        /// reads it, its templates looked for beside it, and the flow it would replace or the name
        /// it would clash with.
        /// </summary>
        Task<FlowScriptPreviewDto> PreviewImportAsync(string scriptPath, CancellationToken ct = default);

        /// <summary>
        /// What a step's script line would be, for a step still being edited: the area, points,
        /// steps and sub-flow it names are read by id. Nothing is saved.
        /// </summary>
        Task<FlowStepScriptLineDto> PreviewStepLineAsync(FlowStep step, CancellationToken ct = default);
    }
}
