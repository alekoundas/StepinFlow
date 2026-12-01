using System.Text;

using Business.FlowScript.Models;
using Core.Helpers;
using Core.Models.Database;
using Core.Models.Dtos.FlowScript;

namespace Business.FlowScript.Files
{
    /// <summary>
    /// A flow script on disk: the .sflw, and its template images in the folder named after it,
    /// beside it. Read the same way for an import and for a look before one, and written the way
    /// both read it.
    /// </summary>
    internal static class ScriptFiles
    {
        private static readonly byte[] PNG_SIGNATURE = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        public static async Task<FlowScriptFile> ReadAsync(string scriptPath, CancellationToken ct)
        {
            string script = await File.ReadAllTextAsync(scriptPath, ct);
            string templateFolderPath = TemplateFolderOf(scriptPath);

            // PNGs only, by their bytes as well as their name: anything else is not there, so its template comes without a picture.
            Dictionary<string, byte[]> templates = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(templateFolderPath))
            {
                foreach (string path in Directory.EnumerateFiles(templateFolderPath).Where(IsPngName))
                {
                    byte[] bytes = await File.ReadAllBytesAsync(path, ct);
                    if (bytes.AsSpan().StartsWith(PNG_SIGNATURE))
                        templates[Path.GetFileName(path)] = bytes;
                }
            }

            return new FlowScriptFile
            {
                Script = script,
                TemplateFolderPath = templateFolderPath,
                Templates = templates,
            };
        }

        /// <summary>
        /// Writes the script and its templates' images beside it. Over an earlier one it writes only
        /// what changed and removes the images the flow no longer uses. Returns how many images it has.
        /// </summary>
        public static async Task<int> WriteAsync(string scriptPath, string script, IReadOnlyCollection<FlowTemplate> templates, CancellationToken ct)
        {
            string templateFolderPath = TemplateFolderOf(scriptPath);
            List<FlowTemplate> pictures = templates.Where(x => x.TemplateImage != null).ToList();

            Directory.CreateDirectory(Path.GetDirectoryName(scriptPath) ?? string.Empty);
            if (pictures.Count > 0)
                Directory.CreateDirectory(templateFolderPath);

            foreach (FlowTemplate picture in pictures)
                await WriteIfChangedAsync(Path.Combine(templateFolderPath, picture.Name), picture.TemplateImage!, ct);

            // Every name the flow has, not only the images written: a template imported with its
            // image missing has no bytes, and a file put back by hand is then the only copy.
            HashSet<string> names = templates.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            RemoveUnusedImages(templateFolderPath, names);

            byte[] scriptBytes = Encoding.UTF8.GetBytes(script.ReplaceLineEndings("\n"));
            await WriteIfChangedAsync(scriptPath, scriptBytes, ct);

            return pictures.Count;
        }

        /// <summary>The .sflw files in a folder, newest first, each with the templates in the folder beside it.</summary>
        public static List<FlowScriptFileDto> List(string folderPath)
        {
            if (!Directory.Exists(folderPath))
                return [];

            return Directory.EnumerateFiles(folderPath, "*" + FileNameHelper.SCRIPT_EXTENSION)
                .Select(x => new FlowScriptFileDto
                {
                    Path = x,
                    FileName = Path.GetFileName(x),
                    ModifiedAt = File.GetLastWriteTime(x),
                    TemplateCount = TemplateCountOf(x),
                })
                .OrderByDescending(x => x.ModifiedAt)
                .ToList();
        }

        /// <summary>Named after the script and beside it, so git shows which image changed.</summary>
        public static string TemplateFolderOf(string scriptPath)
        {
            string directory = Path.GetDirectoryName(scriptPath) ?? string.Empty;

            return Path.Combine(directory, Path.GetFileNameWithoutExtension(scriptPath));
        }

        private static int TemplateCountOf(string scriptPath)
        {
            string templateFolderPath = TemplateFolderOf(scriptPath);
            if (!Directory.Exists(templateFolderPath))
                return 0;

            return Directory.EnumerateFiles(templateFolderPath).Count(IsPngName);
        }

        // Top level only, and only PNGs, so whatever else someone keeps in the folder survives.
        private static void RemoveUnusedImages(string templateFolderPath, IReadOnlySet<string> names)
        {
            if (!Directory.Exists(templateFolderPath))
                return;

            List<string> paths = Directory.EnumerateFiles(templateFolderPath, "*", SearchOption.TopDirectoryOnly).ToList();

            foreach (string path in paths)
            {
                string name = Path.GetFileName(path);
                if (IsPngName(name) && !names.Contains(name))
                    File.Delete(path);
            }

            if (!Directory.EnumerateFileSystemEntries(templateFolderPath).Any())
                Directory.Delete(templateFolderPath);
        }

        // Only when the bytes differ, so a file that has not changed keeps its time and git never looks at it.
        private static async Task WriteIfChangedAsync(string path, byte[] bytes, CancellationToken ct)
        {
            if (File.Exists(path))
            {
                byte[] current = await File.ReadAllBytesAsync(path, ct);
                if (current.AsSpan().SequenceEqual(bytes))
                    return;
            }

            await File.WriteAllBytesAsync(path, bytes, ct);
        }

        // Ignoring case, as Windows and macOS find a file; the script's own name is held to lowercase.
        private static bool IsPngName(string path)
        {
            return path.EndsWith(FileNameHelper.TEMPLATE_EXTENSION, StringComparison.OrdinalIgnoreCase);
        }
    }
}
