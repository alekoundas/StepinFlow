<div align="center">

<img src="assets/logo/all-indigo/logo.svg" width="120" height="120" alt="StepinFlow">

# StepinFlow

**Record a test once. Run it on every build, at every screen size, against real data.**

A QA tester records what they do to an application. The recording becomes a test that runs
unattended and reports which checks passed — with no selectors, no DOM and no code.

</div>

![The flow builder](assets/screenshots/workflow.png)

---

## What it is

StepinFlow works from **what is on screen** — a template image, or text read by OCR — rather than
from a selector or an accessibility tree. So it does not care whether the thing under test is a
website, a desktop program, or something nobody has written an automation library for.

A test is a **flow**: a tree of typed steps that clicks, types, waits, reads the screen and branches
on what it finds. You build it in the UI or record it, and it exports to a text file you can review
in a pull request.

**Why it exists.** Record-and-replay tools have existed for twenty years and testers do not trust
them, because a recording breaks the first time anything moves and nobody can tell why. Three things
answer that here:

- **A recording is not a test until it has validated.** A QA test that never says whether it passed is
  reported as *inconclusive*, not green — a suite of those proves nothing, and the app says so.
- **A failure is diagnosed, not just reported** — with the screenshots, the template that came
  closest and by how much, and a model that can read your flows and their history.
- **The test is a file in your repository**, reviewable by someone who has never opened the app.

---

## Install

Download the newest version from
[Releases](https://github.com/alekoundas/StepinFlow/releases/latest), for a 64-bit Intel or AMD PC.
After that StepinFlow updates itself.

- **Windows 10 or newer** - the `Setup` exe. It is not signed, so Windows warns about it: pick More
  info, then Run anyway
- **Ubuntu or Debian** - the `.deb`, then `sudo apt install ~/Downloads/stepinflow_*_amd64.deb`
- **Fedora** - the `.rpm`, then `sudo dnf install ~/Downloads/stepinflow-*.x86_64.rpm`

Linux needs GNOME or KDE Plasma on Wayland, and has been tried on Ubuntu 26.04 and on Fedora 45 with
KDE. A program may not see the screen or press keys there by itself, so at the first start the
desktop asks you to allow it. It also asks for your password, so that StepinFlow can hear its
hotkeys: that opens your keyboard and mouse to every program you use, not only to StepinFlow. On
GNOME the steps that use a window also take one sign-out. What Linux still lacks is under
[Status](#status).

The AI features need [Ollama](https://ollama.com/) running, and are off without it.

---

## Features

### Record

- **Record once, decide afterwards** — every click, drag, scroll and keystroke is captured with the
  pause before it and a screenshot at each click
- **Review, then a draft** - every action with the screen at that moment, kept or left out, its
  template's rectangle adjusted, typed text an input; then written into the flow as steps that wait
  for each element, with no question per action
- **Or let a model shape it** - Generate flow sends the draft as a script, with your description,
  to the local model or a cloud one; the answer is read back like an imported file, checked against
  what it may not change, and sent back with the line numbers until it reads cleanly. Typed values
  never leave the machine
- **Check it before it executes** - the script with what the model added or changed marked, the
  tree, the warnings, and "ask for changes" in your own words; nothing generated executes on its own
- **Templates cropped from the recording itself**, so nothing is captured twice

### Build

- **Visual flow tree** — drag steps to reorder or renest, with the move validated before it happens
- **Reusable areas and points** — name a window, a monitor or a region once, reference it from any step
- **Sub-flows** — extract part of a flow and call it from anywhere; changes reach every caller
- **Live validation** — a flow tells you what is broken before you execute it, and the flow list shows
  every flow's error and warning count
- **Teardown is steps** — cleanup written under `End Execution` runs whether the flow passed or failed
- **A flow script** — the whole flow as a `.sflw` text file, exported and imported with a byte-identical
  round trip

### See the screen

- **Image search** — OpenCV template matching with two modes: *shape*, and *shape and colour*, which
  also checks the colour and contrast where the shape matched, for telling an enabled button from a
  disabled one
- **Accuracy per template**, and several templates as alternatives for one thing
- **Four search modes** — best match, every match, wait until found, wait until gone
- **Read text** — PaddleOCR's models over a region, the same on Windows, macOS and Linux, with a regex
  to pull out the part you want. Latin is built in; Greek, Cyrillic, Chinese and others download
  from Settings
- **Portable across screens** — each area says whether its contents scale with the screen's DPI (a
  browser, an app) or with its own size (a game), and every captured pixel carries the DPI it was
  captured at. A template captured at 150% is found at 100%, and in a window that is not maximised
- **Areas that follow a window** — anchor a region to an application window and the coordinates stay
  correct wherever the user drags it

### Execute and debug

- **Breakpoints** — click the gutter beside any step
- **Step into / step over** — step over executes a whole sub-flow and stops after it
- **Pause and continue** mid-execution
- **Live view** — every step as it happens, indented by how deep it ran
- **Execution history** — per-step result, duration, location and closest score
- **Failure screenshots** — nothing is written while a flow goes well; a failure writes the last few
  screenshots leading up to it, each named after the step that took it
- **Discord notifications** from a Notify step, rate-limited so a retry loop cannot flood a channel

![Executing a flow](assets/screenshots/debugger.png)

### Ask

- **Ask about your flows** — a panel beside the page that knows which flow or execution you are
  looking at. It answers by querying your own flows, executions and the app's documentation through
  tool calls, rather than being handed a dump, shows what it reads as it goes, writes the answer as
  it comes, and a step it names opens in the editor
- **Explain an execution** — what failed, the closest match, and what to change
- **A model on your machine, OpenAI on top** — every AI feature runs on Ollama locally; screen
  content never goes to a cloud model unless you switch it on, a recording's request shows you
  the lines read off your screen before it goes, and credentials are never shown to a model

---

## Step types

Twenty-one step types in six groups. Any step that can fail has **Success** and **Failure** branches, so
a flow handles its own problems rather than stopping.

| Group | Step | What it does |
|---|---|---|
| **Control** | Wait | Pause, for a fixed time or a random range |
| | Loop | Repeat its children a number of times, or forever |
| | Break | Leave a loop or a check it sits inside and carry on after it |
| | Sub-Flow | Execute another flow and come back |
| | End Execution | Finish, passed or failed, with a reason — and execute the cleanup written under it |
| | Marker | A named divider — becomes a heading in the script |
| **Input** | Move Cursor | Move the cursor to a point, a found image, or an earlier step's result |
| | Click | Click where the cursor is |
| | Drag and Drop | Drag between two locations |
| | Scroll | Scroll where the cursor is |
| | Keyboard | Type text, a CSV column, or send key combinations |
| **Window** | Focus Window | Bring an application window to the front |
| | Resize Window | Resize a window |
| | Move Window | Move a window |
| | Close Window | Close a window |
| **Perception** | Search Image | Find a template image on screen |
| | Search Text | OCR a region, optionally extracting with a regex |
| **Decision** | Check Value | Test what an earlier step produced |
| **System** | Command | Execute a shell command and check its exit code |
| | System Action | Lock the PC, put it to sleep, shut it down, or cancel that shutdown |
| | Notify | Post a message to Discord |

A move or a drag can be positioned from a **named point**, a **found image**, or **another step's
result** — which is what makes a flow survive the window moving. A click and a scroll act where the
cursor is, so every step in the script is one line saying one thing.

---

## How it works

Three processes, talking over two named pipes, which on Linux are Unix sockets:

```
 Electron main  ──"stepinflow-request"────►  .NET host      request / response
       ▲                                          │
       │        ──"stepinflow-broadcast"──────────┘         server → client push
       │
  React renderer
```

The **.NET host** owns the database, the screen, the mouse and the keyboard. **Electron** is the
shell and the bridge; the React renderer never talks to .NET directly. The IPC envelope is protobuf
and the body is JSON, so adding a new DTO never touches the `.proto`. Requests are routed by a
hand-written switch — one line per action, so a duplicate route is a compile error and F12 reaches
the handler.

### The execution engine

A flow is walked with an **explicit stack**, not recursion — infinite loops make recursion depth
unbounded, and a stack gives pause, resume and step-into almost for free.

The walker that decides which step comes next executes nothing: it is handed each step's result. So
the most intricate code in the repository is also the cheapest to test.

### The backend layering

```
App ──→ Transport ──→ Business ──→ DataAccess ──→ Core
 ├────→ Platform.Shared ────────────────────────→ Core
 ├────→ Platform.Windows ───────────────────────→ Core
 └────→ Platform.Linux ─────────────────────────→ Core
```

`Business` holds the domain — validation, the flow script, the execution walker, the searcher — and
**cannot reach native code**, because it references none of the platform projects. The ports it
calls (`IScreenshotService`, `IMousePlatform`, `IGitService` …) are declared in `Core`. Each
platform project binds them to its own adapters, and `App`, the composition root, picks the
projects: the shared one, and the Windows or the Linux one by the framework it is built for.
`Transport` is how a request gets in and cannot reach the machine either. That boundary is what
keeps the domain testable without a screen, and it is where the Linux port slotted in: its first
step added `Platform.Linux`, with a stand-in for every adapter, and changed no line of `Business`.

It is enforced three ways rather than by convention: the target framework, a banned-API list that
makes `Process` and `DllImport` a build error outside the platform projects, and architecture tests.

See [PROJECT.md](PROJECT.md) for the full architecture.

---

## Tests

**5155 backend tests**, and four of the layers found a real bug on their first run — `Press Ctrl+1`
pressing Ctrl+B, `Wait Until No Image` failing exactly when the image went away, `System 99`
parsing as a system action that does not exist, and an engine that refused every start after one
failed while loading.

- **Architecture tests** turn the layering above into failing tests
- **Hand-written fakes** for every port, recording what they were told as readable lines —
  `"move 200,80"`, `"press LeftCtrl+LeftShift+T"` — so a test reads like the flow it drives
- **A real SQLite database per test**, built by the real migrations, and a test that fails if an
  entity changes without one; a change that is refused or cut short has to leave every row as it was
- **Every call the window can make**, all 151, from its JSON to its answer, through the app's own
  services, a real database and real git; only the PC and the network are faked
- **The whole program on Linux**, started as Electron starts it: a new account, a call answered, a
  clean close and a kill, each in a home folder of the test's own
- **Real windows on Windows, on a desktop nobody sees**, so they open, move and close while someone
  works on the PC; on Linux, stand-ins that speak D-Bus and Wayland as GNOME and KDE do, and
  monitors shared through a real PipeWire
- **A fake passes the same tests as the real thing**, so it cannot answer as no PC would
- **Ask AI end to end**, against a stand-in that speaks Ollama's own API: answers arrive word by
  word, tools are called, downloads report how far they are, and no test reaches the network
- **The flow script** round-trips byte for byte and row for row, against an approved sample file a
  person has read, and each mistake in one is reported at its word
- **Template matching on real PNGs** against the real OpenCV, so the table of match scores in
  PROJECT.md is a test rather than a claim
- **98.1% of the lines covered** on 2026-12-31, counting Windows and Linux together

```bash
npm run test:backend
npm run coverage:backend
```

---

## Tech stack

| Layer | Technology |
|---|---|
| Shell | Electron 45, electron-builder, electron-updater |
| UI | React 19, TypeScript 6, Vite 8, React Compiler, React Router 7 |
| Components | PrimeReact + PrimeFlex, CodeMirror 6 for the flow script |
| State | Zustand (UI), TanStack Query (server) |
| Forms | React Hook Form + Zod |
| Backend | .NET 10, a hand-written IPC dispatcher, AutoMapper |
| Data | EF Core 10 + SQLite |
| Input | SharpHook — global hook and event simulation; on Linux the desktop's RemoteDesktop service sends the input |
| Vision | OpenCvSharp4 template matching, PaddleOCR PP-OCRv5 on ONNX Runtime |
| Capture | GDI on Windows, PipeWire on Linux |
| AI | Microsoft.Extensions.AI with tool calling, OllamaSharp, OpenAI |
| Docs search | ONNX Runtime embeddings, Microsoft.ML.Tokenizers, USearch vector index |
| IPC | Named pipes, Unix sockets on Linux, protobuf-net ↔ protobufjs |
| Tests | xUnit v3 on Microsoft.Testing.Platform, Shouldly, ArchUnitNET, FakeTimeProvider |
| Coverage | coverlet + ReportGenerator |
| Code quality | .NET analyzers with warnings as errors, BannedApiAnalyzers, ESLint 10 + typescript-eslint |

**DPI-aware, everything in physical pixels** — a flow authored on a 150% display executes correctly
on a 100% one.

---

## Getting started

### Requirements

- Windows 10 or newer, or Linux with GNOME or KDE Plasma on Wayland
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 22.13 or newer
- On Linux also what StepinFlow's screen library is compiled with, and SharpHook loads. On Ubuntu:
  `gcc pkg-config libpipewire-0.3-dev libwayland-dev wayland-protocols libinput10 libxt6t64`
- [Ollama](https://ollama.com/) running, for the AI features. Without it they are off; a model can
  be downloaded from Settings, AI

### Run in development

```bash
git clone https://github.com/alekoundas/StepinFlow.git
cd StepinFlow
npm run setup
```

`setup` installs both npm projects and downloads the model files the assistant's documentation
search and the recorder use. Then start the backend from Visual Studio (`backend/backend.slnx`, with
`App` as the startup project) and press F5 in VS Code with **StepinFlow** picked in Run and Debug:
it builds Electron, starts Vite, opens the app, and stops Vite when you stop. `npm run dev` does the
same from a terminal, and `npm run dev:spawn` has Electron start the backend itself. The SQLite
database is created on first run and migrations are applied at startup.

On Linux, where there is no Visual Studio, use `npm run dev:spawn`, and stop it by closing the
window, since Ctrl+C can leave the terminal waiting. On an Ubuntu desktop Electron first refuses to
start this way, and [its error](https://github.com/electron/electron/issues/42510) names the file of
its sandbox that has to belong to root.

### Build a release

Releases come from the **Release** workflow on GitHub: Actions, Release, Run workflow, and pick
patch, minor or major. It tests on Windows and on Linux, tags the commit, creates a draft release,
and puts the Windows installer and Linux's deb and rpm on it. Publishing the draft, once every job
is done, is the release. `npm run package` makes the same installers locally, for the system it is
on, in `release/`, without publishing them. On Linux the rpm needs `rpmbuild`, from Ubuntu's `rpm`
package.

### Useful scripts

| Script | What it does |
|---|---|
| `npm run setup` | Both npm installs and the model files |
| `npm run dev` | Vite and Electron, against the backend running in Visual Studio |
| `npm run dev:spawn` | The same, with Electron starting the backend through `dotnet run` |
| `npm run build` | The frontend, the backend for this system and Electron into `dist/` |
| `npm run package` | `build`, then an installer in `release/`, not published |
| `npm run test` | Every backend test project, then the type checks |
| `npm run test:backend` | Every backend test project; on Linux, the ones that build there |
| `npm run coverage:backend` | The tests with coverage, as an HTML report in `backend/coveragereport/` |
| `npm run typecheck` | The frontend's and Electron's type checks |
| `npm run lint` | ESLint over the renderer |
| `npm run models` | Fetch the model files that are missing |

---

## Documentation

| File | What is in it |
|---|---|
| [PROJECT.md](PROJECT.md) | The whole application — architecture, data model, execution, search, AI, tests |
| [flow-format.md](backend/Core/AiDocuments/Reference/flow-format.md) | The `.sflw` flow script grammar, with the AI documents a model is given |
| [SampleFlow.approved.sflw](backend/Tests/Business.Tests/FlowScript/SampleFlow.approved.sflw) | A flow script using most of the grammar, checked by a test |
| [PLAN.md](PLAN.md) | What is left to build, in order |
| [assets/logo/](assets/logo/) | The logo in its colour schemes |
| [TODO.md](TODO.md) | Everything deferred |

---

## Status

In active development. While the version starts with 0, every release is an early one.

On **Windows** the builder, recorder, image and text search, sub-flows, validation, notifications,
the execution engine with its debugger, and the AI assistant all work.

On **Linux**, since 0.10.0, flows execute on GNOME and KDE Plasma: StepinFlow takes screenshots,
moves the mouse, types, listens for its hotkeys, starts and ends programs, finds, moves, resizes and
closes windows, finds browser tabs, and locks, sleeps and shuts down the PC. Still missing there
([PLAN.md](PLAN.md), phase 16):

- **A clean recording**, which comes next: flows record on both, the text you type and the names of
  what you click included, but StepinFlow's own recording bar shows in the screenshots
- **GNOME with a display scale above 100%**, where the mouse reaches only part of the screen
- **Typing a character the active keyboard layout does not have**, such as an emoji
- **Switching the keyboard layout from a flow, on KDE**, which does not always work
- **Desktops still on X11**, such as Linux Mint's own, Xfce and MATE, and a download for Arch and
  SteamOS

The flow script round-trips both ways — export, import, export again, byte identical — from the
editor's Export and the Import page, which reads a file and says what it would do before saving
anything. CSV inputs, the viewport matrix and the CI runner are next on the roadmap.

---

## Licence

[GNU General Public License v3.0 or later](LICENSE).

Copyright (C) 2026 Alex Psychogyios.

StepinFlow is free software: you can redistribute it and modify it under the terms of the GPL as
published by the Free Software Foundation, either version 3 or (at your option) any later version.
It is distributed in the hope that it will be useful, but **without any warranty** — without even the
implied warranty of merchantability or fitness for a particular purpose.

In short: fork it, change it, use it. If you distribute a modified version, that version has to be
open under the same licence.
