# StepinFlow — Project Reference

> The whole application in one document: what it is for, how it is built, what exists today, and
> what is knowingly unfinished. Written to be read top to bottom by a person joining the project,
> or pasted into a model as context.
>
> `backend/Core/AiDocuments/Reference/flow-format.md` holds the flow script grammar and is kept
> separate on purpose — it is a specification you read while writing a parser, not prose. It sits
> with the AI documents because a model revising a script is given it whole, and the assistant
> searches it. `PLAN.md` is the build order and holds only open work. `TODO.md` is everything
> deferred.
>
> Where a section describes something not built yet, it says so and names the `PLAN.md` phase.
>
> Last synced with the repo: 2026-09-26.

---

## 1. What it is and who it's for

StepinFlow turns a QA tester's recording into a test that runs on every build.

A tester records what they do to an application. The recording becomes a flow: a tree of typed
steps that clicks, types, waits, reads the screen and branches on what it finds. That flow then
runs unattended — at several screen sizes, against several rows of data — and reports which checks
passed.

There are no selectors, no DOM and no code. Everything works from what is on screen: a template
image, or text read by OCR. So it does not matter whether the application under test is a website,
a desktop program, or something nobody has ever written an automation library for.

**Who it is for.** A QA tester who knows the application and does not write code. Secondarily the
developer who has to work out why the pipeline went red, and who will read the test as a file in a
pull request rather than opening the app at all.

### What makes it different

Record-and-replay tools have existed for twenty years and testers do not trust them, because a
recording breaks the first time anything moves and nobody can tell why. Three things answer that:

**A recording is not a test until it has validated.** A freshly recorded flow has been seen working
once, by the person who recorded it, on their machine. That is not the same as being a test, and
the app says so rather than letting a green suite prove nothing.

**A failure is diagnosed, not just reported.** The screenshots, the templates it was looking for,
the flow as text, and a model that has read the customer's own requirements all go into explaining
what went wrong.

**The test is a file in the customer's repository.** Reviewable in a pull request by someone who
has never opened the app, with `git log` and `git blame` as its version history.

---

## 2. Architecture

### The layout

Eight projects. The dependency arrows are the design; everything else is detail.

```
App ──→ Transport ──→ Business ──→ DataAccess ──→ Core
 ├────→ Platform.Shared ──────────────────────→ Core
 ├────→ Platform.Windows ─────────────────────→ Core
 └────→ Platform.Linux ───────────────────────→ Core
```

| Project | Target | Holds | References |
|---|---|---|---|
| `Core` | `net10.0` | Models, DTOs, enums, ports, pure logic | — |
| `DataAccess` | `net10.0` | `AppDbContext`, configurations, migrations | Core |
| `Platform.Shared` | `net10.0` | What touches the machine the same way on every system: git, OpenCV for matching and encoding, the global hook | Core |
| `Platform.Windows` | `net10.0-windows` | What touches the machine the Windows way: Win32, GDI+, and simulated input through SharpHook | Core |
| `Platform.Linux` | `net10.0` | What touches the machine the Linux way: screenshots and input through the desktop's portals, programs through `/proc`, windows through KWin or a GNOME Shell extension, browser tabs and what a press landed on through AT-SPI, and a C library for PipeWire and Wayland | Core |
| `Business` | `net10.0` | The features: execution, search, the flow script, validation, AI | Core, DataAccess |
| `Transport` | `net10.0` | The IPC pipes, the dispatcher and one handler per action | Business |
| `App` | `net10.0-windows` and `net10.0` | Host, DI, composition root | all, each platform project in its own framework |

**`Transport` does not reference a platform project either.** It is how a request gets in, not
something that touches the machine. A command-line runner arrives in phase 12 as a folder beside
`Ipc/`, not as another project.

Nine test projects sit beside them in `backend/Tests/`, one per production project, plus
`Architecture.Tests`, which turns the arrows above into test failures, and `Tests.Shared`, a library
of what they share - see §15.

### Inside Business

Feature folders, each named for what it does rather than for what its classes are:

```
Business/
  Engine/        ExecutionEngine, and Memory/ FlowWalker/ History/ Workers/ Debugging/ - the hotkeys
  Searching/     ImageSearcher - shared by the engine and the editor's Test now
  Input/         MouseService and KeyboardService - clicks, drags, scrolls and key combinations -
                 and InputListenerService, which says who hears the keyboard and the mouse
  FlowScript/    FlowScriptService, the one way in, over Import/ Export/ Files/ Models/ Enums/ Catalogs/ Diagnostics/
  Flows/         DataService/ - every write to a flow - FlowValidationService/ with its Rules/ -
                 what every write is checked against - and the tree maths a move uses
  Repository/    the flows kept as files in a git repository: GitRepositoryService writes, reads and commits
  Recording/  Notification/  Shell/  AreaPoint/  AppSettings/  Ai/
```

There is no `Services/` level: it claimed everything below it was a service, and most of it was an
engine, a parser or a worker. **A namespace is never named like a type it holds or an entity.** C#
looks a name up in the enclosing namespaces before the usings, so under `Business` a namespace
`Business.Execution` would hide the `Execution` entity and `Business.ExecutionEngine` the engine.
That is why `AppSettings` is plural and the engine's folder is `Engine`, and why its classes keep
their prefix: `EngineFlowWalker` sits in `FlowWalker/`, `EngineMemory` in `Memory/`.

**A helper, a model or an enum lives with its only consumer.** Used by two or more features, or by
two projects, it is shared vocabulary and goes in Core: `Core/Helpers`, `Core/Models`, `Core/Enums`.
Used by one, it sits in that feature - a helper in its folder, a model in its `Models/`, an enum in
its `Enums/`. A `Helpers/` subfolder only once there are more than three. A few shared models still
sit in their feature; TODO.md lists them.

**A model is a contract, and carries no logic**: the properties a request or a response holds.
Reading it, writing it and mapping it belong to a service or a static class - `ScriptFiles` reads
and writes the `FlowScriptFile` it returns, and `DiagnosticMapper` turns a `Diagnostic` into the DTO
a page shows.

**`Business` does not reference a platform project: `Platform.Windows`, `Platform.Linux` or
`Platform.Shared`.** They are siblings. `App` is the only project that knows they exist, because
`App` is the composition root: each platform project binds the ports to its own adapters, and `App`
picks the projects.

### Ports and adapters

The interfaces for anything outside the process live in `Core/Ports`. The implementations live in
`Platform.Windows` and `Platform.Linux`, or in `Platform.Shared` when the code is the same on every
system. `Business` consumes the interface and never sees the implementation.

```
Core/Ports/IScreenshotService        →  Platform.Windows/Screen/ScreenshotService
Core/Ports/IImageCodecService        →  Platform.Shared/Images/ImageCodecService
Core/Ports/IScreenService            →  Platform.Windows/Screen/ScreenService
Core/Ports/IMousePlatform            →  Platform.Windows/Input/MousePlatform
Core/Ports/IKeyboardPlatform         →  Platform.Windows/Input/KeyboardPlatform
Core/Ports/IInputListenerPlatform    →  Platform.Shared/Input/InputListenerPlatform
Core/Ports/IKeyTextService           →  Platform.Linux/Input/KeyTextService
Core/Ports/ISystemPermissionService  →  Platform.Linux/SystemPermission/SystemPermissionService
Core/Ports/IWindowService            →  Platform.Windows/Windowing/WindowService
Core/Ports/IBrowserTabService        →  Platform.Windows/Browser/BrowserTabService
Core/Ports/IAccessibleElementService →  Platform.Windows/Elements/AccessibleElementService
Core/Ports/IOcrService               →  Platform.Shared/Ocr/PaddleOcrService
Core/Ports/ISystemActionService      →  Platform.Windows/SystemActions/SystemActionService
Core/Ports/IProcessService           →  Platform.Windows/Processes/ProcessService
Core/Ports/IShellService             →  Platform.Windows/Shell/ShellService
Core/Ports/IImageMatchService        →  Platform.Shared/Images/ImageMatchService
Core/Ports/IGitService               →  Platform.Shared/Git/GitService
Core/Ports/IIpcBroadcastService      →  Transport/Ipc/IpcBroadcastService
```

On Linux, `App` picks `Platform.Linux` in place of `Platform.Windows`. Its screenshots, monitors,
cursor and input are real, through one session with the desktop, and so are locking, sleeping and
shutting down, programs, windows, browser tabs and what a press landed on (Linux, below). `App`
picks once, by `XDG_CURRENT_DESKTOP`, what the one window adapter asks: `KWinScript`, or on GNOME
`GnomeExtension`. The global hook runs while input monitoring is on (Linux, below). A Custom command
goes to bash (`ShellService`). PNG and JPEG work there too, since encoding is `Platform.Shared`'s
(below).
Windows' permission adapter always answers granted, as there is nothing to ask for, and
`IKeyTextService` has no adapter there, as Windows' hook says itself what a key typed.

**The rule for `Core/Ports`: it holds only interfaces that Core and Business cannot implement
themselves.** `IFlowValidationService`, `IExecutionEngine`, `IAppSettingService` and
`IFlowScriptService` are declared and implemented inside `Business`, so they stay beside their
implementations. Sweeping every interface into `Ports` would make the folder mean "interfaces"
again and the name would stop carrying information.

### What each project registers

**Each project registers its own services, in one class at its root**: `DataAccessRegistration`,
`BusinessRegistration`, `TransportRegistration`, `PlatformSharedRegistration`, and one for each
system, `PlatformWindowsRegistration` and `PlatformLinuxRegistration`. `Program.cs` calls them one
after another, so it says which projects are in the app, and each project says what it brings. What
only the program has it registers itself: the paths, the clock and the hosted services.

- **.NET's own libraries do the same.** `AddHttpClient` stands in the library that has
  `IHttpClientFactory`, and the class behind that interface is internal to it.
- **`Core` has none**, since it references nothing but the framework. Its one service, the paths, is
  made by `Program.cs`.
- **The tests build the app from the same classes** (§15), so a service nobody registers fails a
  test before it fails a launch.

### What each project exposes

**A class is `internal` unless another project uses it.** Beside its registration class, a project
shows the others only this:

| Project | Public |
|---|---|
| `DataAccess` | `AppDbContext`, `AppDbContextInitialize`, and the migrations, as EF writes them |
| `Business` | the interfaces of the services that the handlers and `Program.cs` call, the data services, a few helpers and models the handlers use, and what all of these take and give |
| `Transport` | the two pipes, which the hosted services in `Program.cs` start, and the five types they take and give |
| `Platform.Windows` | `NativeScreenMetrics`, which `Program.cs` calls for the DPI awareness |
| `Platform.Shared`, `Platform.Linux`, `App` | nothing |

- **The container creates an internal class like any other**, as long as its constructor is public.
  Only the line that registers it has to stand in the same project, which is why each project
  registers its own.
- **Tests are let in by name**, with `InternalsVisibleTo`: a project's own, `Tests.Shared` into
  `DataAccess` for the test database, and `Architecture.Tests` into `Business`, where two of its
  rules name classes.
- **`LayerTests` holds it.** A public class that no other project uses fails a test, which names the
  few that have to be public all the same.
- **`Core` is public**, being what all of them share.

### Where StepinFlow keeps its things

**`IPathService`, in `Core/Paths/`, is the only one that knows**: the database, the repository, the
execution history, the exports, the OCR readers, the documentation index, the models and the two
pipes. A class that needs one takes it in its constructor, where a reader sees that it touches the
disk.

- **A folder is made as its path is asked for**, so whoever writes in it finds it there. An
  execution's folder, its screenshots, the models and the pipes are looked up without making any.
- **`Program.cs` makes the one `PathService` itself**, since the data folder is made private and the
  database is found before there is anything to inject.
- **A test makes a real one too**, on a folder of its own, and needs no fake. The pipes are named
  after that folder, so a test opens real ones while StepinFlow is open and never reaches the app's.
- **It is not a port**, since Core implements it itself, and not in `Platform.Shared`, which
  `Business` and `Transport` cannot see. Jellyfin has the same in `IApplicationPaths`.

### What goes in Platform.Windows

> **A file belongs in Platform if it touches the machine rather than the model** — a `DllImport`,
> or a type wrapping a native handle (GDI+ `Bitmap`, OpenCvSharp `Mat`, SharpHook's global hook).

Falsifiable form: *would removing it let the project drop `-windows` or a `.runtime.win` package?*

A window handle crosses the port as `WindowHandle`, a `readonly record struct` over an `nint`. It
is the opaque pointer of C, with the compiler enforcing what the comment used to ask for: nothing
outside the adapter can interpret one, a monitor handle cannot be passed where a window is wanted,
and KDE's UUID, which has no room in one, has one place to become a number instead of every call
site.

```
Platform.Windows/
  Browser/  Elements/  Input/  Native/  Processes/  Screen/  Shell/  SystemActions/
  SystemPermission/  Windowing/
```

**A folder is one job, with the same name in every platform project that has it**, so a port's
adapter is in the same place on each system. `Platform.Linux` has these ten and four of its own:
`DBus/` asks the desktop's services, `RemoteDesktop/` holds the one session its screen and its input
share, and `Models/` and `Enums/` have the models and enums more than one of its folders uses. A
model or an enum only one folder uses sits inside that folder, as in `Windowing/Models/`.
`Platform.Shared` has four: `Git/`, `Images/`, `Input/` and `Ocr/`.

There is no `Windows/` wrapper folder: the project name already carries the OS. Code that would
move unchanged into `Platform.Linux` is not here but in `Platform.Shared`, below. OpenCvSharp was
the first of it, in a `Common/` folder of this project until 2026-10-25; what stays of it here is
`OpenCvSharp4.runtime.win`, OpenCV's Windows binaries with no code. Note the trap:
`System.Drawing.Common` is named Common and is **not** — GDI+ has been Windows-only since .NET 6,
so it sits with the rest of the Win32 code.

**`Native/` holds the raw system calls, and no other folder has one**, so the services beside it
read as plain C#. A class there is named by what it is about - `NativeWindow`, `NativeCursor`,
`NativePower` - keeps Win32's structs, flags and buffers to itself and answers in .NET's own types:
`NativeWindow.GetBounds` gives a `Rectangle`. A call that takes and gives plain values already gets
no wrapper and is called by its own name, as `NativeWindow.IsIconic` is. UI Automation's interfaces
are declared there too, in `NativeUiAutomation`, and the services walk its elements themselves.
.NET's own source does the same with its `Interop` folders. `Platform.Linux` keeps to the rule as
well, and an architecture test holds both to it (§15).

**A screenshot is GDI's copy of the screen as it shows**, for a search, a recording, the overlay and
an area's preview alike, so a template is cut from what a search will see. A window comes with
whatever covers it, which is also what a click there would land on. Windows.Graphics.Capture, which
can read a covered window, took only the preview of a whole monitor. It went on 2026-12-23, and with
it Direct3D, WinRT and 27 MB of the backend.

What this rule deliberately **excludes**: `DiscordNotifier` and the Ollama client are external
*system* adapters, not platform adapters. They sit behind interfaces already and they do not
constrain the target framework, so they stay in `Business`.

### What goes in Platform.Shared

An adapter that touches the machine the same way on Windows, macOS and Linux: git through
LibGit2Sharp, template matching through OpenCvSharp, and the global hook, which hears the keys and
the mouse everywhere, through SharpHook. LibGit2Sharp and SharpHook carry their native library for
each system, so nothing has to be installed; OpenCV's comes from the platform projects:
`OpenCvSharp4.runtime.win` in `Platform.Windows`, and in `Platform.Linux` the slim
`OpenCvSharp4.official.runtime.linux-x64`, restored only on Linux, which leaves out GTK, since
nothing opens an OpenCV window, and needs glibc 2.28 or newer. It targets plain `net10.0`, depends
on `Core` alone and takes the banned-API list every project but the platform projects takes; the
architecture tests hold it to that, to being the only project that uses LibGit2Sharp and
OpenCvSharp, and to sharing SharpHook with `Platform.Windows` alone.

**An adapter lives once here, or once in each system's project, never some of both**, so a port has
one place to look, even where one system's adapter only calls a cross-platform library. The global
hook is the same on every system: on Linux it reads the input devices through SharpHook's libinput
mode, chosen before SharpHook loads a backend (`SetLinuxMode`), once the person allows it. The
presses a step makes are each system's own: `Platform.Windows` makes them through SharpHook, and
`Platform.Linux` through the desktop, which asks in a dialog (Linux, below). SharpHook's libinput
mode would make them through a keyboard and a mouse the kernel makes up (uinput), which takes one
more permission only an admin can give.

**A single press is the port's; what presses make is `Business`'s.** `IMousePlatform` has where the
cursor is, moving it in physical pixels, a button down and up, and one notch of the wheel;
`IKeyboardPlatform` a key down and up, and a text typed. The order, the waits and what is still held
make clicks, drags, scrolls and key combinations of them. Those are decisions, the same on every
system, so `MouseService` and `KeyboardService` in `Business/Input` hold them once, tested over a
stand-in for the machine, and everything above the platform projects uses the mouse and the keyboard
through these two. Playwright splits its input the same way: a `RawMouse` and a `RawKeyboard` for
each browser, one `Mouse` and one `Keyboard` over them.

A move that does not get there says why, for the step to show, and each system has its own reason:
on Windows the window in front is probably running as administrator, on Linux no shared monitor has
the point. `Platform.Windows` moves the cursor through `NativeCursor`, not SharpHook, whose absolute
coordinates are DPI virtualized, and `Platform.Linux` through the desktop's session. The listener in
`Platform.Shared` asks `IMousePlatform` itself where the cursor is and how far a notch scrolls: it
cannot see `Business`, and no platform project may reference another, so it asks the port.

**The listener reports what it hears; who gets it is `Business`'s.** `IInputListenerPlatform` raises
every key, and the mouse and the typed text only while they are asked for. `InputListenerService` in
`Business/Input` says who gets them. A recording gets every input. A capture - the area overlay,
Pick a point, or a hotkey, F3 in Add a template among them - is broadcast to its window. A
recording and a capture refuse each other, and so do two captures, each saying why, and a stop ends
only the capture it names. The debugger's keys are heard beside either. The frontend names its
capture in two requests, `System.startInputCapture` and `System.stopInputCapture`.

**PNG and JPEG encoding is here too**, behind a port of its own, `IImageCodecService`. A screenshot
adapter only hands over BGRA pixels, through the one method of `IScreenshotService`, and whoever
shows or keeps a picture encodes it: the overlay and the template cut from it, an area's preview,
the recorder and the execution history. A decode is BGRA whatever the PNG holds - grey, colour,
alpha, a palette, 16 bits - and a JPEG drops the alpha. PNG keeps OpenCV's fast default, about twice
GDI+'s size in two thirds of its time; a JPEG's quality means what it did with GDI+, within 2% in
size. The same service makes a picture smaller, a template's thumbnail or a screenshot for a model,
and turns a template's erased pixels white for a model to see. Comparing pictures is another
service's job, behind `IImageMatchService`.

### Why this boundary exists

Before the split, nine files carried a hard Windows dependency and those nine were the entire
reason the 16,000-line `Business` project targeted `net10.0-windows`. Every other line — the
validator, the script writer, the execution walker, the AI services — had no idea what OS it was
on. Everything else that touched `System.Drawing` used only `Rectangle`, `Point` and `Size`, which
live in `System.Drawing.Primitives`, ship with the framework, and are cross-platform.

Splitting gives two things that are not available from folders and convention:

**Business cannot reach native code.** `AppWindowHelper.Focus(...)` inside the execution walker used
to compile, because it was a `public static` class in the same assembly. Now the type does not
exist as far as the Business compiler is concerned — `CS0103` for a bare name, `CS0246` for a
qualified one. A hard error either way, and checked by dropping a probe file into `Business`
that names a Platform type: it fails to compile.

The target framework alone would be a tripwire rather than a gate, and it is worth being honest
about the difference. A hand-written `[DllImport("user32.dll")]` compiles fine in a plain `net10.0`
project; P/Invoke is not gated by the framework, it just fails at runtime on a platform without the
library. The same is true of `System.Diagnostics.Process`, which is cross-platform and so slips
past the compiler entirely while being exactly the kind of machine-touching the boundary exists to
stop.

**So the rule the framework cannot express is written down and enforced instead.**
`Microsoft.CodeAnalysis.BannedApiAnalyzers` reads three lists:

```
backend/BannedSymbols.txt                  every project except the two platform projects
backend/Platform.Windows/BannedSymbols.txt Platform.Windows, which inherits nothing
backend/Platform.Linux/BannedSymbols.txt   Platform.Linux, likewise
```

`Process`, `DllImport` and `LibraryImport` are banned in the first and legal in the other two, which
is the architecture stated as a build error rather than as a paragraph. All three also ban what is
not about layering at all:

- **The ambient clock**, because nothing anywhere has a reason to read `DateTime.UtcNow` when a
  `TimeProvider` is injected - which is what lets a test of a ten-second timeout move a fake clock
  instead of waiting.
- **Blocking on a task** - `Task.Result`, `Wait()`, `GetAwaiter()`.
- **`Regex`**, which must be reached through `Core/Helpers/RegexHelper`. Most patterns in this app
  are typed by whoever is authoring a flow, so two things have to hold everywhere and are easy to
  forget once: a half-written pattern must not throw at the caller, and one that backtracks for ever
  must give up rather than compete for CPU with the application being tested. Five call sites each
  had their own answer, and two of them had neither.

A property is banned as `P:System.DateTime.UtcNow`. Written `M:System.DateTime.get_UtcNow` it
silently matches nothing, and a ban that matches nothing looks exactly like a ban nobody has
broken. That was found by dropping a file that broke every ban into `Core` and checking each one
fired. A banned **type** is broad in a useful way: banning `Regex` also catches
`[GeneratedRegex]`, whose generated member has to name the type.

Worth knowing what a ban does not catch: a bare `using System.Text.RegularExpressions;` references
no banned symbol, so it is reported as an unused `using` rather than as a ban.

One deviation, an `.editorconfig` section beside every other: `RegexHelper` names `Regex`, because
it is where the ban points. `ShellCommandExecutor` was the other until 2026-12-10, when its
commands moved behind ports.

It names **one file**, not its folder, because every banned symbol shares the one diagnostic id:
switching it off excuses all of them wherever it reaches. The executor's, written as
`Business/Shell/**.cs`, once quietly let the regex ban off in the one file most likely to break it
— the executor is where the duplicated pattern matching used to live.

**A platform project exposes the class that registers its services, and nothing else** (What each
project exposes, above). `App` can name the project but no adapter, what the rest of the app reaches
is the ports, and "this is a private detail of the mouse adapter" is a compiler fact.

One could not follow. `NativeScreenMetrics` stays public because `App` calls
`EnablePerMonitorDpiAwareness` at startup, before a container exists.

**The verification:** `Business` drops the `System.Drawing.Common` package reference entirely and
still compiles, so the domain is genuinely GDI-free. `Rectangle`, `Point` and `Size` come from
`System.Drawing.Primitives`, which ships with the framework.

### Splitting the machine from the decision

Moving a file to Platform is the moment to ask what is actually in it. Most of the native helpers
have two things tangled together.

`AppWindowHelper` is the clearest case. Its 343 lines are half `EnumWindows` / `GetWindowRect` /
`PostMessage` — the machine — and half matching a `WindowQuery` against a list of windows by process
name, title pattern and `TitleMatchModeEnum`. The second half is pure logic that has nothing to do
with Windows, and before the split it could not be tested without Chrome actually running.

```
Core/Ports/IWindowService                 ListWindows, GetWindowBounds, Focus, Move, Resize, Close
Core/Helpers/WindowNameMatchHelper        Matches(SystemWindow, WindowQuery) — pure
Platform.Windows/Windowing/WindowService  what the port asks, through Native/NativeWindow
```

The port has one way to look windows up: `ListWindows` gives every open one with a title, front
first, each with its handle, its process and, on Linux, its class. Whoever wants one - an area, a
window step, a browser tab, the area form's Test - picks it from that list by
`WindowNameMatchHelper`. Until 2026-12-24 the port had four lookups, and each adapter had to ask
the helper itself; now none can forget to, so `CONTAINS` cannot end up case-sensitive on one
platform and not on another. The helper sits in `Core` rather than `Business` because `Transport`
asks it too.

Keeping it above the adapter is also what makes it testable with nothing open, including the case
this codebase documents as the reason process name exists at all: `CONTAINS "Notepad"` does match
Notepad++, and adding the process name separates them.

Ask the same question of all nine: *what here is the machine, and what here is a decision?* The
decisions go up, the machine stays down.

And the corollary — **most of Platform needs no interface at all.** `NativeWheel` is called only by
`MousePlatform`, both inside Platform. It is an implementation detail, not a port. Only the things
`Business` calls get an interface.

### Linux

Linux is for Wayland alone, on GNOME and KDE Plasma, and in the releases since 0.10.0 (2026-12-23).
Flows execute there, with bash for a command's shell, tried on GNOME 50 (Ubuntu 26.04) and KDE
Plasma 6.8 (Fedora 45). They are recorded there too, with the text typed and what each press landed
on, but the recorder still reads the words on StepinFlow's own recording bar. What is left is
`PLAN.md` phase 16. The desktops most people have dropped X11: GNOME 50 removed its X11 session in
March 2026, and Plasma 6.8 is Wayland-only. XWayland stays, so X11 programs keep working inside a
Wayland session.

Under **Wayland** a client cannot list or control another client's windows; that is the security
model, not a missing feature. Each need has its own way, or none:

| Need | Wayland |
|---|---|
| Screenshots | `xdg-desktop-portal`'s ScreenCast over PipeWire, behind one consent dialog a restore token remembers |
| Input | the RemoteDesktop portal, in the same session and dialog |
| Hotkeys, picking and recording | no portal: the input devices through SharpHook's libinput mode, after an admin password once; each press placed by the screen's stream, and what a key typed worked out by libxkbcommon |
| Windows | the compositor alone: a KWin script on KDE, a Shell extension on GNOME |

**Most of it is asked over D-Bus**, the message bus Linux programs talk over. `DBus/` has a class
for each service or interface StepinFlow asks, named by it - `DBusLogind`, `DBusGnomeShell`,
`DBusKWin` - and no class outside the folder writes or reads a message. What they share is in three
more. `DBusReplies` reads the values of an answer. `DBusProperties` is the interface every service
has for its properties. `DBusCalls` has the call without arguments, and the wait for an answer
behind a port that is not async: five seconds at most, as a program that takes longer is stuck.

**One session for the screen and the input.** At launch StepinFlow asks the RemoteDesktop portal
for one session with ScreenCast's monitors in it, so one dialog grants both: desktop control, the
first of the permissions (below). `RemoteDesktopSession` opens and closes it, and hands out its two
halves: `ScreenCastStreams` for the screen and `PressQueue` for the input. An X11 session, or a
desktop that is neither GNOME nor KDE, gets the reason on Home's card instead. Until it is granted a
screenshot or a press fails and points to Home. The session asks the desktop to keep the answer
(`persist_mode` 2), and saves the restore token each start gives back, in the app data folder's
`remote-desktop-token`, since a token works once; a start that fails with one clears it, so the next
shows the dialog. GNOME 50 and Plasma 6.8 both start silently with it. Stop on Home closes the
session and empties the token file, so Request shows the dialog again, where other monitors can be
picked. The application id is registered with the portal first (`Registry.Register`), which looks
the id up in the installed desktop files, where the deb and the rpm put
`com.AlexPs.Stepinflow.desktop`. Without a package that fails, and KDE's notice names whatever
started StepinFlow, Konsole from a terminal.

**Screenshots are cut from the screen's streams.** A C library of our own,
`Platform.Linux/Native/stepinflow-screen.c`, takes the portal's PipeWire descriptor and each
monitor's node, and holds back the newest image of each, in shared memory as BGRx, so nothing is
read back from the graphics card: it gives the one before back to the stream, and copies only what
a screenshot asks for. When a stream takes its buffers back, as on a new format, the held image is
copied out first. The streams ask for at most 10 images a second, as the desktop copies one off the
graphics card whenever the screen changes, which in a game is all the time. They pause once no
screenshot has been asked for in 5 seconds, and the next screenshot resumes them. While the mouse
is heard - the overlay, Pick a point, Add a template for F3, a recording - they stay awake at 20 a
second, so a press is placed where it happened (below), and go back to 10 two seconds after the
last listener stops. A stream changes its rate by offering its formats again, which agrees a new
one in the same session, with no dialog (`PLAN.md` 16.1). The library's other file,
`stepinflow-wayland.c`, reads Wayland's `wl_output` and `xdg-output` for each monitor's connector
name, scale and logical place. A monitor's `DeviceId` is its connector, `DP-1`, or `stream-0` where
the desktop names none. Wayland has no primary monitor, so the primary is the one at the logical
origin, where desktops put it. A monitor's physical size is its stream's image and its corner its
logical corner times the largest scale among them, so no two overlap whatever their scales. The same
file reads the keyboard's keymap, from Wayland's `wl_keyboard`, for typing (below). `NativeScreen`
calls the first file and `NativeWayland` the second. `Platform.Linux.csproj` compiles both into the
one library as it builds on Linux, with gcc, pkg-config and the development files of PipeWire and
Wayland.

**An image waits for its turn.** PipeWire's own thread, which hardly anything holds up, receives
what a monitor sends and leaves it in the stream's queue, and the library's thread takes each from
there. On a busy PC an image would be lost otherwise, and the old one stand until the screen
changes again: a pointer move comes as a buffer of its own with no image in it, so the newest alone
hides the image before it, and since PipeWire 1.2 the next buffer overwrites one that nobody has
received. GNOME's own remote desktop receives on that thread too. By their source KDE asks for three
buffers a stream and GNOME for sixteen, of which the library holds one, and the desktop skips an
image while none is free.

**Presses go through the same session.** A move is the portal's absolute one, on the stream of the
monitor holding the point: GNOME reads it in the stream's pixels and KDE in logical units, as the
specification has it, which differ only at a scale other than 100%. Where the cursor is comes from
the streams' cursor metadata, an image or two behind, so for 300 ms after a move it is where the
move put it; with no stream showing it and no move yet, a step that needs it fails and says so.
Keys go by their place, as evdev codes, and so do buttons. A notch of the wheel is one discrete
step, 20 ms apart, and scrolls as far as KDE's `WheelScrollLines` in `kdeglobals` says, or three
lines. Text goes on the active layout (below), as keysyms on GNOME and as keys on KDE. `PressQueue`
sends the presses one at a time, each waiting for the portal's answer: the portal takes each call on
a thread of its own, so a press sent before the one ahead was answered could overtake it, which
scrambled typed text on KDE. A press unanswered after 5 seconds ends the session, as does a broken
connection. The dialog lets the person leave out the keyboard or the mouse, GNOME's with one switch
for both, Allow Remote Interaction. An answer without both counts as refused, and is not kept, as it
would come back at every start without the dialog; Home's card says what to allow (2026-12-15).

**Text is typed on the active layout, which typing never switches** (2026-12-22). Both desktops type
a keysym only where the active layout has it: GNOME types nothing for one it lacks, and the keymap
KWin makes for it typed nothing either (2026-12-13). Switching to a layout that has the text was
built and taken out again: only GNOME Shell may switch GNOME's, which took the extension and a
sign-out, and on KDE an input method still had keys in hand from before each switch, so letters came
out wrong. So `KeyboardLayouts` has libxkbcommon read what the layouts of the keymap type: each
character as the keysym the layout has for it, at the first key and level that have it, as GNOME
looks it up, and what no key has from the locale's compose table, έ as the accent key and then ε. A
character the active one lacks, Greek on an English layout or an emoji, fails the step before
anything is typed, and the message names it and the layout.

On GNOME, since 2026-12-23, the keys ahead of such a text are waited for first and the layout is
read again for up to a second: GNOME switches it a moment after its shortcut's keys, and a recorded
flow, which keeps no pause between keys, types right behind them. A layout that has the text is read
once, so typing is no slower. KDE is asked once: there a shortcut pressed that fast can leave the
layout as it was, however long typing waits, which is a known issue (`TODO.md`).

GNOME presses only the layout's own Shift or AltGr for a level, so nothing counts there at a higher
level, or above AltGr on a layout without that key. KWin only marks Shift and AltGr held in its own
state around a keysym's key, which an input method can lose, so a capital came out small and Shift
stayed held (bugs.kde.org 519973 and 520990). So KDE is sent keys, as a hand presses them: the key
that types each keysym, with the layout's own Shift, AltGr or both held around it, the fewest first,
as a libxkbcommon state with them held works it out.

With Caps Lock on, capitals and small letters come out swapped on both, "Hello" as "hELLO", as on a
keyboard, where Windows types a text as written. It stays so (2026-12-24): a flow started with Caps
Lock on is the person's mistake.

KWin tells any program which layout is active, with `getLayout` on `org.kde.keyboard`. GNOME Shell
tells none, so `GnomeActiveLayout` has `gsettings` read its settings: the last used of the input
sources the person still has (`mru-sources`), as GNOME Shell itself picks one when it starts, and
its place in the keymap, which holds three of theirs at a time and the locale's after them. GNOME
saves that order only as the person switches, so it can name the wrong layout, whose text GNOME then
types as nothing: after they reorder the input sources, or take one out and put it back, until they
switch once, and with one for each window whenever another window comes to the front.

An accented letter that takes two keys reaches the program finished, from the desktop's input
method, and a program takes that ahead of the keys still in its queue: with Plasma Keyboard on, έ
came out before the letter typed ahead of it. So each of its two keys waits for the presses before
it and 100 ms more, as between the keys of a hand. A Stop lands before the next letter. GNOME's own
Text Editor still loses the accent when it opened a file with its Restore Session setting off, until
its window loses the focus and gets it back: the editor's bug, unfixed on 2026-12-23
([gnome-text-editor 840](https://gitlab.gnome.org/GNOME/gnome-text-editor/-/issues/840)).

**Losing the session.** Both desktops show while the screen is shared, and the person can stop it
there. The session's `Closed` signal ends it, and so does the desktop's service going, as when it
crashes or an update starts it again: the next screenshot or press fails with the reason, desktop
control shows Off on Home's card, and the banner comes back. A session that ended took its held
keys with it, so letting go of them as the execution ends fails, which is only logged.

**An unplugged monitor ends it as well**, or one switched off in the desktop's settings, where
several are shared. By their source both desktops take away that monitor's stream alone, whose last
image would stand for good. The next screenshot or mouse move fails with the reason, also that of a
flow on another monitor, and Request shares the monitors that are there. Not tried on a PC with two
monitors.

**It comes back after a lock.** GNOME ends the session every time the screen locks or goes blank, a
Lock or Sleep step's lock included, and opens none until the screen is unlocked. KDE keeps it
through a lock and ends it when another account takes the screen, as with Switch User (2026-12-15).
`Closed` does not say which it was, so `PersonPresence` asks logind whether the person left: the
screen locked or idle, which the desktop tells logind, or another account in front. It asks for two
seconds, as GNOME says it a moment after the session ended. If they left, the card and the steps say
that the desktop lets no program see the screen meanwhile, and desktop control is requested again
within a second of their return, the restore token answering for the dialog. If not, they stopped it
themselves, and it stays off until they request it. Tried on both desktops.

**An execution does not keep the screen awake**, on any system (decided 2026-12-15). So on GNOME a
flow that only watches for longer than the blank delay, 5 minutes unless changed, stops at its next
screenshot. Its own clicks and keys count as activity, by mutter's source.

**Input monitoring is a udev rule**, the second permission. No portal lets one application hear
another's input, so the hook reads the input devices, which only root may open. Request shows
StepinFlow's explanation - it hears every key typed in every application, passwords included, and
the devices open to every program the person runs - and then pkexec, the desktop's own password
dialog, runs a short script as root. The script writes
`/etc/udev/rules.d/70-stepinflow-input.rules`, which tags the keyboards, mice and touchpads
`uaccess`, so logind gives the signed-in person access to them, then reloads udev's rules and
replays the input devices through them. The name has to sort
before systemd's `73-seat-late.rules`, which acts on the tag, or the grant is silently never
applied. The permission is on when a full keyboard opens for reading: Escape, the digits and the
first rows of letters, the test udev itself uses, so a power button or a remote's media keys do not
count. Stop removes the rule the same way and takes each device's access back with `setfacl`, as
what the tag gave would otherwise stay until a sign-out; if the keyboard still opens, as it does for
an account in the `input` group, the card says so. pkexec ends with 126 when its dialog is closed
and 127 when the password is refused or no dialog could be shown, and the card says which. Under
Linux's no-new-privileges flag pkexec cannot become root at all, so StepinFlow looks for the flag
first and the card asks for a start from a terminal or the app menu: a process passes the flag to
everything it starts, and Electron's own relaunch sets it (below). The grant applies without a
sign-out, on Fedora 45 KDE and Ubuntu 26.04 GNOME (2026-12-15). On Fedora, Stop also held through
Switch User: the tag stays among a device's `TAGS` but leaves its `CURRENT_TAGS`, and logind kept
the devices closed when the screen came back.

**The hook runs while input monitoring is on**, the same hook as on Windows: the overlay, Pick a
point, F3 in Add a template, the key captures, Record and the hotkeys listen through it, and none
reads its own window. `InputPermission` starts it once the permission is on, at launch or after
Request, and stops it with Stop, since a device already open stays readable after the rule is gone.
A hook that cannot start, or ends by itself, turns the permission off with why, and Request starts
it again with no password while the keyboard still opens. libinput gives a press no place - its
buttons come at (0, 0) and its moves only relative - so `InputListenerPlatform` places each press,
release, drag and scroll where `IMousePlatform` says the pointer is: the streams' cursor metadata,
every 50 ms while the mouse is heard (above). An event with no known place is dropped, and a press
or a scroll logs why. What the portal sends never reaches the devices, so the hook cannot mistake
StepinFlow's own presses for the person's. There is no fallback to X11's XRecord, which would hear
XWayland's windows without the rule but not a browser: hearing some applications and not others
would confuse. The hotkeys reach the window in front too, as on Windows, and need no
GlobalShortcuts portal, which would have wanted GNOME 48 and a dialog per hotkey.

**What a recorded key typed is worked out as applications do it** (2026-12-23), typing (above) the
other way round. libinput tells which key went down and never the character, so `KeyTextService`
asks libxkbcommon what the key types: on the desktop's keymap, in the active layout, with the keys
held and the locks on, and by the locale's compose rules for an accent key and its letter. The
recorder keeps that after the key-down, as it keeps the character Windows' hook raises by itself
(`KEY_TYPED`, §6). For an accent key and for AltGr it is empty, as their part comes with the next
key; Enter, or a letter under Ctrl, has none. Where the desktop does not tell its keymap or its
layout, the recording does not start and says why: every letter would be kept as the key it is, a
password's too.

The layout and the locks are read again at the next key after a click, or after a key that typed
nothing, as only those switch them, and a read takes a few milliseconds. That misses a window with a
layout of its own that comes to the front by itself. The locks come from the keyboards' lights in
`/sys/class/leds`, which the desktop sets, and count as off where no keyboard has them. libinput
tells no repeats either, so a key held down is one press and a held Backspace takes back one
character. An input method's text, such as Chinese, is recorded as the keys typed into it, as on
Windows.

**Window control is an extension, on GNOME alone**, the third permission. KDE's window manager takes
a script from any program. GNOME's, GNOME Shell, takes none but loads extensions, so a small one of
StepinFlow's own does the work inside it (below). Request explains that and puts it in the person's
own account, which takes no password: in `~/.local/share/gnome-shell/extensions/`, as
`stepinflow@alekoundas.github.io`. GNOME Shell looks through that folder only as it starts, so the
card says Sign out to finish, and the launch after that has GNOME Shell turn it on, once: one the
person turns off later stays off until they request it again. Stop has GNOME Shell unload it and
delete its folder, at once, and a Request after that takes a sign-out again. `WindowPermission`
listens to GNOME Shell, so the card follows the switches in GNOME's Extensions app too. GNOME turns
every extension off itself when it crashes in the first minute after a sign-in, and Ubuntu comes
without that app, so the card then gives the command that turns them on again. A newer StepinFlow
puts its own files in the place of the older ones at launch, and GNOME uses them from the next
sign-in. GNOME loads an extension only if it names that GNOME's version, so it names the ones it was
read against, 46 to 51, and on a newer one the card says that StepinFlow does not know it yet; GNOME
has a new version about every six months. GNOME also asks its extension site for newer versions of
the person's extensions, and the site passes over one that names no version of its own, so
StepinFlow's names none: nothing put there under its name takes its place. GNOME Shell does not look
at who asks, so every program the person runs can use the extension while it is there, which the
explanation says. One in a Flatpak's or a Snap's sandbox cannot, unless it was given access to GNOME
Shell.

**Browser tabs are the desktop's accessibility**, the fourth permission, on GNOME and KDE alike,
since 2026-12-20. A browser describes its tabs only while the desktop's switch for accessibility is
on (below), and looks at it only as it starts. What a press landed on is read through it as well.
Launch turns it on where it is off, with no dialog, and the row's Request turns it on and Stop off,
for every program. The desktop keeps it as it was left, so it stays on once StepinFlow closes, and
one the person stopped is on again from the next launch. Nothing works without it, as without
desktop control and input monitoring (below).
`BrowserTabPermission` follows each turn the desktop announces (`PropertiesChanged` on
`/org/a11y/bus`), and when it turns on while StepinFlow is open the row says that a browser open
from before shows its tabs once it is started again.

**What is missing shows on every page.** Home's Permissions card has a row for each - its name, On
or Off, and Request or Stop - window control's on GNOME alone, and browser tabs' on Linux alone.
Launch asks for desktop control and input monitoring, the desktop's dialog first, then the
explanation and the password, and turns browser tabs on. It does not ask for window control, which
only a step that uses a window needs, and a recording to say what was pressed: without it such a
step ends the execution and points to Home, the Application field says so in place of its list, and
a press goes by the words read under it. One port, `ISystemPermissionService`, has
them all. Its requests are `SystemPermission.getStatus`, which answers with all of them, and a
request and a stop for each - `requestDesktop`, `stopDesktop` - which return at once; every change
of one is broadcast as `SYSTEM_PERMISSION_CHANGED`, with all of them. Until
desktop control, input monitoring and browser tabs are on, a banner above every page but Home names
what is missing and leads to the card, and what needs the screen or the hook is disabled with a
tooltip saying why: Execute, Record, Capture Area, Capture Location, Capture now in Add a template,
the step forms' Test buttons, the Keyboard step's Record keys and the hotkeys' Rebind. One hook,
`SystemPermissionHooks.useGranted`, gives them the state. The backend refuses as well, for a button
that is missed and for a permission that ends between a click and its use: Start execution and Start
recording name the permission that is off, the overlay, Pick a point, the key captures and recording
are refused while input monitoring is off, and the overlay and Pick a point while desktop control
is, which places their presses on Linux. Until desktop control the monitor picker offers only
Primary, as no monitor is known before it. Stop on the card stops a flow executing first, so it ends
as stopped. The desktop ending the session ends one at its next screenshot or press, as an error
that says why, so the engine needs no word of the change. The app is not held on Home: editing needs
none, and a redirect would lose an unsaved form. Windows has them always and reports them as never
asked (`IsAsked`), so neither the card nor the banner shows there. macOS will need two as well,
Screen Recording and Accessibility; it says nothing when one is taken away, so its adapters will
check before each use, to fail the same way.

**On Linux the four stand on one small class**, `PermissionState`: where a permission stands and
what its row says about it, changed from any thread and told to Home after every change. Of two
requests at once only the first goes through, so no dialog shows twice. Beside it and the service,
`SystemPermission/` has a class for each permission, with what that one needs: `DesktopPermission`
with `PersonPresence`, `InputPermission` with the device check and `AdminScript`, which executes a
script as root through pkexec, `WindowPermission` with the extension's files, and
`BrowserTabPermission`. The restore token's file belongs to the session, in `RemoteDesktop/`. From
the port to the card each permission keeps a request and a stop of its own: eight methods in place
of two that take the permission, as eight are clearer to read (decided 2026-12-23).

**Locking, sleeping and shutting down go through logind** (`DBusLogind`), the part of systemd that
knows who is signed in, which the desktops' own Suspend and Power Off ask too. It is on the system
bus, not on the person's own, and takes each from whoever is at the PC without a password. Lock goes
to the session `auto`: an app started from the desktop's menu belongs to no session, so `self` fails
for it. logind answers Sleep before the PC sleeps, so StepinFlow waits for its `PrepareForSleep`
signal to say true, then false. A second shutdown would replace the first without a word, so
StepinFlow looks first and refuses, a scheduled restart included, as Windows does. It goes by the
time in `ScheduledShutdown`, as a sleep leaves its own name there with the time 0. A sleep also
drops a shutdown that was scheduled. All four actions work on GNOME 50 and KDE Plasma 6.8, a
shutdown after a sleep included (2026-12-15).

**A program can hold back a sleep or a shutdown**, through a lock it takes at logind. Only an admin
password gets past one, so the step fails and names the program with its reason. GNOME's session
manager takes one lock for every program that asked it, in its own name, so `DBusGnomeSession` asks
it which did. Ubuntu's terminal asks while something is running in it, by its source. On Windows a
shutdown with a delay closes programs by force instead. The tests talk to stand-ins for logind and
the session manager on a private bus, never to the real ones.

**One window adapter serves both desktops**, `WindowService`, through a small script inside the
window manager. It picks the window, works out its place in pixels and waits for it to settle, and
an `IWindowScript` is all a desktop adds: its own script, and a way to reach it. Either script is
asked for one thing at a time, as JSON - to list the windows, to say which is at a point or in
front, or to focus, restore, place or close one - and answers with the windows as they are then.

**Windows on KDE go through a script in KWin**, its window manager. The first time a window is asked
about, `KWinScript` has KWin load `kwin-windows.js` over the session bus, where it stays until
StepinFlow closes, so nothing is installed. No program can call a script in KWin, so the script
calls StepinFlow, which holds that call until there is something to do: the request is the call's
answer, and the script's next call says what came of it. KWin gives up on a call after 25 seconds
and tells the script nothing, so one with nothing to do is answered after 20, and a script that has
heard nothing for 30, as after a crash, has KWin take it out. Each loading has a connection of its
own, so what a lost script still says reaches nobody. A KWin that does not answer within 5 seconds
ends an execution with that as the reason, and the next request loads the script again. Scripts see
what KWin's version gives them, and kdotool's `windowmove` broke on Plasma 6.6, so each release
needs trying: 6.8 has been, on native windows and on Firestone's X11 one (2026-12-15). What 6.0 to
6.2 lack has a way round it in the script. The tests have Node execute the real script on made-up
windows, behind a stand-in for KWin on a private bus.

**Windows on GNOME go through StepinFlow's extension**, `gnome-extension/extension.js`, which window
control puts into GNOME Shell (above). StepinFlow can ask an extension directly, so it needs nothing
of KWin's held call: the extension adds one object to GNOME Shell's name on the session bus, and
`GnomeExtension` calls that. GNOME turns extensions off while the screen is locked, so a window step
fails there, as a screenshot does. Mutter, the part of GNOME Shell that holds the windows, closes
one without a close button too, so the extension looks for the button first. Of a program that draws
its own title bar Mutter knows only what it paints, its shadow included, so that window's inside is
taken as the whole window. One call changed in GNOME 49, leaving maximised, and the extension goes
by what is there. The tests load the real extension in Node, with a stand-in for GNOME Shell that
has only the names GNOME has and refuses a wrong number of arguments, so a slip shows there and not
first on somebody's GNOME.

**A window is found by its process's name, or else by its class** - X11's `WM_CLASS`, a native
window's application id - which is what is left when the process is another account's or inside a
Flatpak (*unchecked*). Its title never stands in for its program: a file manager showing a folder
named Firestone has the game's name in its own. Both desktops place windows in logical units, so
`MonitorLayout` turns them into physical pixels by the monitor showing most of the window. That
takes desktop control, which shares the monitors; finding, focusing and closing a window do not.
Before it is moved or resized a window is taken out of the taskbar, full screen, maximised and its
tile, where its size is not its own, and StepinFlow waits until it is back where it was. A native
window has its new size only once its program has drawn itself, so a resize waits up to half a
second for it, then sets it once more around the title bar and borders the window has by then. A
focus waits as long, since a program under Wine or Proton takes the keys itself once it is asked.

**A process is named by its program, without `.exe` or `.x86_64`** (`ProcessNameHelper`), on every
system and on both sides of a comparison: Unity ends its Linux programs in `.x86_64`, and a flow
that says Firestone finds it on both. `ProcessTable` reads the names from `/proc`. The kernel cuts
one at 15 bytes, Firestone's to `Firestone.x86_6`, so a name that long is read from the command
line: the first argument whose file begins with it, as Steam's wrappers around a game carry its path
in their own later ones.

**Launch hands a link, a folder or a document to `xdg-open`**, which the desktop opens it with, and
starts a program in a session of its own, so that it outlives StepinFlow, as on Windows. A file is
a program when it begins as one, with ELF's mark or `#!`: on a drive of Windows' every file may
execute, and a shell would take a text file for a script. Steam's link starts Firestone on KDE, and
a folder and a web address open on GNOME (2026-12-15).

**A packaged app is started by its launcher**, since 2026-12-19. Picking an open app fills in
Started by. The port asks one question, what starts the process's app again
(`IProcessService.FindLauncher`), and each system answers in its own order. Linux's `LauncherFinder`
looks for the Steam game in the process's environment, `SteamAppId`, then for its package's
launcher, and else takes its program's file. Steam comes first because a game Proton executes is
Proton's program, which Steam's library would name as Proton, and the games of a Snap or Flatpak
Steam run in Steam's package. The launcher starts the app again where the path of its program would
not. A Snap's program sits in a folder named by its revision, which a later update removes, so it
gets `/snap/bin/<command>`, named by the systemd scope snapd starts it in,
`snap.<snap>.<app>-<uuid>.scope`, when the program is that snap's own: a classic snap's scope holds
the system's programs it starts too. A Flatpak's program has the path it has inside its sandbox, so
its scope, `app-flatpak-<id>-<n>.scope`, names the app, and the launcher its installation exports
starts it: the person's own, else the system's. An AppImage's program runs from the folder its file
is mounted at, gone once it quits, so it gets the file `APPIMAGE` names in its environment, when the
program is inside `APPDIR`, which what it starts inherits. Launch starts each as any other program.
Windows answers with the program's path, which starts it again there, and the Steam library a game's
program sits in names the game (`LaunchCommandHelper`). Started by naming a desktop file, with the
installed apps listed beside it, went beyond what Windows does and was dropped (decided 2026-12-19).
Snap's and Flatpak's scope names on the VMs are *unchecked*, and so is Flatpak's Steam.

**A browser's tabs come from AT-SPI**, since 2026-12-19: the desktop's accessibility, which is what
UI Automation is on Windows, over D-Bus (`DBusAccessibility`). `BrowserTabService` reads the parts
Windows' reads, walked the same way: the address bar, the tabs in the order they are drawn and the
page in front, never walking into a page. `AccessibilityBus` has the one connection and finds the
window on it: the node of the same title in the program with the window's process. A Flatpak reaches
the bus through a go-between of another process, so where no program has the window's, every
program's windows are looked at. Chrome adds its profile to that title and Qt leaves the program's
name out, so in the window's own program a title that starts alike will do. A tab is chosen by its
strip, at its place among the strip's children, and pressed where the strip cannot choose. A
Wayland window does not know where it is on screen, so the page's place in its window, less the
window's own, is added to where the window manager has the window, scaled by the window's width in
both, which says whether the browser counts the desktop's pixels or the screen's. Chromium has its
window in the desktop's, the shadow it draws included, and its page in the screen's, so its page
goes by the corner the window has in the screen's. The window's title comes from
`WindowService.WindowOf`, which the port does not have, so `PlatformLinuxRegistration` registers one
window service for all of these. Programs describe themselves only while the desktop's switch for it
is on (`org.a11y.Status.IsEnabled`), and look at it as they start. Windows needs nothing like it.
The switch is browser tabs' permission, which launch turns on (above), so a browser open from before
shows no tabs until it is started again, and a read leaves it as it is. Chromium says nothing even
then until a program asks for a part's relations, so a read asks for them first (since 2026-12-24).
Firefox's tree is the probe's of 2026-12-18 and Chromium's is Electron's, whose page was placed
right at 100% and 200%; Chrome itself, and Firefox at 200%, are *unchecked*.

**What a press landed on comes from AT-SPI too**, since 2026-12-24, in the words Windows' adapter
has, so Review, the draft and a model read the same on both (§6). `AccessibleElementService` asks
the window manager which window is at the point, finds it on the accessibility bus as above, and
asks its program what is there, counted from the window's corner. The window's size in both says
where that corner is, as some programs have the window alone and some all they paint, the shadow
included, which the window script gives since the same day (`DesktopWindow.Surface`). Then each kind
of program answers in its own way (`ToolkitEnum`):

- GTK 3 answers with the next part down, so it is asked level by level. It keeps a notebook's page
  inside the tab, and only the tab finds what is on it.
- Qt and the browsers answer with the deepest part at once, the browsers for a point in the
  screen's pixels.
- Chromium's window answers with an empty panel that lies over its page, so the page is looked for
  and asked itself. It answers with what it last knew and only then asks the page, so the first
  answer is not taken: it is asked every 10 ms, ten times at most.
- Edges come in the desktop's pixels, but in the screen's for what is in a Chromium page. Electron's
  were right at 100%, 150% and 200%, and GTK 3's at 100%, 125% and 200% (2026-12-24). Firefox's and
  Qt's go by their source.

A press on a button's words or picture is one on the button. Where nothing is said, a press goes by
the words read under it, as in a game: on a menu or a drop-down list, which are windows without a
title; in two windows of one title and one size; and in a program whose size is neither, such as
an X11 one that scales itself, or a Qt one that draws its own title bar, as on GNOME. A GTK 4
program is left out, as it has its parts further up and left than they are drawn (`TODO.md`,
Recording). GNOME needs window control for it. A program that counts its shadow in, as Chrome does,
is placed there from the next sign-in on, when GNOME uses the newer extension; Firefox does not, on
GNOME or on KDE (the probe of 2026-12-18). Asked in WSL, a GTK 3 program answers in about 10 ms and
an Electron one in 40 to 50, at 100% and at 200% (2026-12-24). On the VMs, GNOME's and KDE's,
Firefox named a text field, a password field and a button right the same day. What Qt answers goes
by its source, and by Dolphin's a click on one of its files has no name, as it looks for the file in
the wrong place. On a real desktop every program but Firefox is *unchecked*.

**The UI's words follow the system**, since 2026-12-18: the preload gives the platform, and
`PlatformWords` (`frontend/src/shared/utils/platform-words.ts`) the shell a Shell step's command
executes in, bash or PowerShell, the examples in the fields - `/usr/bin/app` where Windows shows
`C:\Program Files\...` - and the name of the key beside Alt, Super, Win or Cmd. A flow writes
that key Win on every system, which `KeyCatalog` reads, Super, Cmd and Meta too; only what is
shown changes, `KeyCombination.toShown`, so a flow from Windows reads Super+L on Linux and
presses the same key.

**One lane for every target window.** On GNOME and KDE the compositor draws every window and gives
every window its input, XWayland's included, so an X11 program's window is on the portal's
screenshots, gets its presses and is in the compositor's list like any other; the code never asks
which kind a window is. Under fractional scaling the compositor enlarges an XWayland window, so its
screenshots are soft: template images made on the same PC match, ones made on another may not.

**StepinFlow's own windows are the exception.** Electron runs under XWayland
(`--ozone-platform=x11`), because a native Wayland window cannot place itself over another, stay on
top, show without taking the focus or read the cursor; the price is a blurred UI at fractional
scaling. `npm run dev` passes the flag, and any other start that Chromium did not put on X11 starts
again with it (`electron/main.ts`), before the single-instance lock, so the copy with the flag is
the one that takes it; under an AppImage the AppImage file is what starts again. It starts through
a shell that waits for the old copy to exit (`electron/linux-relaunch.ts`), not `app.relaunch()`:
Chromium starts that copy with Linux's no-new-privileges flag, which no process can drop and every
child keeps, so pkexec - input monitoring's, the updater's - and a flow's `sudo` could never become
root. It is a known Electron bug, open in December 2026
([electron/electron#55528](https://github.com/electron/electron/issues/55528)); once it is fixed,
`app.relaunch()` will do. Chromium picks the platform before `main.ts` runs, too early for
`app.commandLine.appendSwitch`, and writes its pick onto the command line, so `main.ts` reads the
switch's value. If XWayland ever goes, only those few windows change: layer-shell on KDE, the
extension on GNOME.

X11 sessions - Linux Mint's default Cinnamon, Xfce, MATE - are left out until someone asks
(`TODO.md`). There the port would be close to one-for-one:

| Windows | X11 / EWMH |
|---|---|
| `EnumWindows` | `_NET_CLIENT_LIST_STACKING` |
| `GetWindowText` | `_NET_WM_NAME` |
| `GetWindowThreadProcessId` | the XRes extension; `_NET_WM_PID` is optional, and wrong inside Flatpak |
| `GetWindowRect` / `ClientToScreen` | `GetGeometry`, `TranslateCoordinates`, `_NET_FRAME_EXTENTS` |
| `SetForegroundWindow` | `_NET_ACTIVE_WINDOW` |
| `SetWindowPos` | `_NET_MOVERESIZE_WINDOW` |
| `PostMessage(WM_CLOSE)` | `_NET_CLOSE_WINDOW` |

### Building and releasing

Project references resolve at **build** time, not runtime: the adapters in `App` are those of
the framework it was built for. Inside one framework the backend asks which system it is on,
through `OperatingSystem`, in four classes: `PathService` for the pipes' path, `Program` for the
data folder's mode and whether the input hook starts with the app, `AppSettingCatalog` for the
recording gestures' defaults, and `InputListenerPlatform` for the hook's backend and where a press
is.

`npm run build` builds the renderer into `dist/frontend/`, the backend into `dist/backend/` and
Electron into `dist/electron/`, with `protobuf.proto` beside the code that reads it. The backend is
published by `scripts/build-backend.mjs`: `dotnet publish -c Release --self-contained
-p:PublishSingleFile=true` for the system it is on, `win-x64` with the Windows framework or
`linux-x64` with `net10.0`, and it stops anywhere else. Development compiles Electron to the same
place, so every window finds its preload and its page one way (`electron/app-paths.ts`): Vite's
page while developing, the built one once packaged. `npm run package` then makes the installer in
`release/`, the Setup exe on Windows, the deb and the rpm on Linux. The backend, `App.exe` on
Windows and `App` on Linux, is carried as an electron-builder `extraResources` entry, and only
`dist/electron` and `dist/frontend` go in the archive.

**The Visual C++ runtime ships beside `App.exe`.** `onnxruntime.dll` and `libusearch_c.dll` need it,
and a bare Windows (Windows Sandbox, a fresh install) lacks it. Without it the app's
`onnxruntime.dll` cannot load, Windows' own older ONNX Runtime in `System32` loads in its place, and
every model fails with *The type initializer for 'Microsoft.ML.OnnxRuntime.NativeMethods' threw an
exception* (inside it: API version 31 asked, 17 there). `scripts/copy-vc-runtime.mjs`, the last
part of `build:backend` on Windows, copies it from the redist folder of the newest Visual Studio, found with
`vswhere`, which the Windows runner has too. With no MSVC build tools installed the build stops.

**The deb and the rpm** are `linux`, `deb` and `rpm` in `package.json`'s `build`. Both put the app
in `/opt/StepinFlow`, the command `stepinflow` in `/usr/bin`, and its desktop file, Linux's Start
menu shortcut, where the desktop finds it. `desktopName` is that file's name and the class Electron
gives its windows, which is how the desktop knows a window or a permission request is StepinFlow's.
The file starts it with `--ozone-platform=x11`, so only a start from a terminal starts twice. On
Ubuntu 24.04 and later the deb also installs an AppArmor profile, which electron-builder writes, as
Ubuntu refuses Chromium's sandbox the user namespaces it needs without one.

What they depend on replaces electron-builder's own list, so it repeats that list and adds ALSA and
GBM, which Electron links to, what the backend loads, and XWayland. Ubuntu and Debian put ICU's
version in the package's name, so the deb names each, and a new Ubuntu can need one more. The rpm
asks for OpenSSL by its library, `libssl.so.3()(64bit)`: Fedora 45 moved to OpenSSL 4, which
LibGit2Sharp does not look for, and keeps version 3 in a package of its own. It also leaves out
`rpmbuild`'s build-id links: two apps on one Electron version would bring the same ones, and rpm
refuses the second. And it says its folders are its own, or removing it would leave them behind,
empty. Building the rpm needs `rpmbuild`, from Ubuntu's `rpm` package.

Tried on Ubuntu 26.04's GNOME and Fedora 45's KDE (2026-12-23), each installs with all it depends
on, opens from the applications menu with Electron's sandbox on and executes a flow, and removing it
leaves the flows. The two of the 0.10.0 release were installed there the same day, from GitHub.
There is no Flatpak and no strict Snap: their sandbox hides other applications' processes and the
input devices the hook reads. An AppImage is `PLAN.md` phase 16.1.

**A release is the Release workflow** (`.github/workflows/release.yml`), a Run button on GitHub.
It is asked for patch, minor or major and works out the next number from the newest
`vX.Y.Z` tag. There are no betas: while the major is 0, every release is an early one. The tag is
the one place a version lives: `package.json` in git says `0.0.0-dev`, the workflow stamps it with
`npm version`,
Electron's version for the updater comes from it, and `App.csproj` reads it as
`$(npm_package_version)` for the backend's. Patch is fixes with the script unchanged, minor is
anything new - a script word an older app cannot read included - and major is something that stops
working. Two jobs go first, side by side: the backend tests and the type checks on Windows, and on
Linux the tests `backend.linux.slnf` holds and a publish of the Linux backend, with `ldd` run over
every `.so` in it, failing on any library not found. Before the tests it installs gcc, pkg-config
and the development files of PipeWire and Wayland, which the screen library is compiled with
(Linux, above), and PipeWire itself, which its tests share a screen through; before the `ldd` check
it installs libinput and libXt, which SharpHook needs and the deb and the rpm depend on. A short
job waits for both, works out the version, tags the commit and creates the draft release. The draft
comes first because electron-builder starts two uploads at once and each creates a draft when it
finds none, which splits the files between them.

Then two jobs go side by side, each stamping that version, building, and having electron-builder
upload to the draft: the Windows installer with the `latest.yml` that `electron-updater` reads, and
the deb and the rpm with a `latest-linux.yml`. Linux's is on Ubuntu 24.04 rather than the newest,
since the screen library it compiles could come to need a newer glibc there. NuGet's libraries need
glibc 2.34, which Ubuntu 22.04, Debian 12 and anything newer have.

Each of the two ends by checking the tag has one release holding its list, every installer the list
names and, on Windows, the installer's blockmap, because electron-builder reports success either
way. One that fails can be re-run alone, onto the same draft. If the code needs a fix, the draft and
its tag are deleted first, or the next Run takes the number after it. Publishing the draft is the
release, and waits for both: electron-builder adds nothing to a release already published. Nothing
is signed, so Windows SmartScreen warns on install.

**The auto-updater** is `electron/ipc/services/auto-updater-service.ts`, around `electron-updater`. It
checks at start and every 4 hours against GitHub's latest published release, so a draft is invisible
to it. A newer version downloads by itself, as the still-packed Setup exe, into
`%LOCALAPPDATA%\stepinflow-updater\pending`, fetching only what changed when the blockmap allows it.
The rail says so only while there is something to say (`AutoUpdaterRailBlockComponent`): downloading
with its progress, ready with Restart to update, failed with Try again and the log. On the narrow rail
it is one icon with the words in its tooltip. Restart is off while a flow is executing. It starts the
installer silently and the installer opens the app again; otherwise the installer starts silently when
the app closes, and the app stays closed. Home's Updates card has the version, a pill for what the
updater is doing - when a check last got an answer, Downloading, Restart needed, Update failed - and
Check for updates, which becomes Restart to update once one is ready. The bottom of Settings' section
list shows only the version. A failed check nobody asked for says nothing, since it usually means the
machine is offline, and all of it goes to `main.log`. Started from source the version reads `dev` and
there is nothing to check. macOS needs the app signed first, since Squirrel.Mac refuses an unsigned
update.

**On Linux StepinFlow installs the deb or the rpm itself**, and electron-updater only downloads it.
electron-updater's own install holds Electron's main process still until the package is in, so the
desktop calls StepinFlow not responding, and closing it by force cuts the install off. After that it
no longer started on Ubuntu (2026-12-24): tried again in WSL, the package was left without the
AppArmor profile Electron needs there. So quitting with an update ready, which is all Restart to
update does, first stops the backend, whose files are replaced too, and then installs while the
window stays open and says Installing… (`UpdateGateComponent`). A shell of its own does it
(`electron/linux-install.ts`): pkexec asks for the password, `apt-get` or `dnf` writes to
`install.log` beside `main.log`, and both go on when StepinFlow is closed or killed. After Restart
to update StepinFlow opens again the way it starts again onto XWayland, also when the password
dialog was closed and nothing changed. When an install fails the window stays, with the end of what
the installer said and a button that opens StepinFlow again. electron-updater 7 no longer holds the
app still, so this step may go once that version is out of alpha (`TODO.md`, Dependencies).

**What's new** is each release's notes, as the description of its GitHub release has them: written
for whoever uses the app, and pasted into the draft before it is published. `latest.yml` carries no
notes, since notes there would win over the description and could not be edited afterwards.
`electron/ipc/services/whats-new-service.ts` asks GitHub's API for the releases each time, passes
over every tag that is not `vX.Y.Z`, and keeps a copy of the answer in `release-notes.json` in the
app's data folder for when GitHub cannot be reached, so an edit on GitHub shows the next time. The
first start of a new version opens the notes of every version since they were last shown, once
(`release-notes-shown.txt`), and only when one of them has notes. Home's Updates card has What's new
for the installed version's notes, and What's in beside Restart to update for the downloaded one's.
The notes are Markdown, drawn by react-markdown, which leaves raw HTML out; a link shows as its
words, since opening it would take the app's own window to the page. Started from source there are
none.

**Nothing reports how the app is used**, not the libraries either. One did until 2026-12-16: ONNX
Runtime, which executes the models, reports unless it is told not to. Its Linux and macOS builds
send Microsoft the processor, the memory, the system, an id made for the machine, each model's name
and how often and how long it executed, at every start, since the docs index loads a model then.
Its Windows build hands the like to Windows' own diagnostics, which pass on what the person's
settings let them. Electron starts the backend with `ORT_DISABLE_TELEMETRY=1`
(`backend-service.ts`), which keeps the first kind from beginning: the library reads it as it
loads, and on Linux a variable set from inside .NET does not reach it, so a backend started there by
hand, as while developing, needs it from whoever starts it. `Program.TurnOffUsageReports` ends the
second before a model is loaded. ONNX Runtime is the only library with such an address in it. The
packed Linux app was also started in a network that leads nowhere, beside a name server that wrote
down what it was asked for. By itself the app asks GitHub for a new version, with a random number
electron-updater gives each installation for staged releases, and for its notes. On Linux it also
asks Google, once, for the spellchecker's dictionary, which is Electron's own doing; Windows has a
spellchecker, and nothing is fetched there.

**The icon** is `win.icon` in `package.json`, naming one of the colour schemes in `assets/logo/`.
Each has the logo as SVG, a simpler SVG for small sizes, a PNG, and an `.ico` that uses the simpler
drawing at 24 px and under. `linux.icon` is the PNG, which the desktop scales down, and macOS would
point `mac.icon` at the same folder. The startup screen and the favicon use
`frontend/public/logo.svg`, the README uses `assets/logo/all-indigo/logo.svg`, and the rail draws
the small one in the theme's colour.

Per-RID publishing is not avoidable here even in principle — the native dependencies (OpenCV,
libuiohook) ship different binaries per platform, so there is no single artifact that runs on both.

Linux has a project of its own, `Platform.Linux`, which is why `Platform.Windows` carries its
platform's name from the start. The other route, one multi-targeted platform project that leaves
`Windows/**` out of the portable build as MAUI does with its `Platforms/` folder, was not taken.

An unsuffixed project cannot reference a platform-suffixed one, so `App` targets
`net10.0-windows;net10.0`: `Platform.Windows` for the first, `Platform.Linux` for the second.
Neither exists in the other framework's build, so `Program.cs` picks whose services to register with
`#if WINDOWS`; an `OperatingSystem` check there could not compile. `Main` begins with another, for
what each system needs first: on Windows the DPI awareness, since `NativeScreenMetrics` is in
`Platform.Windows` too, and on Linux the data folder made its owner's alone (700), before anything
is written to it. They are the backend's only `#if`s. Windows' framework names no version of
its SDK, as nothing calls WinRT. The suffix is what keeps `Business` off `Platform.Windows`, and
what tells the analyzers that GDI+ and the registry are fine there. .NET has no Linux framework, so
plain `net10.0` is Linux's, and macOS is planned inside it too. `dotnet ef` needs that one on
Windows as well, `--framework net10.0`, since `DataAccess` has no other, and it executes `Main` as
far as the host: so a call only Linux has asks which system it is on, inside the `#else` too. The
Windows framework is listed only when building on Windows, since a restore elsewhere stops at it
with NETSDK1100, and it is listed first, so Visual Studio starts it.

A build on Windows makes both, so a change that breaks the Linux build fails there and then, not
first on the Linux runner, which runs only with a release. `dotnet run` and `dotnet publish` are
told which one to build. `npm run test:backend` runs `backend.slnx` on Windows and
`backend.linux.slnf` elsewhere, which leaves out `Platform.Windows` and the two test projects that
need the Windows framework on every system.

---

## 3. Concepts and vocabulary

The words below mean exactly one thing in this codebase and in the UI.

**Flow** — one test. A name, a description of what it is for, the screen sizes to test at, the
data columns it takes, and a tree of steps. Identified across machines by `PublicId`, a GUID.

**FlowStep** — one node of the tree. Typed: the type decides which of the wide table's columns mean
anything and which worker executes it. Steps nest; a step that can fail has `Success` and `Failure`
children so a flow handles its own problems rather than stopping.

**FlowArea** — a named rectangle owned by a flow. A window matched by process name and title, a
monitor, or a region inside another area - in pixels or as a fraction of it. Search steps look
inside one, and the window steps focus, resize or move the window one finds. Each says what its
contents **scale with**: the screen's DPI, or its own size (§8).

**Main area** — the window a flow works in: the one `FlowArea` with `IsMain`, always a root. A
recording is stored relative to it.

**FlowPoint** — a named point owned by a flow, measured from an area. Cursor steps aim at one.

**Template image** — the picture a `SEARCH_IMAGE` step looks for. Each carries its own accuracy, the
point inside it to click, the DPI it was captured at, and the size of the area it was captured in -
of its game's area, when that scales with area size.
Always called a template image or a screenshot; never a "frame" and never a "search image".

**Screenshot** — what the app captures off the screen. An output, per-execution, never checked into
a repository.

**FlowInput** — one input to the flow, `{{name}}` in a step's text, with the value it was recorded
with. A secret's value is kept apart, in the database only.

**Execution** — one complete walk of a flow, with one row of data. The word is
always "execution"; "run" is not used in this codebase.

**Marker** — a named divider in the step tree with no behaviour, which becomes a `##` heading in
the script.

---

## 4. Process model and IPC

Three processes, two named pipes, which on Linux are Unix sockets.

```
 Electron main  ──"stepinflow-request"────►  .NET host      request / response
       ▲                                          │
       │        ──"stepinflow-broadcast"──────────┘         server → client push
       │
  React renderer(s) via contextBridge (preload)
```

The .NET host owns the database, the screen, the mouse and the keyboard. Electron is the shell and
the bridge; the React renderer never talks to .NET directly.

On Linux each pipe is a socket in `$XDG_RUNTIME_DIR`, `stepinflow-request.sock` and
`stepinflow-broadcast.sock`: a folder every systemd desktop makes for each person, open to them
alone, in memory and emptied at sign-out. Electron and the backend each find it for themselves
(`backend-service.ts`, `PathService.GetPipePath`), and without it the backend stops and says why.
.NET takes a rooted pipe name as the socket's path and removes a socket a crash left before it
listens, so the backend has code for neither. On both systems `PipeOptions.CurrentUserOnly` lets
only the person's own programs connect.

A release's Electron starts its own `App.exe`, `App` on Linux. While developing, Electron connects
to the backend already running in Visual Studio, or starts it with `dotnet run`, for the system's
framework, when given `--spawn-backend` (`npm run dev:spawn`). What a backend Electron starts writes is streamed into Electron's log rather
than buffered, since a buffer that fills kills the process. F5 in VS Code, with StepinFlow picked in
Run and Debug, builds Electron, starts Vite as a background task, attaches to the renderer, and stops
Vite when the session ends.

**Starting up.** The main window opens at once on `#121212`, Chromium's canvas under the theme's
`color-scheme`, and `index.html` paints `#startup-screen`, which needs no bundle, theme or backend.
The overlay, the image editor and the recording bar load the same page and keep it hidden.
`BackendGateComponent`, around `AppLayout`, holds every page back until the request pipe connects.
The database is migrated in `HostedLifecycleService.StartingAsync`, which the host finishes before it
starts any hosted service, the pipes included, so a connection also means the database is ready.
The repository and the docs index are not waited for, since they build in the background.
`backend-status-service.ts` in Electron's main process holds `STARTING`, `READY`, `STOPPING` or
`STOPPED`.

Both pipes keep trying to connect until the backend stops, because a migration can take minutes.
They used to give up after about 30 seconds, and nothing else reconnected the broadcast pipe, so a
slow migration would have left an execution's progress with no way to the page. A request that finds
no connection still fails after those 30 seconds rather than hanging.

Only the process Electron started can end in `STOPPED`, so a backend in Visual Studio can be
restarted while the pages stay up. The screen for it shows the end of the backend's stderr, opens
the log, and offers Try again, which relaunches the whole app rather than joining a new backend to
pages left from the old one. Under `npm run dev:spawn` that also ends the dev session, because
`concurrently -k` takes Vite down when Electron exits.

Opening StepinFlow while it is open brings its window forward. The new copy finds Electron's
single-instance lock taken and leaves before it opens a window or starts a backend, since a second
backend would share the database and the pipe names. The lock lives in Electron's data folder, which
the dev build keeps apart from a release's (`%APPDATA%\Electron` and `%APPDATA%\stepinflow` on
Windows), so the dev build and the installed app can still be open together. Try again is
unaffected: the new copy starts only once the old one has exited, through `app.relaunch()`, and on
Linux through the same shell as the start onto XWayland.

**Closing.** Electron holds the window's close, and its own quit, until the backend it started has
left (`main.ts`). The window says Closing… meanwhile: `STOPPING`, which `BackendGateComponent` draws
over everything, an open dialog included. It asks by closing the backend's stdin, which
`HostedLifecycleService` turns into `StopApplication`. In every stop, whatever asked for it, the same
service's `StoppingAsync` then stops an execution still going, before any hosted service stops, and
waits while it lets go of what it held and writes its history and its screenshots. A backend still
there after 10 seconds is killed. On Linux a waiting update installs next (§2, Building and
releasing). The one in Visual Studio is not Electron's to stop, so the window closes at once; its
stdin is a console's, which stays open. A backend started with no stdin at all, as a script or a CI
step starts one, leaves as soon as it starts.

It is not a request on the request pipe: stdin closes however Electron goes, a crash included, and a
request needs an Electron still there to send it.

The host has 30 seconds for the whole stop: every `StoppingAsync`, then the services one at a time,
the last registered first, then the container disposes what it made, stopping at the first dispose
that throws. So each service has to end when its token is cancelled: the request pipe waits for the
answers still going, the documentation's index stops between two of its chunks, and a cleanup stops
between two of its own as it is disposed. Until 2026-11-25 the input hook went on, and the engine,
which then stopped after it, found its time used up. Until 2026-11-26 the Discord queue was
registered twice, so it was disposed twice and threw on the second, at every close. Neither showed,
because Electron killed the backend as it quit and Windows ends a killed process on the spot.

When Electron crashes, Windows ends the backend with it: Node ties what it starts to itself, and
`dotnet run` does the same to its own child. An execution that was going is marked abandoned at the
next start. macOS and Linux tie nothing together, so there the stdin that closes with Electron is
what makes the backend leave. On Linux the tests close it the same way (§15); macOS is not tried.

**Only three protobuf messages exist.** The envelope is protobuf, the body is JSON bytes:

```proto
message IpcRequest   { string action = 1; bytes payload = 2; string correlationId = 3; }
message IpcResponse  { string action = 1; bytes payload = 2; string correlationId = 3; string error = 4; }
message IpcBroadcast { string type = 1;   bytes payload = 2; }
```

`action` is a string like `"FlowStep.update"`, routed by a switch in `Transport/Ipc/IpcDispatcher.cs`
to its handler. `payload` is UTF-8 JSON, camelCase, enums as strings,
`ReferenceHandler.IgnoreCycles`, up to 1,000 levels deep. A step inside a step takes two of them,
and Electron hands the page a tree of 332 at most. A call that fails is logged with its name and
its error, never with what it was sent, which may be a password.

On a pipe, each message is its length, 4 bytes big-endian, and then the message. A request whose
length is below 0 or above 256 MB means the two ends are out of step, since everything after it would
be read from the wrong place, so the backend closes the connection and Electron connects again with its
next request. The largest real request, every monitor's screenshot sent back to be cropped, is tens of MB.

The dispatcher is written by hand: one switch arm per action, over 150 of them, and each handler
registered by name in `TransportRegistration`.

```
"Flow.get" => await Handler<GetFlowHandler>().HandleAsync(Payload<int>(request), ct),
```

MediatR did this job until its licence changed to one this GPL repository cannot ship under. It
turned out to be barely used - no pipeline behaviour, notification or stream anywhere - so all it
did was resolve a handler from the container, behind 103 one-field message records built so it
had something to match on. Two reflective route tables were built as replacements and both thrown
away: the switch was never the problem, the wrapper types were. What the switch gives that neither
did is the compiler's help - a duplicate action is `CS0152`, a handler whose signature changes
breaks the arm that calls it, and F12 reaches the handler.

**Adding a new DTO never touches the `.proto`.** Every response body is `ResultDto<T>`.

Broadcasts are fire-and-forget, delivered to every BrowserWindow, discriminated by `type`
(`BroadcastTypeEnum` as a string). They carry execution progress, recording progress, model
download progress and answers being written.

The execution page applies execution progress in batches, at most every 100 ms and on a screen
refresh, so a window nobody can see draws nothing. Drawing on every event cost more than a fast flow
left between two, and the page fell further and further behind the execution. The list draws only
the rows in view, newest first: a Firestone execution left on for two hours kept 32,699 steps, and
laying all of them out made the page lag. Scrolled down to read, the rows stay put as new ones
arrive on top. What the page keeps, and how a batch costs the same at any length, is under The
execution page.

**Requests take turns only where they have to.** The request pipe reads requests in the order they
come. One that changes what other requests read - the database, the repository, the execution, the
recording, the mouse - waits its turn: it is answered alone, and nothing after it starts until it is
done, so no request sees the state from before one sent ahead of it. Every other request is answered
side by side, on the thread pool, so a slow one - Explain, a push, a pull preview, Test command, a text
reader downloading - holds nothing up, Stop included. A read already going when a change starts keeps
going, on the snapshot SQLite's write-ahead log gave it. Each action's line in `IpcDispatcher` says its
lane, `InTurn` or `SideBySide`, and an action nobody routed waits its turn. Answers are written one at
a time and whole, and come back in any order, since Electron matches each to its request by the
correlation id. At a stop the pipe waits for the answers still going, so none outlives the services it
uses. What a side-by-side request shares it guards itself: on Linux a screenshot copies out of the
streams under a lock, and the repository's fetches and pushes take turns. It is Roslyn's request
queue, where a handler says whether it mutates the solution: a mutating request is a barrier and the
rest go in parallel. Until 2026-11-27 every request waited for the one before it, so a delete, a push
or Explain held up every page, and Stop with them.

**Work longer than a request can wait for is started by the request and reported by broadcast.**
Electron gives up on a call after 30 seconds, so the request starts the work and returns, the
progress goes out as a broadcast, and the result is asked
for once the progress says it is there - Google's long-running operations, Azure's 202 with a
status URL. The result is a request rather than one more broadcast because it can be megabytes,
which every window would be sent, and a window that missed it would never get it.

The hosted services are registered together in `Program.cs`, in the order they start:
`HostedLifecycleService`, the request and broadcast pipe listeners, the repository, the docs index,
the permissions at launch, which only Linux asks for - desktop control, the hook where input
monitoring is on, the desktop's accessibility for browser tabs, and on GNOME the extension turned on
or brought up to date - and on Windows the SharpHook global hook. Only the database is waited for;
the rest start side by side. The app's start and its stop are one service, since
`IHostedLifecycleService` runs every `StartingAsync` before any service starts and every
`StoppingAsync` before any stops, whatever the order: the database first, and an execution stopped
before the pipes go. On Windows the hook runs for the whole process lifetime, and on Linux while
input monitoring is on. It is an `EventLoopGlobalHook`: its handlers run on one thread of their own,
one at a time and in the order the inputs came, so the hook itself is never held up and a recording
keeps their order.

---

## 5. Data model

SQLite at `IPathService.GetDatabaseFilePath` (`.../Database/StepinFlowSQLite.db`), migrated on
startup by `HostedLifecycleService` with `AppDbContextInitialize.Migrate`. Contexts come from
`AddPooledDbContextFactory`.

It is in write-ahead-log mode (`SetWALMode`, asked on every start, kept by the file): a save
goes on the end of `-wal` rather than through a journal made, synced and deleted each time, and a
read never waits for a save. An execution's history saves several times a second, and in the
default mode that was a journal file made and deleted every time. The database is three files, the
`.db`, `-wal` and `-shm`, and a copy taken while the app is open needs all three.

| Table | Purpose |
|---|---|
| `Flows` | The test. Name, `PublicId`, description. |
| `FlowAreas` | Named rectangle owned by a flow, with what it scales with, a game's aspect ratio, and its DPI. `IsMain` marks the window the flow works in. |
| `FlowPoints` | Named point owned by a flow, with the DPI it was captured at. |
| `FlowInputs` | One input and its recorded default. `IsSecret` means the value never reaches a file, so a secret has no default; its value is `SecretValue`, which only the execution reads. |
| `FlowSteps` | One node of the tree. Wide table, one column set per step type. |
| `FlowTemplates` | A template image of a flow: its file name, the blob and its thumbnail, click point, and captured size and DPI. Steps link to it, so one picture serves every step that looks for it. |
| `FlowStepTemplates` | A step's link to a template, with the step's own accuracy and order. |
| `Executions` | One walk of a flow, with one data row, and the commit it executed at. |
| `ExecutionSteps` | Per-step result within an execution. |
| `AppSettings` | Key/value, defined by `AppSettingCatalog`. |
| `DiscordBots` | Webhook targets for notifications. |

`BaseDbModel` gives every row `Id`, `CreatedOn` and `UpdatedOn`, stamped at save by
`TimestampInterceptor` from the injected `TimeProvider` - an interceptor rather than a
`SaveChanges` override because the context factory is pooled, and a pooled context may only have
the one options constructor. `TemplateThumbnailInterceptor` makes a template's thumbnail the same
way, whenever its picture is added or changed: a capture, an edit, an import and a recording all
leave the tree showing the picture that was saved, and a template saved before thumbnails existed
gets one the next time a save loads it, even if nothing about it changed.

Every time is saved in UTC. SQLite keeps it without its zone, and a time that goes out without one
is read by the page as local time, so `AppDbContext` gives every `DateTime` the
`UtcDateTimeConverter`, which marks it as UTC as it is read.

Enums are stored as strings (`HasConversion<string>()`) — which means a migration adding one needs a
**parseable** `defaultValue`, not `""`.

A schema change is a migration, and the migration carries the existing data over: a column that
moves takes its values with it, a table that splits moves its rows, and a renamed enum value
updates the rows that hold it. Since 2026-10-23 the database holds flows built by hand - the
Firestone flow among them - so it is never treated as disposable, and "recreate the database" is
never the way past a change. `SharedFlowTemplates` is the example: it moves every picture into
`FlowTemplates` before dropping the old columns. `DataAccess.Tests` fails if an entity changes
without a migration. The app does not check that as it starts, which EF's own `Migrate()` would.

**A migration is saved whole or not at all.** `AppDbContextInitialize.Migrate` takes each one's SQL
from EF and executes it in a transaction of its own, so a start that is killed halfway, as Electron
does 10 seconds after a close, is finished by the next one. EF's own `Database.Migrate()` cannot do
that on SQLite. It saves a migration that makes a table again in several parts, and while it works
it keeps a row in `__EFMigrationsLock`, which a killed start leaves behind and every later one waits
for, without end and without a word. It does so at every start, also with nothing to update.

SQLite cannot switch foreign keys off inside a transaction, so they are off for the whole of a
migration that makes a table again. One that deleted rows as well would leave behind what stood
under them: `MigrateTests` fails on it, and it has to be two migrations.

### Flow identity: `PublicId`

`Flow.PublicId` is a GUID, generated once at creation, carried in the script file and copied onto
every later version of that flow.

The integer `Id` is unique to one machine's database; a repository is cloned into many. Without a
stable id in the file, a fresh clone cannot tell "a new version of the login flow" from "a second
flow that happens to be called login". It is also what lets an edited flow become a new row while
old executions stay valid — they still point at the same logical test, so history accumulates
instead of fragmenting.

It is called `PublicId` rather than `Guid` because `Guid` names the C# type, not the meaning.

### The wide-table decision

`FlowStep` holds every field for every step type, all nullable, with `FlowStepType` as the
discriminator.

SQLite stores a NULL column as about a byte of record header and zero payload bytes, so thirty
unused columns per row cost almost nothing. The executor loads a whole step in one row with no
joins, and the DTO is flat so the form binds straight to it. `FlowStepFieldCatalog` is the list of
which columns mean anything for which type — written with `nameof`, so renaming a column breaks the
build rather than quietly dropping the field from everything that reads it.

### `RootId`

`FlowStep.RootId` denormalises the owning flow id onto every descendant, so a whole tree loads with
one `WHERE RootId = ?` instead of a recursive CTE. `FlowId` is set on the steps at the top alone,
and `Flow.FlowSteps` holds only those, so a flow's steps are counted, and a step's flow is named,
by `RootId`.

### Delete behaviour

| FK | Points at | On delete |
|---|---|---|
| `FlowId` | Flow | Cascade |
| `ParentFlowStepId` | FlowStep | Cascade |
| `FlowAreaId` | FlowArea | SetNull |
| `FlowPointId` / `FlowPointEndId` | FlowPoint | SetNull |
| `FlowStepReferenceId` / `…EndId` | FlowStep | SetNull |
| `FlowArea.ParentFlowAreaId` | FlowArea | SetNull |
| `ExecutionStep.FlowStepId` | FlowStep | SetNull |

The `SetNull` group is deliberate: areas, points and referenced steps are **reusable**, so deleting
one must clear the reference rather than delete every step using it. An execution step keeps the
name it ran under, so deleting a step keeps its history. The main area is a flag on the area rather
than a key on the flow, so there is no Flow → FlowArea → Flow cycle to break and deleting the main
area simply leaves the flow without one. `DataAccess.Tests/SchemaTests` pins each of these
against SQLite's own foreign keys, through `ExecuteDelete` rather than EF's change tracker.

---

## 6. Recording

### Today

The global input hook records every click, drag, scroll and keystroke with the pause before it, and
the main area at each click. Nothing becomes a step while recording. After the stop, what each click
hit is found and the clicks on the same picture grouped; the tester goes through it all in Review,
and the plain draft - or a model shaping it - writes it into the flow, which the tester reads on
Check before the editor opens - all below. The template is
cut from the recording's own screenshot, so nothing is captured twice.

A per-action wizard did this until 2026-10-14, asking what each action was for, one at a time, and
building steps in TypeScript. Review and the draft replaced it: the questions it asked are answered
by a rule, and corrected in Review or the editor.

**A new flow is set up before the first click** (`Business/Recording/Setup`, `Recording.setup`):
its name, description, whether it is a QA test (`Flow.IsQaTest`), and what it works in - an
**Application**, an `APPLICATION` area, or a **Website**, a `BROWSER_TAB` area of a browser and an
address, named by the address. Both are the area form's own fields (`WindowMatchFieldsComponent`):
open apps one to a row with their windows' titles under them, StepinFlow's own left out, and a Test
that finds the window and brings it to the front. The flow and its main area are saved in one write,
so the name is reserved, with up to two steps the tester asks for, in this order:

- **A launch.** `Launch opens` the main area, so an execution waits for it, and the area is started
  by the program file of the process that owns the window now - quoted when it has a space, or a
  Steam game's link - so the window has to be open. A website's is its browser, which Launch opens
  at the address when no tab has it.
- **A resize** (`Resize Window <[ Resize window to WxH ]> <[ main ]> size W H`), to a size typed or copied from one of the app's
  open windows by "Measure its windows" - measured the way Resize Window sets it: an application's
  inside when its area leaves out the title bar and borders, otherwise the whole window, and a
  browser's whole window. The setup sets the window to it there and then, and the session again at Start
  (`RecordingWindowSize`), since the tester may have changed it while arranging their windows: the
  template images and points are then taken at the size every execution sets. A window that says yes
  and keeps its size - maximised, full screen, fixed - is measured afterwards and refused, saying the
  size it stayed.

The recorded steps go after them. Discard deletes the flow while nothing but the setup is in it.

**Recording steps into a flow that already exists** - the editor's "Record steps here" - is
disabled since 2026-10-15, until how a model's draft lands in an existing flow is settled
(`TODO.md`, Recording). Built and tested, it opens the recording page with the position of the
placeholder it was pressed on, at the flow's top or under a step. The recording is made against the flow's main area; a flow with none is first asked for its
window, in the setup's picker, which saves it as the main area. Review is the same, and the plain
draft is inserted at that position (below).

`Business/Recording/Session` records against the flow's main area, always - a start without a flow is refused:

- **A screenshot from before each press.** It captures the main area four times a second and keeps
  the last three, each stamped when its capture finished. A press takes the newest one stamped
  before it, picked at the hook so a slow drain cannot lose it, and keeps the main area's bounds,
  its DPI and the whole screenshot (`RecordedPress`) - what a click is stored relative to.
- **A website's tab is found by its address once**, at Start, and its browser window followed after
  (`IAreaPointResolver.ResolveTabPage`): a page that goes on to a sign-in on another site is still
  the one being recorded. Matched by its address again only once that window is closed or minimised.
  It is cheaper too: each screenshot reads the browser's controls through UI Automation once, for
  the page, rather than once per browser window for the address and again for the page.
- **Which window a press landed on**, read at the hook from the window under the cursor rather than
  later from whatever is in front: the main window, another window of its application such as a
  Save As dialog, or anything else. A main area that is a monitor or a region has no window, so it
  sorts by where the press landed.
- **Nothing done on StepinFlow's own windows.** Every recording starts with Electron's process id,
  which the page asks Electron for (`electronProcess.getId`) and sends with `Recording.start`; a start
  without one is refused. A press on its windows, or a key while one is in front, is left out. A
  release goes with its press, so a key let go over StepinFlow, or during a pause, is not left held
  for every letter after it to read as a shortcut.
- **Pause and resume**, from the recording bar or its hotkey. A paused session keeps nothing new,
  and the time paused is not read as a wait.

`RecordingSessionService` holds the session - its start, pause and stop, the queue from the hook and
the live list - and what it does beside that is a part of its own, sharing its cache:
`RecordingScreenCapture`, `PressedElementLookups`, `RecordingGestureAsker` and `RecordingProcessor`.
Until 2026-11-11 it was all one class of 1,100 lines.

**Raw input folds into actions in one pass** (`Business/Recording/ActionBuilder`), in the order it
was recorded, so replaying the actions does what the inputs did and only fewer lines say it. Each
action is built from its first input and marks the rest of its own handled - a release, a key's
repeats and key-up, the notches after - so the loop never reads them again and nothing between them
is skipped.
What a key typed is the character the layout made of it - Shift, Caps Lock and AltGr applied, in
whatever language. It comes right after the key-down, from the hook on Windows and from
`KeyTextService` on Linux (§2), and the recorder keeps it as an input of its own (`KEY_TYPED`), so
nothing already published changes. So Caps Lock is never a step, and the text is what appeared. The
builders, one per kind:

- **A press** is a click, a double click or a drag; **a notch** a scroll, with the notches after it.
  The hook counts in wheel units, which on Windows it multiplies by the lines a notch scrolls in the
  mouse options, so the recorder adds a scroll's units up and divides by one notch's: a touchpad's
  slices make whole notches. Replayed, each notch is a wheel event of its own, 20 ms apart, because
  some apps count wheel events rather than add up their size.
- **A modifier** is a hold where it went down and a release where it came up, with everything between
  them a step of its own: Ctrl+C is Hold Ctrl, Press C, Release Ctrl, and Ctrl+click is Hold Ctrl,
  Click, Release Ctrl. Nothing is worked out about what the modifier meant - the order replays it.
  Shift held over typed text and nothing else is the one exception: its capitals already carry it,
  so it is part of the text instead.
- **A gesture** is the check or the step it marks (below), made with a button or with a key: never
  half of a double click, nor a letter of the text around it, which it ends.
- **A key that is pressed** - one that typed nothing or only a control character like Enter's, or
  any key under a held Ctrl, Alt or Win - is a press of that one key, said to be held from half a
  second on: by its time, as Linux tells no repeats. AltGr is Ctrl and Alt on Windows, so its
  characters are held and pressed too, for the layout to make again. On Linux it is a key of its
  own, and part of the text as Shift is.
- **Characters** are read forward as one entry, which starts at the Shift of a first capital: a held
  key types its repeats, on Linux only its one character, a Shift held over text only is passed
  over, a Backspace takes back what the entry typed while some is left, and anything else - a click,
  a pressed key, another window, a resume - ends it. Time does not.

Every action comes out the same shape, a `HumanAction`: the action and every input it was made of,
whose first input places it in the recording and whose last says when it ended - which Review can
later show - and the pauses between them are measured as they come. Each builder adds its own to one
`RecordingReader`, which marks the action's inputs handled as it adds it, and is where every builder
asks what it needs to know about the recording around an input - a key's repeats and key-up, whether
it typed under a held Ctrl - so no builder calls another. What a Shift was held over is the typing
builder's own question, the only one that asks it. The first version's click skipped every input
until its release, a key let go mid-click among them, which left that key held for every letter
after it; a later one folded the cursor and the keyboard apart and merged them back, which needed
rules for what neither could see. Reading everything in one order needs neither.

**The recording bar** (`windows/recording-bar`) is a window of its own: frameless, always on top,
never taking the focus, so a click on it leaves the keyboard with the application, and left out of
every screenshot (`setContentProtection`). Record now opens it at the top of the screen and
minimises the main window, and the recording starts from the bar's Start. The tester arranges their
windows first, and the bar is subscribed before the first `RECORDING_PROGRESS` goes out: a bar
opened after the start would hear nothing until the first click, since a broadcast is never sent
twice. It shows READY, REC or PAUSED with a clock, the action count and the last action, Pause
and Stop with their keys, Stage, and the live list: the inputs folded a few times a second the way the stop
folds them, "Typed 15 characters" rather than every key-down and key-up, typed text counted rather
than shown. The bar only asks. Every change goes out whole as `RECORDING_PROGRESS`, and the
recording page follows a stop or a discard from there, whichever of the bar, a hotkey or the page
made it, and closes the bar.

**Its hotkeys never reach the recording**, whatever window is in front. They are two settings of
their own, F9 and F10 by default, and the same key may also be one of the debugger's, since the
two are never live at once. Stage has no key: it is only on the bar. `RecordingHotkeyReader` reads them at the hook before the filter. A
combination's first keys are held back while they are down, so the Ctrl of Ctrl+F9 is not in the
recording by the time F9 comes, and anything else lets them through first, in order.

**What each click hit is found once the recording stops**, never during it, where it would take the
CPU from the application being recorded (`Business/Recording/Elements/ClickedElementFinder`). For
every click, drag and gesture inside the main area, `Business/Ai/Vision/ElementLocator` runs OmniParser's
detection model over the 640 by 640 pixels of the press's screenshot around the click, at their own
size: the whole screen at full size is six times the work and gigabytes of memory, and shrunk to fit
the model it makes a small icon a third of its size. The model scores every 8, 16 and 32 pixel cell
for an element centred there; the boxes that clear 0.25 are thinned by non-maximum suppression, and
the smallest the click is in is the element, so a click on an icon in a row is the icon. OCR (§8,
Reading text) reads the text on it, and again at twice the size when faint text reads as nothing.

**When the model has nothing to say** - no model file, nothing under the click, or an element that
runs past what it looked at - the element is cut by the edges its application gives, since
2026-12-24 (`ElementFoundByEnum.APPLICATION`). That is for a click beside a field's words: on
www.saucedemo.com's sign-in page the box below had "me" out of Username, and nothing at all out of
Password. A wrong edge gives a template image that is never found again, so they are taken only:

- for what is pressed as a whole, such as a field, a button, a link or a list's item, and not for
  the group or the page it sits in;
- when the click is inside them, and they are at most 640 by 160 pixels at 96 dpi: more is a card or
  a page of text;
- when two letters or digits at least are read in them, since an empty field looks like the next
  one, and OCR reads a magnifier as a Q;
- and not for a field with something typed in it, or a combo box with something chosen
  (`AccessibleElement.IsFilled`). The recording mostly goes on to change it, and the next execution
  would search for what is no longer there. A placeholder does not count.

Of 103 clicks on four pages that the model missed, the whole element was found at its own place
alone 94 times, and the box 46 times.

**Otherwise a box around the click stands in**, 64 pixels at 96 dpi, and its note says why. A box
with nothing to see in it, as on an empty page, is told apart (`ElementFoundByEnum.NOTHING`): no
words, and too flat to be found again (`IImageMatchService.HasDetail`, which the grouping below asks
too). A search for it would find the wrong place, so Review starts that click at its exact spot.

About three quarters of a second per click on the CPU, and a second and a half to load the model,
which is let go after: it is hundreds of megabytes the app has no use for between recordings.

**A stop starts that work and returns** (§4). Whichever of the page, the bar or a hotkey stopped
it, the backend works the recording through in stages - finding what each click hit, then which
clicks hit the same picture, then what changed on the screen - and `RECORDING_PROGRESS` carries
the stage, which of how many, and how far through it: "1 of 3 · Finding what you clicked: 44 of
90". A stage that cannot be counted ahead has no total, and the page shows
a bar that moves rather than one sitting at zero. Stages are never added into one percentage: a
click and a model call are not the same unit, and the bar would jump or stall. A stage that fails
costs the review what it would have added, never the recording, and the progress says why. Then
READY, and the page asks `Recording.getResult` for the actions, what each click hit, the groups
and what changed on the screen.

**Which clicks hit the same picture** (`Business/Recording/Elements/ClickedElementGrouper`) is what
a list of coordinates cannot say - "these four clicks were the download icon on four rows" - and
what lets the draft find them all with one template. It compares the clicked elements, never the
crops around the clicks: the middle of a crop around a small icon is mostly what surrounds it, so
the same icon on two rows did not match and two toolbar buttons side by side did. Each element is
looked for inside the other's rectangle widened by six pixels at 96 dpi, from that press's
screenshot, both ways (`IImageMatchService.GroupSameElements`), since the model's boxes shift a
little between screenshots. It is shy on purpose, because an invented group becomes a loop that
clicks the wrong thing and a missed one only a longer draft: only elements with a rectangle of their
own, the model's or their application's, never a box around the click; never a flat one; never two
whose read text differs. A group in different places is marked moving, the same place clicked again
is not.

**What changed on the screen** (`Business/Recording/Screens/RecordedScreenReader`) is read last:
every press's screenshot of the main area whole, by OCR at the press's DPI, every word with its
rectangle - about a second a screenshot on the CPU - and each compared with the one before
(`Business/ScreenText/`). A
press's screenshot is from just before it, so what a click did shows at the next press, and what
the last one did on the screen the recording stopped on: the newest screenshot of the main area at
Stop, taken while the bar was still up, so StepinFlow's own window is never over it, and kept
unencoded only until it is read. Every line read is kept as well, once each. The line finder
can take a row of buttons for one line, "Bag Fellowship Party", so a line is cut wherever two words
are further apart than one and a half times their height. OCR reads a word differently on every
screenshot - Town was "Town", "Towri" and "TOWR" on three of one screen - so two lines are the same
when their words are, wherever they are, or when no more than one letter in three differs and they
sit within a line's height of each other. Numbers never nearly match: a badge going from 1 to 2 is a
change. Equal lines pair nearest first, so of six "Add to cart" buttons the one that became
"Remove" is the one that changed. How much changed is counted in letters, on lines of four letters
or more, because a game counts up numbers on every screenshot: over one Firestone execution the
same screen scored 0 to 0.17, or 0.43 where OCR missed four labels on one of the two, a dialog
opening or closing about 0.42, and the move to another screen 1. Half or more is a new page. Text
found tilted - the game's slanted lettering, by 5.6 degrees - is read straightened, and each word's
rectangle is put back through the tilt. The words are screen data and reach a cloud model only
through the gate (§10); how much changed is a number and goes anywhere.

The same comparison says whether the main area's window took another title between the two presses -
for a browser, another page, which a single-page application can reach with most of its words in
place. Only presses on the main area's own window count, so a click on the taskbar is no page. The
title is screen text; that it changed is not.

**Which page each press was on** comes out of it too (`RecordingResultDto.ScreenPages`): pages
numbered from 1 in the order first seen, a new one where most of the words or the title changed,
and a new one compared with every page before it, so a dialog closed or a menu left is the page it
was opened from, come back to - the same title, where both had one, and not half of the words
changed - and not one more. A number, so it goes anywhere. The draft nests by it (below). And the
**line under each click** is read on the same screenshot (`ClickedElementDto.LineText`): the
smallest line the click is on, else the nearest one the element's rectangle touches, a text field
clicked beside its placeholder; the text read on the element is cut by its rectangle, and this is
not.

**What a press landed on, as its application describes it** (`IAccessibleElementService`). Every
press is asked of the system's accessibility - what a screen reader is told - at once and off
the drain, which every input after it waits on, and the stop waits up to three seconds for the last
answer, as a gesture that asks does. The answer is the element's kind in English whatever the
system's language (button, link, text field, check box), its name - its label, a web page's
`aria-label` - its edges on the screen, whether it is enabled, ticked, a password field or filled,
and up to four named things it sits in, nearest first: `button "Add to cart", in group "Shipping",
in window "Checkout"`. An application that draws its own pixels, a game,
answers with its window at most, which says nothing its title does not, so that answer is dropped.
An icon font's pictures are taken out of a name (`PressedElementLookups`, since 2026-12-24): a
button with nothing else on it is named by the character that font has its picture under, an empty
box in any other font. Asking turns on an application's accessibility tree if nothing had, which a
browser builds for the whole page, so the first press of a recording can cost it a moment.

Windows is asked through UI Automation (`Platform.Windows/Elements/AccessibleElementService`), which
Chromium answers natively since Chrome 138. Its three COM interfaces are declared by hand, slot for
slot as far as the ones called, as the screen capture's are, and every property comes through
`GetCurrentPropertyValue` - after asking whether the element has the pattern at all, since one
without the toggle pattern answers "unticked". Linux is asked through AT-SPI, since 2026-12-24 (§2,
Linux), and macOS wants an adapter of its own (`TODO.md`, Recording).

Review shows it as "The application says"; a typed field takes its input's name from it before the
text read on the field, which may be a placeholder or what the field held, and a password field is
made secret. Review's titles and the draft name a press by it before the text read on it, unless it
names only what the press sits in (`PressName`, below). Its edges only say what to cut where the
element model finds nothing (above): execution stays image-based.

**Review** comes before anything becomes a step (`features/recording/review/`). Every action is listed
with a checkbox to keep it, the main area at that moment (`Recording.getScreen`: the action's own
press, or for typed text and keys the last click's before it) with where the cursor was, and the
rectangle the template will be cut from, whose corners are dragged to change it. Each action says
what it becomes - wait for the element then click it, click the exact spot, an input or the text
as written, or left out; a click outside the main area starts left out, and one on nothing at its
exact spot - and typed text is named from the field clicked before it, secret when that field reads
as a password. What was read under a click, how long the tester waited and, where it waits, how long
that becomes - three times as long, at least ten seconds, at most sixty - and the clicks on the same
picture are shown beside it. A gesture shows the forms its window asks with (below), starting from
what the tester answered there. Nothing goes to the backend until the draft is asked for, which
sends it all in one call (`Recording.review`) for the draft to be built from.

A click, a drag or a check is titled with the name its step gets (`RecordingResultDto.PressNames`,
since 2026-12-24): `Clicked "Username"` becomes `Find Username`.

### A recording and a description become a flow

The tester describes the flow and records it once, and reviews the result rather than answering for
each action. A QA test is the same path with more added (below). Every result lands in the editor
and never executes on its own - a model that could execute what it wrote would turn a prompt
injection in OCR'd screen text into a moving mouse.

```
Setup -> Record -> Review -> Draft (rules) ---------------------------------> Import -> Check -> Editor
                                    \-> Outline -> Model -> words, field by field -/
```

`Business/Recording` is a pipeline whose folders are its stages, the way `Business/FlowScript` is:

```
Business/Recording/
  Setup/        RecordingSetupService     the flow, its main area and a Launch step, before the first click
  Session/      RecordingSessionService   start, pause, resume, stop; the queue from the hook; the live list
                RecordingScreenCapture    the main area a few times a second, a tab followed in its window
                PressedElementLookups     each press asked of its application, off the drain
                RecordingGestureAsker     a gesture paused at and asked about
                RecordingProcessor        a stopped recording worked through, stage by stage
                RecordingSessionCache     what all of them remember
  ActionBuilder/ RecordingActionBuilder   events into actions, one builder per kind
  Elements/     ClickedElementFinder      per click: place in the main area, the element's rectangle,
                                          the text on it
                ClickedElementGrouper     the clicks that hit the same picture
                PressName                 what a press is called, in Review and in its step
  Screens/      RecordedScreenReader      what changed between presses, which page each was on, the
                                          line under each click
                RecordingScreenDescriber  the local model looking at new pages and wordless clicks
  Draft/        RecordingDraftBuilder     the reviewed recording into entries, one builder per kind of
                                          action; RecordingDraft holds what they share
                DraftLayout               where each entry sits: branches, pages, stages
  Generation/   FlowGenerationService     draft, script, scanner, import; the model's words too
                RecordingOutline          the draft as the model reads it: the searches by id
                RecordingWordsService     the model asked for words, in a shape Ollama holds it to
                RecordingWordsApplier     the words put on the draft, field by field
                FlowGenerationSessionService  the model's words and Check's revisions in the
                                              background, by broadcast
Business/Ai/ScriptRevision/
                ScriptRevisionService     a script and an instruction in, a script that reads cleanly out
Business/Ai/AiDocuments/
                FlowExampleIndex          the example flows, picked by meaning
Business/Ai/Vision/
                ElementLocator            phase 6's detection model, with a fallback box
```

**The main area.** Before the first click the tester names the flow, describes it, and picks the
window it works in from the windows open at the time: the flow's main area (`FlowArea.IsMain`,
written `main` in the script). Everything the recorder keeps is relative to it - where a click
landed, the template cut there, the area's size and DPI - which is what makes a recording portable
(§8, Coordinates). A main area placed in screen coordinates says the flow is not portable.

**What the recorder keeps** is the session above. A press on anything outside the main area's
application starts left out.

**The draft is built without a model** (`Business/Recording/Draft/RecordingDraftBuilder`). Each
reviewed action becomes steps by a rule rather than a question, one builder per kind of action as
there is a parser per kind of line, all adding through `RecordingDraft`, which holds what every step
shares: a name unique in the flow, the templates, the points and the inputs. It holds what each step
is, in the order it was done, and never where it sits: `DraftLayout` gives each entry its parent and
its order, and is asked again whenever an entry is renamed or one is added between two others - a
model's stage or check. So nothing a model says can move or reorder what was recorded. The recording
comes after the steps the flow already has - the setup's Launch step first.

- A click waited for is three lines - `Find Image` waiting for the element, `Move to` it, `Click` -
  because every step is a line and a click acts where the cursor is. At its exact spot it is a
  `Move to point` and the click, the point inside the main area at that press, or `on screen` when
  it fell outside it. A drag is one line from the element or its start to where it was let go; a
  scroll a move and the scroll.
- Everything after a search, up to the next search, sits in that search's Success branch, since it
  only makes sense once the element was found. The Failure branch ends the execution, failed, with
  the reason - `Find Invoices found nothing within 10.0s` - because an empty one carries on and
  clicks blind.
- **Searches on one page sit beside each other, and a new page goes under the click that opened
  it**, by which page each press was on (What changed on the screen, above): the first search on a
  new page is in the Success branch of the search before it, after its click; a page come back to -
  a dialog closed, a menu left - goes back beside the searches of that page; a stage marker is at
  the top of the flow and what follows it starts there again. A model was told to do this from the
  notes before 2026-11-11; the recorder has the pages, so it is a rule.
- The template is the element's rectangle as Review left it, cut from the main area at the press,
  with where the click landed inside it and the area's size and DPI. Clicks that hit the same
  picture share one template.
- **Clicks on one picture in several places, one after another**, nothing else kept between them
  and each waited for by its picture - a moving click group (Which clicks hit the same picture,
  above) - are a search waiting for the picture and a `Find All Images` whose Success branch moves
  onto each hit and clicks it (`EveryClickDraftBuilder`): the download icon on every row. Every one
  on the screen is clicked, as many as there are then. The same place clicked again, or the picture
  clicked with something done between, stays clicks of their own. A model was told to fold them
  before; the groups say which, so it is a rule.
- **Or by its words**, which Review offers for a click, a drag or a check: the words read on the
  element, which the tester can change, and the same rectangle as an area of its own inside the main
  area - `Find Invoices area`, placed as a point is, at the press's DPI. The search is a `Wait For
  Text` there. A text search succeeds with its area's centre, so the move goes to the middle of the
  rectangle, which is why for a click it sits on what was clicked. Words left empty go by the
  picture. Read by PaddleOCR, the same on every system (§8, Reading text).
- **A search is named after what was pressed** (`PressName`): as its application named
  it - `Find Username`, `Find Open Menu` - unless that names what it sits in, a group, a page or a
  pane, rather than the thing; then the words read on it, and when the element is only a
  box around the click, the whole line under the click read on the screenshot, which a box cuts
  through: at 3840 by 2100 a box is 80 pixels and read "andard cked_ou" for `standard_user`; then
  what the local model called it; `Find icon` when there is nothing. Through
  `FlowNameHelper.MakeUnique`, in the one namespace steps, areas, points and inputs share; found by
  its words, from those.
- Typed text is an input with what was typed as its default, and the step types `{{email}}`; a
  secret keeps no value in the draft, and is typed once on the Inputs tab. Typed as written, the
  text is on the line. A key is a `Press`, held and released around a click as it was recorded.
- A pause is no step at all: it sizes the next wait. What was left out in Review is no step either.

The draft is a flow on its own, so with no model configured it is what the tester checks and then
edits, and it prints and reads back with no diagnostics, which a test holds it to.

**The plain draft ships.** Review's "Plain draft, no AI" sends what was decided, then
`Recording.importDraft`: `Business/Recording/Generation/FlowGenerationService` loads the flow's
rows the setup made, builds the draft on them, prints it, and imports the script through the
scanner like any file, with the templates it cut as the images. So a recorded flow, a file and a
model's answer land the one way, and the plain draft is held to what a file is: one that does not
read cleanly leaves the flow as it was and says on which line. Then Check shows it (below).
The import replaces the flow's rows and keeps the row, so its name, description, QA switch and
sub-flow setting stay as the setup left them.

**Not for a QA test**, which is generated by the model only. The setup's QA switch needs AI on
first (§10), Review leaves the plain draft out for one, and
`Recording.importDraft` refuses one, so the rule is not the page's alone. When no answer from the
model reads cleanly, the plain draft is still saved in its place, as for an automation, so the
tester has a flow to fix rather than nothing. Steps recorded into a QA test that already exists are
inserted as a plain draft, as into any flow.

**Into a flow that already existed it is inserted, not imported.** `Recording.insertDraft` builds
the draft on the flow's rows at the editor's position - the steps after it move down, and each
search sits at that position rather than at the top - and reads it back through the scanner the same
way, but writes only the new rows, through `FlowStepDataService.CreateTreeAsync`. An import replaces
every row, and a step replaced loses its link to the executions it was in, which only its name then
keeps. A draft that does not read cleanly writes nothing and says on which line, as an import does.

**A model writes its words, never its script** - Review's "Generate flow". Until 2026-11-11 the model
was handed the plain draft as a script, under the whole of the flow format, and answered with the
whole script revised, three attempts at most. On the tester's `qwen3.5:4b` it never got through: a
step renamed but not the line that moved to it, a point used that the header never declared, two
steps given one name - each attempt fixing one and breaking another, and the plain draft saved.
A small model writes a good name for one step; it does not rewrite a hundred lines with every
reference intact. So the split is now between the words, which are the model's, and the structure
and every reference, which are the code's:

- **The outline** (`RecordingOutline`) is what the model reads: the task in the tester's words, the
  flow's name and kind and the window it works in, then each search by an id of its own - `S1`, `S2`
  - its name, the notes of what the screen said there, and what was done once it was found, `then:
  double click, hold Ctrl, press C, release Ctrl`. Stage markers stand among them as `## name`. An
  input is its name, never its value. No script, no header, no format: a model given only this
  cannot misname a point or an area, because it never writes one.
- **The answer is words by id** (`RecordingWordsService`): for each search a name, a comment saying
  what it is for in the task, and what its failure says, with questions only the tester can answer
  and notes of what to check. Its shape is a JSON schema sent as the response format, which Ollama
  decodes against: every field required and no other, and an id only one the outline has. Thinking
  is off, as for every request to Ollama. Asked again when an answer does not read, twice at most;
  not when the model cannot be reached.
- **Put on the draft field by field** (`RecordingWordsApplier`). A name empty or longer than a line
  keeps the draft's and is said in `NotTaken`; one already used is numbered; a search renamed takes
  its own area along, and a failure message that only named it. A comment goes over the search,
  above the one saying how long the tester waited. The rest of the answer is taken whatever one
  field did, so a mediocre answer still improves most of the flow, and nothing in it can stop the
  import. Measured on `qwen3.5:4b` on the tester's recording of Swag Labs, eight searches: about
  seventeen seconds for the words, every comment and failure message fitting the task, and the names
  kept, since the plain draft's were right (`SwagLabsRecordingTests`, left out of the tests unless
  `-p:Model=true` brings in `Category=Model`).

The request is a few thousand tokens where the script and the format were fifteen thousand, which is
most of the time on a CPU. A cloud model goes through the same path; a bigger model only writes
better words.

**How a finished flow names its searches goes with the outline** (`FlowExamples.WordsOf`): the
example's searches, each with its name, its comment and what its failure says, which a small model
copies better than it follows a description of them, and the instruction to take none of its names.
Which example is picked by meaning (`FlowExampleIndex`): each document in `AiDocuments/Examples` is
embedded once by its title and what it is for, with the bge-small model the assistant's guide index
uses, and the nearest to the flow's name, description and window goes, above a floor; below it, with
a description of fewer than three words, or with no embedding model, the main area's rule picks, the
game for a window that stretches its contents and the website for anything else. An example is added
by adding a file, and a store's most used flows could be indexed the same way. The vectors belong to
the embedding model, so changing the model that answers changes nothing here. "Ask for changes"
takes its example the same way, whole.

**Each example is still a real flow finished by hand**, an AI document in `AiDocuments/Examples` -
what it shows, then its script fenced as ` ```sflw ` - so the assistant searches them too. The
website's also carries the draft as it was recorded (` ```sflw recorded `), with what was wrong with
it, for a person or the assistant, never the request. Firestone is cut to four of its thirteen
notifications, one of each pattern. `FlowExamplesTests` imports every finished example as a file is
imported, validation included, so a format change cannot leave an example the app refuses; the only
issue allowed is a Notify with no Discord bot: a bot is the machine's own, and no example names one.

**The local model looks at the screens first** (`Business/Recording/Screens/RecordingScreenDescriber`),
the generation's first stage, "Looked at the screens with the local model: 3 of 8". It is always
the local model, through `IAiClientFactory.CreateLocalAsync`, even when a cloud model writes the
words: the pictures never leave the machine, and only what it says goes on. It describes in one
sentence the first screen and every one where a new page began, by its words or its title - from
the screenshot, never from the OCR text, which made a small model invent what a screen was for -
and names in two to four words every kept click that neither OCR nor Windows named, from its
cutout, enlarged to 64 pixels at least, with the verb and the full stop a small model adds anyway
taken off. Measured on the tester's `qwen3.5:4b` on a graphics card: about 2.5 seconds a look,
"settings gear" for the Firestone gear and "This is a character skill tree interface showing
attribute points and specialization paths for Tree XLVII in a game." for its research screen. Eight
pages and twelve clicks at most, a look that fails is passed over, and none at all when the local
model takes no pictures, or when a cloud model may not be sent screen content, since what it said
would be withheld. Not at Stop: a plain draft needs none of it, and a model on a CPU is slow.

**The notes of what the screen said** (`Business/Recording/Draft/ScreenNoteWriter`) are lines
starting `screen:` under each search of the outline, from what changed on the screen, what was
pressed and what the local model saw (above) - where a new page began, by its words or by the
window's title, what was on it and what the local model sees it as; what was pressed, as Windows
named it or the local model sees it; and what appeared and went after the click, in the words read,
lines of four letters or more, six at most, each cut at fifty characters with an ellipsis. They are
never in the flow: they are screen text, and a flow is written into a repository (§11). With screen
content not allowed, the notes say where a new page began and what kind of thing was pressed in
what state, and no word read, no title, no name and nothing the local model said; the model is told
the names are placeholders, to name the steps from the task and what was done.

**A QA test is asked a second time** (`AiPromptHelper.ProposeTestParts`), once its searches have
their names: where each part of the journey the task names begins, as stages, and the checks that
turn a replay into a test - after "Add to cart" the button reads "Remove", so a `Wait For Text` for
"Remove" right after that click, its Failure ending the execution. In one request with the names, a
4B model's names got worse, so the two are apart. The code holds both to what it can stand behind:
a stage goes only before a search where no stage begins, so the tester's stand; a check only for
words a screenshot showed appearing after that search's click, quotes and a cut line's ellipsis
taken off, four letters at least - anything else would fail the first execution - in the main area,
after what that search did (`RecordingDraft.AddCheckAfter`). With screen content not allowed there
are no words to check for, and the schema allows no checks. Whatever the answers, a QA test has a
stage, named after the flow when nobody named one, and ends with `End Execution passed`
(`RecordingWordsApplier.MakeTest`) - which the code asked the model for before, and refused an
answer without. A value typed wrong on purpose (below) is typed as it was, since the model writes no
step; the outline shows it as such.

**The checks a model adds are proposed, and the tester keeps or drops each**
(`Business/Recording/Generation/ProposedChecks`). Which checks it added is told by comparing the
saved flow with the plain draft, not by anything the model marks: a search nothing moves to is a
check rather than a click's, and one with the words or the templates of a check the draft had is
the tester's own, however renamed. Each is tested the way an execution tests it against every line
OCR read on the recording, and Check says when no screenshot showed its words. Check lists each with
its line and the search it sits under: Keep only stops offering it, since it is in the flow already;
Drop (`Recording.dropProposedCheck`) takes it out with its Failure branch, and what its Success
branch holds takes its place, then imports the flow again. A check another step reads is not
dropped, and says which step. "Ask for changes" carries the ones not yet decided, by name, so a
revision still offers them even renamed.

**What the model asks, and what of its answer was left out**, are on Check beside its notes: a
question only the tester can answer - "Should it sign in with a different account each time?" - is
answered through Ask for changes or the editor.

A model takes minutes over a draft, so it is work longer than a request can wait for (§4):
`Recording.generateDraft` starts `FlowGenerationSessionService` and returns;
`FLOW_GENERATION_PROGRESS` reports writing the draft, each attempt with the last refusal's lines,
and saving; and `Recording.getGeneratedDraft` has what was saved - which draft, the model's notes,
and the exact request it was sent, its lines that hold text read off the screen marked. The page
draws it as the mockup's Generating board, beside what went to the model and what stayed on the
machine.

**A cloud model is sent text read off the screen only once the tester has read it.** When a cloud
model answers and the request holds any, the generation stops at `WAITING_TO_SEND` with the request
- `ScriptRevisionService.RequestOf`, the one ReviseAsync then sends - and its lines that hold it,
found by `ScreenTextLines`: every note, and every line with the words read on an element - OCR's,
the name Windows had, the words Review searched by - as whole words. `Recording.sendDraftRequest`
lets it go; Cancel sends nothing and saves nothing. The local model is never held, since nothing
leaves the machine, and neither is a cloud model with "Let the cloud model see your screen" off,
unless Review searched by words: those go all the same (`TODO.md`, Recording), so they are shown
first. Lines are found by their words, so the tester's own line with the same words is marked too -
too much rather than too little.

**Check comes before the editor**, for either draft (`features/recording/check/`). What it shows is
read back from the database rather than taken from what was sent: the script, numbered, with the
lines the model added or changed marked against the draft it was given; the tree; the model's notes;
the import's warnings at their lines and what the validator says; and the steps, inputs and
templates counted, a template once however many steps search for it. The script is the script
view (§13) with the draft as its merge original, so what the model wrote is green and the draft's
lines it replaced sit red above it; "Changes from the draft" puts the two side by side with the
unchanged stretches folded. A test holds the saved flow to differ from the draft by what the model
changed and nothing else, so the marks are the model's. Nothing there executes: "Open in the
editor" goes on, and "Discard the flow" deletes it and the recording.

"Ask for changes" sends the flow's script back with what the tester wrote, through the same
`ScriptRevisionService` under `AiPromptHelper.ReviseOnRequest`: make those changes, leave the rest,
and say in a note when a change needs a search no template shows. `Recording.reviseDraft` starts it
in the same session, followed by the same broadcast. An answer that reads cleanly replaces the flow
and becomes what Check shows, marked against the script before it; when none does, the flow is as
it was and Check says why beside the ask. The script goes as the flow holds it, step names
included, so a cloud model without screen content gets the names the plain draft read off the
screen (`TODO.md`, Recording). What it wrote never executes on its own (§10).

**Two gestures while recording**, in either kind of flow: a key held, and a click or another key
pressed with it, where the cursor is. Each is a row under Recording keys in Settings, with the
cursor's place fixed and the other two the tester's to pick. By default they are Ctrl + click and
Ctrl + right click, and on Linux, since 2026-12-24, Ctrl + F8 and Ctrl + F11 (below); a real Ctrl +
click is recorded once no gesture is bound to it. Since 2026-11-09 a gesture pauses the recording
and asks what it is for, in a window of its own over the application (below); with "Ask at once" off
(`RECORDING_GESTURE_ASK`), it only marks, and Review asks, as before.

- **"Check here" marks a check on what the cursor is on**, which is why it is the left button where
  it is a click: by its picture, or by its words and a rule they follow - Check Text's contains, is
  exactly, matches a pattern, a number above, below or between, not empty - waiting until it is
  there or until it has gone. Every recorded check waits, so "it must be there" and "wait until it
  appears" are one step. The draft makes it a `Wait For Image`, a `Wait Until No Image`, or a `Wait
  For Text` or `Wait Until No Text` on an area of its own, its Failure ending the execution and what
  came next in its Success branch, as after a click's search
  (`Business/Recording/Draft/Actions/CheckDraftBuilder`). A rule that compares a number or a pattern
  names the check from what was read on the element, not from the rule. A check keeps a template of
  its own: one shared with clicks could be folded into their `Find All Images`.
- **A check can tell Discord** when it succeeds, when it fails, or both, each with a message of its
  own, through one bot. A success's `Notify` is the first step of its Success branch, a failure's
  comes before the `End Execution failed` already in its Failure branch
  (`RecordingDraft.AddToFailure`), each `with result of` the check, so what it found, or why it
  failed, goes with the message and there is nothing to pick for it.
- **"Do something else here" marks a step that is not a click** where one would have been: a
  command, an application opened, a notification through a bot, an input's value typed, a wait of a
  set time, or a stage begun there - a `Shell`, a `Launch`, a `Notify`, a `Type {{input}}`, a `Wait`,
  or no step, its name beginning the stage at the next search as any action's does
  (`SubstituteDraftBuilder`). Where it was marked does not matter, which is why it is the right
  button where it is a click. An input the flow does not have yet is added with no value.
- **A notification can read the screen where it was marked** and send what it read: "Read text from
  the screen" on its form, and a pattern for the part to keep. The draft writes a `Wait For Text` on
  an area of its own, the rectangle Review left around what was pressed, that waits until it reads
  anything, its timeout a recorded search's, with the `Notify` in its Success branch `with result
  of` it, since a Notify reports only on a step it sits under (`RecordingDraft.AddRead`,
  `AddToSuccess`). Its Failure branch is empty, so a read that finds nothing sends nothing and
  carries on, and what was done next sits beside it, as after a Find All Images. It is named by the
  words read there with no digits in them, "Read Gold" for "Gold 1,234", or "Read text" for a price
  alone: the value seen while recording changes, and the name heads every message. It is the one
  step marked instead of a click whose place matters, so what the cursor was on is found for each of
  them as for a check; the window shows the area and what reads in it now, and says it is moved and
  resized in Review. A press outside the main area has nowhere to read, and the notification goes
  without it. In a QA test the read is a check that cannot fail the execution, so validation notes
  it as one.
- **Asked at once.** The session pauses itself at the gesture, as it is drained - its release is
  still held back, since the hook goes by the press it held rather than by the list - notes the
  window in front, and `RECORDING_PROGRESS` carries `Asking` until it is answered: in the progress,
  sent whole, because the question's window opens after it. The bar opens that window
  (`electron/ipc/handlers/recording-gesture-handler.ts`, `windows/recording-gesture/`): frameless,
  on top, left out of screenshots, and focusable where the bar is not, since its forms are typed
  into. The choices one under the other, then the form of the one picked with a way back; the forms
  are the ones Review shows (`features/recording/gesture/`). For either gesture,
  `ClickedElementFinder.FindAtAsync` finds what was pressed while the window is open - the CPU is
  the tester's while paused - and for a check `Recording.testGestureRule` tests the rule against the
  words read there with `ConditionEvaluatorHelper`, the code an execution tests it with. The
  detector stays loaded for the next gesture, and the stop's finding takes each press found already
  as it was and lets the detector go. The preview says what came of it: what was marked, a box
  around the cursor, an empty spot, or a cursor outside the main area: a check there is no step.
- **Add and keep recording, or Decide in Review.** `Recording.decideGesture` keeps the answer by the
  press, or none, resumes, and gives the keyboard back to the window that had it
  (`IWindowService.FocusWindow`); a resume or a stop from the bar or a hotkey meanwhile leaves it for
  Review. There is no Cancel: the gesture marked a moment of the recording, and the application may
  have changed since, losing the keyboard among other things, so the marker stays for Review to keep
  or leave out. `RecordingResultDto.GestureAnswers` carries the answers by action
  (`RecordedActionDto.PressIndex`), Review starts from them and has the last word, and the bar's live
  list says what each was answered as. The time spent asking is no wait: the resume marks it.
- **A gesture is one input** (`RecordedInputTypeEnum.GESTURE`, 2026-12-24), the same for a button
  and for a key, placed where the cursor is. Neither its release nor a held key's repeats are
  raised, so no part of it is left to read as a click or as text: a check marked right after a click
  at its spot used to be taken for the second half of a double click, and was lost. The recorder
  leaves out the modifiers held for it, as it does a hotkey's (`RecordingHotkeyReader`).
- **On Windows and macOS it never reaches the application** - a Ctrl + right click would open its
  menu, a Ctrl + click a link in a new tab. The hook's handlers run on a thread of their own, too
  late to hold an input back, so `Platform.Shared/Input/GestureGlobalHook`, SharpHook's event loop
  written again because that one is sealed, decides on the hook's own thread whether a press is a
  gesture, and holds it and its release back. Paused, nothing is held back.
- **On Linux it does**, since input monitoring listens beside the desktop and can hold nothing back.
  So there it is a key that nothing uses: Ctrl + F8 and Ctrl + F11 are the only Ctrl + F-keys that
  GNOME, KDE Plasma, Chrome and Firefox all leave alone (read in their sources, 2026-12-24). A click
  can be picked there as well, and Settings says that the application gets it. The question's window
  can be in a screenshot taken as it closes, since `setContentProtection` does nothing on Linux, and
  Wayland lets no application give another the keyboard back (`PLAN.md` phase 16).

**The tester names the stages**, since what they are testing is the one thing no model can work
out. Stage on the bar marks where one begins - paused as well, while the next part is made
ready - as an action of its own (`RecordedActionKindEnum.STAGE`) that takes no time, so the click
after it still waited from the click before. Nothing is typed while recording: the bar never takes
the keyboard from the application, and the click back into it would be recorded. Review asks for
the name, "Delete customer", and offers a stage at each action where the comparison found a new page
(What changed on the screen, above), marked "new page" in the list. A named stage is a stage marker at
the top of the flow over the next search, so what came between stays in the search before; one at
the end closes the flow, where a test says what it proved; one never named, or left out, is none
(`RecordingDraft.BeginStage`). A stage of the tester's is an entry of the draft no
model's words reach: a model can only propose one before a search where none begins (above).

**A QA test adds to it**: stage markers and `End Execution` checks for what the description says
the flow is meant to prove (above), and failure paths written by provoking them rather than
imagining them. The tester types a wrong value on purpose, marks a check on the application's
rejection, and in Review makes the typed text **Wrong on purpose**, offered only in a QA test.
The draft types it as written - never an input, which changing its value could put right, and
never a secret - with the comment `# wrong on purpose: the application should reject
it` (`TypingDraftBuilder`), and the model is told to give it a stage of its own, "Rejects a wrong
password", with the check after it as that stage's check. The screen sizes to test at and what
happens when an execution ends wait in `TODO.md`.

### Search mode and timeout

**Every recorded check waits** - `WAIT_UNTIL_STILL` for a picture and `WAIT_UNTIL_FOUND` for text,
never `FIND_BEST`. Reading the tester's speed
is the tempting shortcut and it is wrong both ways: a quick click only means the element was
already on screen on the recording machine, and a slow one is as likely to be someone reading as
the app being slow. Waiting costs nothing when the element is there - the first poll runs before
any delay, so a wait that hits at once is exactly one capture and one match.

The timeout is `max(10s, observed × 3)`, capped at 60 seconds, and always written: a timeout of 0
waits for ever, which in CI eats the whole job. The observed pause is a sample of one; the floor
covers the common case and the multiple catches the outlier. The timeout answers how long before
the step is called failed, not how long the application should take, and CI runners are routinely
two to five times slower than the desktop that recorded the flow, so being generous costs time only
on executions that were going to fail anyway. The step carries a code comment saying why:
`# recorded after a 4.2s wait`. Even where it does not drive the timeout, that is intent a screenshot
cannot carry, and the first thing a model reads when working out why a step got slow.

The recording draft writes it (`RecordingDraft.TimeoutFor`).

Polling is deliberately not as fast as possible. Screenshot plus template match is real CPU, and a
tight loop on a tester's laptop competes with the application being tested.

---

## 7. The flow script

A flow exports to a `.sflw` text file. `flow-format.md` (with the AI documents) is the grammar; this is the shape and the
decisions behind it.

```
Script Language: v1
Flow:    Login and add to cart
Id:      8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111
Description:
  # Signs in to Swag Labs with the account its inputs name.

Areas:
  <[ Browser ]>       main   window process <[ chrome.exe ]> title contains <[ Swag Labs ]>   scales with dpi   at 120dpi
  <[ Login form ]>    inside <[ Browser ]>   ratio 0.30 0.18  size 0.40 0.40

Inputs:
  <[ username ]>      default <[ standard_user ]>
  <[ password ]>      secret

Templates:
  <[ template-u9d3n.png ]>    click 150 18   captured 922x648 at 120dpi

Steps:

## Sign in

Find Image      <[ Find username field ]>   template <[ template-u9d3n.png ]> accuracy 0.85   in <[ Login form ]>
 Success:
  Move            to <[ Find username field ]>
  Click
  Type            <[ {{username}} ]>
 Failure:
  End Execution   failed  <[ no username field on the login page ]>
```

### Shaped like a compiler

`Business/FlowScript/` is a pipeline, and the folders are its stages:

```
              FlowScriptService                        the one way in: import, export, previews
Import/       Scanner                                  the stages below, one line at a time
  Lexing/     ScriptLineSplitter → ScriptTokenizer     text into lines, a line into tokens
  Parsers/    ScriptLineParser → a parser per line     tokens into linked rows
Export/       Printer → a writer per line, Writers/    the model back to text
Files/        ScriptFiles                              the .sflw and its template images on disk
Models/       FlowScriptSchema                         the flow as linked rows, both directions
              ScriptLine, ScriptToken, ScriptKeyword   a line, its tokens, a word of the grammar
              FlowScriptFile                           a .sflw as read: its text and its images
Enums/        ScriptTokenKindEnum, ScriptSymbolEnum    the feature's own; the diagnostics' are in Core
Catalogs/     ScriptKeywordCatalog                     every word the grammar knows, once
Diagnostics/  Diagnostic                               what went wrong, and whether it is fatal
              ScriptSyntaxException                    a line that stopped making sense, at its token
              DiagnosticMapper                         diagnostics as the pages get them
```

**One way in.** The rest of the app uses `FlowScriptService` alone: an import of a file or of
text, an export, a flow rendered as text, text read into rows and rows written as text, and two
previews - what an import would do (`PreviewImportAsync`) and the line a step being edited prints
as (`PreviewStepLineAsync`). It is also the only class in the feature that touches the database or
the data services: `Import/` and `Export/` turn text into rows and back, the `Scanner` and the
`Printer` are static, and `ScriptFiles` under `Files/` reads and writes the files on disk.
`LayerTests` holds both. Outside `Business.FlowScript`, nothing uses anything below its root but the
five types other features still share - `FlowScriptSchema`, its `SubFlowReference` and
`DiscordBotReference`, `Diagnostic`, and the `DiagnosticMapper` that turns one into a DTO, which wait
to move to Core - and neither `Import` nor `Export` uses `DataAccess` or the data services.

**One model, both directions.** `FlowScriptSchema` is the flow as the rows the database holds,
linked: a step's area is `step.FlowArea`, its parent `step.ParentFlowStep`, never an id or a name.
The scanner reads a file into it, an export loads one out of the database into it - EF links the
rows as they load into one context - and the printer writes it. So the scanner and the printer are
exact mirrors, and the round trip needs no database.

**Every name is declared above its first use**, which a `Break` that only leaves a step it sits
inside keeps true of every reference. So a line is linked the moment it is read: `ScriptScope` holds what the lines above
declared, every parser is handed it, and a parser resolves a name as it reads the quote - a step
comes back already pointing at its area, its point, the step it reads. A name nothing above
declares is `NAME_UNKNOWN` at that quote, and the line reads on, so every unknown name in a file is
reported in one pass. A line is declared only after it is read, so nothing can name itself, and a
name declared twice is `NAME_DUPLICATE` at the second. Areas go one level deep, so an `inside`
naming an area that is itself inside another is `AREA_TOO_DEEP`. The forms offer only a root as a
parent, hide the choice on an area with regions inside it, and refuse the rest on save. This replaced a binder that handed out positions as ids, an importer that swapped those for real
ids one table at a time, and an exporter that built id-to-name dictionaries for the printer: four
translations of one thing, one of which let the last of two duplicate names silently win.

**The tokenizer cuts and never fails.** It splits a line at spaces, keeps a quote whole, and joins
neighbouring words into the longest keyword the catalog has, so `Wait Until No Image` is one token.
A token is a `KEYWORD`, a `QUOTE`, a `NUMBER`, `UNKNOWN`, or the `END_OF_LINE` every line ends with,
and each knows its line and column. Whatever does not belong is still a token, so every error comes
from one place: the parser.

**One parser per kind of line.** `ScriptLineParser` picks it from the section the line is in and
the keyword it opens with - one for each header line, one for each step type - and is the only class
that writes the schema. The grammar of a line is its parser's, and so are the names on it. What the
lines mean together is the orchestrator's: the tree the leading spaces draw, the names each line
declares, a comment belonging to the line below. The parsers share `BaseParser`: `Expect` takes a token that must be there, `Extract`
takes one and returns its value, an `Optional` one never throws, and the index moves in one place.
A line that stops making sense throws `ScriptSyntaxException` at that token, and the Scanner records
it and reads on from the next line, so one typo is one error rather than the end of the report.

**One writer per kind of line, the mirror of the parsers.** `Export/Writers/Header`, `Steps` and
`Structure` hold a writer for each parser in the same place under `Import/Parsers/`, so
`AreaParser` reads what `AreaWriter` writes, and changing a line's grammar means two files with the
same stem and a catalog row. Each writer takes its row and writes its line a piece at a time, in
the order it reads - one `WriteKeyword`, `WriteQuote` or `WriteInteger` per piece, as its parser
expects and extracts one token at a time - keyword choice included: a search picks its word by
mode, `Type` or `Press` by input type, `Shell` or `Launch` by mode. Pieces are a space apart unless
a gap (`WriteGap`: three spaces between clauses, two in a few places) or a column
(`WriteGapUntil(KEYWORD_GAP_UNTIL)`) already parts them, so a separator is only written where the
format wants more than one. They share `BaseWriter` - the
pieces, the gaps and the columns the file is laid out in - and the steps' writers `BaseStepWriter`,
with the clauses more than one step writes (`in <[ area ]>`, a target, a condition, a timeout), as
the parsers share `BaseParser` and `BaseStepParser`. `Printer` is the orchestrator, as
`ScriptLineParser` is: the sections, their order, the leading spaces, the blank line above each
top-level step, comments above the line they belong to, and which writer writes a step.

`Printer.Write(FlowScriptSchema) → string` is a pure function, and deterministic: the same flow
writes the same bytes. Children in `OrderNumber` order through their `ParentFlowStep` link, and
areas roots-then-children alphabetically, so a caller cannot hand it rows ordered by chance.

`ScriptKeywordCatalog` holds every word the grammar knows **for both directions** - each row a text
and the value it means: a step type, a condition, a title match, a section header, a clause word
like `inside` or `timeout`, a unit like `ms`. It answers both ways - `Get<TEnum>(text)` for the
value a word means, `GetTextOfKeyword(value)` for the word a value is written as - and the printer,
the parsers and the validator all ask it, so a keyword cannot mean one thing on write and another on
read. A value is read as a catalog word and nothing else: the first reader used
`Enum.TryParse`, which also accepts a number and comma-joined flags, which is how `Press Ctrl+1` once
pressed Ctrl+B and `System 99` parsed as an action that does not exist.

### Everything that makes a template portable travels in the file

```
Templates:
  <[ template-k3x9q.png ]>    click 150 20   captured 922x648 at 120dpi

Steps:
Find Image  <[ Find login ]>   template <[ template-k3x9q.png ]> accuracy 0.9   match shape and colour   in <[ Browser ]>
```

Facts about the picture go in the header - the click point, and the area size and DPI it was
captured at. Decisions about the search go on the step - `accuracy` on each template, `match` for
the mode. The area line carries `scales with`, a game's aspect ratio (`scales with area 16:9`) and
its DPI. In a script a template is named by its
file, and the step's parser takes the picture from the scope as it reads each template: every step
naming the file links to the one `FlowTemplate` the header line made, with its own `accuracy`, the
way the database holds them. A `required` after a template, from files written when templates could
be AND-ed, is read and ignored.
Every template has a click, so the printer always writes it and the parser always requires it. A
step naming a template with no line in the header is `TEMPLATE_UNKNOWN`, reported at the name.

Before this, export wrote the PNG and nothing else, and import filled the rest with defaults: every
imported flow clicked the top-left corner of every button, and a step with three alternative
templates came back needing all three on screen at once. The byte-identical round trip could not
see it, because the printer never printed those fields - which is why the round trip now also
compares rows.

### Import is transactional

Parse, then replace. Everything before the transaction is pure, so a file with a typo reports
the line and leaves the flow exactly as it was — half a flow is worse than no import, and whoever
hit the error is usually mid-edit.

The rows are added as one graph and saved once: EF inserts them in dependency order and fills every
key from the links. Only the flow row is saved ahead of them, because `RootId` names it by id with
no link to follow. The semantic validator runs on the saved flow, as it does after a save from a
form, so a flow it finds errors in is imported and shows them.

Deleting the old steps does not take their history: an execution step keeps the name it ran under
and its foreign key is `SetNull` rather than cascaded, so the trend for a step survives a re-import
as long as its name does.

A diagnostic carries a code and a severity as well as a line, so a warning is something a flow can
be imported with and an error is not. The import result returns them as two lists, `Errors` and
`Warnings`, and fills `Warnings` on an import that worked too, so a warning reaches the UI rather
than being dropped with the parse.

The template images come in as a dictionary by name rather than a folder path. The folder overload
reads the folder into one, so the recorder can import its crops straight from memory.

### Export and import in the app

**Export** sits beside Execute in the editor's header. Its dialog starts in the app's export folder
(`IPathService.GetExportDataPath`, `StepinFlow\Export` under the user's local application data),
Browse picks another through the system's folder dialog, and a script of the same name there is
replaced. It ends on where the files went, with "Show in folder".

**Import** is in the rail, and reads a file before it saves anything. `FlowScript.preview` -
`FlowScriptService.PreviewImportAsync` - reads the file and the folder beside it with the import's
own `ScriptFiles.ReadAsync`, scans it, and asks the flow data service what the write path would meet, the
way `ReplaceAsync` decides it: the flow with the file's `Id`, which it would replace, and a name
another flow already has, which refuses it. So the page can say, before Import, whether the file is a new
flow, replaces one - whose executions stay and whose script is shown beside the file's, folded to
what differs - or cannot be imported, with every diagnostic marked at its line in the script view
(§13). Templates the file names that are not in the folder beside it are listed; they import
without a picture. The file dialog opens in the export folder, the scripts already there are listed
to pick from (`FlowScript.getExportFolder`), and a file can be dropped on the page, its path asked of
the preload since a page cannot see one. The system dialogs, the file manager and the dropped file's
path are the `files` group of the Electron bridge.

### The round trip is the acceptance test

Export, import, export again, byte identical — over a flow using both search kinds, all four search
modes, every placement form, branches, a loop, a section, a comment and cleanup under
`End Execution`. It runs two ways: purely, and through a real database with template bytes written
to disk and read back - where the imported rows are also compared with the originals field by
field, because identical bytes cannot see a field the printer never prints. See
`backend/Tests/Business.Tests/FlowScript/`.

It earned that status on its first run by finding a writer bug: `Scroll` emitted `in match`, because
the writer used the point-target fragment for its `in` clause and that falls through to "match" when
a scroll names neither a point nor a step — while the format means an area. A line no parser could
read, found the moment something tried to read one.

The round trip starts from rows the app wrote, so every template in it has a generated name. That a
file's own names are kept is tested on its own: `login.png` and `logo.png`, imported and exported
again, come back with their names and their bytes.

A round trip proves `A == B`; it cannot prove either is right. So beside it sits
`SampleFlow.approved.sflw` - a printed flow a person read once and approved, compared on every
build. On a difference the new text is written beside it as `.received.sflw` and the failure names
the first line that changed. It is also the most complete example of the format in the repository.

`GoldenFlow.approved.sflw` goes the other way and starts from the file: every step, mode and field,
with a value and without one, in a flow that reads and would mean nothing if executed. Imported into
a real database and exported again, it has to come back character for character, and imported over
itself it has to leave every row as it was. `GoldenFlowTests` also holds the file to its claim, so a
new keyword, step type, enum value or column fails until the file shows it. To add a case, add the
line where the printer would put it. A file cannot show a column the language has no words for, so
those are named in the test's `NotInTheLanguage`, and each one taken into the language comes off.

Beside them **every class that reads or writes a line has tests of its own**, in folders that mirror
the code's: each way the line can be written, with the whole row it makes, and each word out of
place, with the column it is reported at and the message in full. What a file cannot know - a
sub-flow, a Discord bot, a name another flow has - is asked of a real database, in
`FlowScriptServiceTests` and in the tests of the two data services that find them.

### Grammar rules that only emerged from reading real output

**Every piece of text is quoted, and the quotes are `<[` and `]>`**, even when it would read fine
without. The original spec had bare names in aligned columns — a parser cannot tell where such a
name stops. Double quotes came first and needed escaping, and a stray one typed by hand cut a
message short without a word; quotes no text uses mean nothing is escaped, double quotes and
backslashes are ordinary text, and the only rule is that a quote ends at its first `]>`. The forms
refuse `<[` and `]>` as they are typed, and `FlowValidationService` flags them on any step that
arrived another way.

In the code a quote is three tokens - `<[`, the text, `]>` - and every parser reads them as written:
`ExpectKeyword(QUOTE_OPEN)`, `ExtractText()`, `ExpectKeyword(QUOTE_CLOSE)`. A quote that never
closes is then simply a missing `]>` at the end of the line, reported like any other missing word.
Four keywords take the rest of their line as text without quotes, because nothing can follow them:
`Flow:`, `Id:`, `#` and `##`.

**Every word is read, in order.** A line is read in the order the printer writes it and stops at the
first token out of place: `Unexpected "offset", expected "inside" or "on screen".` The expected half
is collected from the catalog as the parser goes, the optional clauses it passed over included, so
no parser writes a message. A word too many and a word missing are both that error, with a column,
so a hand edit that goes wrong is named rather than quietly dropped. Every syntax error is one code,
`TOKEN_UNEXPECTED`: a code per place in the grammar would only repeat what the message says, and
nothing branches on it. The codes left are kinds of problem - too many leading spaces, a template
described twice, a comment with no step below it, a missing `Flow:` line, a flow name that cannot be
a file name, a name nothing above declares, a name declared twice, an area inside one that is
already inside another.

**Unquoted, a word is a keyword or a number**, and a number carries its unit: `800ms`, `120dpi`,
`1920x1080`. A duration is always milliseconds, so it has one spelling. Pairs read like the rest of
the line - `offset 40 8`, `click 60 12`, `ratio 0.30 0.18 size 0.40 0.40` - so no value hides a comma.
A ratio has two decimals, and up to four when it needs them, as fine as a form saves it.

**A comment belongs to the line below it**, whatever that line is - a step, a `##` stage or a
`Success:`/`Failure:` branch - because every step type carries `CodeComment`. A branch with nothing
under it is left out of the file unless its comment says why it is empty. A comment above anything
that is not a step is left out with a `COMMENT_UNATTACHED` warning at the comment: handing it to
the next step down would attach a note to a line it was never written above, and failing the
import over a note would refuse a flow that works.

**The description is comments under a heading.** `Description:` sits under `Kind:` and every `#`
directly below it is a line of its text, a blank line a bare `#`. It reuses the comment's spelling
rather than a quote, so it can run to many lines and hold `<[` and `]>` - a quote ends at its first
`]>`. Each line is trimmed as a comment is, so indentation inside a description does not survive.

**A `Notify` of several lines is a quote for each**, `<[ first ]>  <[ second ]>`, a blank line an
empty one. A quote ends with its line, and the form is a text area, so a message with a line break
used to print a line nothing could read and the whole import was refused.

**The main area is a word on its area line**, `main`, after the name. A flag on the area rather than
a key on the flow: the key it replaced, `Flow.AppUnderTestAreaId`, was `NoAction` to break a cascade
cycle, so an import that deleted the old areas would have failed the moment one was set. Two are
`AREA_MAIN_DUPLICATE`; `main inside` is refused by the grammar, as the main area is a root.

**An input carries its recorded value**, `default <[ v ]>`. A secret writes none: a hash cannot be
typed back, and an encrypted value would need its key wherever the flow executes. So `secret` and
`default` never stand on one line. Its value is typed on the Inputs tab and kept in the database,
and an import keeps it for a secret of the same name, since the import writes the inputs anew.

**Every step is a line, and the line says everything the step does.** A click and a scroll act
where the cursor is, so the script writes the position as a step of its own: `Move to <[ X ]>`, then
`Click`. The script once wrote `Click at <[ X ]>` and `Scroll down 3 in <[ area ]>`, and the
validator wanted a point on both, while the worker and the form had always acted at the cursor - so
every click made in the editor was an error and Start refused the flow. Drag stays one line: it is
one gesture, and both its ends are written on it.

**A key held over a click is its own line before and after**, `Press <[ Ctrl ]> hold` and
`Press <[ Ctrl ]> release`, rather than a modifier on the click. The click stays the cursor's, and
a held key is one idea for every step between - a click, a scroll, a drag - the way `Click hold` and
`Click release` already split a press around what happens between. A plain press writes neither
word, so every existing script reads the same.

**A `Find All Images` works through its hits in its own Success branch**, once per hit, and inside
that branch the search's own name is the hit of the current pass: `Move to <[ Find add buttons ]>`.
The grammar used to promise a `Loop each match in` with a `match` keyword the engine never had - a
loop naming a search has no count, so the validator refused it and it made one pass. Building that
loop was rejected: it would have touched the walker, the cache, the worker, two validator rules and
the history to say one more thing, "once, when something was found, before the hits".

**A reference to nothing is an empty quote**: `Move to <[  ]>`, `Break out of <[  ]>`, `Focus Window
<[ name ]> <[  ]>`. It is a step with an error, which the validator reports and Start refuses, but an
import keeps a flow with errors - so the line has to read back as what it was, and the next import or
branch switch shows the same unfinished step. Until 2026-11-07 these were the word `nowhere`, whose
only job was telling the reader the empty value was on purpose, and an empty quote says that too. A
name nothing above declares is still `NAME_UNKNOWN` and refuses the file, since importing it would
erase what the line said.

**A `Launch` with no area takes one command string**, not an executable plus arguments. The model
stores one string; inventing a split it does not have would fail the round trip on the first export.
A launch of an area has the split stored: the program on the area, the arguments on the step.

**`Id:` is in the header.** Identity travels in the file or a clone cannot recognise a flow.

**A blank line goes above each top-level step, and nowhere else.** A marker is written like any
other step, so it gets the same one gap, and none goes inside a loop or a branch, where the leading
spaces already group the lines.

---

## 8. Execution

### The engine

A flow is walked with an **explicit stack**, not recursion. Infinite loops make recursion depth
unbounded, and a stack gives pause, resume and step-into almost for free.

A `Break` leaves a loop or a check it sits inside by unwinding the stack to that step's level: what
is pending inside it is dropped, a loop's next pass and a search's next hit with it, and the walk
carries on with what follows the step it left. It replaced `Go Back`, which jumped to an earlier
step: a retry is now a loop with a count and a Break on success, so it gives up after the count and
the part that repeats is indented under the loop. Going back from inside a branch also left the
step after the target pending once per jump, which ran it again for every retry.

`EngineFlowWalker` decides which step executes next and executes nothing - it is handed each step's
result - which is what makes the most intricate code in the repository the cheapest to test.
`ExecutionEngine` drives it: execute the worker, place the result, ask for the next step. **A
`FIND_ALL` search comes back from the walker once for each hit after the first**, the way a loop
comes back for each pass, with `MatchIndex` saying which hit is due. The engine serves that hit from
the search's one screenshot instead of searching again, so to the debugger, the history and the
page a hit is a step like any other: a breakpoint on the search stops before every hit, and Step
over covers one. Until 2026-11-29 the walker built the hits' rows itself and the engine had to
collect them after every step.

Everything an execution needs sits in memory rather than in the database. History is written in
batches, a failed step with the rest, and only if it was asked for — turning history off changes
what gets stored and never what a flow does. **A step's result is kept for the steps under it** and dropped as the walk leaves it,
since 2026-10-26: a location for the Success side, a value for both, because a Read Text or a System
Command keeps what it read or printed either way. The validator holds a `{{name}}` written in text
to the same rule as a step picked from a dropdown. Until then the walker dropped nothing - two lines
in the wrong order - and every result stayed readable until its step executed again, a stale value
from an earlier loop pass included.

`StepWorkerFactory` maps `FlowStepTypeEnum` to an `IStepWorker` in one switch that names every
type and has no default, so a type added to the enum and not mapped is a build error (CS8509) rather
than a step that quietly passes, which an unmapped type did until 2026-11-29. The workers are
injected into it, so it needs no container, and the whole type-to-worker relationship is on one
screen. Workers are singletons because they hold no state.

**Every change of the engine's state takes one lock**: claiming it, the debugger's commands, and
letting go. A command is refused, false, in a state its button is off in, so a Pause landing as an
execution ends cannot write over the end and leave the engine claimed. **It lets go only once the
history is written**, then sends the end, and a start is refused until that end has gone out - a
start let in earlier reset the history under the execution still closing. Stop is broadcast as it
is accepted, from the key as from the button. **A start reads the flow before it claims the engine**
and resets the memory inside the claim, after the checks, so a refused one changes nothing of the
execution going. `GetState()` reads under the same lock, so the page never gets a state that mixes
two executions.

### The step types

```
System     WAIT, LOOP, BREAK, SYSTEM_COMMAND, SYSTEM_ACTION, SUB_FLOW,
           NOTIFY, END_EXECUTION, STAGE_MARKER
Input      CURSOR_CLICK, CURSOR_DRAG, CURSOR_SCROLL, CURSOR_RELOCATE,
           WINDOW_FOCUS, WINDOW_RESIZE, WINDOW_RELOCATE, WINDOW_CLOSE,
           KEYBOARD_INPUT
Perception SEARCH_IMAGE, SEARCH_TEXT
Decision   CHECK_VALUE
Hidden     SUCCESS, FAILURE
```

`SEARCH_IMAGE`, `SEARCH_TEXT` and `CHECK_VALUE` are the branching types: each gets `Success` and
`Failure` children. The script shows the *mode* rather than the type, so `SEARCH_IMAGE` in
`WAIT_UNTIL_FOUND` mode writes as `Wait For Image` and in `FIND_ALL` as `Find All Images`.

`SearchModeEnum` is one axis, not two: `FIND_BEST`, `FIND_ALL`, `WAIT_UNTIL_FOUND`,
`WAIT_UNTIL_STILL`, `WAIT_UNTIL_NOT_FOUND`. Acting on every match only ever made sense while looking
once, so it is a mode rather than a flag that would be dead in four cases out of five; waiting until
it stands still only makes sense while waiting for a picture, so it is one too, and text has neither. A `FIND_ALL` search takes one
screenshot, and its Success branch executes once per hit; inside it the search's own result is the
hit of that pass, so a move to the search followed by a click clicks each one. A `WAIT_UNTIL_NOT_FOUND`
search is the opposite: a condition with no location or value, so nothing below can read it.

A `Shell` waits for its command to exit; a `Launch` starts its program through
`IProcessService.Launch` and carries on, since an application never exits on its own. Given its
window (`opens <[ area ]>`), a launch is skipped when that window is already open and otherwise waits
for it - 30 seconds, or the step's timeout - so the next step does not act on a screen that is still
loading. The executor refuses a launch outright, and every mode has a catalog entry, which a test
holds to: Launch had none, and threw the first time one executed.

**Only Custom has a shell**, since 2026-12-10: `IShellService` executes it, PowerShell 5.1 on
Windows and bash on Linux, so a step names no shell, and `CommandsThroughPowerShell` handed each
saved cmd command to cmd as `cmd /c '<command>'`. Every other mode is done by StepinFlow itself -
`IProcessService.IsRunning` and `KillAll`, and .NET's `Ping` - and exits 0 when it did what it says
and 1 when not, so the step's success codes, result source and pattern read it as they read a
command. Kill a process refuses no program by its name (decided 2026-12-09), but a name that comes
out blank, its `{{variable}}` being empty, is no program: .NET takes one for every process there is.
Read clipboard and Write clipboard went the same day, their steps turned into the
`Get-Clipboard` and `Set-Clipboard` commands they executed: copying and pasting is a keyboard step's
job.

**A System Action asks one thing of the PC itself**, through `ISystemActionService`: lock, sleep,
shut down after a delay, or cancel that shutdown. It is a leaf. When the system refuses, or on Linux
a program holds it back (§2, Linux), the step shows as failed with the reason and the flow carries
on, since there is nothing to branch on. Sleep is done once the PC is awake again, so the next step
never executes on its way to sleep.
The delay is the Wait step's `WaitForMilliseconds`, `System SHUTDOWN_IN 60000ms` in the script, and
0 is at once. One shutdown can be scheduled, so a second is refused until the first is cancelled;
cancelling with none scheduled is done. Both shutdown actions were System Command modes until
2026-12-15. The `ShutdownAsSystemAction` migration turned those steps over: what was under their
Success comes out right after them, disabled if the shutdown was, and what was under their Failure
goes. Seconds that were a `{{variable}}`, or more than the delay's 24.8 days, stay a command,
`shutdown /s /t {{variable}}`, with its branches. Monitor off and Monitor on went the same day,
their steps with them: any input wakes the screens, the flow's own included.

**An application area says what starts it**, since 2026-11-01: `FlowArea.LaunchCommand`, **Started
by** on its form and `started by <[ … ]>` on its line in the script. A launch of an area starts
that, with its own **Arguments** after it - `FlowStep.ShellArguments`, `Launch <[ Open the shop ]>
opens <[ Browser ]> with <[ --user-data-dir={{temp}} ]>` - which is
where a QA test's fresh profile goes. A launch with no area keeps its whole command
line in `ShellCommandValue`, `Launch <[ Open the notes ]> <[ notepad.exe notes.txt ]>`: two columns,
each meaning one thing, rather than one whose meaning turned on the area. The form shows the one that
applies and empties the other on save. An area started by a link takes no arguments
(`LAUNCH_ARGUMENTS_ON_LINK`), since Steam passes a game's its own way. A program this machine does
not have is an error, `LAUNCH_PROGRAM_NOT_FOUND`, since 2026-12-10, so a flow from another PC or
system says so in the editor rather than at its launch: `IProcessService.FindProgram` looks where
Launch would - the path itself, each folder on the PATH, and on Windows PATHEXT's endings and App
Paths, where an installer registers a program it leaves off the PATH - and what a `{{variable}}`, a
link or a relative path starts is left to the launch. Picking an open app fills it in
(`Lookup.launchCommand`, `LaunchCommandHelper`) - on Linux its Steam game or its package's launcher
first, as Linux in §2 says - then the program file, or `steam://rungameid/<id>` when
the program sits in a Steam library, the id read from the `appmanifest_<id>.acf` that names its
folder, since a Steam game's program started on its own restarts through Steam or refuses. A library
is laid out the same way on every OS. Nothing in the form says to launch only when the app is
missing, because that is always so: launching an open app brings the same one up, or a second
window the area cannot tell from the first. The `LaunchArguments` migration splits each saved launch
of an area the same way, and one starting another program than its area's keeps its command line
and lets go of the area, rather than start something else unseen.

**A window step names a window area**, since 2026-10-26: `Focus Window <[ name ]> <[ Browser ]>`,
`Resize Window <[ name ]> <[ Browser ]> size 1280 720`, `Move Window <[ name ]> <[ Browser ]> to point
<[ X ]>`. The window is described
once, by the area, and the searches inside it and every step that places it follow when its title
changes; several steps share one area. Before, each window step carried its own process, title and
match mode, so the same window was described twice and a renamed title broke the steps but not the
searches. The step keeps `FlowAreaId` and drops those three columns (`WindowStepArea`, which links a
window step to an area of its flow that finds the same window and makes one where none does). The
worker finds the window the way the area does, but whole: a minimised window has no inside to
measure and can still be focused. An `APPLICATION` area is a window and so, since 2026-11-01, is a
`BROWSER_TAB` - a monitor or a region is `AREA_NOT_A_WINDOW` - and an old `process <[ … ]>` line is
refused with a message saying how it is written now.

**Resize Window sets what its area measures**, since 2026-11-17 (`WindowResizeHelper.SetsInside`):
an `APPLICATION` area that leaves out the title bar and borders gets its inside set, the title bar
and borders added on at the thickness the window has then and measured again once, since a menu that
wraps can change them with the size. A `with frame` window and a tab's browser window are set whole,
a browser's page reflowing rather than growing with its window. Setting the whole window tied the
inside to Windows' scaling, which draws the title bar and borders thicker: Firestone's 1771 x 956
left 1753 x 909 at 125%, where its template images were captured, 1755 x 917 at 100% and
1735 x 853 at 300%, where Firestone drew everything 6% smaller and its weakest template image fell
under its accuracy. The `ResizeWindowInside` migration moves each saved resize of such an area to the
inside most of its area's template images were captured at, when that is within a title bar and
borders of the window it set, otherwise to the window less the title bar and borders at 100%
(16 x 39), and a name that said the size says the new one.

**A browser tab area is found by its address**, since 2026-11-01: `FlowArea.TabAddress`, `tab <[
address ]>` straight after the browser's process, and the area is the tab's page. It names its
browser and no title, because a browser's title is its front tab's. `IBrowserTabService`
(`BrowserTabService`, UI Automation) reads a window in one walk over its controls, 40 ms in Chrome
and 55 in Edge (measured 2026-12-24): its address bar - the first field with a value outside a page,
a text field in Chromium's browsers and a combo box in Firefox - its tab items in the order they are
drawn, and the page in front, all in one `BrowserWindow`. It selects a tab, too. A page is never
walked into. A browser describes its page only once something has asked, so its first read has the
address and no page yet, and a search that finds its tab that way reads the window once more.
Firefox marks every page offscreen while another window is in front, so then the largest page is
taken, its tabs' pages all filling the same space; a minimised window has none. `TabAddressHelper`
decides: the tab's address starts with the area's at a boundary, `https://` and `www.` left out of
both, since the address bar shows neither.
`BrowserTabFinder` holds the rule for which tab: the resolver takes the front tab of each window of
the browser only, so a search never switches tabs behind the user's back and a tab behind another is
not on screen; Focus, Resize, Move, Close and Launch bring it to the front, the front tabs tried first and
then each tab in turn, a window it is not in put back on the tab it showed. A launch with no tab at
the address starts the area's Started by - the browser - with `--new-window` and the address, which
Chromium's browsers and Firefox all take. `BrowserTabAddress` renamed `TabMatchValue` to `TabAddress`,
dropped `TabMatchOn` - finding a tab by its title went, since a title changes with a notification
count - and cleared the title patterns tab areas had. `tab title contains` is refused. Linux reads
the same through AT-SPI (§2, Linux); macOS has AppleScript for it, not written.

**`Close Window` closes the way the window's X does**, since 2026-11-03: `Close Window <[ name ]>
<[ Editor ]> [timeout 10000ms] [then force]`, `WINDOW_CLOSE` beside the other three window steps, with Success
and Failure. `IWindowService.CloseWindow` posts `WM_CLOSE`, so an application can save its session,
let go of its profile lock and remove its own temp files, and `IsWindowOpen` - `IsWindow` and
`IsWindowVisible` - says when it has gone, a window hidden in the tray counting as gone. The wait is
`TimeoutMilliseconds`, 0 being 5 seconds as a launch's 0 is 30. Still open is a failure, usually a
"save changes?" box, unless `FlowStep.IsCloseForced` (`WindowCloseForced`, a column defaulting to
false): then `IProcessService.Kill` ends the window's own process and its tree, found by
`GetProcessId` before the close, never every process of the name the way `Shell KILL_PROCESS`
(`IProcessService.KillAll`) does; Explorer and `ApplicationFrameHost`, which own other programs'
windows, are left alone, as are Plasma's shell, KWin and GNOME Shell on Linux. A `BROWSER_TAB`
closes only its tab: the browser is focused with the tab in front, and only once `FocusWindow` says
it is in front is Ctrl+W pressed, since it goes to whatever is; the tab is gone when the window is
or its tab count drops. A tab is never forced - its process is the whole browser - and `then force`
on one is `CLOSE_FORCED_ON_TAB`. On KDE and GNOME the window manager closes the window, the same
way. macOS closes through Accessibility's close button and wants Cmd+W for a tab.

**A disabled step is skipped**, since 2026-11-04: `FlowStep.IsDisabled` (`StepIsDisabled`, a column
defaulting to false), and `Disabled` ahead of the step's line in the script, `Disabled Wait  800ms`,
so it is kept in git and shows in a review. A file without the word reads as enabled, and the word
before a `Success:`, a `Failure:` or a `##` is refused, since none executes anything of its own
(`TreeStepHelper.CanBeDisabled`). `TreeStepHelper.WithoutDisabled` leaves out a disabled step and
everything under it, and three things read through it. The engine loads only those steps, so the
walker has no rule of its own and a disabled Sub Flow's flow is not loaded. `StartExecutionHandler`
does not validate that flow. `FlowValidationService` reports nothing about what is skipped, so a
half-built step can be parked and the rest tried. Two things still count a disabled step: its name
stays taken, because the script reads by name, and a branch holding only a disabled step is not
`BRANCHES_EMPTY`. No rule second-guesses what was disabled. The existing ones judge the flow that is
left, so a disabled key release is `KEYS_NOT_RELEASED` and a check whose only End Execution is
disabled is `CHECK_CANNOT_FAIL`. A model writing a recording's words writes no step, so it cannot
disable one, and one revising a script is told to leave the word alone.

A key combination is pressed, held or released (`KeyboardKeyActionType`), the way a click is
single, double, held or released. A held key stays down for the steps after it - a Ctrl+click is
hold Ctrl, click, release Ctrl - so the click never has to know about keys. `KeyboardService` and
`MouseService` keep what steps put down and nothing let go of, and the engine has both let go of all
of it as an execution ends, however it ends: a flow that fails between a hold and its release, or a
`Click hold` with no `Click release`, does not leave a key or a button down on the machine.

**The waits are `MouseService`'s**, one set for every system. Each press of a button waits 16 ms
first, since a program takes the move before it in its own time; a click moves nothing itself. A
double click's two are 40 ms apart, and a scroll's notches 20 ms, where a Stop lands. A drag travels
in twenty moves, 16 ms each, and a Stop waits for it, so what it carries is not dropped on the way.
One that does not reach its end lets go where it got to and fails with why: on Linux, an end no
shared monitor has. Windows holds such an end at the edge of the screens, as it does a Move's.

**The keys are the 132 that both Windows and Linux press** (2026-12-18): `KeyCodeEnum`, SharpHook's
code for each in `Platform.Windows/Input/SharpHookMap`, its evdev code in
`Platform.Linux/Input/EvdevMap`, and the recorder's way back from SharpHook's code in
`Platform.Shared/Input/HookEventMap`, each with a test that fails when a key is missing; and the
page's copy in `electron/shared/types.ts`. `KeyCatalog` reads each by its member's name, a digit as
its number key, and the names people write - `Up`, `Esc`, `Del`, `PgDn`, `Return`, `Menu`.
Of the 168 keys SharpHook reports, 36 are left out: Power and Sleep, which a System Action does on
purpose, the Japanese and Korean input keys, the keys only one system has, the two launch keys
whose program differs by system, and three whose code differs by keyboard. A recording leaves such
a key out unless it typed a character, and the form's key capture ignores it. A name no key has, or
a press with a key before its last, is `KEYS_INVALID`, found before the press would fail. macOS, a
port still to come, lacks ten of the 132 in SharpHook: F21 to F24, the browser keys, Stop and Mail.

### Searching the screen

`Business/Searching/ImageSearcher` is the whole look at the screen - the guards, the capture, the
template loop, the click points and the closest score - and both the engine and the editor's
**Test now** call it, so the two can no longer disagree. It knows the screen, OpenCV and templates,
never an execution step, a DTO or the poll loop.

**Test now's Details tune an accuracy by looking.** The matcher keeps, besides the hits, the best
candidate under the bar (`TemplateMatchRequest.RejectedLimit`, one), and the test returns it with
`IsAccepted` false. The dialog (`FlowStepSearchImageTestDialogComponent`) lists the templates with
a 0 to 1 strip each - hit, accuracy, closest wrong place - and draws the picked one on the
screenshot, its hit and near miss cut out beside the template. The accuracy to use sits between the
lowest hit and that near miss, so it is suggested halfway (`image-search-test.ts`); with no hit, just
under the near miss, worded as only right if that box is the thing. One near miss is all the bar
needs: it is the highest wrong score. Under Shape and colour the shapes its checks refused come back
too, drawn dotted with the check that refused them, and a hit carries its colour and contrast; a
refused one is never the near miss, since lowering the bar would not find it. SikuliX's matching preview and Eggplant's Image Doctor answer
the same question; a live slider was left out, since a suggestion and Test again do its job with
less to read. The form renders the dialog itself rather than through the dialog store, which keeps
elements, because **Use** writes to the form (in edit mode only, so Save keeps it) and **Test
again** replaces the result under it. It resizes with the mouse (PrimeReact's `resizable`).

**Two match modes, one accuracy.** Both find candidates with masked `CCoeffNormed` on grayscale,
so the accuracy is the shape score in both and a template starts on 0.80 in either. Shape and
colour then checks each candidate over the bar, and only those (`ImageMatchService.IsSameColour`):

| | `SHAPE` | `SHAPE_AND_COLOUR` |
| --- | --- | --- |
| the right template | 1.000 | 1.000, colour 0 apart, contrast 1.00 |
| letter A, screen blank white | 0.000 | 0.000 |
| letter A, only B on screen | 0.523 | 0.523 |
| enabled button, disabled one on screen | **1.000**, found | 1.000, refused: colour 25 apart, 16 allowed |
| the same, template cut 10 pixels wide | **1.000**, found | 1.000, refused: colour 18 apart, 12 allowed |

`ImageMatchServiceMatchModeTests` measures every cell on screenshots headless Edge rendered - a
letter in Segoe UI on white, a PrimeReact button enabled and disabled - with each template cut from
its screenshot 4 pixels wide of it, so the table is checked on every test pass rather than claimed.
Shape alone clicks a disabled button: PrimeReact disables one by drawing it at 60% opacity, and a
fade is exactly the change shape is built to forgive. The other four OpenCV methods are gone: the
unnormalised ones return scores in the millions that no 0..1 threshold can judge, and
`CCorrNormed` scores 0.95 against blank grey.

Colour is the distance between the average Lab a and b of the kept pixels, lightness left out,
allowed up to 28% of the template's own colour and never less than 8 (`ColourCheckLimits`).
Contrast is how widely Lab lightness varies over the kept pixels after a blur of sigma 1.5 that only
kept pixels feed, allowed from 0.85 to 1.18 of the template's. A candidate failing either is refused
and the search goes on to the next peak, up to 20 refusals, so a greyed copy with the better shape
cannot hide the live one. The refusals come back as `TemplateMatchOutcome.Refused`, the best across
the templates as `ImageSearchResult.BestRefused`, and a miss says so: `research at 0.97 refused by
its colour, 41 apart where 17 is allowed`.

**A template image of one plain colour is refused**, in both modes, since 2026-12-23. OpenCV scores
one 1.000 at every place, so the first place won, the top left corner of any screen: a recorded
click on a text editor's empty page went to its Open button. The search now says it is one plain
colour, so there is nothing to find it by, which counts for a wait as a try that cannot look. Plain
means every kept pixel has the same grey; however faint, a template with two is looked for.

**Why colour and contrast rather than brightness.** The mode this replaced, Shape and brightness,
was `SqDiffNormed` on grayscale, which mostly measures average brightness. A UI crop is mostly
background and background always agrees, so it found an "A" on an empty screen at 0.80, a phoenix
for a potion in Firestone at 0.96, and the disabled button whenever the template was cut 10 pixels
wide (0.964 against its 0.95). Hue alone is not enough either: the disabled PrimeReact button keeps
its hue within 5 degrees and only loses saturation, so the colour is hue and saturation together.
Colour cannot see a dimmed or faded grey thing, and contrast can. Contrast is measured blurred
because a screenshot at another display scale is softer: a plain spread refused the true match of 9
of 114 templates under a 0.8 pixel blur.

**The limits are fixed, and sized on simulated PCs.** The 114 templates of every flow and the test
assets were compared with copies of themselves changed the way another PC changes a screenshot -
softer from scaling, a game's gamma at 0.85 and 1.15, a colour-managed browser on a wide-gamut
screen either way round, saturation 15% either way - and every one was accepted but one, under the
stronger gamma. Copies changed into another state - 20% fainter on white or on dark, 20% darker,
greyed - were all refused, but for templates with too little colour to grey. A state 15% apart
mostly passes: a 20% one reaches a contrast of 0.84 and a true match on another PC goes down to
0.86, so 20% is about the finest a fixed limit separates. On the 175 Firestone screenshots stored at
the time, the mode agreed with the old one on every step but a close button the old one missed at
0.950. Night light, the monitor's brightness and its calibration do not reach a screenshot, and
neither did HDR: on the development PC an SDR app scored 1.00 under Shape and brightness with HDR on,
at every SDR brightness, against a template captured with it off. A second slider was left out,
since a limit tuned on one PC is the one that fails on the next; Eggplant's own advice is to use its
second tolerance sparingly.

**The migration, `ShapeAndColour`, moves every Shape and brightness step across.** A template on the
old default, 0.95, takes the new one, 0.80. One set stricter keeps a strict shape bar, 0.95, since
it was raised for something the colour may not see: Firestone's Daily missions with its small red
badge, which at the average colour is the same button without it (shape 0.90, colour 8 apart where
17 is allowed). The badge as a template of its own is the lasting fix.

**A step made in the editor starts on Shape and colour**, a recorded one on Shape, since its
template is cut under the cursor and often in its hover state. A script line without `match` is
Shape.

**Accuracy belongs to each template**, because one variant of an icon can need a looser bar than
another. A failure names the template that came closest - `no template matched, closest play hover
at 0.78 - play at 0.80, play hover at 0.90` - because a score read against the wrong template's bar
would pass a threshold it never had to clear.

**A step's templates are alternatives**, tried in list order: the first hit ends the search and
gives the point, and `FIND_ALL` takes every template's hits, the first template's first, up to Max
matches for the step as a whole. The waits follow: `WAIT_UNTIL_FOUND` and `WAIT_UNTIL_STILL` until
any one is there, `WAIT_UNTIL_NOT_FOUND` until none is. There is no AND: two things that must both be
on screen are two steps, the second inside the first one's Success.

**A wait for an image can wait until it stops moving**, since 2026-11-07: `WAIT_UNTIL_STILL`, written
`Wait For Still Image`. The first match is looked at again 100 ms later, and counts only as the same
template within 2 pixels, grown with the scale it matched at, which is a match's jitter rather than
movement; one that moved is held to where it went at the next poll. Only the position counts, so a
glow in place is still and a fade is not caught. On the form it is **Wait until it stops moving**
under Wait until found, ticked whenever that mode is picked, and a recording always uses it.
`Wait For Image` keeps taking the first match, for something that never stops - a game's idle
animation - and every wait saved before it is one. A mode rather than a column, so each line says
which it is and the keyword is still the one place the mode is written.

**A wait finds its area again on every try**, image and text alike, so it follows the window: one
that opens during the wait, moves or changes size is looked at where it is now. Found once before
the wait, a window not open yet failed the step at once, and one that moved was searched where it
used to be. `AreaResolution.Unresolved` says why an area was not found, and the waits act on it:
`NOT_ON_SCREEN` (no window, tab or monitor) is "not yet" to a wait to see it and "gone" to a wait to
see it go, since what was in the window went with it; `NO_SIZE` (minimised, or outside the area it
sits in) is "not yet" to both, since it comes back; `NOT_SET_UP` (deleted, or a region with no size)
fails at once, since no try finds it. A search that cannot be done on a try - a template bigger than
the window is now - is "not yet" too, never "gone", and a wait that gives up says why its last try
could not look. A text wait checks the `{{Name}}` it compares against before the first read, since
one never set is the flow's mistake and no try mends it.

**One computed scale, no sweep.** The area decides it (see Coordinates below), and a template
scaled larger than the screenshot is an error rather than "not found". Nine attempts at one
threshold would be nine chances at a false positive; one attempt fails legibly - "0.62 at 1.25"
says the ratio was wrong.

**Known limits, recorded rather than fixed.** Text does not survive a DPI change - a new DPI
re-renders text rather than scaling it, so a word captured at 100% scores 0.67 at 125% where an
icon scores 0.93: capture icons with Find Image, read words with Search Text. A single-colour
template matches everywhere, because OpenCV defines a template with no variance as a perfect match.
Shape and colour compares the average colour, so a state shown by a small detail - a badge - is not
told apart; the badge is a template of its own. On macOS a screenshot comes in the display's colour
space, often Display P3, which would move the colour of a flow made on a PC; the macOS capture will
have to convert it to sRGB. A template cut from HDR content itself, such as an HDR game, is
tone-mapped into the 8-bit screenshot and has not been tested.

`SEARCH_TEXT` captures the area, reads it with OCR at the area's DPI, optionally keeps the part a
regex captures, and evaluates the condition against it: as text, as a number, or by its length in
characters, counted without the spaces OCR adds at either end.

### Reading text

Since 2026-11-08 text is read by PaddleOCR's PP-OCRv5 models (Apache-2.0) on the ONNX Runtime the
element detector already uses, in `Platform.Shared/Ocr/PaddleOcrService`: the same models and the
same code on Windows, macOS and Linux, where Windows OCR was Windows only, needed a language pack
per language, and asked for administrator permission to install one. Measured against it on pages
whose every word was known, it reads 98% of English words exactly to Windows' 69%, and 97% of Greek
to 89%. Windows read `104.120` as `104.12`, `14:58` as `1458`, and missed the town names on a
Firestone screen. The price is time and memory - below.

- **A line finder** (`TextLineFinder`, `ocr-line-finder.onnx`, the small PP-OCRv5 detector, 4.8 MB)
  answers with a heat map: how sure it is that each pixel is text, marking only the middle of a line
  so lines close together stay apart. Each patch above 0.3 becomes a rectangle, tilted when the text
  is, kept when its mean is 0.6 or more and grown back by area × 1.5 / perimeter; top to bottom,
  then left to right. The big detector took 6 to 8 seconds a screen on a CPU and found nothing on a
  4K page at 7 GB, so it is not offered.
- **A reader** (`TextLineReader`) cuts each line out level, scales it to 48 pixels tall, and guesses
  for every 8 pixels across it which character is there, or none. Repeats merge and the "none"s
  drop; the characters come from the model's `inference.yml` (`OcrCharacterList`), an entry a
  string, since the Chinese list has emoji. One line at a time: six at once was slower.
- **A word's rectangle** runs between the blank columns that part it from its neighbours, found
  from the slices its characters were seen in (`WordEdges`), its top and bottom at the ink: 1 pixel
  out typically and 2 for nine words in ten, as Windows was. A line's words are joined by spaces
  for `ReadAsync`, as Windows joined them.
- **The DPI.** A screen at 150% draws text half as large again, so the line finder looks at it
  shrunk by 1.5: a 4K page read 99.3% of its words in half the time and memory. The reader reads the
  pixels as captured.
- **Memory.** Loaded on first use and kept, about 40 MB for the line finder and Latin. The line
  finder runs without ONNX Runtime's arena, so a read's working memory - hundreds of MB for a whole
  screen, over a gigabyte for a tall page - goes back when it ends; a reader, on one line 48 pixels
  tall, keeps its arena and its speed.
- **Speed**, on an i9-9900K with a game running: a Read Text area 25 to 40 ms where Windows took
  2; a 1753 by 909 game screen about a second where Windows took 70 ms, a 1600 by 1000 page 1.5
  seconds, a 1920 by 1949 web page 3.4. A recording's screens are where it shows.

**Readers.** `Core/Catalogs/OcrReaderCatalog` lists them: Latin - English and the other languages
written in Latin letters - ships with the app and is the default; Greek, East Slavic, Cyrillic,
Chinese and Japanese, Korean, Arabic, Devanagari, Thai, Tamil and Telugu are downloaded from
Settings, about 8 MB each, by `Business/ScreenText/OcrReaderDownloadService` from the app's own
`ocr-v1` release into the `OcrReaders` folder beside the database. A model is checked against the
catalog's SHA-256 before it is kept; the release is filled by `publish-ocr-models.yml` from pinned
Hugging Face revisions against the same hashes, and `npm run models` fetches the line finder and
Latin. `scripts/download-models.mjs` checks every model file it fetches against the SHA-256 its
release lists, and fetches again a file already there that does not match. A step's `OcrLanguage` names its reader - empty is Latin, on every machine, and the step's form
shows Latin picked for it, the field required - and one not
on this machine is an error, `OCR_READER_NOT_DOWNLOADED`, naming the reader to download, so the
flow does not start. Validation asks `IOcrService.GetLanguages` only when the flow reads text. The Greek reader reads English too,
though an English word inside a Greek sentence comes out in Greek letters.

### The matrix

Planned for phase 10. One execution would be one screen size and one CSV row, which means **the
matrix loop sits above the walk and cannot be a step**. Three sizes and ten rows is thirty
executions.

It needs a table for the sizes, a script line for them, `{{width}}` and `{{height}}`, and the size
on each execution. `FlowViewport`, `Sizes:`, those variables and `Execution.ViewportWidth` and
`ViewportHeight` were dropped on 2026-11-07 while nothing used them, to come back under a better
name.

It would run **sequentially**. There is one mouse, one keyboard and one screen. That triples
wall-clock in CI for three sizes and nobody should be surprised by it later.

### Setup and teardown

Each execution is launch, then steps, then teardown. Self-contained and repeatable, which is what
would make a sequential matrix safe.

**Teardown is steps under `End Execution`.** That step no longer stops the walk: the walker drops
everything still pending — the stack holds a sibling for every level walked down to reach it — and
pushes the step's own children, so the cleanup written beneath it runs and the walk ends when that
cleanup does. Close the application, notify, call a webhook: all of them are ordinary steps, which
means they are visible in the tree, in the script and in the execution history, and copy-paste
replicates them across every `End Execution` in a flow.

The verdict is **latched** at the first `End Execution` reached. Cleanup below it is recorded like
anything else but cannot change what the flow already said happened, and a second `End Execution`
under the first is rejected by the validator as unreachable.

### A test that says nothing is not a test that passed

An execution ends one of five ways, and the distinction that matters is the third:

| | |
| --- | --- |
| `COMPLETED` | an `End Execution` said it passed, or an automation reached its end |
| `FAILED` | an `End Execution` said it failed |
| `INCONCLUSIVE` | a QA test reached the end and **nothing ever said** |
| `STOPPED` | somebody pressed stop, or closed the app while it was going |
| `ERRORED` | the harness broke, not the product |

`INCONCLUSIVE` exists because a QA test whose every check failed looks, from the outside, exactly
like one that ran to the end. Reporting that as green is the precise failure this whole model was
built to stop. MSTest and NUnit both carry the same outcome; JUnit writes it as `skipped`, which is
amber in every dashboard rather than green.

It adds no inference. The engine still does not count checks — it reports the structural fact that
no step declared a verdict.

It is a QA test's only, since 2026-10-25 (`Flow.IsQaTest`). An automation is written to do
something rather than to prove it, so one that reaches its end did what it was written to do and is
`COMPLETED`. It fails only where an `End Execution` says so, as a generated one's waits do when they
time out.

**A failed execution knows which check failed it**, since 2026-12-26 (`Execution.ErrorFlowStepId`).
It is the nearest step above the `End Execution` whose Failure branch the walk was in
(`EngineFlowWalker.FailedStepAbove`). That step's last failure is the one marked as having ended the
execution, on its page and in what Ask AI reads. An errored execution holds the step that threw
instead. It left no row to mark, so Ask AI is told its name.

An **exception** is the one path with no cleanup, because there is no `End Execution` in scope and
so nothing was authored to run. It ends the whole execution, the viewport matrix included — there
is no next pass to protect, which is what the old flow-level close mode existed for. What that path
gets instead is a notification: see the roadmap.

### Variables

Two kinds of name translate through one helper, `VariableTranslator`:

| written | translates from |
|---|---|
| `{{username}}` | an input: its default, or a secret's saved value |
| `{{Read the total}}` | what a step it sits under read or printed |

**One mechanism**: every text field holds `{{name}}`, since a notify message like `"Login failed:
{{Login error}}"` mixes literal and variable and that mixing is the point. A Type step's form puts
an input in at the end of its text, or adds a new one, but the text stays free. `ExecutionEngine`
loads the value of every input of the flows the execution reaches - the flow started first, so its
value wins over a sub-flow's input of the same name - and `EngineMemory` fills them in
before the steps' results. An empty value is none, and the step says which name has nothing. The
validator catches, at save rather than at execution, a variable that names nothing, a step that
keeps no value, a step this one does not sit under, and an input a step types with no value
(`INPUT_VALUE_MISSING`, on the input, so the Issues tab opens its row). Renaming an input does not
rewrite the steps; the validator says which still use the old name. Extracting a sub-flow copies the
inputs its steps type, a secret's saved value with them, as it copies their areas and points, and
refuses a `{{name}}` of a step that would end up on the other side of the split, as it refuses a
picked one: a sub-flow keeps no value for its caller.

### Coordinates

Everything persisted is in **physical pixels**, and every set of pixels carries the DPI it was
captured at - a template, a child area's offset and size, a point - because each is captured at its
own moment, possibly on a different monitor. The process is Per-Monitor-DPI-V2 aware.
`NativeScreenMetrics.EnablePerMonitorDpiAwareness` must run before anything else touches a
coordinate API — without it Windows virtualises every rect to 96 DPI, so a screenshot comes out
scaled and nothing lines up with the low-level input hook, which is always physical.

What makes a flow authored at 150% work at 100% is the area. Each says what its contents scale
with, and everything inside it inherits the answer:

| `ScalesWith` | for | ratio |
| --- | --- | --- |
| `DPI` | a browser, a native app, the OS | `dpiNow / authoredDpi` - the window's size does not matter |
| `AREA` | a game | `pictureHeightNow / pictureHeightThen`, the picture being the largest rectangle of the game's aspect ratio that fits its game's area |

One formula for both was the bug this replaced: a browser reflows rather than growing its
contents, so scaling its templates by the window's size shrank them until nothing matched. It
looked right in the demo because maximised 1080p at 100% to 4K at 200% makes both ratios 2.0.

`AREA` follows the game's picture rather than its window. A game draws its picture in the largest
rectangle of its shape that fits the window, and fills the rest with more of its world or with bars,
so the area names that shape (`AspectRatioWidth`:`AspectRatioHeight`, 16:9 unless set). The rule
before took the smaller of the two window ratios, which treated the capture window's shape as the
game's: right in windows at least as wide, up to 8% small in narrower ones - Firestone maximised on
a 4K monitor drew 2.28 times its capture size where the rule said 2.19, and two of its three
notifications were missed. It never also applies DPI - the area is measured in device pixels, so a
higher DPI already shows in its size.

The game's area is the nearest area up the chain with its own `AREA`. A region that follows it is
measured on it, since the game sized what is in the region, and a template captured in the region
records the game area's size, which the area preview reports. Games that size their interface some
other way - a UI scale setting, whole steps, a layout that rearranges - are not followed; a Resize
Window step at the start of the flow keeps the window at the size its templates were captured at,
which covers every game.

A browser tab and a monitor default to DPI. An application asks, because a native app and a game
look identical from outside. A region inside another inherits and can override - the game inside a
browser tab: the tab is `DPI`, the canvas inside it `AREA`. The DPI now is the monitor holding the
largest part of the area - the rule Windows uses for a window - and an empty monitor name means the
primary, which is the portable choice.

Anything placed in screen coordinates - a region with no parent, a point measured from nothing -
gets a `SCREEN_COORDINATES` warning, because no ratio fixes it.

A step whose area, or a point it uses, is on a named monitor that is not connected is an error,
`MONITOR_NOT_CONNECTED`, so the flow does not start until the area is given a connected monitor or
Primary, which is never flagged (decided 2026-12-13). A region inside the monitor and a point
measured from it count. Windows names a monitor `\\.\DISPLAY2` and Linux by its connector, `DP-1`,
so a flow moved between them gets the error, as an undocked laptop's does. Validation asks
`IScreenService` only when an area names a monitor, and on Linux only once desktop control is on,
before which no monitor is known; there a monitor left out of the desktop's dialog is not connected.

---

## 9. Validation and the fix loop

### Static validation

`FlowValidationService` runs a set of rules in `Rules/` over a flow before it is executed - a flow
tells you what is broken while you are still writing it. The flow list shows each flow's error and
warning counts, and the editor names the step.

| errors - the flow cannot be right | warnings - the flow works, but |
| --- | --- |
| a required field missing - area, point, templates, text, condition, command, window size, loop count, Discord bot | a check whose branches are both empty |
| a step reading a result it does not sit under through Success | a step with no name |
| a `Notify` including the result of a step it does not sit under | anything positioned in screen coordinates |
| a `Break` out of a step it does not sit inside | keys held with nothing below letting them go |
| a sub-flow that does not exist | |
| an `End Execution` under another one, which reads as a decision and is not | |
| `NAME_DUPLICATE` - two steps, areas or points sharing a name | |
| a `{{variable}}` nothing in the flow defines | |
| text holding `<[` or `]>`, which the script could not write | |
| `KEYS_INVALID` - a key combination naming no key, or a press with a key before its last | |
| `STEP_MISPLACED` - a step where it cannot execute as written | |

`NAME_DUPLICATE` is an error rather than a warning: the script refers to things by name, so a
duplicate cannot round-trip, and it makes two steps share one history trend. Creating a step, an
area or a point picks a free name automatically, so only a manual rename can reach it.

**`STEP_MISPLACED` is what a script's indentation can do and a drop cannot** (2026-12-18). The
reader puts a line under the nearest line written less deep, whatever step that is
(`ScriptLineParser.AddToTree`), and the walker takes a check's first Success or Failure and nothing
else under it, and any other step's children whatever it did (`EngineFlowWalker.FirstChildOf`). So
`Rules/FlowStructureValidator` names the step and the one it is under for a step under a check
itself, a second branch of a kind, a `Success:` or `Failure:` of a step without branches or at the
top of the flow, and a step under one that holds none. The first two never execute; a `Failure:`
under a `Press` executes every time, which ended a VM test flow right after a press that had
worked. It is the flow check's and not the reader's, so an import still saves the flow and its page
counts these with the other errors, and Start refuses it, as it does any flow with errors.

**A QA test gets notes too**, a third severity, `INFO`, quieter than a warning and blocking nothing
(`Rules/FlowQaTestValidator`). `CHECK_CANNOT_FAIL` names a check with no `End Execution` failed
anywhere under its Failure branch, its own or under a check inside it - `FlowCheckListHelper`'s
`IsFatal`, which the assistant's check list reads too. Such a check changes nothing when it fails,
and a suite of them is green whatever the application does. A note rather than a warning, because a
search that only decides which way the flow goes is fine, and the draft already ends every Failure
branch with `End Execution` failed, so it fires only on one somebody removed or on a flow written by
hand. A check under an `End Execution` gets none: the verdict is decided by then. The tree badges it
grey with an info icon, the editor's header and Check count it, the flow list does not, and the
export dialog names the checks before a QA test leaves the app.

**An error stops a run, not a save.** A flow is validated once it is saved - after a form, and
after an import, whose result carries the issues - and a flow with errors stays saved and shows
them. One loader serves every caller: `FlowValidationService.ValidateAsync` takes a flow or a batch,
the flow list's badges come from the batch, and the editor, an import and Start from the same code,
so a badge and a refusal cannot disagree. `StartExecutionHandler` refuses to start it, or any flow that calls it as a sub-flow, before
the engine is asked - the engine runs whatever it is given - and the refusal names the flow, the
step and what is wrong. The Start button reads the same answer, so the two cannot disagree.

**Finding them.** Each issue carries the steps above it, and the list comes in the tree's order, the
flow's own first (`FlowValidationService.Locate`), so nothing has to load the whole tree to place
one. The editor's Issues tab lists a row per step, errors first, with its path. Picking a row opens
the step in the Flow tab's form beside the list, its messages above the form, so the list stays
while each is fixed and a fixed one leaves it; Show in tree opens the branches down to the step. A
name two parts share opens that part's tab. A closed tree row with something wrong under it carries
a dot. The header's count opens the tab, and so does Show the errors beside a Start it refuses.

The rules that relate two steps live once, in `TreeStepHelper`, and three places ask them: the
validator, the form's dropdown, which offers only what the validator accepts, and a drag and drop,
which clears a reference the move would break. A `Break` may leave only a step it sits inside, up to
the top of its flow - never one beside it, and never a Success or Failure row, since leaving a branch
is leaving its check.

`FlowCheckListHelper` and the `GetFlowChecks` AI tool expose the checks a flow contains, so a
question about "what does this flow verify" is answerable without walking the tree by hand. The
validator does not judge them: a check whose failure ends nothing may be a question the flow asks
itself, and a flow may be executed whether it verifies anything or not.

### Planned - phase 9: a recording is not a test until it has validated

**A freshly recorded flow is not allowed to run in CI.**

A **Validate** button executes the flow and stops at the first `END_EXECUTION`. If it passes, the
flow is marked ready and viewports can be added. Each viewport then has to pass validation of its
own, because a flow has to work at that size to be worth running there.

If it fails, the app asks a model for a fix, giving it:

1. the flow exported as a script
2. the application's own documentation
3. the customer's documents — requirements, acceptance criteria, whatever they have
4. common issues and their solutions
5. scripts of flows that already validate

The app applies the proposed fix and executes again. After a bounded number of attempts — ten is the
working number — it stops and asks the tester rather than editing forever. When the tester answers,
the app re-executes, takes fresh screenshots where it needs them, regenerates templates, and carries
on from where validation stopped.

This is the loop the whole product turns on: the difference between a recorder that produces a
brittle script and a tool that produces a test somebody trusts.

---

## 10. AI

### Today

**A local model is the base.** Every AI feature runs on a model on this machine through **Ollama**,
behind `Microsoft.Extensions.AI`, and is switched off rather than failing until Ollama answers with
the model chosen in Settings - so is a recording's QA switch, since a QA test is generated by the
model (§6). `AiProviderService.ReadAsync` is that one definition, and it asks Ollama's `/api/tags`
every time (`OllamaService`), because a model chosen once can be deleted and Ollama can be stopped.
**OpenAI** (or anything speaking its API) is added on top, never instead: once it has a model and a
key it answers in the local model's place. A model can be pulled into Ollama from the settings page;
Ollama itself the tester installs for now, and the app fetching and starting it is in `TODO.md`, AI.

**Connecting to Ollama.** Every client that talks to Ollama, OllamaSharp's for the model's answers
included, gets its connection from `OllamaConnectionHelper`: IPv4 addresses first, and 200 ms for a
local one, which answers in well under a millisecond when anything listens. The default address is
`localhost`, which resolves to `::1` before `127.0.0.1`. Ollama listens on `127.0.0.1` only, and
Windows takes two seconds to give up on a refused connection. So each new connection used to take two
seconds: at start, every two minutes as the HttpClient factory renewed its handler (82 of 782 calls in
one log), and on every AI request, since OllamaSharp made a client of its own each time. With Ollama
not installed each call took four, and the Local model card held the request pipe for eight seconds
of every fifteen. macOS and Linux refuse a connection at once, so the wait was only ever Windows'.

**When Ollama refuses**, it writes why into its answer. A download, and OllamaSharp but for a 400,
would show the status number alone, so `OllamaErrorHandler` stands on both connections and makes
that reason the error's text. A model that crashes part way can only say so in a line of the answer
itself, which OllamaSharp throws as an error since 5.5.7: before, half an answer counted as done.

**A model needs tools and vision.** Ask answers by calling tools, and what a model is shown of an
execution or a recording is screenshots. Thinking is not needed: every request turns it off
(`OllamaContextChatClient`). `AiModelService` says why a downloaded model falls short
(`AiModelDto.UnusableReason`, from what `/api/show` reports), and both model dropdowns grey it out
with that reason rather than leave it out, since a model that vanished once downloaded would look
like a bug; one chosen before stays shown, with the reason under it. The list to download from
(`AvailableAiModelsHelper`) is hand kept, since Ollama answers only for a model already pulled, and
a test holds every entry to both. Qwen3-VL's plain tags are its thinking models, so the list offers
its instruct one.

**Ollama's own cloud models are left out**, since 2026-12-26. Asked at this machine's address,
Ollama passes a question for one on to its own servers, so it would count as the local model and be
sent screenshots whatever the setting says. Ollama marks each with a `remote_host` in its list,
which `OllamaService.ListModelsAsync` goes by, and one chosen before counts as not downloaded.

**Free memory.** Home's Local model card is always the local model, whatever cloud model answers.
`AiModelService.GetLocalModelStatusAsync` asks `/api/tags` and then `/api/ps` each time, stopping at the
first that goes unanswered, and the card asks every 15 seconds, because Ollama says nothing when it
starts, stops or lets a model go. Free memory
is `POST /api/generate` with the model, `keep_alive: 0` and no prompt. Ollama agrees at once and, if
the model is busy, unloads it when it goes idle, cutting nothing off, another app's request included.
So the reply confirms nothing, and `useLocalModel` shows the button loading and checks `/api/ps` every
second until the model has gone. That stops at 2 minutes, with "Still in use", since a job of several
model calls loads the model again after each one. Such a job gets slower and does not break.
`/api/ps` has no busy field, so there is no
"Using" state; counting the app's own calls in `AiClientFactory` would give one, for this app only.

**Ask** is a chat about your own flows and executions, in a panel docked beside the page
(`AiChatPanelComponent`). It pushes the page rather than covering it, lies over it in a window under
1200 px, and stays open from page to page. The model answers by calling tools rather than being
handed a dump: `DbQueryTools` - search flows and steps, read a flow with its areas, points and
templates, list executions and their steps, count outcomes and step types, list what a flow checks -
and `AiDocumentTools`, which searches the app's own documentation. The loop - ask, call a tool, feed
the result back, ask again - is `UseFunctionInvocation()` middleware with a cap on rounds, so there
is no orchestration framework. A list that can get long stops at 50 rows, a flow's steps at 200,
and says how many it left out, so the model does not take what it got for all there is. A flow's
steps come in the editor's order, each with how deep it stands and in which branch. An execution
gives its last 200 steps, where a long one's end is, with how many came before them, and after a
crash the name of the step that crashed, which left no row of its own.

An answer takes longer than a request can wait, so `Ai.ask` starts it and returns, and
`AiChatSessionService` says how it goes on `AI_CHAT_EVENT`: each tool in plain words
(`AiToolActivityHelper`), then the text in 40 ms batches, since a local model writes a hundred tokens
a second, then the whole answer. Every event carries the id the page chose for the answer, which is
what Stop names and what keeps a stopped answer's last words off the next one. Several conversations
can answer at once, and Ollama queues them. What a model writes on the way to a tool is narration,
qwen3.5:4b did it with the prompt telling it not to, so the answer is the text after the last tool
call. Ollama's stream ends without throwing when it is cancelled, so `FlowQuestionService` checks the
token once the stream ends, or a stopped answer would say it finished.

What "this" means follows the page. `useAiChatPage` reads it off the address, the composer shows it
as a chip that can be taken off, and `FlowQuestionService` adds a line to the prompt. An execution's
images go with the first question and after that on a click, since an image left in the history is
re-read on every tool round. A name in backticks that a tool returned as a step opens it in the
editor: `DbQueryTools` remembers the steps it returned, under the name they executed with, so the link
never depends on the model writing one. A name two steps share is left as text, since the link could
only guess. Conversations live in the page's store and go at a restart.

**Explain** is a question in that chat, asked from a past execution's page. The model reads the
execution's steps, the closest scores and the images when allowed, and says what went wrong and what
to change. The images are what the failed step looked for, its screenshot and the one before it: the
check that ended a failed test, or else the last step that failed. When no such step kept one, or a
step crashed, which leaves none of its own, they are the last two. Each says what it shows
(`ExecutionScreenshotReader`).

**Generate flow** shapes a reviewed recording's plain draft into the flow its description asks for,
as a script read back like any import, and Check's **Ask for changes** revises the saved flow the
same way with what the tester wrote (§6).

**The element detector.** OmniParser v2's `icon_detect_v3`, a YOLOv9-E whose weights are MIT,
Copyright Microsoft - the earlier `icon_detect` is AGPL-3.0, inherited from Ultralytics, and is not
used. Microsoft ships it as TorchScript; `publish-element-detector.yml` exports it to ONNX on
GitHub's runner (opset 17, with a height and width that can vary), checks the copy against the
original, and publishes `element-detector.onnx` beside `OmniParser.LICENSE.txt` as the
`element-detector-v1` release, which `npm run models` fetches. The resize, the decoding of its three grids and the suppression are
C# (`ElementDetector`), as OmniParser's `util/yolov9.py` does them in Python. It finds what a
recorded click hit (§6) and reads nothing out of the machine.

**The documentation index.** `backend/Core/AiDocuments/` is markdown written for the model - one
file per step type and concept, troubleshooting, every validation message. `AiDocumentIndexService`
splits it into chunks, embeds them locally with BAAI's bge-small-en-v1.5 (MIT) and
`Microsoft.ML.Tokenizers`, and searches them with USearch. The model is `text-embedder.onnx` and
`text-embedder-vocab.txt`, published by `publish-text-embedder.yml` as the `text-embedder-v1`
release beside `BGE.LICENSE.txt` and fetched by `npm run models`. The index is built at the first
start and saved, and every start loads the model in the background, so no question waits for it.
StepinFlow closed before it is done leaves no file, and the next start begins it again.
`OnnxEmbeddingService` runs on the machine, but `AiDocumentTools` returns raw chunk text — so
**embedding is not a privacy layer** and must not be described as one.

### The screen-data gate

`AI_SEND_SCREEN_CONTENT` is a boolean, **default off**. `IAiProviderService.CanSendScreenDataAsync`
is the single chokepoint — the local model always may, a cloud model only on the setting.
`FlowQuestionService` resolves it once per question and hands the answer to both the screenshots and
the tools, so the two cannot disagree. Typed text is redacted from every tool result unless it is
allowed, and `DbQueryTools` never selects the `AppSetting` API key or `DiscordBot.WebhookUrl` in any
projection: the webhook URL *is* the credential and is never logged.

AI-generated flows go into the editor and never execute on their own, because a prompt injection in
text read off the screen would otherwise be code execution.

### The local model reads the screen

The cloud is an addition, not an alternative, which the settings already are (above), and the two
split the jobs.

| | local | cloud |
|---|---|---|
| always present | yes | only when an API key is set |
| sees screenshots, OCR text, typed values | yes | only on opt-in |
| receives what was read off the screen, as notes | — | on opt-in, after a preview |
| job | see, extract, structure | reason, propose, summarise |

Every install gets a working assistant with no configuration, which matters most for the fix loop —
the feature the product turns on cannot be gated behind an API key a customer may never add. It also
means one component touches raw screen data and everything downstream gets derived text.

**Accepted limitation:** a good vision model wants a GPU. A tester's laptop may not have one, and
small CPU models read dense interfaces poorly. That cost is being taken for now rather than designed
around.

**What a screen says, without OmniParser.** Its detector over a whole screen costs seconds and
gigabytes and finds almost nothing on a game (measured 2026-10-30), so it stays on the 640 pixels
around a click. A screen is read by three things instead, cheapest first: OCR over every
press screenshot, each line with its rectangle, compared with the screenshot before - what appeared,
what went, and the window's title; what each press landed on as its application describes it - role,
name, state, and the dialog or page it sits in - where it has an accessibility tree, a browser or an
ordinary desktop application and never a game; and the local model, for a click on something with
no words, from its cutout, and for one sentence where the page changed, from the screenshot. All
three built (§6).

**Notes in the script, not a schema.** All of it reaches the model as comments over the searches in
the script it already reads and answers with (§7), in the words read, so a step can be named for
exactly what its button says. The answer replaces them with comments a person would write, and a
check in code holds it to the recorded clicks, typed text and keys, in order.

**This localises leakage; it does not remove it.** The notes are text read off the screen, so one
can be `Welcome, alex@company.com`, and so are the names the draft gives a search from the words
under its click, and the words Review searched by. Those are the places in the script where screen
text appears, which is what makes review possible. How much of a screen changed is a number, and
goes anywhere.

**The payload is shown before it is sent**, which is the actual guarantee, built 2026-10-31 for the
recording's draft (§6): the request a cloud model would be sent waits on the Generating page with
the lines that hold screen text marked, and goes only on Send. Visibility rather than a promise: a
filter that claims to catch everything is worse than a preview that admits it cannot. Ask, Explain
and Check's "Ask for changes" are not shown first yet (`TODO.md`, AI).

---

## 11. Repository and CI

How a flow gets out of the database, into a repository, through a pipeline, and back to whoever has
to work out why it went red.

**Partly built** - phases 8 and 12 to 14. What exists: the script and its transactional import
and export (§7, the editor's Export and the Import page), `PublicId`, the main area, and the
flows kept in a local repository with its discard, restore, branches and remote (phases 14.1 to
14.3, below).

### Every flow is kept in a repository of the app's own

`%LOCALAPPDATA%\StepinFlow\Repository\` (`IPathService.GetRepositoryPath`) is a git repository the
app makes and owns: every flow as `<Name>.sflw` at the top, its template images in `<Name>/` beside
it - the layout Export writes. `GitRepositoryService` is the only thing that works in it - it
writes the flows, reads the changes and commits - and `IGitService` reaches git.

- **Made at startup.** `HostedGitRepositoryService` hands over to
  `GitRepositoryService.StartBackgroundService`, off the startup thread. `GitRepositoryInitializer`
  makes a repository on `main` when there is none, a `.gitattributes` (`*.sflw text
  eol=lf`, `*.png binary`), a `.gitignore` that keeps out everything but `.sflw`, `.csv` and `.png` -
  a flow's CSV of values is committed, since a secret is never written to it - both put back
  whenever they differ; then every flow is written. Only when it has just
  made the repository does it commit, "Snapshot of N flows", so the first edit shows as a change
  against it rather than inside it. It only reads the database.
- **Every save writes the flow's files.** Each public data-service write calls
  `FlowChangeQueue.Changed(flowId)` once it has saved or committed; the repository's background
  service waits for half a second of quiet, then writes each changed flow and every flow that calls
  it - a `Sub Flow` line names the file of the flow it calls - and removes the files of flows that
  are gone or hidden. Not a `SaveChangesInterceptor`: several deletes are `ExecuteDelete`, which
  never reaches one. The queue is a class of its own so the data services need nothing of the
  repository, which writes through the flow script, which saves through the data services.
- **A flow is written by its export.** `FlowScriptService.ExportAsync` writes a file only when its
  bytes differ, and removes a PNG only when the flow names it no more, at the folder's top level,
  so a README survives - the same for an export to a folder of the user's choosing. Before any flow
  is written, the files of a flow renamed or deleted go whole, compared by exact name: a rename
  that changes only case then gets files in the new casing, which Windows and macOS would not give
  it by writing over the old ones, and git and Linux would never see. Nothing is removed while the
  database has no flows at all. One flow that cannot be written costs its own files and is logged.
- **Committing is a button.** `GitRepositoryService.CommitAsync` starts the index from the last
  commit and stages exactly the files picked, so nothing staged before comes along. The author is
  the Settings fields, else the user's git config, else the system's user name with `user@computer`
  for an email, since git refuses a commit without one. The fields are hidden with the remote for
  now: who a commit is by only matters once its history is shared.
- **One thing at a time.** A write, a read and a commit each wait their turn on the service's own
  lock, so a commit never takes a file half written. Writing takes its turn a flow at a time, after
  reading the flow from the database, so a read or a commit waits for one flow rather than for the
  whole startup. A fetch and a push go outside that lock, since the network can take seconds, and take
  turns on one of their own: requests go side by side (§4), and two at once would fight over
  libgit2's lock files.
- **Templates are PNGs.** A template's name ends in lowercase `.png` (`TEMPLATE_NOT_PNG` otherwise),
  and an import reads only the PNGs beside the script, by their bytes as well as their name, so the
  `.gitignore` above can let back `*.png` alone.
- **An execution records what it executed.** Git is the version history; what git cannot answer is
  "what exactly did execution 37 execute". As an execution starts, `ExecutionHistoryService` asks
  `GitRepositoryService.GetFlowVersionAsync`, which writes the flow and every sub-flow it calls
  first - so a save a moment before Execute counts - then answers with the last commit and whether
  any of their files changed since. `Execution` keeps both, and keeps the flow's script as well
  only when the commit cannot say: changes not committed, or no commit. A repository that cannot be
  read costs the record, never the execution. Three nullable columns, so older executions simply
  have none.
- **What the app shows.** The editor header has the branch and its menu, the flow's changes and Commit; the
  commit dialog lists every changed file with this flow's ticked and a message filled in from
  what changed; the Script tab is Script, Changes and History - Script marks each line changed
  since the last commit in its margin (`change-gutter.ts`, a line diff), the other two are
  CodeMirror's merge view with the unchanged lines folded; the Flows page counts each flow's changes; Settings
  has the folder and who commits; a run's header and the runs list show the commit it executed at,
  marked when it executed changes not committed yet. `REPOSITORY_CHANGED` is broadcast after each
  write and commit, and the app reads it all again.

The folder is the app's: a `.sflw` edited in another program is replaced the next time that flow is
saved (`TODO.md`, Git).

**Discard and Restore this version** read a flow back. `GitRepositoryService.ReadFlowAtAsync` finds
the flow's script in a commit by the `Id:` in its header - the file of its name now first, then
every other, so a flow renamed since is found under its old name - and its images in the folder of
that name. `FlowRestoreService` imports them over the flow the way a file is imported, so its row
and executions stay, then writes the flow's files at once. Discard reads the last commit and leaves
nothing to commit; Restore reads an older one and lands as a change. It is a class of its own because
the import saves through the data services, which tell `GitRepositoryService` what they changed -
the service cannot also depend on them - and it still reads the commit through that service.

**Branches.** The branch in the editor header opens a menu of the local branches and a new one. A
new branch starts at the last commit and is checked out at once, so nothing differs and changes not
committed yet come along. A switch is refused while anything is not committed or a flow is
executing. `GitRepositoryService.SwitchBranchAsync` writes every flow first, so a save a moment ago
counts as a change, then compares the two branches' last commits: for each flow whose files differ
it reads the script and images as the other branch has them, and it takes the `Id` of each flow the
other branch does not have from the `Id:` of the scripts that differ, so a flow renamed between
them is one flow. It checks the branch out and hands that to `BranchSwitchService`, holding the
folder until the database has caught up, so the background writer cannot write a flow into it
halfway; when anything fails, the old branch is checked out again. `BranchSwitchService` - a class
of its own for the reason `FlowRestoreService` is - reads every script first, so one that does not
read refuses the switch before anything is saved. Then, in one transaction, it hides the flows the
branch does not have, names the ones it imports by their `Id` for the moment, since a branch may
have swapped two names, and imports them sub-flows first, so a `Sub Flow` line finds the flow it
calls.

A hidden flow is `Flow.IsHidden` (`FlowHidden`, which leaves every existing flow visible): its row
and its executions stay. Nothing lists it - flows, sub-flows, lookups, health, the runs summary, the
AI's search - its name is free for another flow, a `Sub Flow` line does not link to it, and the
writer leaves it out of the folder. A branch that has it imports it back as the same row, since
identity is the `PublicId`: the same flow on two branches is one row, and its executions
accumulate. `REPOSITORY_BRANCH_SWITCH` carries the progress to a dialog that holds the app until the
switch is done, and a flow open in the editor that the branch hides is left for its list. The dialog
closes on the answer, so Electron gives a switch and a pull ten minutes for it rather than 30 seconds;
both wait their turn (§4), so nothing that changes state goes while they do, whatever window asks.

**The remote.** Settings, Repository has its address, HTTPS only, and a token - a secret setting,
`GIT_REMOTE_TOKEN`, never sent back to the page. The address lives where git keeps it, as `origin`
in the repository's config; an SSH address, a password in the address, or one that does not answer
is refused, and the address it replaced is kept. The token is the password, under any user name or
the one the address names. **Connect** fetches: an empty remote is sent every local branch, and one
with history comes back with what pulling the branch checked out would do, which the person agrees
to first. **Push** sends the branch checked out to the remote's branch of the same name, and is
refused while the remote has commits it does not. **Pull** fetches and shows the commits that arrive
and the ones never pushed that would go; agreed, `GitRepositoryService.PullAsync` keeps those on
`backup/<date time>`, moves the branch to the remote's commit - refused when the remote has moved
since the dialog - and the database follows as for a switch, the same `BranchSwitchService` and the
same dialog, with the branch and its backup put back when an import fails. A branch only the remote
has is in the branch menu, and switching to it makes it here. A fetch and a push go outside the
service's lock, since the network can take seconds and they touch only what the remote has.

### The file is `.sflw`

Git decides binary or text by looking for NUL bytes, not by extension, so a UTF-8 script diffs
correctly with no configuration. What does want configuring is line endings: `*.sflw text eol=lf` in
`.gitattributes`, because flows are authored on Windows and CI runs on Linux, and the round-trip
test compares bytes.

### The file says which version of the language it is in

`Script Language: v1` is the first line the printer writes (`Catalogs/ScriptLanguage`). It is one
counter, raised only when the grammar changes and never by an app release, so updating StepinFlow
does not rewrite the first line of every flow in the repository; the app's own version lives in the
git tag (§2, Building and releasing). The reader upgrades anything older and the writer writes only
the newest. A file in a newer version stops at that line with `SCRIPT_LANGUAGE_NEWER`, which says
the version it needs and the one this app reads up to, rather than reading on into a page of errors
about words it has never heard of. Reading forwards only is the usual rule for documents, and the
right one here: the parser refuses a word it does not know, and a script that drives the mouse is
better refused than half understood. A file without the line is read as v1; from v2 on, a converter
checks the version rather than the shape of a line. Forms from before the first release are not
read: no saved flow used them when they went, on 2026-11-07.

### Every step a line can point at carries its name

A line is named when anything can refer to its step, or when nothing about its settings would name
it: searches, checks, loops, stage markers, window steps, `Launch` and `Shell` (a check or typed text
reads what a command printed, `{{Read it}}`), and `Sub Flow`. A step named by its settings - a click,
a wait, an `End Execution`, a `Notify` - writes none, and is named on import. `Launch`, `Shell`, `Sub
Flow` and the window steps always write theirs, an empty one as `<[  ]>`, and a line without it is
refused. A recording names
the ones it adds (`SubstituteDraftBuilder`), and the `NameUnnamedSteps` migration named the ones
saved without one. Before it, a check reading a command's output exported as `{{System Command}}` with nothing in the
file called that, and the file did not import back. `Notify` writes the step whose result it
includes, `with result of <[ … ]>`; it did not before, and an export lost the pick. Since
2026-11-09 it names its Discord bot too, `through <[ Alerts ]>`, one the header lists under
`Discord Bots:` by name only, as the templates are listed: a bot is a webhook kept on the machine,
so the file carries its name and the import finds it, the same name exactly first, else in any case,
a sub-flow's way. A `through` the header does not list is `DISCORD_BOT_UNDECLARED`, an error. A
name no bot has is `DISCORD_BOT_UNKNOWN`, a warning at its header line, and the import adds a bot by
that name with no webhook, saved with the steps (`DiscordBotDataService.LinkAsync`; its `NameAsync`
is the way back, for an export and for a recording's draft), so they
keep the name through every export and the user only pastes the webhook in under Settings, where
the bot says "No webhook yet"; until then a `Notify` through it sends nothing and says so, and the
flow's validation warns at each one, `DISCORD_BOT_NO_WEBHOOK` - which is what a branch switch, whose
import warnings go nowhere, leaves to say it. A preview adds nothing. The model's revisions may send only through a bot the script it was given lists
(`DISCORD_BOT_NOT_GIVEN`). Before, every export, every branch switch and every recording's draft
lost the bot.

A window step can be pointed at, by a `Break` out of it or a `Notify` reporting it, so its name is
the first thing on its line, read by its own parser as Image Search's is. The file cannot leave a
reader to work it out: the number follows the order the steps were made in, so `Focus window 2` can
sit above `Focus window`, and counting down the file would land the `Break` on the wrong window.
Nothing can point at an `End Execution`: `TreeStepHelper.BreakTargets` leaves it out, because a `Break`
out of one would only skip the rest of its cleanup, the walker having already dropped everything
after it. The other steps named by their settings hold no steps. So none of them needs a name in the
file, and a line that gives one is refused.

### A flow's name is a file name on all three systems

The name becomes the `.sflw` file and its template folder, and a repository is cloned onto Windows,
macOS and Linux. `Core/Helpers/FileNameHelper` keeps one fixed list, Windows', the strictest, rather
than `Path.GetInvalidFileNameChars()`, which is the running machine's and on Linux only `/` and the
null character: none of `< > : " / \ | ? *` or the control characters, no space or dot at either
end, and none of the device names (`CON`, `NUL`, `COM1`...) with or without an extension. A flow's
name is validated against it - by the create, update and extract handlers, by `flow.zod.ts` with the
same rules, and on the script's `Flow:` line as `FLOW_NAME_INVALID`. A step's name stays free text,
so its failure screenshot's file name is cleaned with the same list instead: each refused character
becomes a space and the ends lose dots and spaces. A valid name comes out of that unchanged, so a flow's name
is exactly its file name.

That makes two flows with one name two flows with one file, and on Windows and macOS `Login` and
`login` are one file too. `FlowDataService` refuses a name another flow has, whatever its case, on
every write that names a flow - create, update, extract, and the import as `FLOW_NAME_TAKEN`. It
compares in C# rather than in SQL, because SQLite folds only A to Z.

### Git is the version history. The execution carries what ran.

Once a flow is a text file, `git log`, `git blame` and `git show HEAD~20:...` are the version
history, with diffs and pull requests no in-app feature would match. Building a second history in
the database would duplicate that, and only for customers who use a repository at all.

What git cannot answer is "what exactly ran in execution 37". So the execution stores the flow script
as text — a few KB — alongside the branch and commit it ran at. That reproduces the execution
exactly, renders read-only in the app, and works whether or not the customer uses git.

### Templates are inputs and live in the repository. Screenshots are outputs and never do.

A template is part of the test definition, like a snapshot in a unit test: a flow from three months
ago cannot execute without the images it was written against. They sit in the folder beside the flow
and they are small. Nobody names a template, so each is given its file name when it is created:
`FileNameHelper.GenerateTemplateFileName` draws `template-k3x9q.png`, five random characters from
`0-9a-z`, and `FlowTemplateDataService` draws again while the flow already has it, ignoring case as
Windows and macOS do. It keeps that name for good: the database, the script and the folder all hold
the one string, an import takes it from the file and an export writes it back unchanged. Not the
database id, which every import renumbers, and **not** a content hash. A hash would dedupe
identical images, but it also changes whenever one is edited, so git would record a delete and an
add instead of a modification, and the point of a folder of loose images is that a reviewer can
see which one changed. Two git branches drawing the same name for one flow is a merge conflict,
never a silent duplicate.

Screenshots are per-execution and large, and pile up with every execution until it is deleted. They
travel as build artifacts.

### Results travel as an execution bundle

The CLI runner writes a folder: the JUnit XML, the execution steps as JSON, the flow script that ran,
and the failure screenshots. CI uploads it as a build artifact, which every CI system already does.
The app imports it.

JUnit XML is the interchange format because every CI system already renders it. `<failure>` means
the product is broken; `<error>` means the harness is.

Later the app can fetch that same bundle from the CI provider's API instead of the user downloading
it. A central StepinFlow server that receives results directly is a product decision about becoming a
service, not a technical one, and it should not get decided by accident.

### The window a flow works in is its main area

You cannot resize "a flow", only a window, so the viewport matrix needs a target — and guessing it
from whichever window has focus is exactly the implicit behaviour that breaks on another machine.

`FlowArea` already binds to a window by process name and title, so this needs no new concept: one
root area marked `IsMain`, written `main` in the script. Viewport sizing targets that window, and
a `WINDOW_*` step names it, or any other window area, rather than describing a window itself. The recorder stores what it keeps relative to the same
area, which is what makes a recording portable; a main area in screen coordinates makes a flow that
works on one machine only.

### Secrets live in the local database, never in the repository

Resolution order, most specific first:

```
CI argument  >  environment variable  >  local secrets file  >  stored value
```

`FlowInput.IsSecret` means the value is never stored in any file. A password in a repository is
a leak.

**What is built.** A secret's value is typed once on the Inputs tab and kept in
`FlowInput.SecretValue`. Nothing sends it back: the form only ever sends a new one
(`NewSecretValue`, empty keeps the saved one) and is told only `HasSecretValue`; an export's rows,
so the script and what a model is sent, leave it out; the validator loads whether there is one,
never what. Only `ExecutionEngine` reads it. An import writes a flow's inputs anew from a script, so
it keeps the saved value of a secret still called the same - a branch switch, a model's change and
an import of the file again all go through it. A secret a step types with no value saved is an
error on that input, and the flow does not start.

**What an execution leaves behind has `***` in a secret's place.** `ExecutionEngine` writes it over
each secret's value in a step's command, message and error (`HideSecrets`) before the history, the
page, Discord and Ask AI get them. Four things keep the value: what a program prints itself, its
error output too when the step reads that as its result, since a step below may check it or type
it; text read off the screen; a part of the value, as PowerShell leaves when it cuts a long command
line in its error; and a Notify whose own message has the `{{name}}`, sent as written.

**Not encrypted yet**: the value is plain text in the SQLite file, which only this account can read.
On Linux that takes the data folder, `~/.local/share/StepinFlow`, made the person's alone (`700`) at
every start, since older Ubuntu and Debian let every account on the PC read a home folder.
The rest of this section is the master password plan for phase 8; the system's keyring in its place
is still open (`PLAN.md`).

Stored values are encrypted at rest under a master password. Not DPAPI — that is Windows-only and
this has to work on Linux. Plain AES-256, composed from .NET's own primitives:

| stored in the clear | what it is |
|---|---|
| salt | 16 random bytes, per installation |
| wrapped data key | a random 32-byte key, encrypted with the password-derived key |
| each value | nonce, tag and ciphertext, with a fresh 12-byte nonce every time |

`Rfc2898DeriveBytes` turns the master password into a key, deliberately slowly, because a password is
short and guessable where a key is not. `AesGcm` encrypts and authenticates, so a tampered value
fails loudly instead of decrypting to noise. Both live in `System.Security.Cryptography` and behave
identically on Windows and Linux.

The wrapped data key is what makes changing the master password cheap: derive a new key, re-wrap the
same data key, and every stored value is untouched. It also removes the need for a separate password
verifier — a wrong password simply fails to unwrap, and that failure is the check.

Two consequences that are features rather than bugs. Forgetting the password means the stored values
are unrecoverable, so there is a "reset stored values" path. And **CI never decrypts anything**,
because a pipeline resolves from environment variables — a headless execution that can block on a
password prompt is a broken CI story.

### Sub-flows always resolve to the latest version

Not pinned. A fix to a shared sub-flow reaches every flow that calls it, which is the point of having
one.

### Switching branches hides flows, it never deletes them

The working tree is the truth; the database is a cache plus execution history. On a branch switch the
app rescans the flows folder and shows what the working tree contains. Anything else is hidden,
because its executions still matter.

This only holds together because identity is `PublicId`: the same flow on two branches is one family,
so its executions accumulate rather than fragmenting. Each execution records the branch and commit,
which is what turns "why does this fail in CI but not locally" into an answerable question.

### Flows appear in the folder structure the repository has

Adding a folder in the app adds a folder in the repository; adding a flow inside it writes the script
there. Script changes are visible in the app — including what a model changed when asked to fix
something, so a tester can see the edit before trusting it.

---

## 12. Reporting and notifications

**Discord notifications** are a `Notify` step, so they go wherever the flow puts one - usually under
a failure branch or an `End Execution`. It can include the result of a step it sits under, either
side, above its own message (`with result of <[ … ]>` on its script line): what an image search found and its accuracy against the one it
needed, or the closest it came; the text a search read; what a command printed. That is read from
what the execution recorded, not from the step's settings. It posts through one queue rate-limited
per bot, so a flow in a retry loop cannot flood a channel. The webhook URL is the credential: it is never logged and never shown
to a model.

**Execution history** records every step's result, duration, location, closest score and message,
in batches: 200 steps or a second, whichever comes first, a failed step with the rest. Writing each
failure straight away was a transaction for four steps in five of a polling loop like Firestone's,
where a search that finds nothing is the usual case. A pause writes what is waiting, so the page
shows every step the execution stopped after.

**Screenshots**: an execution keeps its last ones, 50 unless Settings says otherwise, 100 at most.
They stay in memory - about 200 KB each - older ones letting go of their picture as newer ones
arrive, and are written to disk as the execution ends, each named after the step that took it; the
rows it kept them for are then named after their files. While it goes, the screenshot call answers
from memory (`IExecutionHistoryService.GetKeptScreenshot`). Until 2026-11-12 it kept its first 20:
a 17-hour Firestone execution kept steps 3 to 25, its first three seconds, and nothing of the 495,000
steps after. Writing every screenshot and deleting the oldest would have kept the right ones at a
megabyte a second of disk writes, so they wait in memory instead. Closing the app stops an execution
first (§4, Closing), so it writes them. One the app had no chance to stop, in a crash or when its
process is killed, writes none.

The execution pages, Explain and the cleanup find a screenshot through
`IPathService.GetExecutionFolderPath` and `GetExecutionScreenshotPath`. The names come from the
database, so one that would land anywhere but directly inside the folder before it gives no path:
`..`, a path, or `...` and a space, which Windows reads as the history folder itself.

**Deleting** is by hand: an execution, every execution of a flow but one still going (both from the
Executions page), or a flow with all of its executions. A delete only marks the rows, at once however
many steps they have (`ExecutionDataService`, `FlowDataService.DeleteAsync`), and they are gone from
every page at once. There is no EF Core query filter: each read that shows executions says
`!x.IsDeleted` itself, `!x.Execution.IsDeleted` for steps read across executions, so the cleanup and the
migrations see every row as it is. `DeletedExecutionReadsTests` and `DbQueryToolsTests` check every
page's read and the model's tools for it, since a read that forgets would show a deleted one. A
deleted flow is hidden for good as well, its name free, and its callers' Sub Flow steps cleared, as
deleting the row would have done. A branch that still has it, or its script imported again, brings it
back as a new flow, since the unique index on `PublicId` counts only the live flows.

The rows, the screenshots folders and the space go in the **cleanup**, which the person starts from
the Disk space card on Home (`CleanupService`, which calls `ExecutionCleaner`, `FlowCleaner` and
`DatabaseFileCleaner` in `Business/Cleanup/Cleaners` in turn). It goes in the background in chunks of 5,000 rows,
each its own short write, so a save, or an execution writing its history, waits for one chunk rather
than for all of it, and reads never wait. A deleted flow's row goes last, once the links to its steps
are cleared, in chunks, from every execution step that executed one, a sub-flow's callers' too:
deleting the row first would have cleared them in one statement. Closing the app part way loses
nothing, since what is done is done and Home shows the rest. The database is in incremental
auto-vacuum since 2026-11-12, switched on at start, a VACUUM done once (16 s on a 1 GB database); after
that the cleanup moves only what sits past the holes, 2,000 pages at a time. On a copy of a 1 GB
database, deleting a 17-hour execution took 2.2 s and its space back 0.1 s; a full VACUUM after it would
have taken 13 s, and grows with everything kept. Deleting a flow executed for three weeks, four million
steps, took 16 s and 8.5 s, as one write that held every other back, which is why a delete became a
mark on 2026-11-27. Nothing is deleted on its own, and there is no limit on the steps an execution
keeps.

Last, the cleanup empties the `-wal` into the database file and cuts it to nothing
(`AppDbContextInitialize.EmptyWALAsync`). That checkpoint needs no write going on and every read done
with the `-wal`, and the connection has no busy timeout, so it answers busy at once rather than wait:
it is tried again every 100 ms for about 30 s. A busy timeout would have held the write lock while it
waited, and every save behind it. Until 2026-11-28 it was tried once, and a read open at that moment
left the `-wal` as big as the cleanup had made it.

**Planned - phase 15.** Every check that can fail an execution is a thing worth counting. A flow
that ran a hundred times — fifty at one viewport, fifty at another — with four failures is a
sentence the product should be able to say. So is which checks those four fell into, and which
checks have never failed at all. That is the difference between "the login test is flaky" and "the
login test fails at 390x844 four times in fifty, always on the cart badge check".

---

## 13. Frontend

React 19 and TypeScript 6 on Vite 8, with the React Compiler through Babel; PrimeReact, on
its lara-dark-indigo theme, and PrimeFlex for components; React Router 7; TanStack Query for server state and Zustand for UI state;
React Hook Form with Zod 4 for forms; `react-markdown` for the assistant's answers; CodeMirror 6
for the script view. ESLint 10 with
`typescript-eslint` and the React hooks rules. Electron 45 is the shell, packaged by
electron-builder, with `electron-updater` and `electron-log`.

Feature-based: `features/<name>/{components,hooks,store}`, shared code in `shared/`, Electron-window
pages in `windows/`. The recorder is `features/recording/`: the setup, Review, Generating and
Check, with the recording bar's own window in `windows/recording-bar/`.

**The shell** is the mockup's (`app-layout.tsx`): a rail on the left with Home, Flows, Sub-flows
and Executions, then Import and Ask AI, Settings, and the model the AI features use with where it
runs, a link to its settings. On the editor and an execution it keeps only its icons, since those pages want the
width. Settings shows one card at a time, picked from a list of sections beside it, each at its own
address such as `/settings/ai`, so the model's link opens the AI card. Every page but those two sits in
`PageComponent`: its content grows with the window up to 1200 px for a form - Recording, Settings,
Import - or 1600 px for a list or a dashboard - Home, Flows, Sub-flows, Executions - then stays that
wide in the middle, so a 4K screen does not leave it against the rail. The window has no menu bar on
Windows and Linux: `main.ts` clears Electron's default, and its Ctrl+R reload, Ctrl+Shift+I developer
tools, Ctrl+= zoom and F11 full screen go with it. macOS keeps it, since Cmd+C and Cmd+V reach a text box only through
its Edit menu.

**Home** (`features/home/`) leads with what to do next, then what is in the way of it. Each card reads
what it shows for itself, so none waits for another. Which cards there are depends on whether any flow
exists, so Home shows placeholders until the executions list's summaries say. It used to guess there
were flows: a new install showed Needs attention, then took it away once the summaries came back
empty, and the cards it mounted on the guess put their requests ahead of the summaries, back when the
request pipe answered one at a time.

- Permissions leads, on Linux alone: desktop control, input monitoring and on GNOME window control,
  a row each with Request or Stop (§"Linux").
- The hero is the flow last executed, from the executions list's summaries, which leave out a flow
  the branch hid. Execute opens `/execution/:flowId` and stops there, since starting is that page's
  button. While an execution is going it says View execution. With no flows at all it is Build a
  flow (`/flows/new`), Record a flow (Beta) and Import a flow instead, and Needs attention is left out.
- Needs attention lists the flows validation has something to say about, from `Flow.getHealth`, which
  carries each flow's name for it. The health query used to stay stale for up to five minutes after a
  step was saved, because a step's mutations invalidate `flowStep` and `flowValidation` and never
  `flow`. Now it asks on every page opened, and `useRepositoryEvents` asks again on
  `REPOSITORY_CHANGED`, which the backend sends after writing a flow's files however it was changed.
  That covers the Flows list's badges too.
- Repository reuses `BranchMenuComponent` and `CommitDialogComponent`: an uncommitted change refuses
  a switch, so the way out is on the same card.
- Local model is §"Free memory" under the AI section.
- Updates sits under Needs attention, which takes whatever height the other column leaves, so the
  columns end together; with no flows it goes under Local model. Its last check is `lastCheckedAt`,
  set only by a check that got an answer, so an offline day shows the morning's time. It lives in the
  main process's memory, since a check runs as the app starts. §"Building and releasing" has the rest.
- Disk space is there only once the deletes have left 50 MB or more to win back, or while a cleanup
  is going: how much - the deleted steps' share of the database, their screenshots, and the pages
  already free - and how many executions and flows. Clean up starts the cleanup (§"Deleting") and
  returns; `CLEANUP_PROGRESS` says how far, and the card asks for the status again once it is done.
  The cleanup goes on with Home closed, so the card reads how far it is from the status when it opens.
  It goes last in the right-hand column, with flows or without.

**The script view** is CodeMirror 6, read-only (`shared/components/script-view/`). A
`StreamLanguage` tokenizer colours a line the way the scanner reads one - the step's keyword where
it starts, its options, its `<[ quoted ]>` text, `{{inputs}}`, numbers - from the words of
`ScriptKeywordCatalog`, and colours only: `Scanner.Read` stays the one judge, and what it says
arrives as `@codemirror/lint` marks at their line and column. A line folds what is indented under
it, and a `##` section everything to the next. Given an original, `@codemirror/merge` shows what
changed from it in place; `ScriptMergeComponent` puts two scripts side by side. Its colours are the
theme's variables, so it follows the app. Not Monaco, settled 2026-10-14: it loads from a CDN unless
told not to, wants web workers set up for Vite, and takes its colours as fixed values in script.

Every entity form is a pair — `XFormComponent` (React Hook Form setup, header, footer, submit) and
`XFormFieldsComponent` (fields only, reads `useFormContext`) — with a sibling `x.zod.ts`.

> **Any field missing from the Zod schema is dropped on submit.** Forms submit
> `{ ...defaultValues, ...data }`, so an unvalidated field silently keeps its default. This has
> already cost one debugging session: a form typechecked, looked correct, and quietly discarded two
> new columns because the schema had not been updated.

**Adding a step.** The + in the tree opens `FlowStepPickerComponent`: every type in `FLOW_STEP_CATALOG`
but the two branches, in five sections by the tree's groups - Look at the screen, Mouse and keyboard,
Flow control, Windows, System - each entry wearing its tree row's left edge, tint and icon square. The
catalog is the one list of types: its order is the picker's, and each entry carries the sentence under
its label and the other words the search finds it by. The search has the focus as it opens. Every word
typed has to be in an entry's label, sentence or those words; Enter adds the marked entry - a label
that starts with what was typed, else the first shown - and the arrows move the mark. Each cursor and
window type is an entry of its own and opens the form they share in that mode. A type created with
Success and Failure says "branches". Recent is the last three types picked, kept in `localStorage`.

**A step's form** puts its fields inside `FlowStepFormLayoutComponent`, the mockup's "Step forms"
boards. It reads the values on the form and draws the rest, so no form repeats it:

- **The header:** the step's type, its name, and its mode, coloured by the type's group as in the tree.
  A step named by its settings shows the name it will be saved with.
- **A sentence:** what the step will do. A form can pass its own.
- **"Gives":** what later steps can use from it.
- **"Comment":** the step's `CodeComment`, which the script prints above the step as `#` lines.
- **The script line:** the line the step will be in its flow's script.
- **Test now:** where the step has a test, beside Cancel and Save.

The sentence and "Gives" come from `flow-step-description.ts`. The script line comes from
`FlowStep.getScriptLine`, once typing pauses. `FlowScriptService.PreviewStepLineAsync` reads by id
the areas, points, steps and sub-flow the step names, and prints with the printer an export uses,
so the form and the file cannot disagree. It also returns those names, which is how the sentence can say
"onto where “Find the email field” matched". Success and Failure have a form too: the comment and a
sentence naming the check they belong to. Every step schema includes `CODE_COMMENT_SCHEMA`, for the
reason the warning above gives.

**Steps named by their settings.** A cursor, wait, keyboard, system action, break, end or notify step
has no Name field, and no name on its script line. `FlowStepNameHelper` names it from its own settings
- "Double right click", "Wait 2s", "Type {{email}}" - whenever it is saved, pasted, recorded or
imported, and `FlowNameHelper.MakeUnique` numbers it like any name: "Click 2", or "Wait 2s (2)" when
the name already ends in a number. Only the step's own settings, never the name of the point or step
it goes to: those can be renamed, and keeping a copy of their name current would mean renaming steps
nobody edited. The tree shows where a Move goes beside its name instead. The form's header gets the
name back with the script line, so it shows what the step will be called before it is saved.

**A window step's name follows its settings until someone types their own.** It can be pointed at, so
it has a required Name field, first on its line. `windowStepName` in `window-modes.ts` fills it in
with what `FlowStepNameHelper.NameOf` says - "Focus window", "Resize window to 1280x720" - and
replaces it when the settings change, as long as it is still that name, empty, or that name with the
number a clash gave it. A recording's resize comes with no name and takes the same one.

**A duplicate name is refused on Save.** `FlowStepDataService.UpdateAsync` refuses a name someone typed
that another step, area, point or input has, on every step that has a Name field, and the form shows
why and stays open. A window step's filled-in name is numbered instead, since nobody chose it. Before,
the save went through and the validator flagged it, but the exported file did not read back, because
`ScriptScope` refuses a name declared twice. Creating a step still numbers a clash rather than
refusing it, since a new step's default name, "Image Search", cannot be told from a typed one.

**A paste lets go of what it cannot reach.** A reference between the copied steps follows the copy. One
to a step outside it is kept when the new place can reach it and cleared when not, the same answer a
drag gets from `TreeStepMoveHelper`, and the validator says the step needs one. It used to be kept,
and a Break pasted above the step it names wrote a line that did not read back.

**Testing a location.** Every Test of a location works it out with `AreaPointResolver`, the way an
execution does: `FlowPoint.resolve` for the values on the location form, measured from the saved
area, and `FlowPoint.getPreview` for a saved location beside a Move or a Drag. A Move or a Drag
between saved locations has Test now: `FlowStep.testCursor` works out both ends with the resolver,
then moves or drags the real cursor in `TestCursorStepHandler`. A step result exists only while the
flow executes, so a step that reads one is not tested. "Measured in" follows the area a location is
measured from: Percent, fixed, in an area that scales with its size, where pixels are not scaled;
Pixels, changeable, in one that scales with DPI.

TanStack Query for server state, keyed `["flow", …]`, `["flowStep", …]`, `["lookup", …]`; mutations
invalidate. Zustand for UI state. Dialogs go through `useDialogStore` rendering into
`DialogRootComponent`.

### The flows list

Flows and Sub-flows are the mockup's first board, one page with the sub-flow flag flipped. A bar
over it has the page's name, the branch and its menu, and **Search flows and steps**: every word
typed has to be in a flow's name or description, or in a step's name, on the branch checked out
(`Flow.search`). Ctrl K puts the cursor in it. A flow found opens in the editor; a step found opens
its flow with the tree opened down to it, the way a "Used by" row does. Below the page's title, chips
filter the list - All, Automation, QA tests, With issues, Not committed; a sub-flow page has no kinds
to filter - and the table has a row a flow: its name, its changes not committed and the first line
of its description, its kind (or for a sub-flow, how many flows call it), its health, its last
execution and when, or when it was last edited when it has none, its steps, and Execute, with Clone,
Settings and Delete in a menu. The list comes whole from `Flow.getLazy`, so the chips filter it here,
with the health and the repository's status the page already has. Settings opens the flow's name and
description to edit. Clone opens them as "… copy" to change, and saving makes a new flow with a copy
of every area, location, input, template and step (`Flow.clone`). The copy calls the same sub-flows
and Discord bots, which are not the flow's own.

### The editor

The workflow page is the mockup's editor boards (8 to 8e). Its header has the way back to Flows or
Sub-flows, the flow's name and kind, whether it would execute - the validator's errors and
warnings - and Export and Execute. Below, the tabs take the whole width. Under them the left side
lists the tab's parts and the right side edits the one picked; a splitter between them remembers its
place.

- **Flow:** the tree, and the step or flow form for the row picked. The flow's form keeps its
  name, description, sizes and callers. **−** and **+** above the tree draw it from 70% to
  130%, and the percentage puts it back. It is CSS `zoom` on the tree rather than a font size,
  because the rows' padding, icons and thumbnails are in rem and would stay put. Like the
  splitter's place, the size is the window's `localStorage` (`workflow-tree-zoom`), kept per
  user on this machine, not in the database.
- **Areas, Locations, Inputs:** a list, regions under their window, each with how many steps use
  it, and the picked one's form. Each is created, saved and deleted on its own
  (`FlowArea.*`, `FlowPoint.*`, `FlowInput.*`), so `Flow.update` no longer touches them. An
  application area's **Application** lists one row an app, its open windows' titles under it,
  because the area matches on the process and a title would promise a window it never picks; the
  field shows the saved app whether it is open or not.
- **Templates:** one tile per picture (`FlowTemplate.getByFlow`), and the picked one's image,
  click point and steps. **Edit image** and **Set click point** save with `FlowTemplate.update`,
  for every step that links to it.
- **Script:** the whole width, the script Export writes (`FlowScript.render`), with Copy.

Every "Used by" comes from `Flow.getStepUses`: for each step, its area, its locations, the
`{{names}}` in its text and its templates. A step in that list opens in the Flow tab, its branches
loaded and opened down to it. The Flow tab is hidden rather than unmounted while another is open,
so the tree keeps its open branches and a half-edited step its edits.

Renaming an input does not rename it in the steps that type it; the validator says which ones still
use the old name. A secret keeps no default, whichever form saves it; its value field is shown as
dots, empty with "Saved" or "Not set yet", and ticking Secret moves the default into it.

### The tree

`DataTreeComponent` renders a PrimeReact `Tree`, lazily loading children on expand.

**Expand all and Collapse all** sit beside the size control. Expand all takes the whole flow in one
query, `FlowStep.getTreeNodesRecursive` as the execution page does, rather than a level at a time:
Firestone has 105 steps with something under them. Collapse all closes every step and leaves the
flow open on its first steps.

**Node keys are namespaced.** Flow ids and FlowStep ids are separate sequences, so a raw id would make
Flow 5 and FlowStep 5 the same node as far as selection and expansion are concerned. Keys are
`flow-{id}` / `step-{id}`, built by `TreeNodeDto.BuildKey` in C# and `TreeNodeKeys.buildTreeNodeKey` in TypeScript
— **these two must stay in sync.** `TreeNodeDto.entityId` carries the real id; nothing parses the key.

For the same reason `FlowStep.getTreeNodes` takes `{ id, isFlow }` rather than a bare id.

**A search row shows its template.** The first template's thumbnail takes the icon's place, the
step's icon sits on its corner, and a step with more templates stacks them behind it with "+2". The
row reads the thumbnail from `FlowStepTreeNodeProjection`, never the picture itself.

**The picked row wears a ring** from its step's colour into the accent, with a soft glow.
`TreeSelectionRingComponent` draws it as a masked overlay, so only the ring is painted and the row
shows through. It turns once as the row is picked: a Web Animation on `--tree-ring-angle`, a
property registered from script because the app keeps its styles inline. It stays still when the
system asks for less motion.

**Copy and paste.** A selected step shows Copy, which takes it and everything under it. A bar
over the tree then names what was copied, with × to forget it, and every + has Paste here beside it.
There is one copy at a time. It stays after a paste, and goes when another flow is opened. A Success
or Failure row is not copied on its own; it belongs to its step. Buttons only: no Ctrl+C and Ctrl+V
in the tree.

`FlowStep.paste` reads the copied rows untracked and inserts them with `CreateTreeAsync`'s code,
the recorder's. So a copy gets free names ("Find button 2"), links to the same template images, and
both branch rows, placed at the end of the branch the + is in. References between the copied
steps follow the copy. A reference to a step outside it is kept, and validation says when the new place
cannot reach it.

A copy pastes only into the flow it came from, since its areas, points and inputs are that flow's.
Pasting into another flow would have to bring those along, or ask what to point them at
(`TODO.md`).

**Disable and Enable.** A selected step shows Disable beside Copy, or Enable once it is disabled,
except a Success, a Failure or a stage marker. It saves at once through `FlowStep.setDisabled`
rather than the form's Save, so it works with the form in VIEW and leaves what is being typed in
EDIT alone. `FlowStepDataService.UpdateAsync` keeps the saved value for the same reason: a form open
since before the click holds the old answer. The row is dimmed with a Disabled chip, and
`TreeNodeKeys.keysUnderDisabled` dims the rows under it, in the editor, the execution page and the read-only
trees. Dimmed rather than greyed, because a Wait or a Loop is blue-grey already. A disabled step's
form says so in one line with Enable, and the script view greys its line as it does a comment.

### The executions page

`/executions` is every execution on this machine, newest first, in one feed, rather than a flow to
pick before anything shows.

- **Executing now** sits above it: the flow, how long, and the steps so far, from the engine's state
  read every second while it lasts (`ExecutionStateDto.StepCount`). View opens its execution page.
- **The flows**, by when each last executed, with its last ten outcomes and how often it completed.
  All flows comes first and is picked to begin with; a flow picked narrows the tiles and the feed,
  and is in the address (`?flow=`), so coming back from an execution finds it still picked. A
  sub-flow executes inside the flow that calls it, so it is listed once it has executions of its own.
- **Four tiles** over the last 7 days (`Execution.getStats`): executions, completed, failed, stopped.
  For one flow, how long it usually takes - the median of the completed ones, which one left waiting
  all night does not drag - and when it last failed, instead of the last two.
- **The feed** (`Execution.getFeed`), by day, 50 at a time below the last id shown. All, Failed,
  Completed and Stopped, and Inconclusive when there are any, each counted over every day. A row has
  the outcome, the number, the flow, when, how long, the steps, the version and what it kept - the
  camera opens the screenshots' folder - and under a failure the message that ended it, with Explain
  when the AI is on.
- **Stopped is not a verdict.** A stopped or abandoned execution is grey, and "completed" counts only
  the executions that ended with one - completed, failed or errored - so a loop always stopped by hand
  has no verdict rather than 0%.

The step count is counted as the walk goes (`ExecutionEngine.GetState()`), so a stopped or errored
execution keeps it. It used to be written only when the walk reached its end, so every stopped one
said 0; `CountStoppedExecutionSteps` counted those from the steps their history kept, and an
execution abandoned at start-up is counted the same way.

### The execution page

The mockup's "Execution · two hours in, newest on top" board, drawn on a Firestone execution of
32,699 steps. Of those, 28,432 were searches that found nothing, so the page is built to find the
few passes that did:

- **The header:** the flow, the execution's state and number, what it keeps and the commit it
  executed at, with the debugger beside it - or, for a past execution, Explain and Ask.
- **The debugger:** Continue, Pause, Step into, Step over and Stop, each with its key from
  Settings. The keys work whatever window is in front: from an execution's start to its end, and
  only then, every key a person presses is passed on (`IInputListenerService.PersonKeyChanged`,
  turned on by `StartListeningForKeys`), and `DebuggerHotkeyService` calls the engine as the buttons
  do. The engine refuses what does not apply, and the page follows from its events like any other
  change - nothing in the page listens for keys. A flow's own presses never arrive: SharpHook marks
  what SendInput injected as simulated, so a flow that presses F9 cannot pause itself. Start reads
  the keys from Settings for each execution. They still reach the window in front, as the Settings
  page says, and on macOS the F-keys are media keys unless Fn is held.
- **Tiles:** elapsed, steps and their rate, the loop's pass, the passes that found something, and
  the failures handled.
- **Activity:** steps a minute over the whole execution - a second, or ten minutes, whatever keeps
  it to 120 bars - marked where something was found and where a failed check ended it.
- **The tree:** how often each step executed, how often a check found, how often a branch was
  taken. Every branch is open but the ones you close, and the step being executed stays in view:
  the branch it is in opens and the panel scrolls it to the middle, though not while the pointer is
  over the panel. The tree is given `onToggle` for this: without it PrimeReact reads `expandedKeys`
  on its first render only, which usually came before the flow had loaded.
- **The list:** newest first. Live while the top is in view, "14 new · back to latest" once
  scrolled down. All, Found and Failed, and Find a step by name or number.
- **The step:** where it executed, what it found against what it needed, its screenshot or why
  there is none, Open in the editor, and Suggest a fix on a failure.

**A loop pass that found nothing folds.** A pass is a loop row and every deeper row after it. It is
quiet when it ran at least one check and none succeeded, and two or more quiet passes of one loop in
a row become one row, "224 passes that found nothing", that opens. The pass still executing never
folds, since it may yet find something, nor the one that ended the execution. "Going the same way as
the pass before" was the other rule weighed: it folds a loop that clicks before it looks, but it
also folds two passes that found the same thing, which are the ones being looked for.

**The overview is counted as the rows arrive.** `ExecutionTally` (`execution-overview.ts`) takes
each batch and keeps the counts, the activity a second at a time and the passes still open; the
tiles, the activity and the tree read a snapshot of it. Worked out again from every row on every
batch, it cost more with each pass: three hours into a Firestone execution of 41,000 rows the
renderer used 670 MB and more CPU than the backend. A live row carries its start and its best match
in the broadcast, so the activity and the found chips are right before the execution ends.

**A live page lets go of what a fold hides.** It keeps its newest 2,000 rows and every pass that
found something. Older quiet passes, of a loop no other loop holds and beside another quiet one,
are kept as a count (`releaseQuietPasses` in `execution-list.ts`), and Show reads their rows back
from the history (`Execution.getSteps`, by sequence, which works while the execution is still
writing). Past 20,000 rows kept the oldest go as well, and the last row says how many. A batch then
costs the same at any length: under 1 ms on 41,000 Firestone rows and under 4 ms on a day's 339,000,
where it took 14 ms and 156 ms. Find a step and the filters look through what is kept, and say so.
A live row has no database id, so the step panel asks for the saved one for its screenshot, exit
code and stderr, once the history has written it.

### Capture flows

**Overlay capture** (for `FlowArea` and templates) opens a fullscreen transparent window per
monitor, all showing a frozen screenshot plus a dimmer, clipping one shared physical selection rect
to their own monitor. Confirm sends the physical absolute rect back. The backend's monitors, in
physical pixels, pair with Electron's displays by place - both sorted left to right, then top to
bottom, with a cloned monitor counted once - and each window turns physical pixels into its own by
its monitor's two sizes, one ratio per axis (`overlay-capture-handler.ts`). That holds however
Electron counts its pixels, in both of XWayland's scaling modes too, where `screenToDipRect`, which
it replaced, is Windows' alone. If the counts differ, the capture ends as if cancelled and the log
says why. The hint at the top of each monitor has Cancel beside "ESC to cancel", a way out that
needs no key, for when the hook goes quiet. The hook hears a press on it too, so one there starts
no selection, which would hide the button before its click.

A template is cut from the screenshots the overlay showed, not grabbed from the screen after
confirming. Windows can still be fading the overlay out by then, and a fresh grab caught the
selection's border round the template's edge. The screenshots are PNG, taken the way an execution
takes its own, so the template matches what a search will see. Electron keeps them while the overlay
is open and, on confirm, sends the selection back with the ones it lies on; `System.cropScreenshots`
cuts it out, across monitors when it spans two.

**F3 captures a template from where the cursor rests.** The screenshot is taken as the overlay
opens, so a click on Add template's "Capture now (F3)" leaves the cursor on the dialog and loses
whatever the application shows on hover. While the dialog's choices show, it listens to the global
hook (`System.startInputCapture`, `HOTKEY`), whichever window has the keyboard - one clicked
into first to open a menu included - and the first F3 `KEY_DOWN` stops it and captures, as the
click does (`FlowTemplateAddDialogComponent`). Closing the dialog, Reuse a template, or the
capture itself stops it too, and it is stopped before the overlay starts, since one window listens
at a time. F3 is not held back, so the window with the keyboard gets it as well: a
browser's find bar can open and show in the picture. The screenshot is a screen copy
(`CopyFromScreen`), which leaves the cursor out.

**Point capture** (for `FlowPoint`) is deliberately not a window. The page listens to the
always-running global hook (`POINT`) and resolves on the first `BUTTON_DOWN` — not `BUTTON_UP`,
because the press that armed the capture happened before it started, so its release is the only
stale event that can arrive.

> The click is **not swallowed**. SharpHook observes, it does not suppress. That is what allows
> picking a point inside a live application, but it also means the click reaches whatever is
> underneath.

**Image editor** opens at `/image-editor` to produce a template: zoom, pan, pixel grid, minimap,
rectangular and lasso crop, eraser to transparency, undo/redo with thumbnail history.

---

## 14. Conventions

### Naming

> **A `Helper` is a static class that owns nothing.** It holds no state and no injected
> dependency: everything it needs arrives as an argument, including a `DbContext` when it needs
> one. Anything that owns something is a service.

The line is ownership, not purity. `FlowStepDataService.CreateAsync(dbContext, step, templates, ct)`
is async and writes to the database, and it still owns nothing — the caller owns the context and
the transaction — so it is static, while the overload that opens its own context needs the factory
and is not. `IAppSettingService` holds its own factory, so it is a service. That is the whole
distinction, and it is what makes a static method safe to call from anywhere: there is nothing in
it to share, configure or dispose.

**Pure functions stay static; only what holds a dependency is injected.** A pure static function
is the cheapest thing in the repository to test - no fake, no fixture, no container. Wrapping
several in one injected orchestrator would turn a test that needs nothing into one that needs a
fake of all of them.

What `Helpers/` must not become is the folder where anything without a home lands. Native interop
is the case that went wrong once: `AppWindowHelper` and `Direct3D11Helper` were the OS API
surface wearing the name, and they moved to `Platform.Windows` in the split.

A few classes keep an agent noun where it says more than the suffix would — `VariableTranslator`,
`FlowStepTreeNodeProjection`. They follow the same ownership rule.

### Catalogs and constants

Two different things, two homes.

**`Core/Catalogs/`** holds structured tables that answer a question: `AppSettingCatalog` (every
setting's label, description, default, min and max — read by the loader *and* the settings page so
the two cannot disagree), `FlowStepFieldCatalog` (which columns mean anything for which step type),
`KeyCatalog` (how keys are named - what the recorder writes as "Ctrl+V" and the execution and the
validation read back into keys, so the round trip cannot break), `OcrReaderCatalog` (every text
reader, its languages and the hash its download is checked against), `ShellCommandModeCatalog`
(every mode of a command step: what the form says of it, what it takes and what it reports it did).
These are not constants; they are queried, and a `Constants.cs` full of
`public const string` would describe them less accurately than `Catalog` does. The pattern has a
well-known precedent in Roslyn's `SyntaxFacts`.

**Things that genuinely are constants** live in the class that uses them — `WM_CLOSE` in
`NativeWindow`, the DPI awareness handles in `NativeScreenMetrics`, the line finder's thresholds in
the internal `TextLineFinder`. There is no `Constants/` folder, for the same reason there is no
`Helpers/` folder in `Business`.

### Backend

- **One handler per action**, one class per file, in `Transport/Ipc/Handlers/<Entity>/` - the
  folder is the part of the action before the dot. A plain class with `HandleAsync`, no base type.
- **As thin as the second caller makes it.** Logic with one caller stays in its handler; a second
  caller, or one that is not a handler, and it moves into its `Business` feature.
- **Every write to a flow goes through its data service**, in `Business/Flows/DataService/`. A
  handler is given `DataService`, which groups `Flow`, `FlowStep`, `FlowArea`, `FlowPoint` and the rest, `Execution` among them, so a
  call names the table it changes: `_dataService.FlowPoint.UpdateAsync(dto, ct)`. The handler maps the dto,
  calls it and maps the result. The rules live there once - names unique across steps, areas and
  points, a check's branch rows, a step's templates, the references a move breaks, validation after
  an import - so a form, the recorder and a file go through the same ones. The rules that span the
  tables are base methods on `BaseDataService`; a rule one table has is private to its service.
- **A data service method opens its own context and saves once**, which EF already makes atomic.
  Only one that saves more than once - an import, an extraction - opens a transaction, written out
  in the method, and every failure returns before its commit so the transaction rolls back as it is
  disposed. One that takes an `AppDbContext` runs inside the caller's, which is how an import or an
  extraction composes several tables in one transaction.
- **A data service speaks rows**: an entity, a row's own DTO for an update, linked rows, or the ids
  of an operation on rows that exist. Never instructions for building rows - the recorder's draft,
  with its temp ids and "under this step's Success branch", is turned into linked rows by its
  handler, and the data service saves them as a tree, the same rules an import's steps get.
- **A check that needs only the request belongs to the handler** - nothing to save, no name given.
  A check that protects stored data stays in the data service even when it needs no database,
  because every caller has to obey it: a step cannot be dropped into itself.
- **A data service does not know the engine.** A check against what is executing now - deleting the
  execution going, or a flow it uses - is the handler's, made before it calls the data service
  (`DeleteExecutionHandler`, `DeleteFlowExecutionsHandler`, `DeleteFlowHandler`). Those requests and a
  start wait their turn in the request queue, so nothing starts between the check and the delete.
- **Reads stay in the handlers**, which take `IDbContextFactory<AppDbContext>` and own their
  `DbContext`. **There is no generic repository**: EF's `DbSet` *is* the repository, and a layer over
  it would add indirection and remove LINQ. An earlier `IDataService` was removed because it rented a
  context per call and its `SaveChangesAsync()` row count was misread as success; a data service
  returns a result, not a row count.
- **Reads** use `AsNoTracking()` and project straight into the DTO when the shape is known, so counts
  and joins happen in SQLite in one round trip.
- **Updates** load the tracked entity then `Entry(entity).CurrentValues.SetValues(dto)` — scalars and
  FKs only, so round-tripped navigations cannot overwrite unrelated rows and `CreatedOn` survives.
- **Deletes** use `ExecuteDeleteAsync()`.
- **Child collections are synced by hand**, matching on `Id`: update matched, insert `Id == 0`, delete
  missing. AutoMapper must never assign a collection onto a tracked entity — it deletes and
  re-inserts every row, changing ids and breaking every `FlowStep` that referenced one.
- **AutoMapper**: entity → DTO maps may carry navigations; DTO → entity maps ignore every navigation
  and `CreatedOn`.

### C# style

- Explicit types over `var`, and `new TypeName()` rather than a target-typed `new()`.
- No expression-bodied `=>` members.
- An `if`, not a multi-line ternary, inside a block. A ternary is fine in a LINQ projection, an
  object initializer, or when it is short enough to read at a glance.
- No LINQ in a `foreach` header: the query goes in a named local above the loop, a call a line.
- A flow's tree is walked with a `Stack<T>`, never by a method calling itself, as the walker is
  (§8): nothing bounds its depth, and .NET cannot catch a stack overflow, so the backend would
  close rather than report one. A walk up a parent chain is a loop bounded by the count, so a chain
  that circles back ends.
- `<summary>` on public members only; `//` on private ones.
- A class is `internal` unless another project uses it (§2). Its members are public or private,
  never `internal`: the class already keeps its public ones inside the project.
- Constants are all capitals with underscores: `KEYWORD_GAP_UNTIL`, `WM_CLOSE`.
- Comments explain *why*, not *what*. Names and logic carry the meaning.
- A validate method opens with what it checks, the one place a comment says *what*:
  `// Validate {title}`, then `// 1. Check {what is checked}` a line each, and `// Check 1 {title}`
  over each check's block.
- `//===` section banners inside long P/Invoke files.
- A regular expression goes through `RegexHelper`, a clock through the injected `TimeProvider`, and
  neither is a convention: both are build errors (§2).

### Frontend style

- **One value exported per file**, with the types that belong to it (below), so a call names where it
  comes from, as a C# static class does:
  `Clock.toElapsed(ms)`, `HomeFormat.diskSize(bytes)`, `BackendApiService.Flow.get(id)`. A file
  that offers several things exports one PascalCase object holding them; its functions keep their
  names, camelCase, and its constants their ALL_CAPS. A group inside it is PascalCase too
  (`ElectronApiService.Overlay`). What only its own file uses is not exported.
- **A component is one per file, exported directly.** React's hot reload needs that, and
  `react-refresh/only-export-components` holds it.
- **A file of hooks exports `XxxHooks`** (`RepositoryHooks.useRepositoryStatus()`), its query keys
  as the member `keys`. The name has to be PascalCase: the rules-of-hooks lint checks
  `Namespace.useX()` only then, as it does `React.useState`. Plain helpers live in a module of their
  own (`FlowValidation`), not in a hooks file. A store exports its one `useXStore` hook.
- **A type stays in the file of what it belongs to**, exported beside it: `AiChatPage` with
  `useAiChatPage`, a component's props with the component, a store's state with the store. One only
  its own file uses is not exported. A DTO, with no code of its own, is one per file, and a file that
  held several became a folder of them (`shared/models/repository/`). An enum's `const` and `type`
  share one name and count as one export.

### Rules a person has to remember are rules already broken

The house style is enforced by the compiler wherever it can be. `backend/Directory.Build.props`
decides which rules run — analyzers on, `EnforceCodeStyleInBuild`, and `TreatWarningsAsErrors` with
the NuGet audit codes exempt, because a CVE published overnight against a transitive package is
news rather than a reason nobody can build. `backend/.editorconfig` decides what each rule says,
and it is the only one of the two that can be scoped to a folder.

Roughly 350 warnings on the day it went on, and none now. Two thirds of those were three rules
arguing with a deliberate convention rather than finding a defect: `CA1707` wanted the underscores
out of `KILL_PROCESS`, `CA1711` wanted the `Enum` suffix off `FlowStepTypeEnum`, and `CA1725`
wanted MediatR's `cancellationToken` in place of the house `ct`. Each was turned off with the reason
written beside it. The last was off only under the handlers, because elsewhere it caught six real
ones, and it is on everywhere again now the handlers implement no MediatR interface.

`IDE0005` reports an unused `using` as an error, because a dead `using` is how a project keeps a
package it stopped using - one in `DiscordNotifier` alone would have kept protobuf-net on
`Business`. It only runs at build when `GenerateDocumentationFile` is on, since a `using` can be
needed by an XML `cref` alone; that flag brings `CS1591`, missing XML comment, which
`.editorconfig` turns off.
EF migrations are exempt by path, because EF writes their usings from a template.

A deviation is recorded three ways, and the width of the record matches the width of the exception:
a severity in `.editorconfig` for a rule everywhere, a path-scoped section for one file or folder,
and a `[SuppressMessage]` with a `Justification` for a single call site. Prefer the narrowest that
does the job — `RS0030` is one diagnostic id for every banned symbol, so a section excuses the whole
list wherever it reaches, and a folder glob reaches further than anyone remembers.

### Priorities

**Correctness → execution speed → memory → clean structure.** In that order, when they conflict.

---

## 15. Tests

5155 tests, all passing, in nine projects under `backend/Tests/` - one per production project, plus
`Architecture.Tests` - and three more that need a live desktop, left out unless asked for. Windows
skips 662. 645 of them are in `Platform.Linux.Tests`, and need what only Linux has: 333 a D-Bus bus
of their own, 115 a PipeWire of their own, the rest libxkbcommon, a Wayland socket, bash, or Linux's
own programs and files. Those of windows also need Node, and KDE's `dbus-send` as well. Of the
others, eleven start the whole program, two are about a missing runtime folder, one about a press
with no known place and one about a folder closed to its own owner, which only Linux has. One is
about the window in front, and one listens on the network, as Ollama may, which Windows' firewall
would ask about.

| project | tests | what it holds |
| --- | --- | --- |
| `Core.Tests` | 349 | the pure helpers - regular expressions, conditions, variables, names, the tree rules, window matching, a program's name without its ending, command lines - the key names and the recording gestures, with each system's own by default; the settings, with what each is worth until it is changed and what it refuses; and where StepinFlow keeps its things - every folder where the last version left it, made as it is asked for, the pipes where Electron looks and named after the folder, and no execution's name leading out of its history |
| `Business.Tests` | 2977 | the walker, the engine end to end - what it broadcasts, the `Execution` row, how it ends, what it lets go of, one execution at a time, the debugger, a secret's value kept out of the command, the message and the error a step leaves behind - the history's batches and the last screenshots it keeps, deleting executions with their folders, the workers, the presses and waits a click, a drag, a scroll and a key combination are made of, who hears the global hook and who is refused, the recorder and what changed on the screen between its screenshots, with OCR's misreadings, what its application said each press landed on and what Review calls it, a gesture asked about while paused with what it pressed found meanwhile and its answer kept for Review, a click on nothing told apart, a check's rule and the notifications it sends, what the local model is shown and when it is not, the notes a model is given of it, the request a cloud model waits on the tester for with its screen text marked, the draft named as its application named each press and nested by page, clicks on one picture folded into one Find All Images, the outline a model reads and its words put on the draft field by field, the tester's stages and their notifications, and the checks it proposes - only for words seen after their click, told from the draft's, and dropped with what they held kept - a real recording of Swag Labs asked of the local model when `-p:Model=true` brings it in; the flow script - each line read into its row and written back, each mistake refused at its word and in words of its own, a flow replaced by its file with its executions and its secrets kept, and a sub-flow, a bot or a picture that is not here warned about; the searcher, the resolver; validation - each rule kept and broken, in the words the person reads, and a flow ten thousand steps deep; a flow and all that is in it saved, copied, pasted, moved, extracted, replaced by its script and deleted, with every row it leaves compared, and each change whole or not at all when the disk is full; the cleanup - what it takes, what it leaves, and one stopped halfway finished by the next; the repository's writing and its commits, discard, restore, branch switches, connecting, pushing and pulling; Ask AI end to end - the words as they come, each tool with what it reads and what it keeps back, what the model is told of the page the person is on, the screenshots it is sent, a stop, a refusal and a lost connection; the local model described, downloaded, stopped and let go of its memory; that nothing AI is on without it, and when a cloud one answers in its place; the documentation and the example flows found by meaning, in an index made at the first launch and kept by the next; the element under a click; a flow changed by a model, and every answer refused with why; the settings saved, read back and never shown their secrets; Discord's messages with their limits, their pictures and their turn; that Ollama is reached over IPv4 first, and given up on quickly when it is not there; and each fake put through the tests of what it stands in for (below) |
| `DataAccess.Tests` | 111 | migrations, one that is cut short changing nothing and finished by the next start, the model matching them, the AI settings carried to their new keys and back, timestamps, every time read back as UTC, template thumbnails, every delete rule, a delete's space handed back to the disk, and the file made at the first launch and left as it is by the next |
| `Architecture.Tests` | 20 | the layering in §2 as failing tests; that a project exposes only what another one uses; and what the projects register, put together as `Program.cs` does: every service finds what it asks for, on Windows and on Linux's two desktops |
| `Transport.Tests` | 548 | every call the frontend makes, all 151, from its JSON to its answer, through the app's own services on a real database, real files and real git, with only the ports and the network faked: what it answers, every refusal in the words the person reads, and what changed in the database, the script, the folder or the repository; every field a form saves kept; executions started, paused, stepped, stopped and deleted; a recording made, reviewed, drafted and put in a flow; flows committed, restored, branched, pushed and pulled between two PCs; answers, drafts and downloads from a stand-in for Ollama; each handler built from the app's own list of services; and the two pipes themselves, at the app's own loops - a save holding back what comes after it and a slow read holding back nothing, every answer whole, a request as long as the buffer or longer, a length no request has, a frontend that goes away and comes back, a close that waits for the answers still going, and an event told while nobody was there not told later; and the AutoMapper profile: what a form's DTO may not set on an entity |
| `Platform.Windows.Tests` | 142 + 2 | Windows' services on windows and programs of the tests' own, the windows on a desktop nobody sees (below): a window found by its program and title, front first, and at a point on one of its controls; measured whole and inside its title bar and borders, and as nothing where it is minimised; moved, resized and closed, brought back first where it is minimised, one that keeps its size, one whose title bar wraps as it narrows, and one that asks before it closes; a browser's tabs as the strip has them and which is in front, its address and never a field in the page, the page in sight and not a bigger one out of it, a tab selected, pressed or refused, and a window of thousands of things not read to its end; what a press lands on - each kind by its name in English, whether it is ticked, filled, a password or not to be used yet, what it sits in, and nothing of a program that hangs; the programs Launch would find - a path, a name on the PATH with or without its ending, an App Paths entry - and a Linux name or path found nowhere; one started in its folder with its arguments, and ended by its name, or by its id with all it started, but never one that holds other programs' windows, nor StepinFlow itself; a command's output and its errors, read in the console's code page however long they are, and a cancelled one ended with what it started; the monitors where Windows has them, each at its scale; a screenshot as big as its rectangle, black where no monitor is; every P/Invoke in the assembly bound to its library and never called, so a misspelt entry point fails by name; every key's own SharpHook code, and each press and notch as SharpHook gets it, through a stand-in that presses nothing; and, traited `Desktop`, every monitor captured whole with its picture, and the window in front |
| `Platform.Linux.Tests` | 846 | every P/Invoke in the assembly bound to its library, as on Windows; the desktop's D-Bus replies read - a session handle either way, what the desktop left out, values inside variants, each stream's node, place and size; a call waited for until it is answered, refused or five seconds old; the monitors laid out from the streams and the Wayland outputs - at 100% and 200%, at two scales without overlapping, a point sent to its monitor's stream in logical units or pixels, the cursor placed by its monitor, each named by the output at its place or by its index, the one at the logical origin primary, a stream with no image yet sized by its output's scale, a window in logical units to pixels and back by the monitor showing most of it; a start that shared no monitor refused before PipeWire; the presses sent one at a time in the order made, a refused one passed over, and no answer in five seconds or a lost connection ending them; keys and buttons as evdev codes; what each keyboard layout types, read from a keymap by libxkbcommon - the keysym the layout has, a dead key and a letter from the compose table, the levels GNOME reaches, the key KDE is sent for each with the layout's own Shift, AltGr or both held, and control characters as nothing - a text on one layout a character at a time, an accent with its letter, each character the layout lacks named once, a layout that lacks some read again while it is being switched, and the compositor's own keymap where one runs; the active layout, from KWin and from GNOME's settings - the last used, one removed since passed over, the first before any switch, and its place among the three the keymap holds - with what each says when it cannot; what each key typed for a recording - on each layout, under Shift, the locks and AltGr, none under Ctrl, Alt or Win, an accent with its letter, the Compose key, a layout switched by keys or before a click - and a start refused with why; KDE's lines per notch; GNOME and KDE on Wayland driven, and an X11 session or another desktop told why not; desktop control asked of a stand-in for the desktop's dialog - the keyboard, the mouse and the monitors at once, the pointer beside the screenshots or not at all, an answer that stands in for the dialog next time, its token found where an older version left it and one that cannot be read or written passed over, a refusal, half an answer, a desktop too old or without the service, the dialog taken away as StepinFlow closes, and what each screenshot and press says until it is open; desktop control open, over a real PipeWire with monitors of the test's own - every pixel in the four layouts, across two monitors and past their edge, a new resolution, a picture marked as broken or too big for its place passed over, one that still waits as the pointer moves on kept, the pointer from one monitor to the other, the streams asleep once unused and asked twice as often while the mouse is heard, each press as KDE's service gets it and as GNOME's, and its end by the person, the desktop, its service, the whole bus, PipeWire, an unplugged monitor or a press left without an answer, which Home's row and every later use say; the monitors and the keymap as the C library reads them from a stand-in for the Wayland compositor - names, turns and scales from its older and newer parts, sixteen monitors at most, and one that leaves halfway; no memory kept by what is read for each text typed and each recording; processes named from a `/proc` of the test's own, a name the kernel cut read whole and an exited process left out; the packaged app a systemd scope names, a snap's command, a second install's included, and a Flatpak's id, and none for the menu's, a terminal's, the session's or a snap's hook; and, on Linux alone, a program found on the PATH or by its path, and a Windows path or name found nowhere, programs of the test's own started apart from StepinFlow and ended by their name or with what they started, links, folders and documents handed to the opener, and what starts a process's app - its Steam game's link before anything else, an AppImage's file, a Flatpak's launcher, else its own program; windows on both desktops through their real scripts, which Node executes on made-up windows behind a stand-in for KWin and one for GNOME Shell - found by program, class and title, front first, measured by their monitor, focused, moved, resized out of the taskbar, full screen, maximised and a tile, and closed - and a window manager that is missing, refuses the script, does not answer or comes back; GNOME's extension put in the person's account, turned on once they have signed in again, turned off by them, replaced by a newer one and removed, with what Home's card says of each; the lock, sleep, shutdown and cancel sent to a stand-in for logind on a private bus, with what it refuses and the program that holds it back, and the person away from the screen, back, or never gone; a browser's tabs over a stand-in for the desktop's accessibility - the address bar and never a field in a page, the tabs in strip order and the one in front, a Flatpak's window found by its title, a tab chosen by its strip or pressed, the page in physical pixels on a monitor at twice its size, Chromium woken and its page placed as well, and a browser from before showing nothing until it is started again, with the switch left as it was; what a press landed on, asked of made-up programs that answer as GTK 3, Qt, Firefox and Chromium do - a button and what it sits in, on a monitor at its own size and at twice that, how each kind of control stands, what is on a notebook's page, a page still on its way asked again, the window found by its process, title and size with its shadow left out, and nothing said of a title bar, a menu, a GTK 4 program or what is gone as it is asked about; each row of Home's card on, off, waiting and unsupported, with input monitoring's password asked through a stand-in for pkexec and its rule as udev reads it; where a permission stands, told after each change and at no other time, and of many requests at once one going through; a command that bash executes as in the person's own terminal, with its output and errors apart, its exit code, its folder, and what it started ended with it; and browser tabs' permission turning the switch on at launch where it is off, Request turning it on and Stop off for the whole desktop, a desktop that will not turn it, Home's row following it as anyone turns it, and a desktop without accessibility |
| `Platform.Shared.Tests` | 141 + 1 | PaddleOCR with the real models on lines drawn straight, tilted and at 150%, each read word for word where it was drawn, a reader not downloaded, one found once both its files are there, a reader's character list with an empty entry and an escape only YAML has refused, and the blank columns a word's edges go to; git through the real libgit2, in a folder of its own: changes, commits of only what was picked, a flow's history, what a commit changed, a `.gitignore` that lets back only some files, branches made, checked out and compared, a push one repository fetches and is reset to, through a bare repository standing in for the server, and a remote that is not there or a server on this machine answering 401, 403 or 404, each said as what to change; the global hook, its inputs raised by a stand-in for SharpHook's - what each key typed right after it, or why it cannot be told, a key a program pressed marked, the mouse only while asked for, where each press was, and a gesture made with a button or a key, one input where the cursor is, held back with its release and its repeats; every key, button and notch its hook hears, named as StepinFlow names it; and OpenCV: grouping clicked elements, a template with erased pixels beside a flat patch, on drawn screenshots, one of a single colour refused, whether a picture shows enough to be found again, the match-mode table in §8 on real PNGs in `Assets/`, and PNG and JPEG to and from BGRA - a PNG back exactly, a padded row, grey, colour, a palette with a transparent entry and 16 bits, a JPEG keeping the colour without the alpha at the quality asked for, the thumbnail of a template, a screenshot shrunk to an edge and a template's erased pixels turned white |
| `App.Tests` | 21 | the program itself, on Linux, started as Electron starts it - on an account that has nothing yet and on one it knows, its data folder its owner's alone, a call answered, what happens told, the desktop's permission asked for, and neither a database command nor a web request in its log - and ended by its input closing, by signing out, in the middle of its start, by a kill, also while it makes its database, and with a command still going, the next start finding what was saved; the host's start and stop on both systems - a new database ready before anything else starts, one that cannot give its space back used as it is, an execution left going abandoned, closing stdin stopping the app, a stop asked for elsewhere not waiting for stdin, and an execution still going stopped with its history written before anything else stops; and the documentation's index made beside the start, which a close does not wait for, with nothing that goes wrong in it stopping the app |

```bash
npm run test:backend
npm run coverage:backend
```

Off Windows `test:backend` runs `backend.linux.slnf`, which leaves out `Platform.Windows` and the
two test projects that need the Windows framework - `Platform.Windows.Tests` and
`Architecture.Tests` - for the release's Windows job. `App.Tests` is built as `App` is on each.
Linux's `Desktop` tests, once there are some, stay out of CI too, since Xvfb has no portals or
compositor.

### What they share

`Tests.Shared` holds one fake for each of the 18 ports in `Core/Ports` and one for the network with
Ollama and Discord on it, the tests a fake shares with the real thing, the database each test gets,
pictures to put on the screen, models small enough to know their answers, what a project wrote into
the log, what saves a flow or an execution, and what changes each field of a form. It references
`Core` and `DataAccess` alone: a fake is for what is outside StepinFlow, and one of its own services
does not build there. From before the rule are the fakes `Business.Tests` keeps of some services,
and three here that stand for StepinFlow's own git and OpenCV. Each goes as its area gets its tests
(`PLAN.md`, Tests).

- **`FakeOllama` answers as Ollama does**, from its API's description and, where that says too
  little, its source: models listed, described, downloaded and unloaded, an answer written a word at
  a time, tools called, and each refusal in its own words. OllamaSharp and StepinFlow's services
  talk to it as to the real one.
- **`FakeDiscord` takes a message as Discord does**, with its pictures, and refuses one that is
  empty or too long.
- **OpenAI has none yet.** Its client makes its own connection, so in `Business.Tests` a cloud model
  is played by `FakeOllama` (`CloudPlayedByOllama`).
- **`TestServices` is `Business` put together as in the app**, for the tests of one service: the
  real ones behind it, a database and a data folder of the test's, and only the ports and the
  network faked.
- **A model whose answers are known** is written by the test, small, in ONNX's own format
  (`OnnxModelWriter`). The app loads and asks it as it does the one it downloads.

### A fake passes the tests of the real thing

`Tests.Shared/Ports` has a class of tests for each port whose answers `Business` builds on: windows,
programs, the shell, a browser's tabs, what is at a point, screenshots, permissions and text
recognition. Each system's own service passes them, and so does its fake (`Business.Tests/Fakes`),
which then cannot answer as no PC would. Elsewhere these are called contract tests, and such a fake
a verified one.

- **It changed fakes on its first day.** They listed windows without a title, gave a smaller picture
  at the edge of the screen instead of one with a black rest, read text with a reader that was not
  downloaded, and took a request for a permission that was on.
- **Seven have nothing to compare**: the mouse, the keyboard, the listener, the monitors, what a key
  types, the system's actions and what the window is told. They keep what they were asked, or give
  back what the test put in.

### Windows and programs of the tests' own

**On Windows the windows are on a desktop nobody sees** (`HiddenDesktop`), which Windows makes
beside the person's. No monitor shows it, and only a thread put on it finds its windows, so they are
opened, moved, pressed and closed there while someone works on the PC.

- **Three things it does not have**: a window in front, a picture, and the cursor. The first two are
  the two `Desktop` tests, and that the cursor moves is seen by hand.
- **Two things of Windows' held windows up there, and are left out**: a question about the title
  bar, which for such a desktop may never be answered, while the person's own windows freeze
  (`HiddenForm`), and the input methods, which made a window open seconds late (`HiddenWindow`).
- **The person's own windows stutter meanwhile**, up to three seconds at a time over some fifteen,
  since Windows draws the hidden ones as well.
- **The programs have no window.** Windows opens one on the person's desktop, whoever starts it.
- **Where no one can be at the screen**, as in a service's session, those with a window skip.

**On Linux every service of the desktop is a stand-in that speaks its protocol**, and all that is
StepinFlow's is real, its window scripts and its C library included. On a D-Bus bus of the test's
own are the desktop's RemoteDesktop service with a person who answers its dialog, logind, the
accessibility tree, and KWin or GNOME Shell, for which Node executes the scripts; on a socket, a
Wayland compositor with its monitors and its keymap; and on a PipeWire, the monitors the person
shares.

- **None asks anything of the desktop it is started from** but its keymap, where it has one. The
  addresses and folders StepinFlow would find are the tests' own from the first moment
  (`TestSession`), what a test changes of them is put back (`TestEnvironment`), and its bus starts
  no program that is installed on the PC (`TestBus`).
- **PipeWire is the real one**, a daemon of the test's own, and only the monitor on it is played
  (`FakeMonitor`): its picture in each layout a desktop sends, its pointer, a new resolution, a
  picture marked as broken, and its end, cut off or unplugged. A test can also hold up the thread
  StepinFlow takes the pictures on, as a busy PC does. Where PipeWire is not installed, these tests
  skip.
- **What needs desktop control open starts from `AllowedDesktop`**, a desktop whose person allows
  StepinFlow what it asks.

### The whole app, without its window

`Transport.Tests` makes every call the frontend can make. `TestApp` builds the app from the classes
`Program.cs` calls, each project's own registration (§2), on a database and a data folder of the
test's, and puts a fake in the place of each port that reaches the PC. What can be real is: the
database, git, OpenCV and everything in `Business`. A call goes in as the JSON the frontend sends,
and its answer is read as the frontend reads it. It is what `WebApplicationFactory` is for ASP.NET
Core.

- **A second PC is a second `TestApp`**, and the remote between them a bare folder, which git
  reaches as it does a server.
- **The two pipes are real as well**, under names of the test's own (§2), and their tests are the
  frontend at the other end.
- **Nothing reaches the network.** Ollama and Discord are the stand-ins above, and any other
  address fails as it does on a PC that is offline. So `Repository.connect`, which takes only
  `https://` addresses, is refused here; `GitRepositoryServiceTests` has the rest of it.
- **The app writes nothing outside the test's folder**, which goes when the test ends.
- **The models are left out**, so a test does the same on a PC that has not downloaded them.
- **A form is changed field by field** by `FormFields`, so a field added to a DTO and forgotten on
  its way to the database fails a test that was there before it.
- **A call that does something goes through `DoAsync`**, which insists that it says so.

### The program itself

`App.Tests` starts `App` as Electron does, asks it over its pipes and closes its input
(`TestProgram`). Each test has a home folder of its own, which on Linux is all it takes to keep the
program away from the person's: it finds its data folder and its pipes from `HOME` and
`XDG_RUNTIME_DIR`. Windows has no such way, and there the program would open the database of the
StepinFlow installed on the PC, so these tests skip.

- **It hears nothing of the desktop the tests are started from**, so it asks that one for no
  permission and no dialog opens.
- **What needs that permission is tested inside a host of the test's** (`TestHost`), on both
  systems. It has the services `Program.cs` has, none of them faked, and executes a flow that only
  waits.
- **The models are left out here as well**, so no test waits for the documentation's index.

### The stack

**xUnit v3 and Shouldly**, on Microsoft.Testing.Platform - each test project is its own executable
rather than a dll in a shared runner, which matters with OpenCV, SharpHook and ONNX Runtime all
carrying native bits. TUnit was weighed and passed over: its mutation-testing runner is in preview
and Fine Code Coverage cannot drive it, in exchange for start-up speed this suite would not notice.
FluentAssertions was ruled out because version 8 is a paid licence for commercial use, and a
routine upgrade would put it into a GPL repository. **ArchUnitNET** for the layering;
`FakeTimeProvider` for the clock.

**Fakes are written by hand**, one for each port. Each keeps what it was told, an action as a
readable line - `"move 200,80"`, `"press LeftCtrl+LeftShift+T"` - so an assertion reads like the
flow. A fake recording lines shows a reader what the ports bought; `Received()` shows them a mocking
library.

**The database is real SQLite in memory, one per test**, built by the real migrations - not EF's
in-memory provider, which is not relational, enforces no foreign key, and would leave every delete
rule in §5 unverified. The migrations take a third of a second to build one, so a test program
builds one, and each test gets a copy of it through SQLite's own backup, under a millisecond. The
one trick: an in-memory SQLite database lives inside its connection, so the test opens one, holds
it, and hands EF the connection rather than a connection string. The whole app opens connections of
its own, so `TestApp` gets the same database in a file. A change that is refused, cancelled or cut
short is checked against every row of every table (`EveryRow`), so nothing half saved goes unseen.

**Names are sentences** - `A_missing_required_template_fails_the_search_even_when_others_match` -
and the class names the subject. One class per subject, so
`Engine/Workers/` holds one file per worker rather than four files grouping them by kind. A
class called `SimpleWorkerTests` or `InputWorkerTests` names a bucket, and the `// ====` banners
inside it were doing the work a class name should do - the same mistake as `Parser.Steps.cs`, where
the dot was the symptom and the partial was the thing. It also means a missing file is a visible
gap - which is how the last untested worker got its tests.

### What the wiring needed

- **`backend/global.json` opts `dotnet test` into Microsoft.Testing.Platform**, which the .NET 10 SDK
  requires for xUnit v3. It is read by the `dotnet` CLI before anything builds, so it cannot live in
  code. The switches changed with it: `dotnet test --solution backend.slnx`, and test options after
  `--`.
- **One `Directory.Build.props`.** Test projects are recognised by the `.Tests` suffix and get their
  packages and settings there, and inherit everything else - analyzers, warnings as errors and the
  shared banned list. A test reaching for `DateTime.UtcNow` fails like anything else. Eight files
  have the list taken off them, by name: those that start the app or another program, make the
  hidden desktop, stand in for Wayland or a monitor, or count what a C library holds.
  `Tests.Shared` executes no test itself, so its name ends in something else.
- **`Platform.Linux.Tests` compiles a C file of its own on Linux**, `fake-monitor.c`, with what
  `Platform.Linux` needs for its own (§2, Linux): a monitor agrees with PipeWire how its pictures
  look, which is inline C there as well.
- **xUnit's generated `Main` blocks on a task**, which the banned list refuses.
  `XUNIT_GENERATED_DISABLE_WARNINGS` silences warnings in that generated file and nowhere else.
- **Exit code 8, "no tests ran", is not a failure**, so a project whose tests are all filtered out
  passes.
- **A test that needs a live desktop is traited `Category=Desktop`**, and `Directory.Build.props`
  filters the trait out, so a headless machine never meets one.
  `dotnet test --solution backend.slnx -p:Desktop=true` brings them in.
- **A Linux test that writes a program and starts it executes with no other test beside it**, by its
  `NonParallelCollection`. A program another test starts in that instant holds a copy of every file
  the tests have open, the new one included, and Linux refuses to start a file open for writing. Two
  classes failed that way at random, about one time in seven, until 2026-12-23. The same goes for
  one that changes the environment, or counts the memory C libraries hold: the whole test program
  shares both.
- **The engine's tests wait rather than poll.** The engine keeps the execution's task as
  `Completion`, and the broadcast fake hands back a task for an event - a pause at a given step -
  so a test waits for exactly what it needs and no sleep loop decides how long that is.
- **The snapshot is twenty lines rather than Verify.** Verify 33 fails the build until a project
  declares sponsorship, a licence or an exemption - a statement about the project that is not a
  test suite's to make. `ApprovedFile.ShouldMatch` compares the printed sample flow with
  `SampleFlow.approved.sflw`.

### What they found

Each of these was found by a layer's first run, and none had been reported:

- **`Press Ctrl+1` pressed Ctrl+B.** The key parser used `Enum.TryParse`, which reads `"1"` as the
  enum member at position 1. The recorder writes `Num1`, which is why nobody saw it; a hand- or
  AI-written script did. Its twin was in the script parser: `System 99` was accepted as a system
  action that does not exist.
- **`Wait Until No Image` and `Wait Until No Text` took their Failure branch when the thing went
  away** - exactly when they should succeed - and failed again when it timed out still there. Since
  the wait modes were written.
- **Results were never forgotten.** The walker recorded where a result sat and then dropped that
  same record, so every result stayed readable until its step executed again. Left open while the
  rule was decided, fixed 2026-10-26 - see §8.
- **A start that failed while loading left the engine claimed.** `StartAsync` claims the engine,
  then loads the steps and writes the `Execution` row; a throw there - a database error, or the
  request cancelled - never let go, and every later start was refused as "already running" until
  the app restarted. Layer 5, 2026-10-26.
- **The P/Invoke probe never checked the five calls that move or close windows.** It resolved each
  with `Marshal.Prelink` on the method a `LibraryImport` declares, which is a generated managed
  wrapper rather than the native call, so there was nothing to bind. Planting `PostMessage` for
  `PostMessageW` passed the probe; the test that replaced it binds the generated calls themselves
  and names the missing export. 2026-10-29.

Proving the tests bite: planting two bugs in `ImageSearcher` - the required rule off, the larger
scale ratio instead of the smaller - each failed exactly the test written for it and nothing else.
Taking the engine's fix back out failed its test and no other. Mapping shape-and-brightness onto
the removed `CCorrNormed` failed five cells of the match-mode table.
Adding a column to an entity without a migration failed every `DataAccess` test. A throwaway
architecture rule that is false today failed and named every class that broke it.

### The architecture tests

Seven layer rules, one per project but `App`, each naming what it may not depend on; no OpenCvSharp
or LibGit2Sharp outside `Platform.Shared`, SharpHook only there and in `Platform.Windows`, and
AutoMapper only in `Transport`; `Core` using nothing but the framework; of the flow script, only its
service and the types it shares used outside it, and no database touched by its scanner or its
printer; in `Business` and `Transport`, the ports of the mouse, the keyboard and the listener used
by `Business/Input`'s services alone; and native calls declared nowhere but in the `Native/` folders
of `Platform.Windows` and `Platform.Linux`. A reference to `Platform.Windows` from a plain `net10.0`
project does not build at all, but `Platform.Shared` and `Platform.Linux` are plain `net10.0` too:
`Business` reaching for either would build, and these rules are what stop it.

### Coverage

**98.1% of the lines on 2026-12-31**, Windows and Linux put together: a line counts once a test on
either reaches it. Transport and Core have 99%, Business and Platform.Linux 98%, DataAccess 97%,
Platform.Shared 95%, Platform.Windows 92% and App 90%. Measured over the production assemblies
only - libraries that ship debug information would otherwise be counted as ours - and without the
generated migrations, which the tests execute in full just by building a database.
`npm run coverage:backend` shows less: it measures Windows alone, and leaves `Platform.Shared` and
`Platform.Linux` out.

The aim is 90% at least, and 99 to 100% where that comes easily. What no test reaches stays in the
number, and is most of all:

- **What would touch the PC**, 47 lines: Windows' lock, sleep and shutdown, and the real cursor
  moved.
- **Input monitoring once it is allowed on Linux**, 62 lines, since a test cannot have a keyboard
  plugged in or taken out.
- **What only Windows executes in `Program.cs`**, since no test starts the program there.
- **What answers for something that is not there**: ONNX Runtime's library, a page of the guide
  missing from the program itself, a program that ends between being found and being asked.

A line a test reaches is not yet a line it checks. Before the calls had their tests, 600 bugs were
planted across the code: the tests met 576 and caught 480. Since then one was planted at each of the
927 places in `Transport` that had room for one, and 887 are caught. One is never reached, in the
event pipe's watch for a frontend that has gone; the rest change nothing anyone would see, such as a
buffer's size. The same was done to the code of Ask AI, Discord, the settings and a recording's
draft: 1564 places, 1482 caught. In what talks to Windows and Linux it was 1360 places, 1257 caught,
in the C library that Linux's screen comes through 305, with 247 caught, in the flow script 1836,
with 1799 caught, and in what checks, saves and cleans up flows 1612, with 1518 caught; most of
the rest changes nothing that shows. Of 25 planted in `Program.cs` by hand every one is caught. A
mutation score over everything comes last (`PLAN.md`, Tests).

Not tested yet: the frontend. There is no Playwright and will not be: this product *is* a UI
automation tool, and its end-to-end test is a flow script that tests StepinFlow.

---

## 16. Status

In active development. While the major is 0, every release is an early one.

Working on Windows: the flow builder, the recorder with Review and its plain draft, image search
that survives another monitor and DPI, OCR, sub-flows, validation, Discord notifications, the
execution engine with breakpoints, step into and step over, execution history with the screenshots
leading up to its end, the flow script in both directions, flows kept and committed in a local git
repository, and the AI assistant on a local Ollama model with OpenAI on top. 5155 backend tests.

On Linux, in the releases since 0.10.0 (2026-12-23), flows execute and are recorded on GNOME and KDE
Plasma. The recorder still reads the words on its own bar there, which comes next (`PLAN.md` phase
16.2).

`PLAN.md` holds the open build order. `TODO.md` holds everything deferred.

### Known gaps

- No inputs from CSV, no viewport matrix, no CLI runner - phases 8, 10 and 12.
- The 5.7 forms - template capture and an area's "Contents scale with" - are verified by the build
  and tests but have not been clicked through by hand.
- `ShellCommandValue` can hold a credential in a command line. It is authored rather than read off the
  screen, so it is not currently redacted for AI. Flagged in `TODO.md` rather than folded in silently.

---

## Licence

GPL-3.0-or-later. Copyright (C) 2026 Alex Psychogyios.
