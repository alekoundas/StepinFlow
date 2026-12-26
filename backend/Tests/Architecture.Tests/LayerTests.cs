using System.Reflection;

using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;

using Business.FlowScript.Diagnostics;
using Business.FlowScript.Models;
using Business.Input;

using Core.Ports;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

using SolutionArchitecture = ArchUnitNET.Domain.Architecture;

namespace Architecture.Tests
{
    /// <summary>
    /// Test:
    /// 1) Project references are correct between them.
    /// 2) Certain core libraries are used only by a specific project
    /// 3) Other features reach the flow script through FlowScriptService, and its scanner and printer touch no database
    /// 4) Everything above the platform projects uses the mouse, the keyboard and the global hook through Business/Input
    /// 5) Native calls are declared only in the Native folders of the platform projects
    /// 6) Every project but Core exposes only what another project uses
    /// </summary>
    public sealed class LayerTests
    {
        private const string FLOW_SCRIPT = @"^Business\.FlowScript(\..+)?$";
        private const string INSIDE_FLOW_SCRIPT = @"^Business\.FlowScript\..+$";
        private const string SCANNER_AND_PRINTER = @"^Business\.FlowScript\.(Import|Export)(\..+)?$";
        private const string DATA_SERVICES = @"^Business\.Flows\.DataService(\..+)?$";

        private static readonly Assembly Core = Assembly.Load("Core");
        private static readonly Assembly DataAccess = Assembly.Load("DataAccess");
        private static readonly Assembly Business = Assembly.Load("Business");
        private static readonly Assembly Transport = Assembly.Load("Transport");
        private static readonly Assembly PlatformShared = Assembly.Load("Platform.Shared");
        private static readonly Assembly PlatformWindows = Assembly.Load("Platform.Windows");
        private static readonly Assembly PlatformLinux = Assembly.Load("Platform.Linux");
        private static readonly Assembly App = Assembly.Load("App");

        private static readonly SolutionArchitecture Solution = new ArchLoader()
            .LoadAssemblies(Core, DataAccess, Business, Transport, PlatformShared, PlatformWindows, PlatformLinux, App)
            .Build();


        // 1) Dependences - References
        [Fact]
        public void Core_depends_on_no_other_project()
        {
            Types().That().ResideInAssembly(Core)
                .Should().NotDependOnAny(Types().That().ResideInAssembly(DataAccess, Business, Transport, PlatformShared, PlatformWindows, PlatformLinux, App))
                .Check(Solution);
        }

        [Fact]
        public void DataAccess_depends_on_Core_alone()
        {
            Types().That().ResideInAssembly(DataAccess)
                .Should().NotDependOnAny(Types().That().ResideInAssembly(Business, Transport, PlatformShared, PlatformWindows, PlatformLinux, App))
                .Check(Solution);
        }

        [Fact]
        public void Business_never_touches_the_machine_or_the_transport()
        {
            Types().That().ResideInAssembly(Business)
                .Should().NotDependOnAny(Types().That().ResideInAssembly(Transport, PlatformShared, PlatformWindows, PlatformLinux, App))
                .Check(Solution);
        }

        [Fact]
        public void Transport_never_touches_the_machine()
        {
            Types().That().ResideInAssembly(Transport)
                .Should().NotDependOnAny(Types().That().ResideInAssembly(PlatformShared, PlatformWindows, PlatformLinux, App))
                .Check(Solution);
        }

        [Fact]
        public void Platform_Shared_depends_on_Core_alone()
        {
            Types().That().ResideInAssembly(PlatformShared)
                .Should().NotDependOnAny(Types().That().ResideInAssembly(DataAccess, Business, Transport, PlatformWindows, PlatformLinux, App))
                .Check(Solution);
        }

        [Fact]
        public void Platform_Windows_depends_on_Core_alone()
        {
            Types().That().ResideInAssembly(PlatformWindows)
                .Should().NotDependOnAny(Types().That().ResideInAssembly(DataAccess, Business, Transport, PlatformShared, PlatformLinux, App))
                .Check(Solution);
        }

        [Fact]
        public void Platform_Linux_depends_on_Core_alone()
        {
            Types().That().ResideInAssembly(PlatformLinux)
                .Should().NotDependOnAny(Types().That().ResideInAssembly(DataAccess, Business, Transport, PlatformShared, PlatformWindows, App))
                .Check(Solution);
        }


        // 2) Libraries
        [Theory]
        [InlineData("OpenCvSharp")]
        [InlineData("LibGit2Sharp")]
        public void Only_Platform_Shared_uses_a_native_library(string library)
        {
            List<string> users = new[] { Core, DataAccess, Business, Transport, PlatformShared, PlatformWindows, PlatformLinux, App }
                .Where(x => x.GetReferencedAssemblies().Any(r => r.Name != null && r.Name.StartsWith(library, StringComparison.Ordinal)))
                .Select(x => x.GetName().Name ?? string.Empty)
                .ToList();

            // Platform.Shared is in the list on purpose: a misspelt library would otherwise pass.
            users.ShouldBe(["Platform.Shared"]);
        }

        [Fact]
        public void Only_Platform_Shared_and_Platform_Windows_use_SharpHook()
        {
            List<string> users = new[] { Core, DataAccess, Business, Transport, PlatformShared, PlatformWindows, PlatformLinux, App }
                .Where(x => x.GetReferencedAssemblies().Any(r => r.Name != null && r.Name.StartsWith("SharpHook", StringComparison.Ordinal)))
                .Select(x => x.GetName().Name ?? string.Empty)
                .ToList();

            // The global hook is the same everywhere; the presses are each system's own, and only Windows makes them through SharpHook.
            users.ShouldBe(["Platform.Shared", "Platform.Windows"]);
        }

        [Fact]
        public void Only_the_transport_uses_AutoMapper()
        {
            List<string> users = new[] { Core, DataAccess, Business, Transport, PlatformShared, PlatformWindows, PlatformLinux, App }
                .Where(x => x.GetReferencedAssemblies().Any(r => r.Name == "AutoMapper"))
                .Select(x => x.GetName().Name ?? string.Empty)
                .ToList();

            users.ShouldBe(["Transport"]);
        }

        [Fact]
        public void Core_uses_nothing_but_the_framework()
        {
            string framework = Path.GetDirectoryName(typeof(object).Assembly.Location) ?? string.Empty;

            List<string> outside = Core.GetReferencedAssemblies()
                .Where(x => !Path.GetDirectoryName(Assembly.Load(x).Location)!.Equals(framework, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Name ?? string.Empty)
                .ToList();

            outside.ShouldBeEmpty();
        }


        // 3) The flow script
        // The five other features still share move to Core with Diagnostic (TODO.md, Flow script).
        [Fact]
        public void Outside_the_flow_script_only_its_service_and_its_shared_types_are_used()
        {
            Types().That().DoNotResideInNamespaceMatching(FLOW_SCRIPT)
                .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(INSIDE_FLOW_SCRIPT)
                    .And().AreNot(typeof(FlowScriptSchema), typeof(SubFlowReference), typeof(DiscordBotReference), typeof(Diagnostic), typeof(DiagnosticMapper)))
                .Check(Solution);
        }

        [Fact]
        public void The_scanner_and_the_printer_never_touch_the_database()
        {
            Types().That().ResideInNamespaceMatching(SCANNER_AND_PRINTER)
                .Should().NotDependOnAny(Types().That().ResideInAssembly(DataAccess).Or().ResideInNamespaceMatching(DATA_SERVICES))
                .Check(Solution);
        }


        // 4) The mouse, the keyboard and the global hook
        [Fact]
        public void Only_the_input_services_use_the_system_s_own()
        {
            Types().That().ResideInAssembly(Business, Transport)
                .And().AreNot(typeof(MouseService), typeof(KeyboardService), typeof(InputListenerService))
                .Should().NotDependOnAny(typeof(IMousePlatform), typeof(IKeyboardPlatform), typeof(IInputListenerPlatform))
                .Check(Solution);
        }


        // 5) Native calls
        [Fact]
        public void Only_the_Native_folders_declare_native_calls()
        {
            BindingFlags declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;

            List<string> namespaces = new[] { Core, DataAccess, Business, Transport, PlatformShared, PlatformWindows, PlatformLinux, App }
                .SelectMany(x => x.GetTypes())
                .Where(x => x.IsImport || x.GetMethods(declared).Any(m => m.Attributes.HasFlag(MethodAttributes.PinvokeImpl)))
                .Select(x => x.Namespace ?? string.Empty)
                .Distinct()
                .ToList();

            namespaces.ShouldBe(["Platform.Windows.Native", "Platform.Linux.Native"]);
        }


        // 6) What a project exposes
        [Fact]
        public void A_class_is_public_only_if_another_project_uses_it()
        {
            HashSet<string> usedByOthers = Solution.Types
                .SelectMany(x => x.Dependencies)
                .Where(x => !x.Origin.Assembly.Equals(x.Target.Assembly))
                .Select(x => x.Target.FullName)
                .ToHashSet();

            List<string> unused = new[] { DataAccess, Business, Transport, PlatformShared, PlatformWindows, PlatformLinux, App }
                .SelectMany(x => x.GetExportedTypes())
                .Where(x => x.Namespace != "DataAccess.Migrations") // EF writes each one as public.
                .Select(x => x.FullName ?? string.Empty)
                .Where(x => !usedByOthers.Contains(x))
                .ToList();

            unused.ShouldBe(
            [
                // Taken or given by what another project uses, so the compiler wants them public.
                "Business.FlowScript.Diagnostics.Diagnostic",
                "Business.FlowScript.Models.DiscordBotReference",
                "Business.FlowScript.Models.FlowScriptSchema",
                "Business.FlowScript.Models.SubFlowReference",
                "Business.Flows.DataService.BaseDataService",
                "Business.Flows.DataService.DataHandlers.DiscordBotDataService",
                "Business.Recording.Models.Session.RecordedPress",
                "Business.Repository.FlowChangeQueue",
                "Transport.Ipc.IIpcDispatcher",
                "Transport.Ipc.Models.IpcCall",
                "Transport.Ipc.Protobuf.IpcBroadcast",
                "Transport.Ipc.Protobuf.IpcRequest",
                "Transport.Ipc.Protobuf.IpcResponse",
                // Only App's Linux build uses it, and the App loaded here is Windows'.
                "Platform.Linux.PlatformLinuxRegistration",
            ], ignoreOrder: true);
        }
    }
}
