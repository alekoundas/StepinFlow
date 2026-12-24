using Platform.Linux.Tests.Input;
using Platform.Linux.Windowing;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Platform.Linux.Tests.Native
{
    /// <summary>
    /// Every P/Invoke in Platform.Linux, bound to its library and never called, so it needs no
    /// desktop.
    /// </summary>
    public sealed class NativeImportTests
    {
        // Most of the C library's are called only on a real desktop, where a misspelt one would first fail.
        [Fact]
        public void Every_native_import_resolves_against_its_library()
        {
            TestKeymap.SkipUnlessInstalled();
            List<MethodInfo> imports = typeof(WindowService).Assembly.GetTypes()
                .SelectMany(x => x.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(x => x.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
                .ToList();
            List<string> unresolved = new List<string>();

            foreach (MethodInfo import in imports)
            {
                try
                {
                    Marshal.Prelink(import);
                }
                catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
                {
                    unresolved.Add($"{import.DeclaringType?.Name}.{import.Name}: {ex.Message}");
                }
            }

            imports.ShouldContain(x => x.Name.Contains("sflw_keymap_read"));
            unresolved.ShouldBeEmpty();
        }
    }
}
