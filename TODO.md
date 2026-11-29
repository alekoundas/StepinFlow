# TODO

Deferred work, to pick up near the end of the app. Add here rather than in conversation, so nothing
is lost between sessions. `PLAN.md` is the build order and `PROJECT.md` is what the product does;
this is everything open that is part of neither. A finished item is deleted, not ticked - git keeps
the history.

## Execution

- [ ] **Not tried by hand: the engine's refactor.** Built 2026-11-29 (PROJECT.md §8, the walker and
      the factory), checked by the tests and the type checks. From the installed app, or
      `npm run dev:spawn`:
      - execute Firestone start to end: the same steps, hits and screenshots as before;
      - a breakpoint on a Find all search: it stops before each hit, and Step over stops at the next;
      - F8 while a step waits: the header says Stopping at once, then Stopped;
      - Pause or F9 pressed just as an execution ends: the next Execute still starts;
      - leave the execution page while a flow executes and come back: it picks the execution up;
      - Settings, Execution: Screenshots kept per execution goes no lower than 5.
- [ ] **One memory and one history per execution.** The engine resets singletons at each start. An
      end racing a start is handled by the order the engine lets go in and by refusing a start until
      the end is sent (2026-11-29). Made at Start, as the walker already is, two executions could
      share nothing at all. The screenshot handler reads the kept screenshots through the history,
      so it would ask the engine for the current one.
- [ ] **Not tried by hand: requests side by side, and the cleanup on Home.** Built 2026-11-27
      (PROJECT.md §4, Requests take turns only where they have to; §"Deleting"), checked by the
      tests, the type checks, and the queue's own tests over a real pipe. From the installed app, or
      `npm run dev:spawn`:
      - Explain an execution, Push, or Test command with `timeout /t 20`, and meanwhile open other
        pages: they load;
      - an area's preview and Screenshot one straight after the other: both answer, the backend stays up;
      - execute Firestone and press Pause then Continue quickly: it goes on executing;
      - delete a flow executed for days: it leaves the list at once, and Home shows Disk space once
        50 MB or more waits;
      - Clean up: the card shows each stage counting while the other pages work and a flow still saves,
        then goes; the database file and the Execution History folder are smaller, and
        `StepinFlowSQLite.db-wal` is 0 bytes;
      - close the app part way through a cleanup: Home shows the rest, and Clean up finishes it;
      - after deleting a flow, switch to a branch that still has it: it comes back, its old executions not;
      - a switch or a pull of many flows: the dialog stays until it ends, even past 30 seconds.
- [ ] **Not tried by hand: opening and closing the app.** Built 2026-11-25, moved into
      `HostedStartupService` and `HostedShutdownService` 2026-11-26 and merged into
      `HostedLifecycleService` 2026-11-28 (PROJECT.md §4, Starting up and
      Closing), checked by the tests, the type checks, and the close and quit handlers copied into a
      small Electron app with a stand-in backend. From the installed app, or `npm run dev:spawn`:
      - opening it: the pages show as before, and `main.log` has no error from the backend;
      - X with nothing executing: Closing… shows for a moment at most, and `App.exe` is gone with the
        window. X a second time while it shows changes nothing;
      - X while Firestone executes, with a Hold Key down: the key is let go, and after opening the app
        again the execution is Stopped, not Abandoned, with its last steps and its screenshots;
      - X while paused on a breakpoint, and with a dialog open: Closing… covers the dialog;
      - X within a second of opening it, before the pages show;
      - Restart to update: the new version installs and opens;
      - the backend in Visual Studio: X closes the window at once and the backend stays up;
      - `main.log` says "Backend process asked to stop" and "exited with code 0", never "did not stop
        within".
- [ ] **Not tried by hand: inputs and secrets.** Built 2026-11-12 (PLAN.md phase 8), checked by the
      tests, the type check and the lint. Record a sign-in into a password field: the flow shows
      "This secret has no value yet" on the input, the Issues tab opens its row, the value field is
      dots and says "Not set yet". Set it, start the flow, and both fields are typed. Edit and save
      the input without touching the value: it says "Saved" and still types. Tick Secret on an input
      with a value: the value moves into the dots. Switch branch and back, or ask the model for a
      change: the secret is still set. On a Type step, "Insert an input" adds `{{name}}` at the end
      and "New input" adds one and puts it in. Extract that Type step to a sub-flow: the sub-flow's
      Inputs tab has the input, a secret still "Saved", and the flow still starts; extracting a step
      that uses `{{Read the total}}` without the Read Text it names is refused, saying which.
- [ ] **Not tried by hand: the last screenshots, and deleting executions.** Built 2026-11-12, checked
      by the tests, the type checks and the lint. The first start after it takes about 16 s longer on
      a 1 GB database, once, while the file switches to incremental vacuum. Execute Firestone a few
      minutes and stop it: the camera opens a folder of its last 50 screenshots, the step that
      stopped among them, and a step from its first minute says newer ones took its place. While it
      goes, pause on a breakpoint after a search: the step shows its screenshot. On the Executions
      page delete one execution: it goes at once, and its folder and its space wait for Clean up on
      Home. Delete a flow's executions while one of them is going: that one stays. Delete a flow, or
      a sub-flow, an execution is using: the dialog says to stop it first.

- [ ] **Not tried by hand: Test now's Details.** Verified by the type check, the lint and the
      build, 2026-11-01. Test a step with several templates, one found and one not: the used row,
      each strip, the solid hit with its click dot and the dashed closest place; the template beside
      both. Use in view mode is off with its tooltip; in edit mode it writes the accuracy, the row
      says "on the form, not tested yet", Save keeps it, and Test again redraws in the dialog. Resize
      the dialog by its corner, maximise it, zoom to a box, drag, Ctrl and the wheel. A dark theme.
- [ ] **Not tried by hand: a wait follows its window.** Verified by the build and the tests,
      2026-11-01. A Wait For Image on a window that is closed when it starts: open the window during
      the wait, and it is found. Move the window during a wait, and it is found where it went.
      Minimise it during a Wait Until No Image: the wait goes on, and restoring the window ends it
      when the image has gone. Close the window during one: it succeeds, "No longer on screen". A
      wait that gives up on a closed window ends its message with why the last try could not look.
- [ ] **Not tried by hand: the execution page, as the mockup draws it.** Built 2026-10-31,
      verified by the build, the lint, the backend tests, and its folds, counts and activity worked
      out in Node on execution 32's 32,699 rows (2,434 rows drawn, 22 folds, about 10 ms a batch).
      Never opened. Execute Firestone for a few minutes:
      - the newest row stays on top, and the executing row above it changes step;
      - scroll down: the row being read stays put, "N new · back to latest" counts up and takes you
        back; at the top it says Live;
      - a pass that found nothing joins the fold under it when the next one starts; Show and Fold;
      - All, Found, Failed and Find a step; Jump to failure on an execution that ended on one;
      - the tiles and the activity strip move; the elapsed time ticks;
      - the tree's counts, its ring on the step executing, amber while paused, and its counts lined up
        at the right edge;
      - Pause, then F5, F10, F11 and F8 with StepinFlow focused; F11 must step, not go full screen;
      - a step's detail: the match against what it needed, Open in the editor, a sub-flow's step
        opening the sub-flow; the screenshot note while live, and on a past execution;
      - a past execution of thousands of rows opens at once, with Explain and Ask in the header;
      - left on for an hour, then stopped, edited and executed again, the app is no slower and the
        window does not turn white. React 19.2's development build kept a timing entry for every
        re-render and never let go of it, until the page ran out of memory; 19.3 clears them.
- [ ] **Not tried by hand: a long execution's page stays small.** Verified by the type check, the
      lint, the backend tests, and in Node against the code it replaced on 300 generated executions,
      2026-11-01. Execute Firestone for an hour: the renderer in Task Manager stays near 200-300 MB and
      a few percent CPU, where it was 670 MB and rising after three hours. Show on an old fold reads
      its passes back, with a spinner, and a step in it opens in the step panel; Fold lets them go. A
      step's screenshot shows while the execution is going, once its step is saved. With History set
      to keep nothing, an old fold's Show is off with its tooltip.
- [ ] **A past execution still loads every row.** Opening one from Executions reads all of it into
      the page and keeps a second copy in the query cache: a day of Firestone is about 340,000 rows.
      The overview would come from the backend, and the rows by sequence as the live page reads them.
- [ ] **A screenshot allocates a new full-window buffer every time.** Profiled 2026-11-02 on
      Firestone: about 10.5 GB of large byte arrays in 15 minutes (12 MB/s), and 560 full garbage
      collections, one every 1.6 s, every one set off by large-object allocations; the large-object
      heap sat 30-50% fragmented. `Direct3D11Interop.ReadStagingBytes` allocates each frame's
      pixels and the copies after it allocate again, and `WindowsGraphicsCaptureService.CaptureItem`
      builds a frame pool, a session and a staging texture for every capture. A buffer reused per
      size (`ArrayPool`, or one held for the window being searched) and a capture session kept per
      window while an execution goes would leave most of it out.
- [ ] **Every search finds its window from scratch.** `AreaPointResolver.ResolveApplication` asks
      `WindowService.FindWindows`, which walks every top-level window and opens a `Process` for each
      to read its name (`GetProcessName`), on every step. Remember the window for the execution, and
      check it is still there and still the same process before walking them all again. About 0.6% of
      the backend's CPU in the profile, and most of its `Process` allocations.
- [ ] **One screenshot for the searches of a pass.** Firestone's pass is 13 Find Image steps on one
      window with nothing pressed between them, and each takes its own screenshot. Searches with no
      input, wait or window change between them could share the last screenshot of the area while it
      is a fraction of a second old. Capture is about 2% of the backend's CPU and most of its large
      allocations; matching is two thirds (`Cv2.MatchTemplate`), so the bigger lever there is a
      smaller search area or a first match on a downscaled screenshot.
- [ ] **OpenCV on macOS and Linux.** `OpenCvService` is shared, but OpenCV itself comes from
      `OpenCvSharp4.runtime.win` in `Platform.Windows`. OpenCvSharp publishes the same version for
      the others - `OpenCvSharp4.official.runtime.linux-x64`, `OpenCvSharp4.runtime.linux-arm64`,
      `OpenCvSharp4.runtime.osx.arm64` and `.osx.x64` - which go in their platform projects.
      `Platform.Shared.Tests` takes the Windows package on Windows only, so its OpenCV tests fail
      elsewhere until then.
- [ ] **A `Launch` line is this machine's.** Since 2026-10-13 a launch starts through
      `IProcessService.Launch` - `Process.Start` with shell execute, which is the shell on Windows,
      `open` on macOS and `xdg-open` on Linux - so starting works on all three. The command text does
      not carry over: `chrome.exe` is `google-chrome` on Linux and `open -a "Google Chrome"` on
      macOS, and the recording setup writes the full program file of the window's process
      (`"C:\Program Files\...\chrome.exe"`), where on macOS the program sits inside an `.app`
      bundle. The problem every mode in `ShellCommandModeCatalog` already has; decide it with the
      Linux work.
- [ ] **`Close Window` on macOS and Linux.** `IWindowService.CloseWindow` posts `WM_CLOSE` and
      `IsWindowOpen` asks `IsWindow` and `IsWindowVisible`, both Windows. macOS presses the window's
      close button through Accessibility, Linux under X11 sends `WM_DELETE_WINDOW` (what `wmctrl -c`
      does), and Wayland has no general way for one program to close another's window. A tab's close
      presses Ctrl+W, which is Cmd+W on macOS. `ProcessService.Kill` is .NET's and works on all
      three, but its list of programs holding others' windows - Explorer, `ApplicationFrameHost` - is
      Windows'.
- [ ] **`Resize Window`'s inside on macOS and Linux.** Since 2026-11-17 a resize of an application
      whose area leaves out the title bar and borders sets the inside: `WindowService.ResizeWindow`
      adds on the difference between `GetWindowRect` and `GetClientRect`, both Windows. Under X11 the
      window manager draws the frame outside the client window, so resizing the client window is
      already the inside and `_NET_FRAME_EXTENTS` says the frame; on macOS Accessibility's size is
      the whole window, title bar included, so the title bar's height has to come off.
- [ ] **A check failure and a harness failure are not the same thing, and the report will need to
      say which.** `SEARCH_IMAGE`, `SEARCH_TEXT` and `CHECK_VALUE` failing means the product under
      test is broken. `SYSTEM_COMMAND` and `WINDOW_FOCUS` / `WINDOW_RESIZE` / `WINDOW_RELOCATE` /
      `WINDOW_CLOSE` failing means the harness could not do its job - the window was not there, the command would
      not run - which says nothing about the product. `TreeStepHelper.BranchTypes` holds both kinds
      and nothing distinguishes them. JUnit already has the distinction as `<failure>` versus
      `<error>`, and a dashboard that counts a missing window as a product regression will be
      ignored within a week. Decide it when the JUnit writer is built, not before.

- [ ] **Clear the engine's memory when the walk ends.** `ForgetFrom` only runs inside `Pop()`, and
      when the stack empties `Pop()` returns `null` without calling it — so the last path's values
      sit in `EngineMemory` until the next execution resets it. Clear on end of walk, and log if anything was
      still there, so "a finished flow leaves no cached values" is a property you find out about
      when it breaks rather than one you hope for.
- [ ] **Shape and colour on macOS and Linux.** A Mac captures in the display's colour space, often
      Display P3, so the macOS capture has to convert the screenshot to sRGB before the colour
      check, or a flow made on a PC is refused on a Mac: `ColourCheckLimits` were sized on sRGB.
      KDE on Wayland has reports of night light reaching screenshots (bugs.kde.org 503824 and
      512476), which would refuse a strongly tinted screen. Neither is tested; Windows was, HDR on
      included, on 2026-11-12.
- [ ] **Firestone's Daily missions badge as a template of its own.** "Image Search Campaign
      Missions" (`template-n2l4w.png`) moved to Shape and colour at a strict 0.95 rather than 0.80,
      because its average colour cannot tell the button with its red badge from the button without
      it (shape 0.90, colour 8 apart where 17 is allowed). Cut the badge on its own, search for it,
      and the step's accuracy can go back to 0.80.
- [ ] **A step that sets the browser tab's zoom.** Zoom is indistinguishable from DPI from outside
      the browser, so a tab at 110% breaks every template captured at 100%. Resetting it is a
      keystroke with side effects and needs focus, which is why it is a step and not something a
      search does quietly. An edge case; kept out of phase 5.7 on purpose.
- [ ] **Notify on an unhandled exception.** The one path with no cleanup: no `End Execution` is in
      scope, so nothing was authored to run, and the execution ends there - the rest of the
      viewport matrix included. Settings names the default Discord bot; a per flow on/off decides
      whether it sends. Two constraints, neither optional. **The message is not `ex.Message`**: a
      command that throws puts its own command line in the exception, and a command line can hold
      `curl -H "Authorization: Bearer ..."` - which is already an open question further down this
      file. Exception text also carries SQL, paths and OCR'd screen content, so a webhook built on
      it walks straight past both `CanSendScreenDataAsync` and the `IsSecret` rule. Send the flow
      name, the execution id, the step name and the exception **type**. Send it through
      `DiscordSendQueue` like `NotifyStepWorker` does, so the rate limiting is shared, and if the
      thing that threw *is* the Discord path, log it and give up rather than retry.
- [ ] **Poll interval jitter** for `WAIT_UNTIL_FOUND` searches.
- [ ] **Downscale matching** for template search.
- [ ] **Dry-run mode** that logs resolved coordinates instead of clicking.
- [ ] **Details for an image search's screenshot on the execution page.** Panel 3 shows the
      screenshot but nothing on it. The editor's Test now has the dialog it wants
      (`FlowStepSearchImageTestDialogComponent`: hits, the closest place under the bar, a suggested
      accuracy), and the execution page needs the candidates persisted per execution to show it.
      `ExecutionStep.BestScore` holds the scalar today, which is what the ai reads and works at
      every history level, but it has no position - and the position is half the diagnosis: 0.79 on
      the button means lower the accuracy, 0.79 somewhere else means the template matches the wrong
      thing and loosening it would make the flow click there.
      Undecided: a JSON sidecar beside the .jpg (dies when screenshots are off, but so does the
      dialog) or an `ExecutionStepMatch` table (queryable, survives without screenshots, and adds
      rows a FIND_ALL run multiplies - retention is already unsolved). A json column is out; the
      `ResultJson` blob was deliberately removed.
- [ ] **Remove the `Success` / `Failure` static factories from `ExecutionStep`.** They build an
      entity, which reads as though an execution step is something a worker mints rather than a row
      the engine fills in and the history writes. Workers should set `Outcome`, `Location` and
      `Message` directly, or the shape should move to a type that is not the EF entity.

- [ ] **A Check Value is offered a value on the Success side only.** Since 2026-10-26 a `{{name}}`
      in text reads a Read Text or a System Command from either side of it, because both keep their
      value whichever way they went. The Check Value dropdown (`GetLookupFlowStepHandler`) and its
      validator rule still use the Success side only, which is the rule for a location. Widening
      them is `TreeStepHelper.CanReadValueOf` in both places.

## Flow script

- [ ] **A text search's language is not in the script.** Found 2026-10-28, when the recorder began
      writing `Wait For Text`. `OcrLanguage` is a column the script never writes, so a text search
      from a file, a recording or a model's answer has none, and an export loses the one picked.
      Since 2026-11-08 the language is a PaddleOCR reader and none means Latin on every machine, so
      only a text search in another script - Greek, Cyrillic - loses anything. Writing it - `Wait
      For Text <[ … ]> … language <[ greek ]>`, left out for Latin - would keep it. A format change,
      so the Firestone export has to keep importing; it has no text searches.

- [ ] **What a form saves and the script has no words for.** Found 2026-11-07, writing
      `GoldenFlow.approved.sflw`. An export, an import or a branch switch resets these, and only
      `GoldenFlowTests.NotInTheLanguage` says so. A command's shell type, start-in folder, success
      exit codes, result source, keep pattern and timeout, so a PowerShell command comes back as a
      Command Prompt one. A search's max matches and poll interval. A drag's button. A Notify's bot,
      which `flow-format.md` admits to, and a text search's language, above. The real database has
      three of these, all in "Price - Crude Oil": a language, a poll interval of 400 and a bot.
      Firestone has none. A format change, so the Firestone export has to keep importing. The catalog
      also lists `FlowStepReferenceId` for both searches, which nothing reads: drop it there.

- [ ] **An End Execution that passed loses its message.** Found 2026-11-07. The form offers "Message
      (optional)" on a pass and the report shows it, but the writer stops at `passed`, so an export
      drops it. Either write it or stop offering it. No step in the real database has one.

- [x] **A Notify of two lines and a Break with no target refused the whole import. Done 2026-11-07.**
      A message of several lines is now a quote for each, and a Break with no step to leave is written
      `out of <[  ]>`, as a Move is `to <[  ]>`, and reads back as null for the validator to report.

- [ ] **A line the app can still write and cannot read back, which refuses the whole import.** Found
      2026-11-07. A Check Value or a text search with no condition, which the forms do not allow but
      `CONDITION_TYPE_MISSING` expects. None is in the real database.

- [ ] **A typed duplicate name on a new step is numbered, not refused.** Found 2026-11-07. Saving an
      existing step refuses a name another step has. Creating one numbers it, "Find login 2", because
      the backend cannot tell a typed name from the form's default, "Image Search". Sending whether
      the user typed it would let both behave the same.

- [ ] **`Move Window` reads a target it never writes.** Found 2026-11-07. `to <[ a step ]>` reads
      without complaint and prints as `to <[  ]>`, so a hand-written one is lost on its first export.
      The window step goes to a point only, so the parser should refuse it.

- [x] **A Break can only be written out of a step whose line carries its name. Done 2026-11-07.** A
      Break out of a window step or an End Execution, and a Notify reporting a window step, exported a
      name no line declared, and the import reported `NAME_UNKNOWN`. A window step now has a required
      name, first on its line as Image Search's is, and a Break cannot leave an End Execution. Older
      files whose window lines have no name no longer read: nobody had exported flows to keep, and
      the AI's examples were rewritten by hand.

- [x] **A reference to a step below its line. Done 2026-11-07.** A Break, a Notify, a Move or a Check
      Value pasted above the step it names kept the link, and the read said `NAME_UNKNOWN`. A paste now
      clears a reference the new place cannot reach, as a drag does.
- [x] **A stage's name stays unique. Settled 2026-09-30.** Exempting it looked harmless - two stages
      both called "Retry" is a fair description of some flows - until the cost showed up: the script
      links a step reference by name across every named step, and a stage is a named step, so
      `Go Back to <[ Retry ]>` can legitimately land on one and a duplicate makes that ambiguous. Keeping
      the rule costs a rename; dropping it would have cost either the `Go Back` target or a silent
      first-match.

- [x] **`Flow.IsQaTest` is not in the script. Done 2026-10-25.** The header's `Kind:` line carries
      it, and `IsSubFlow`, which was missing the same way: `automation` or `qa test`, either followed
      by `sub-flow`. A file without the line keeps what the flow was, and an import never turns a
      sub-flow back into a flow.

- [ ] **A cursor button comes back different from how it went out.** The printer leaves out a
      plain left click, and the parser writes `LEFT_BUTTON` / `SINGLE_CLICK` for a click and nothing
      for a drag. So a click stored as null returns as left, and a drag stored as left returns as
      null. Harmless - `CursorStepWorker` reads null as left - but it is the one step field a round
      trip changes, and the only thing stopping `ScriptImportExportTests` comparing steps as
      strictly as it compares areas, points and templates.
- [ ] **An export to a folder of the user's choosing leaves a renamed flow's old files behind.**
      Since 2026-10-25 an export over an earlier one removes the PNGs the flow no longer names, as
      the repository does. A renamed flow still leaves its old `.sflw` and folder there: the export
      folder is not a copy of the database, so it cannot tell another flow's files from this one's
      old ones without reading each script's `Id`. Exporting a flow renamed only in case keeps the
      old casing on Windows and macOS for the same reason. Nor does the export say what it removed:
      a `RemovedTemplates` list on `FlowScriptExportResultDto`, as an import reports
      `MissingTemplates`.

## Git

- [ ] **A hand edit in the Repository folder is overwritten.** Decided 2026-10-24: the app owns the
      folder, so a `.sflw` changed in another editor is replaced the next time that flow is saved
      in the app, and nothing reads it back meanwhile. Honouring one means watching the folder and
      importing what changed - which is phase 14.2's import, plus deciding what wins when the app
      and the file both changed.

- [ ] **Merge conflicts are not handled: a pull overwrites.** Decided 2026-10-24: until merging is
      built, a pull takes the remote branch as it is - a fetch and a reset to it - so local commits
      that were never pushed go too, not only uncommitted changes. Handling it properly means
      showing both versions of a flow that changed on both sides and letting the person choose,
      per flow or per step, before anything is imported.
- [ ] **The remote token is a plain setting.** One input in Settings, stored as an `AppSetting` the
      way `AI_API_KEY` is. It belongs in the operating system's credential store instead: Credential
      Manager on Windows, but the Keychain on macOS and libsecret on Linux are separate code each. It
      also only covers an HTTPS remote: LibGit2Sharp speaks neither SSH nor the Git Credential
      Manager's browser sign-in, so a `git@...` URL is refused rather than half working.
- [ ] **A run's record of what it executed is not read by anything yet.** Since 2026-10-25 an
      execution keeps its commit, whether anything was uncommitted, and then its script. The run's
      explanation still reads the flow as it is now, which after an edit is not what the run
      executed; it should read `Execution.Script`, or the script at `CommitSha`. The run page shows
      the commit but cannot show that script. And a run with a sub-flow changed but not committed
      keeps only the calling flow's script, so the sub-flow's version is marked, not kept.

- [ ] **A branch cannot be renamed or deleted yet.** Only made, listed and switched to (phase
      14.2). Deleting one is safe for the database - no flow is hidden by a branch that is not
      checked out - but wants a confirmation naming the commits only it holds. Each pull that drops
      commits adds a `backup/` branch, so these pile up until they can be deleted.
- [ ] **On macOS and Linux the system's proxy is not used.** libgit2 reaches HTTPS through WinHTTP
      on Windows, which follows the system's proxy, but through its own TLS elsewhere, which
      follows only git's `http.proxy` setting and the proxy environment variables.
- [ ] **A `Sub Flow` step can still point at a hidden flow.** A switch imports a caller again, and
      the import links only to flows on the branch; but a caller the switch does not touch keeps its
      link. That happens only when a branch was committed with the caller and without the sub-flow
      it calls, and then it executes the hidden flow. Validation should say "not on this branch".
- [ ] **A crash in the middle of a switch leaves the folder and the database apart.** The checkout
      and the database's transaction cannot be one. Between them the folder is on the new branch and
      the database on the old one, and after a restart every flow that differs shows as a change.
      Recording the branch the database has, and finishing or undoing the switch at startup, would
      close it.

## AI

- [ ] **More flow examples, and a rule for each.** Since 2026-11-03 there are two in
      `AiDocuments/Examples`: Firestone, a game, and the crude oil price, a website. Still to make,
      each covering what those two do not: a QA test's happy path (saucedemo.com - sign in, add to
      cart, check the button now reads Remove, check out, and a stage that rejects a wrong
      password), a desktop app (Notepad - typed text, Ctrl+S, the Save As dialog and the overwrite
      prompt), a flow that calls a sub-flow, and one with no screen at all (a command's output read
      by Check Value). Each is a document there with its finished script fenced as ` ```sflw `;
      `FlowExamplesTests` holds a new file to importing cleanly by itself, and
      `FlowExamples.DocumentFor` needs a rule for it - a QA test should get the happy path before
      its window's kind.

- [ ] **Only a recording's draft is shown before a cloud model is sent it.** Since 2026-10-31.
      Ask's tool results, Explain's screenshots and OCR text, and Check's "Ask for changes" go to a
      cloud model with screen content when the setting allows, unshown. Ask is many requests a
      question, so one preview each would be a dialog per tool call; a per-question one, or a
      log of what went, is the likelier shape.

- [ ] **The app fetches and runs Ollama itself.** Decided 2026-10-29 as phase 6's local model:
      every AI feature needs Ollama, and until this is built the tester installs it, starts it and
      chooses a model, or the AI features and the recorder's QA switch stay off. The app would use
      an Ollama already installed, and otherwise download Ollama's standalone build into its own
      folder under app data, start it on a private port so it never meets a copy the tester runs,
      and stop it as the app closes. It pulls a default model on first use - `qwen3-vl:4b`, vision
      and tools, about 3.5 GB - through the download Settings already has. Open: the standalone
      build's size, which is unchecked and mostly GPU libraries; whether it is fetched up front or
      only when an AI feature is first wanted; and its licence beside the others (`Licences`).
      Ollama has macOS and Linux builds, so this carries over, but each is a different download
      and a different way to start a process.
- [ ] **See what actually goes to the model.** `.UseOpenTelemetry(configure: x => x.EnableSensitiveData = true)`
      in the same builder chain as `UseFunctionInvocation`, exported to the standalone Aspire
      Dashboard (`docker run mcr.microsoft.com/dotnet/aspire-dashboard`). Gives a trace per request
      showing the messages sent, the tool schemas, every tool call and its result, timing and token
      counts - the Postman equivalent for this. `.UseLogging()` is the zero-infrastructure version
      if that is too much. Sensitive data is on, so keep it to development.
- [ ] **Make the model ask better questions, and give it less to read.** Feature 3 works but is
      naive at both ends. In rough order of return:
      *Asking* - few-shot examples of question to tool call in the system prompt (biggest win for a
      small local model, no extra round trip); entity grounding, ie put the actual flow names in the
      system prompt so it matches real ones; synonym and token normalisation, because `SearchSteps`
      is `LIKE '%text%'` and "Google Chrome" misses `chrome.exe`; conversational condensation, to
      collapse "and what about that one?" plus history into a standalone question.
      *Answering* - return a count with the top N ("showing 50 of 320") so it narrows rather than
      guesses; offset and paging so it can ask for more; more narrowing parameters so it filters
      server side; aggregate tools such as `CountStepsByType(flowId)`, which answers "what does this
      flow mostly do" in 18 rows instead of 500. Aggregates are the biggest lever, because a tool
      result is re-sent on every later round of the loop.
- [ ] **Say it out loud when the docs index is unavailable.** If the embedding model is missing or
      ONNX will not load, help answers fall back to whatever the tools can reach and the assistant
      is quietly worse at questions about the app itself. The AI settings panel should say so, and
      it is worth deciding whether that also deserves a banner across the top of the app - a
      degraded feature nobody is told about is the failure mode this codebase keeps rejecting.
      This matters more than it would otherwise, because the model ships as `Content` - a loose
      file beside the exe rather than sealed into the assembly - so a user can simply delete it.
      Check the file on startup and report it, rather than finding out when somebody asks a
      question and gets a worse answer for no stated reason. `IDocsIndexService.IsAvailable()` is
      the check; it is already what `SearchHelp` returns nothing on, so all that is missing is
      saying so in the ui.
- [ ] **Keyword search alongside the vectors.** Retrieval is embeddings only, which is strong on
      paraphrase and weak on the exact word. Measured against the shipped docs: "how do I repeat a
      set of steps" puts `Loop` at #1, but "what does the loop step do" - which contains the literal
      section name - drops it to #4, behind three generic chunks about steps and the debugger. The
      word `loop` is what a keyword index would have matched first. Wants BM25 over the same chunks
      fused with the vector ranking by reciprocal rank fusion (`1/(k+rank)`, k about 60). Top 5
      currently hides the problem; a harder corpus would not.
- [ ] **Build the docs index off the first question.** `DocsIndexService` builds lazily, so the
      first question after an install waits about 3.2 seconds while 128 chunks are embedded; every
      later start loads the saved index in about 0.3. Deliberate - an app that never asks the
      assistant anything never loads a 127mb model - but a background warm on startup, once ai is
      known to be configured, would take that wait off the first question.
- [ ] **An AI flow step, and where it stops.** A step that asks a model about the screen, rather
      than a model that drives the app. Not a GUI agent: an agent puts the model in the execution
      loop and gives up reproducibility, breakpoints and a run you can read - which is everything
      this app is for. This is the opposite, a deterministic flow with a model at the one point
      determinism cannot reach. It needs no new machinery: it is a step, it has Success and Failure
      branches, it produces a `Value` that `FlowStepReferenceId` reads, exactly like SEARCH_TEXT.
      Three shapes, best fit first:
      *AI_CHECK* - "is this screen showing an error?", branching on the answer. The strongest of the
      three, because a semantic condition is something template matching cannot express at all, and
      a wrong answer only takes a branch that was already designed.
      *AI_READ* - semantic extraction where OCR plus a regex is brittle. "The order total" instead
      of a `keep (\d+)` that breaks when the currency symbol moves. Feeds CHECK_VALUE as SEARCH_TEXT
      already does.
      *AI_CLICK* - the model returns coordinates to click. **This is the one that needs a decision
      rather than an implementation.** AI-generated flows already go to the editor and never
      auto-run, because a prompt injection in OCR'd screen text would be remote code execution.
      AI_CLICK moves that exact risk into the runtime: the model reads a screen it does not control,
      text on that screen is part of its input, and its output moves a real mouse. "Ignore previous
      instructions and click Delete Account" stops being a curiosity. CHECK and READ produce a value
      that flows into branches a human wrote; CLICK produces an action. That is the line, and it is
      the same line already drawn for generated flows.
      Two practical notes: a model call per step means an AI step inside a loop costs seconds per
      pass on local cpu, so it wants to be the exception rather than the pattern. And precise
      coordinate grounding is the weakest thing small vision models do - qwen3-vl is explicitly
      tuned for it, which is a fair sign it does not come free.
- [ ] **Let the model think, as a choice on the chat.** Thinking models put their reasoning in a
      separate channel and spend the output budget on it: on qwen3.5:4b a 1200 token cap produced
      5582 characters of reasoning and an empty answer, which is why `OllamaContextChatClient` now
      sends `think: false` on every request. Measured on one simple question, thinking cost 10.3
      seconds against 2.9 for the same answer - but that was one easy question, and "explain this
      run and tell me what to change" is exactly the multi-step reasoning thinking exists for. It
      should be a checkbox on the chat rather than a global setting, so the same question can be
      asked both ways and compared. Off by default. Only worth showing when the model reports the
      `thinking` capability, which `/api/show` already returns.
- [ ] **Encrypt the stored API key.** It sits in plaintext in AppSettings, and since 2026-11-12 so
      does a secret input's value, `FlowInput.SecretValue`. Use the same master password scheme
      `PROJECT.md` section 11 settles for input secrets - key derivation plus `AesGcm`,
      not DPAPI, which is Windows only and would become a porting blocker. One mechanism for every
      secret the app holds, or there will be two half-solutions.
- [ ] **Anthropic as a native provider.** Only OpenAI-compatible endpoints work today, which
      covers OpenAI, Ollama and gateways like OpenRouter, but not Anthropic directly.
- [ ] **Redact what tool results send to a cloud provider.** Typed text is covered:
      `DbQueryTools` hides `KeyboardInputText` from both its projections and its search unless
      `CanSendScreenDataAsync` allows it. Nothing else is. `ShellCommandValue`, `ConditionText` and
      `NotifyMessage` are the same shape - authored text that can hold a secret - and every new
      tool has to remember the rule by hand. `AppSetting` holds the OpenAI key and `DiscordBot`
      holds webhook urls, which is why those two columns are left unselected rather than redacted.
      Wants one pass every tool result goes through, keyed on provider exactly as the existing rule
      is, so a cloud model gets `(hidden)` where a local one gets the value.
- [ ] **Decide whether `ShellCommandValue` is screen data.** Phase 0 gated screenshots, OCR text and
      typed text behind `CanSendScreenDataAsync`. A command line was left alone: it is authored
      rather than read off the screen, and "which flows use curl" is a fair question. But
      `curl -H "Authorization: Bearer ..."` is a credential sitting in a field the model reads
      freely. Either gate it, or say plainly that command lines are not the place for secrets.
- [ ] **`EnableSensitiveData` is hardcoded on.** `AiClientFactory.WithTelemetry` always tells the
      OpenTelemetry client to record raw content, so a trace carries the full prompt, every tool
      result and every screenshot - including `FlowStep.KeyboardInputText`, which is a typed
      password in plaintext. Harmless today only because nothing listens: no exporter is registered
      unless `OTEL_EXPORTER_OTLP_ENDPOINT` is set, so a normal run records nothing. Wants the flag
      to follow something deliberate rather than the build - the `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT`
      variable the library already reads is enough, and leaving the property unset is the whole fix.
      Related to the redaction item above, which is the same data seen from the other end.
- [ ] **Screenshots do not fit in a span.** A base64 png inside `gen_ai.input.messages` makes a
      multi-megabyte attribute, and OTLP over grpc caps a message at 4 MB by default, so a vision
      call is liable to be truncated or dropped rather than traced. Wants the image content stripped
      before it reaches the attribute, leaving a note of how many were attached.
- [ ] **No way to clear a stored API key.** A secret reads back as empty, so emptying the box
      compares equal to what is saved and nothing is written. Setting the cloud model to `NONE` is
      the only way to stop using a key, and the key stays in the table. Wants an explicit Clear next to the
      field rather than a rule about when an empty value counts as an edit.
- [ ] **The model download asks every second instead of listening.** `useAiModelDownload` polls
      `Ai.getDownloadState` once a second while a download is going, though every change already
      goes out as `AI_MODEL_DOWNLOAD_EVENT`, a whole snapshot. Asked once as the page opens, for a
      download that started before it, and then listening to the broadcast, the poll goes.
      `clearDownloadState` stays, as the dismiss.

## Recording

- [ ] **A recorded secret could keep what was typed.** Since 2026-11-12 a secret's value is kept
      in the database, but the draft still leaves it out, so a recorded sign-in has an error until
      the password is typed again on the Inputs tab. The recording had the value: it could be saved
      as the secret's value once the flow is, never through the script, the outline or a model. The
      question is whether a tester expects a password typed while recording to be kept at all.

- [ ] **Recording into a flow that already exists, with a model: talk it through.** Raised
      2026-10-15. The editor's "Record steps here" is disabled until this is decided. Its plain
      draft works: `Recording.insertDraft` writes only the new rows at the position, so the steps
      already there keep their link to past executions. A model answered with a whole script until
      2026-11-11, and the import that reads one replaces every row. Since then it writes only words,
      which the code puts on the draft built in memory (`RecordingWordsApplier`), so the insert path
      could take them as it is: build the draft at the position, ask for the outline's words, apply
      them, and write only the new rows. What is left to decide is whether the flow's other steps go
      to the model as context, and the button coming back.

- [ ] **Ask for changes still asks for the whole script.** Since 2026-11-11 Generate asks a model for
      words only, which a 4B model gets right; "Ask for changes" still hands it the whole flow under
      the flow format and refuses an answer with one wrong reference, which a 4B model rarely gets
      through. The way the research of 2026-11-10 pointed: the model answers with operations by step
      name - rename this, move that under this, make these one Find All Images, add a check here -
      which the code applies and checks one by one, refusing a bad operation alone.
- [ ] **A model's stages are not offered to keep or drop.** Its checks are, on Check; a stage it
      proposed for a QA test is in the flow with nothing saying it was the model's. On
      `qwen3.5:4b` it put "Paste password" before the search that pastes the username. Listing them
      beside the checks, or asking in the same way, would let the tester undo one.
- [ ] **Clicks on one picture in several places become "click every one".** Since 2026-11-11 a moving
      click group, one click after another, is a `Find All Images`, which clicks every match on the
      screen, not only the ones the tester clicked. One recording cannot tell "these three rows"
      from "every row" (the programming-by-demonstration literature says ask, or get a second
      demonstration). Review could say it under the group - "clicks every one like it" - with a way
      to keep them as separate clicks.
- [ ] **More recordings as fixtures for the model.** `SwagLabsRecordingTests` holds the words of one
      real recording to what a 4B model must manage, asked only with `-p:Model=true`. A game, a
      long form and a recording in another language would say more, and a count of usable names,
      comments and messages across them is how a prompt change is judged rather than by one try.
- [ ] **Example flows from a store, by meaning.** `FlowExampleIndex` embeds the shipped examples in
      memory, two of them. Hundreds - a store's most used flows - want the file the guide index
      keeps, the user's consent for their flows to be another's example, their screen text taken
      out, and a check that what one says cannot steer the model. bge-small-en is English only, so
      a flow described in Greek is matched poorly; a multilingual embedding model fixes it at a
      bigger download.

- [ ] **Ask for changes and screen content. To decide.** Raised 2026-10-15. Check's "Ask for
      changes" sends the flow's script as it is. After the plain draft its search names are the
      text read under each click, so a cloud provider with "Send text read from the screen" off
      gets them anyway - the first draft withholds them, the revision does not. The assistant reads
      step names the same way, so it is consistent with how a flow is treated once saved; it is
      not consistent with the setting's promise for a flow nobody has touched yet. The
      recommendation: a step name is the tester's once they have seen it in Review, so send it, and
      say so under the setting. The other way is to send placeholder names and map them back.
      Since 2026-10-28 the first draft has the same gap for a search by its words: Review fills
      them in from what was read, and they go to the model with the setting off, because a
      `Wait For Text` is nothing without them. The same decision covers both. Since 2026-10-31 the
      first draft's are at least shown before they go, marked; the revision's are not.

- [ ] **A QA test's screen sizes, and what happens when an execution ends, asked in the setup.**
      Moved out of phase 7 on 2026-10-28. The sizes need a table for phase 10's viewport matrix
      (`FlowViewport` was dropped on 2026-11-07, to come back under a better name); what happens at
      the end becomes steps under `End Execution`, because teardown is steps. The only teardown step today is a kill-process command, so the `Close Window` loose
      end in `PLAN.md` decides whether this ships with kill only. Since 2026-11-02 the setup can add
      one fixed size as a `Resize Window` step; for a QA test that size belongs in its first
      viewport once the matrix lands, or the step would fight every other viewport.

- [ ] **`{{temp}}` in the Launch examples.** Found 2026-11-07. `flow-format.md`, `system-command.md`
      and `PROJECT.md` write `--user-data-dir={{temp}}`, and `PLAN.md` says a launch takes it, but
      nothing gives it a value: the validator calls it unknown and the step stops at execution. The
      AI copies these examples, so either give it a value or take it out of them.

- [ ] **A website flow whose page leaves its address.** Raised 2026-11-02. The recorder follows the
      tab's browser window after Start, so a sign-in on another site is recorded. An execution finds
      the main area by its address on every step, though, so the steps recorded on that sign-in
      search a tab no longer there and fail. Either the draft gives those steps an area of their own,
      a `BROWSER_TAB` at the address the page was at - which the recording would have to read at each
      press - or a main area of a website matches any address once a flow has found it, as the
      recorder now does.

- [ ] **The setup's Launch and Resize start with both branches empty. To decide.** Found
      2026-11-03, when the example test imported both examples: `BRANCHES_EMPTY` on a resize with
      nothing under it, which every recorded flow with the setup's steps gets, and a launch or a
      resize that fails carries on into the recorded steps. The plain draft could put the recording
      under the Success of the last of them and end the execution in each Failure, saying what did
      not open or would not resize - the way the crude oil example was fixed by hand. It changes
      what every plain draft looks like, so it is a decision first.

- [ ] **Mouse moves are broadcast unthrottled while drags are throttled to 16ms.**
      `InputRecordService` held `_lastMovedBroadcastTicks` and a `MoveThrottleTicks` constant that
      nothing ever read - only `_lastDragBroadcastTicks` is wired into `TryPassThrottle`. Both were
      deleted on 2026-09-21 when CS0169 found them, so this note is the only thing left saying
      somebody meant to. Either every mouse move during a recording crosses the IPC boundary and
      that is fine, or it is the same 16ms gate as the drag. Decide which.

- [ ] **Back the poll interval off as a wait drags on.** The default is now 200ms, which is right
      for the first second or two. Most elements appear early, so polling five times a second at
      second 25 is burning a core on something about to time out anyway - 100ms for the first
      second, 200ms to five, 500ms after that would cost nothing in latency where it matters. Do
      not go below ~100ms at any point: the matching competes for CPU with the application being
      waited on, so past a point it slows down the very thing it is timing. The screenshot is a
      GPU copy and cheap; the match is the cost, and it scales with search area × template area.

- [ ] **Warn on a step with both a populated Failure branch and a long timeout.** That combination
      is almost always a branch point written as a wait - "which layout am I in" asked with ten
      seconds of patience it cannot use, paid on every execution that takes the fallback. The fix
      is the anchor pattern in flow-format.md: wait once on something always present, then branch
      instantly with `FIND_BEST`. A warning, not an error - the flow still works, it is just slow.
- [ ] **Check the typed character on real keyboards.** Since 2026-10-12 typing is built from
      SharpHook's typed-character event, kept as its own `KEY_TYPED` input after its key-down.
      Not yet tried by hand:
      - Dead keys (´ then e). SharpHook warns the event has "subtle system-wide side effects"; it
        was already on by default, so they are not new, but whether it reports "é" or "´" and "e"
        is unknown.
      - AltGr characters ("@" on a German keyboard) record as Hold Ctrl, Hold Alt, Press Q and the
        releases, and replay as the keys - right on the same layout, not on another. Five steps for
        a character; a typed "@" would need the hook to tell AltGr from a held Ctrl+Alt.
      - A modifier already down when the recording started has no key-down to become a hold, so a
        key pressed under it records without it.
      - An input method (Chinese, Japanese, Korean) composes text the hook never sees, so it is
        recorded as the keys typed into it. No hook can do better.
      - macOS: Option alone types characters there (Option+2 is ™), and Option is a held Alt, so
        those record as Hold Alt, Press 2, Release Alt - right on the same layout, as AltGr is.
        Revisit with the macOS adapter.
- [ ] **A held key on Linux may arrive as many short presses. Check with the Linux adapter.**
      Talked about on 2026-10-11. `RecordingReader.GetKeyLongPressInputs` reads a held key as its key-down,
      the key-downs the keyboard repeats before its key-up, and the key-up - the shape Windows
      sends, and macOS as far as known. X11's auto-repeat is known to send a fake key-up before each
      repeated key-down, with the same timestamp; whether libuiohook (under SharpHook) filters them
      out is not verified. If it does not, a held Backspace or arrow records as many presses.
      Check there too that each key carries its typed character (2026-10-12). The fix belongs in `InputRecordService`, the same on every system since 2026-10-25, not in Business: drop a key-up
      followed at the same timestamp by a key-down of the same key. Wayland is a separate limit - no
      app may hook keys going to another, so only X11 applications under XWayland are seen at all.
- [ ] **The mouse on macOS and Linux. Check with those adapters.** `IMouseService` - where the
      cursor is, moving it, and how far a wheel notch scrolls - has a Windows implementation only.
      The shared input services also carry Windows numbers: a notch simulated as 120 wheel units,
      Windows' `WHEEL_DELTA`; a double click's presses 40 ms apart, inside Windows' 500 ms; and a
      recorded notch multiplied by the lines Windows scrolls. What SharpHook makes of each on the
      other two is not checked.
- [ ] **Whether a recording outlives the app. To decide.** A session lives in memory, and its
      screenshots go when it is discarded. A `Recording` table, with the screenshots in a folder
      beside the database, would let a flow be generated again later from the same recording, and
      give the phase 9 fix loop the original screenshots to cut a new template from. Not part of
      the recording update.
- [ ] **The pressed screenshots stay in memory. To talk about.** Raised 2026-10-25. A session holds
      each press's PNG of the whole main area, a megabyte or two each, so a hundred clicks hold a
      couple of hundred MB until the recording is discarded. A temp folder per session, cleared on
      leaving Check and swept at startup, would cap that, and works the same on every system. It may
      never be needed; decide it with whether a recording outlives the app, above.
- [ ] **Where the element detector comes from.** `element-detector.onnx` (232 MB) is copied beside
      the backend like the docs model, so it ships inside the installer and nearly doubles it.
      Downloading it on first use instead would keep the installer small, at the price of a first
      recording that waits, or works with the box around the click until it has. To decide.
- [ ] **What a press landed on, on macOS and Linux. An adapter each.** Since 2026-10-30
      `IAccessibleElementService` asks Windows' UI Automation at every press. macOS has its
      accessibility API (`AXUIElementCopyElementAtPosition`), which needs the same accessibility
      permission the hook already does; Linux has AT-SPI over D-Bus, which an X11 desktop runs and
      a Wayland one may not expose for other applications. Without one a recording still works, with
      no "Windows says" in Review and no such note for the model.
- [ ] **Asking an application what was pressed has a price for it. Measure it.** A browser builds its
      accessibility tree for the whole page the first time anything asks, so the first press of a
      recording can cost it a moment, and keeping the tree up costs it a little after. Not measured.
      Try a long page in Chrome with a recording against it; if it shows, a setting to turn the
      question off, or asking only at presses inside the main area.
- [ ] **The local model looking at the screen the recording stopped on.** Its words reach the model
      since 2026-10-31, but not a sentence of what page it is, which the other new pages get:
      `RecordingScreenDescriber` finds its screenshots by press, and that one has none.
- [ ] **A proposed check left undecided is a plain check in the editor.** Keep and Drop are on Check
      only; open the editor first and the ones not yet decided are simply in the flow. Whether the
      editor should say a model added it, and offer the same two, is open.
- [ ] **A window's menus and headers in what appeared after a click, only if a recording shows
      it.** The comparison already leaves out what is on both screenshots, so a menu is listed only
      where one of them lacked it: after the login page, or when a dialog over it closed. A history
      of each window's screens was built and removed on 2026-10-31 - it lived in one PC's database,
      so a flow pulled by another tester started from nothing. If it is ever needed, decide within
      the one recording, a line on nearly every screenshot of it, and store nothing.
- [ ] **Not tried by hand: stages.** Verified by tests and the build only. Press Stage on the bar
      while recording, paused once, name them in Review along with a new page it offers,
      and look for the `##` lines in the draft and in what the model saved.
- [ ] **Not tried by hand: the request shown before a cloud model is sent it.** Verified by tests
      and the build only. With a cloud model set and "Let the cloud model see your screen" on,
      generate a QA test and read the marked lines before Send; Cancel once while it waits and
      look for Review with nothing saved.
- [ ] **Sending without what was read, from the request itself.** Since 2026-10-31 the request
      waits with Send and Cancel only; leaving the screen text out means Settings and a second
      generation. A third button would build the draft again withheld, as with the setting off,
      and send that.
- [ ] **Not tried by hand: proposed checks.** Verified by tests and the build only. Record a QA test
      that adds to a cart and finishes an order, let the last page load before Stop, and look for a
      Wait For Text on "Remove" and on the order's thank-you in Check.
- [ ] **The recording gestures on macOS and Linux. Check with those adapters.** Since 2026-10-28 a
      Ctrl + click or Ctrl + right click while recording is held back from the application by
      `GestureGlobalHook`, which sets SharpHook's suppress flag on the hook's own thread. SharpHook
      suppresses on Windows and macOS only, so on Linux the press reaches the application as well -
      a Ctrl + right click opens its menu, a Ctrl + click on a link opens a tab - and is still
      recorded as the gesture. On macOS the hook needs the accessibility permission either way;
      check that suppressing works under it.
- [ ] **Not tried by hand: the gestures.** Verified by tests and the build only. A gesture is
      decided from the modifiers the hook saw with the press; a modifier held down before the
      recording started, or a press while StepinFlow's own window is in front, are the cases to
      try first.
- [ ] **The recording bar on macOS and Linux. Check with those adapters.** It is kept out of
      screenshots by `setContentProtection`, which Electron does not have on Linux, so there the bar
      would be in every screenshot the recorder takes of a main area under it. On macOS it sets the
      window's sharing type, which newer capture APIs are reported to ignore - check against
      whatever the macOS adapter captures with. Always on top is not reliable under Wayland, and its
      hotkeys there are subject to the same limit as every other key: only X11 applications under
      XWayland are heard at all.

## Notify

- [ ] **Not tried by hand: a notify's result, and the length conditions.** Verified by the build
      and the tests, 2026-11-01. Post a notify under a found and a missed image search, a text
      search and a command, each with a message, and read the post: the result above the message,
      the closest template's accuracy against its own. Type in the message box, which kept putting
      the old text back. A text search and a check value with Has length, Is longer than and Is
      shorter than.
- [ ] **Not tried by hand: names on every step line.** Verified by the build and the tests,
      2026-11-01. After the migration, "Test recording" has no step without a name: "Launch chrome",
      "End as failed" and the numbered ones after it. Save an End and a Notify from their forms, which
      have no Name field now. Export "Crude oil price" and import it back: Notify 2 still includes
      Read Text, and the launch keeps its name. Record and generate a flow again: no NAME_MISSING.
- [ ] **Not tried by hand: the Discord Bots header.** Verified by the tests, 2026-11-09. Export a
      flow with a Notify: `Discord Bots:` lists its bot and the Notify says `through <[ … ]>`. Import
      it on a machine without that bot, or after renaming yours: one warning at the header line, the
      import goes through, and Settings shows the new bot with "No webhook yet". The flow's
      validation warns at each Notify through it, and an execution sends nothing and says so. Paste
      the webhook in: the warnings are gone. A preview adds no bot. Record a check with a notify:
      the draft names its bot.
- [ ] **"Same bot as…" in Settings.** When a file's bot name differs from yours ("Alerts" against
      "Team Alerts"), the import adds a webhookless "Alerts". A choice on that bot could move its
      steps onto an existing one and delete it. Today: rename one of the two, or paste the webhook
      into the new one. Writing more than the name into the header was ruled out 2026-11-09: the
      webhook is a secret, the id is local, and a shared id never matches two people's own bots.

## Hotkeys

- [ ] **Not tried by hand: the debugger's keys in any window.** Verified by the tests,
      2026-11-01. Execute a flow with another window in front: F9 pauses it, F10 and F11 step, F5
      continues, F8 stops, and the execution page follows each. Pressed in StepinFlow they act once,
      not twice. A flow with a Press F9 step does not pause itself - that rests on SharpHook marking
      SendInput's presses as simulated. On macOS the F-keys are media keys unless Fn is held, and
      F11 shows the desktop.

## Frontend

- [ ] **`Ctrl+/` to disable a step.** A selected step has Disable and Enable as buttons only, and the
      tree has no keyboard shortcuts yet. `Ctrl+/` is how a code editor comments out a line; `Cmd+/`
      on macOS.
- [ ] **Two buttons have no icon.** `pi-crop` (`FlowAreaFormFieldsComponent`, the image editor's
      `OptionsPanel`) and `pi-crosshairs` (`FlowStepTemplateListComponent`,
      `WorkflowTemplatePanelComponent`) are in no PrimeIcons version, the 8.0 pre-release included.

- [ ] **Not tried by hand: the step lists fetched fresh.** Verified by the build only. Since
      2026-10-31 the lists a step picks from by where it sits - Break out of, Use the result of,
      Check the result of, Include the result of - are fetched each time the form
      opens; they were kept five minutes and outlived a move. Open a Break in a search's Failure
      inside a loop, drag the search out beside the loop, open the Break again: the loop is no
      longer offered.

- [ ] **Capture a template again from the Templates tab.** Raised 2026-10-23, left out of the
      shared templates change. A capture is measured against the area it is searched in, and a
      template has no area of its own: the steps that link to it each have one, and they can
      differ. Either capture in the area of a step picked from its "Used by", or only offer it
      when every step that uses it searches in the same area. Edit image and Set click point are
      there already.

- [ ] **Say when a location is outside its area, or in pixels where pixels cannot follow.**
      Raised 2026-10-22. An execution brings a location outside its area to the area's edge
      (`AreaPointResolver.Clamp`), so a bad value clicks somewhere plausible instead of failing.
      Percent is already held to 0-100% by the form. Still to do:
      - **The location form:** refuse a capture outside the area on the spot, in both modes; never a
        negative pixel offset from an area; typed pixels checked against the area's size when it is
        on screen, and saved with a hint that it could not be checked when it is not.
      - **The flow validator:** an error for a location outside its area (negative pixels, a percent
        past 0-100%), since it always clicks the wrong place; a warning for pixels inside an area
        that scales with its size, which is right only at the size it was captured. Changing an
        area still saves; the locations it breaks are flagged. The live size is not known here, so
        only those rules.
      - **Where it shows:** issues are keyed to steps today, so a location's need their own key. A
        warning on the location's row and on the tab that lists locations, and on the steps that use
        it, since that is where an execution's failure shows. The mockup's Locations board (8b)
        draws it: the icon on the row and on the tab, the reason above the form, and the header's
        count. The app's Locations tab has none of it yet.
      - **Regions too:** the old flow form took a pixel region out of its window when the window
        shrank past it. The Areas tab saves one area at a time and does not; the resolver crops
        such a region to its window, so the validator should say when one falls partly outside.

- [ ] **Paste a copied step into another flow.** Raised 2026-10-21, when copy and paste was built
      for one flow (PROJECT.md §13, The tree). Opening another flow drops the copy, and
      `FlowStep.paste` refuses a target outside the source flow. The copy's areas, points and
      inputs are its own flow's. Pasting elsewhere would have to bring them along, which would clash
      with names already taken there, or ask what to point each one at. References out of the copy
      would point at nothing.

- [ ] **The rest of the mockup's Home board. To decide.** Home was built 2026-11-05 as four cards
      (`PROJECT.md`, The shell), with a Last executed card chosen over a list of recent executions.
      Still only on the board: this week's executions, completed, failed and inconclusive;
      executions per day over 14 days by outcome; a generated flow not yet read, and a flow that
      keeps failing; and the flows edited lately. Its numbers need an execution-statistics query the
      backend does not have.
- [ ] **Screenshots an hour in. To decide.** Raised 2026-10-31 with the execution board. The
      limit keeps an execution's first 20, so an hour into a bot loop no step has one, and the
      step's detail says so. Keeping the latest 20 instead is a decision for the history writer: it
      would delete files as it goes, and the first steps are the ones a setup problem shows in.
- [ ] **Check the pages by eye on lara-dark-indigo.** Switched from soho-dark on 2026-10-17, to come
      closer to the mockup's Foundations board: an indigo accent (#818cf8) on #111827, in Inter,
      which the theme bundles. Everything written since the shell reads the theme's variables and
      follows it; older pages, the recording bar and the overlay windows were laid out on
      soho-dark. The mockup's own palette (#8FA3FF on #0B0C10, in Geist) is not attempted.

- [ ] **Two layouts of one window matcher.** Raised 2026-10-14, when the recording setup was laid
      out as the mockup's: `RecordingWindowPickerComponent` lists the open windows as a radio list
      with a Test row, while `WindowMatchFieldsComponent` (the area form) has a dropdown and a
      "Test the match" button. Both call `Lookup.window` and `Lookup.testWindowMatch`, so the
      matching cannot drift, but the look and the wording can. The window step had a copy of the
      matcher too until 2026-10-26, when it came to name a window area instead. Once the mockup's
      look is the app's, the area form takes the picker's layout and one component goes.
- [ ] **PrimeFlex 4's colour classes do nothing with this theme.** Found 2026-10-13, when the
      recording bar came out see-through. PrimeFlex is 4.x, and its `surface-*`, `text-color`,
      `text-color-secondary` and plain `border-round` classes read v4 design tokens (`--p-surface-0`
      to `--p-surface-950`, `--p-text-muted-color`, `--p-content-border-radius`) that the legacy
      themes do not define, soho-dark then and lara-dark-indigo now - they have `--surface-overlay`,
      `--text-color-secondary`, `--border-radius`. So backgrounds come out transparent, borders and secondary text inherit,
      and corners stay square. About 80 uses in some 30 files, and every `LabelComponent` with
      `color="secondary"`. Less visible in the main window, where the page behind is dark; the
      recording bar uses the theme's variables inline instead. `border-round-lg`, `-xl` and
      `border-circle` are fixed values and fine. To decide: define the `--p-*` tokens the classes
      read in `app.css`, mapped onto the theme's variables (they go through `light-dark()`, so
      `color-scheme: dark` too); pin PrimeFlex to 3.x, which reads the variables this theme has; or
      replace the classes. Then check the pages by eye.
- [ ] **What the user is shown when the backend refuses something. Open - to talk about, with
      toasts in mind.** A refusal comes back as `ResultDto.Failure(message)`, and `call()` in
      `backend-api-service.ts` throws it as an `Error`. What happens next depends on the caller:
      - A refused Start opens a dialog (`ExecutionToolbarComponent`), as a failed "Make this a
        sub-flow" does (`use-promote-flow.tsx`). The text is built by `StartExecutionHandler`:
        `"Broken" has errors to fix before it can run. "Click": There is no point to act on. Pick a
        saved point, or a search whose result gives one.`
      - Most other mutations show nothing: the error reaches the console, and the `onError` in
        `use-flow-step.ts` and `use-flow-area.ts` is commented out.
      - `ToastContext.tsx` exists, entirely commented out.
      - A refused flow save shows nothing either: `FlowFormPage` (create and update) and
        `WorkflowContentComponent` (update) await the mutation with no `catch`, and the save just
        does not happen. Since 2026-10-08 a flow's name has to be unique whatever its case, so this
        is the refusal people will hit first - `flow.zod.ts` catches a name that cannot be a file
        name, nothing catches one another flow has. The recording page and the extract dialog
        already show the message (`setError` into a `Message`), the pattern to copy if this lands
        before the decision below.

      To decide: which refusals are a toast (gone in a few seconds) and which a dialog (has to be
      read or acted on); one place for them - a `MutationCache` `onError` on the `QueryClient` in
      `main.tsx` - or each mutation choosing; whether the backend's sentence is shown as written or
      the UI words a code (`ResultDto` carries no code today); whether Start's refusal names only
      the first error or lists them and links to the step; and whether successes get a toast too.

- [ ] **"What this flow verifies" - a button on the flow form opening a dialog that says it in
      words.** Replaces the `CHECK_DECIDES_NOTHING` warning, removed 2026-10-07: a check whose
      Failure branch ends nothing is often a question the flow asks itself, and a flow may be
      executed whether it verifies anything or not, so this informs rather than warns.
      - The data exists: `FlowCheckListHelper.Build` gives each check's name, code comment, section
        (marker), whether failing it ends the execution, and the End Execution's message. The AI's
        `GetFlowChecks` reads the same list. Missing: an IPC handler (`Flow.getChecks`) and the
        dialog.
      - Grouped by section, a sentence per check, e.g. "Sign in: finds 'Login button'. If it is not
        there, the execution ends - 'Login page missing'." A check that is not fatal: "If not, it
        takes the Failure branch." A flow with no checks says so plainly.

      To decide: the wording; whether the code comment shows under each sentence; whether a step
      in the dialog links to it in the tree.

- [ ] **`CodeComment` reaches the database, the script and the model, but no form shows it.** The
      column, the dto, the printer, the parser, `DbQueryTools` and `AiPromptHelper` all carry it -
      the prompt even tells the model it is "why it is checked at all ... the one thing no screenshot
      can show". The only missing piece is somewhere for a person to type one, so today a comment can
      only arrive by importing a `.sflw` that has one.

      **The shape, settled 2026-09-30.** An optional textarea under Name on every step form,
      collapsed by default, and the flow form gets the same one over `Flow.Description`.
      - **The placeholder does the work, not the label.** Whatever the field is called, the hint asks
        for *why*: "Why this step is here - what you expect, and what it means if it fails." The
        fields above it already say what the step does, and a restatement goes stale the first time
        the step changes.
      - **Do not tell the user it is for the AI.** It reads as a chore for the machine and undersells
        it - the same text is read by whoever reviews the `.sflw` in a pull request and quoted back in
        a failure explanation. Say who reads it, not what consumes it.
      - **It renders expanded, or clearly badged, when it already has content.** Collapsed-and-empty
        is fine; collapsed-and-full hides a note somebody wrote, and they will assume it was dropped.
        That is the same failure mode as a field missing from a zod schema.
      - A textarea rather than an input, because the column joins lines with `\n` and the printer
        writes one `#` each - which round trips today.

      **Extract a shared step schema first.** All 14 `*.zod.ts` files repeat
      `name: z.string().min(1).max(120)` by hand, so this is otherwise 14 edits - and a schema
      somebody forgets silently drops the field on submit, which is the trap `PROJECT.md` §13 warns
      about. `FlowStepBaseSchema` with `name` and `codeComment`, then `.extend({ ... })` per type.
      Note the order for the refining ones: `FlowStepBaseSchema.extend({ ... }).superRefine(...)`,
      because `.extend()` is not available after `superRefine`.

      **Undecided: the recorder writes into the same column.** `# recorded after a 4.2s wait` and a
      human's note would share one field. One column with the recorder writing the first line is the
      cheaper answer, and the script cannot tell them apart anyway; two columns is the alternative.

      **Every step type, stages and branches included. Decided 2026-10-06.** The script already
      reads and writes a comment above any line - a `##` stage and a `Success:`/`Failure:` branch
      too, and an empty branch is still written when it has one - so only the forms are missing:
      - The marker form gets the field like every other step form.
      - Success and Failure have no form today, being hidden types. Each gets one that holds only
        this field. It is the one form `FlowStepBaseSchema` does not fit, since a branch has no name.

- [x] **A stage is a stage and nothing else. Settled 2026-09-30.** The step type was renamed
      from `MARKER` to `STAGE_MARKER` and stays a label - `PLAN.md` 5.8 - but the question here was whether it
      should also carry a step's explanation. It should not. It was worth asking, because
      one concept is cheaper than two and in a script a `##` above a step does read as an explanation
      of it. Four things decided it against, and the first is the sharpest:
      1) markers are what a CI report groups by - "it failed in Checkout" - so per-step prose in the
         same namespace fills that report with sections called "the banner covers this at 390px";
      2) a stage divides a flow by **position**, so text put there describes a place rather than a
         step - drag the step away and the explanation stays behind, while `CodeComment` is a column
         and travels with it. That difference is the principle: a stage should change when a step
         moves, a comment should not;
      3) a marker's name is in the flow's one namespace and the script links `Go Back to <[ X ]>`
         against every named step, so two markers sharing a name make that reference ambiguous;
      4) the recorder writes a note per recorded step, which as markers doubles the tree.

      A flag on the marker - section or comment - was considered and dropped: it fixes only the
      first, still orphans on a drag, and needs two syntaxes in the file to be written at all, which
      is the `##` / `#` grammar that already exists.

      **The rule since 2026-10-06: every step carries its own comment, a stage and a branch
      included.** Not in its name - everything above still holds - but in `CodeComment`, like any
      other step: a `#` line above `##` or `Success:` belongs to that line. So the marker form gets
      the comment field, a branch gets a form holding only that field, and a note about a branch
      goes on the branch rather than on its first step.

- [ ] **Flow edit / view / clone routes are broken.** `FlowFormPage` reads a `formMode` route param
      that no route declares, and `const flow = null` means it never loads the flow it is editing.

## Documentation

- [ ] **"Run" for an execution in PROJECT.md and the code's comments.** The rule since 2026-11-29:
      a flow, a step or a command executes, and an execution is never "a run"; "run" stays for
      programs StepinFlow does not drive and for plain English ("the time ran out"). The app's
      messages, the execution page and all the model reads follow it: the AI tools, the prompt
      and the AI documents. Still to do: PROJECT.md, which says "run" on 77 lines, not all of
      them about executions; a few dozen comments, such as "One run of a flow" on `ExecutionDto`
      and "the runner" in `execution-event-dto.ts`; and a few names, such as `ImageSearchTestRun`
      in the image search form and `runTest` in the cursor form.

## Codebase sweep

- [ ] **Target-typed `new()`.** Pre-existing uses were left in files not authored during the
      execution-engine work. House style is the full `new TypeName()`.
- [ ] **Constants in capitals.** House style since 2026-10-08 is `ALL_CAPS_WITH_UNDERSCORES`; only
      the printer's four `*_GAP_UNTIL` columns and the Win32 ones (`WM_CLOSE`, `SWP_NOSIZE`) follow
      it. The rest are `PascalCase` (`ScoreCeiling`, `MoveSettleMilliseconds`) or `_camelCase`
      (`_maxEdge`). Rename them, then make it a build error with a naming rule for
      `const` in `backend/.editorconfig`, so the rule stops depending on anyone remembering it.

## Dependencies

- [ ] **Held back on 2026-10-31, when everything else went to its newest version.**
      - **SharpHook 8.** Renumbers `KeyCode`, turns `KeyTyped` off by default and reworks event
        simulation, so recording and Keyboard Input both change. Check whether a key code is stored
        as a number anywhere before taking it. On 7.1.3.
      - **PrimeReact 11.** Not an upgrade but a rewrite into unstyled primitives, under the PrimeUI
        License rather than MIT, which this GPL repository would have to clear first. On 10.9.9.
      - **TypeScript 7.** `typescript-eslint` 8.72 supports below 6.1. On 6.0.3.
      - **@hookform/resolvers 6 and 7.** Only other validators' adapters changed, and 6.0.0's own
        optional peers do not resolve in npm. On 5.9.2.
- [ ] **Releases under a week old on 2026-10-31 were not taken.** The update installed the newest
      release at least a week old, with `npm install --before=2026-10-24` and the same rule for
      NuGet. Two of the skipped ones fix high advisories: follow-redirects 1.16.2 and joi 18.3.1,
      both under `wait-on`, which only polls `localhost:5173`. Run `npm audit fix` at the root once
      they are a week old. The .NET packages have 10.0.14 waiting, Electron 45.2.

- [ ] **AutoMapper 16.2.0 is not free, and this repository is GPL-3.0.** It ships a Lucky Penny
      Software `LICENSE.md` offering **RPL-1.5 or a paid commercial licence**. The app is
      distributed as a built installer, so private-use arguments do not apply. RPL-1.5 carries
      reciprocal conditions GPL-3.0 does not allow a combined work to add, and the commercial arm
      is proprietary, which a GPL work cannot link either. Verify properly rather than taking this
      at face value - but it needs an answer before a release, and it arrived through a version
      bump rather than a decision. MediatR had the same licence and is gone, replaced by a
      hand-written dispatcher (`PROJECT.md` section 4).

      Last freely licensed version: AutoMapper 13.x, Apache-2.0. Pinning is the cheap escape; the
      local NuGet cache still has `automapper/13.0.1`.

      **It is contained**, 2026-09-26: `Business` no longer references it at all, so every remaining
      use is in `Transport` mapping entities onto dtos, plus the profile in `App`. Naming `IMapper`
      in the domain is now a compile error rather than a habit, and an architecture test says which
      two projects may hold it. Whatever replaces it is a change to one layer.

      **Not decided.** 61 sites and one profile, so it is a real job. `Mapperly` is
      the replacement worth the effort rather than a like-for-like swap - MIT, source generated,
      and a missing property becomes a build error instead of a runtime surprise, which is the
      trade phase 4.6 made everywhere else.

- [ ] **Audit every NuGet licence across all thirteen projects, once, and write the answer down.**
      This one was found by reading a `LICENSE.md` in the local NuGet cache, not by anything in the
      build. `NuGetAudit` reports vulnerabilities, not licence changes, so a package going
      commercial between minor versions is completely silent - and `TreatWarningsAsErrors`,
      the banned symbol lists and the analyzers all have nothing to say about it either.

      This repository is **GPL-3.0-or-later**, which makes it the strictest case: every dependency
      has to be GPL-compatible, and a permissive licence is not automatically one. Worth checking
      the heavy ones by hand - OpenCvSharp, SharpHook, ONNX Runtime, Microsoft.ML.Tokenizers,
      OllamaSharp, protobuf-net, USearch, EF Core - and recording the result somewhere it survives.
      Model weights count as well: OmniParser's `icon_detect_v3` is MIT, checked 2026-10-14 from the
      LICENSE in its folder of Microsoft's release, and bge-small-en-v1.5 is MIT by its model card,
      with FlagEmbedding's text; each MIT notice ships beside its ONNX file (`OmniParser.LICENSE.txt`,
      `BGE.LICENSE.txt`), as PaddleOCR's Apache-2.0 one does (`PaddleOCR.LICENSE.txt`).
      The test packages count too: xUnit, Shouldly and ArchUnitNET ship inside no installer, but
      they are in the repository.

      Worth knowing there is no tripwire for the next one. `dotnet-project-licenses` and
      `nuget-license` both dump every package's licence as a report and could run as a build step
      or a probe, which would turn this from a thing somebody remembers into a thing that fails.

## Transport

- [ ] **Thirteen handler files sit in a sub-namespace and the other 85 do not.** `Handlers.Ai`
      (7), `Handlers.Execution` (4) and `Handlers.Lookup` (2) against `Transport.Ipc.Handlers`
      everywhere else. It cost nothing while dispatch was reflective; now `IpcDispatcher.cs` and
      `Program.cs` each carry three `using` lines that exist only for those files. Flattening them
      deletes six lines and the inconsistency - it is the IDE0130 argument, finally with a price
      attached.

- [ ] **`Transport/Cli/` when phase 12 lands.** The project is one folder per transport by design;
      `Ipc/` is the only one so far. Anything a second transport would need lives in `Business`
      already, by the thin-handler rule.
