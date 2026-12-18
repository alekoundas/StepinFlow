# System Command step

## What System Command does

`SYSTEM_COMMAND` executes a command and branches on whether it succeeded. It has **Success** and
**Failure** branches, and its output is available to a `CHECK_VALUE` step below it.

A `CUSTOM` command is executed by PowerShell 5.1 on Windows and by bash on Linux. It is one line,
and `;` chains several in both. There is no choice of shell: a Command Prompt command goes through
PowerShell as `cmd /c '<command>'`.

## Presets

Rather than typing a command, pick a preset and fill in its one parameter:

| Preset | Parameter |
|---|---|
| `KILL_PROCESS` | Process name, with or without its ending, `.exe` or `.x86_64` |
| `IS_PROCESS_RUNNING` | Process name, with or without its ending, `.exe` or `.x86_64` |
| `CHECK_INTERNET` | Host to reach |
| `CUSTOM` | The whole command |

The step stores the preset and its parameter, never a command. StepinFlow does what a preset says
itself, with no shell, and exits 0 when it did it and 1 when not, so the success codes, the result
source and **Keep only** treat it as they treat a command. Improving a preset later fixes every
flow that uses it.

`KILL_PROCESS` ends every program of that name at once, nothing saved, and fails when none is
running. To close one window and let its application save first, use `Close Window` instead.

`CHECK_INTERNET` succeeds only when the host itself answers a ping, within 5 seconds or the step's
own timeout. A router answering that the host is unreachable is a failure.

Shutting the PC down, locking it and putting it to sleep are a `SYSTEM_ACTION` step's.

There is no clipboard preset: copying and pasting is a keyboard step's job, `Press <[ Ctrl+C ]>`
and `Press <[ Ctrl+V ]>`. To check what was copied, a `CUSTOM` step executing `Get-Clipboard` puts
the clipboard's text into its result, and `Set-Clipboard -Value '<text>'` puts text there. Both are
PowerShell's, so Windows only.

## Launching an app

`LAUNCH_APP` starts something and carries on without waiting for it to close. It names the area it
**opens**: when that app is already open the launch is skipped, and otherwise the step waits for its
window - 30 seconds, or the step's own timeout - so the next step finds it loaded.

What starts is the area's **Started by**, and the step's **Arguments** go after it: a fresh browser
profile and a window size for a QA test, say. An area started by a link, such as a Steam game's,
takes no arguments (`LAUNCH_ARGUMENTS_ON_LINK`); a Steam game's are set in Steam. A launch with no
area has a **Program and arguments** of its own instead: a script, a file or a URL, started and left.
A program this machine does not have is an error (`LAUNCH_PROGRAM_NOT_FOUND`), as a flow made on
another PC or system can name one; a link, a `{{variable}}` or a relative path is not checked. On
Linux a Started by can be an app's desktop file, `org.mozilla.firefox.desktop`: the launch starts
its command as the desktop's menu does, Snap and Flatpak apps included, with the step's
Arguments after; one that runs in a terminal is refused.

There is no "only when it is missing" option, because that is always so.

A browser tab is open already when it is in front of a window of its browser, and brought to the
front when it is behind another. When no tab has its address, the browser the area is started by
opens at the address, in a new window.

```
Launch   <[ Start the game ]>   opens <[ Firestone ]>
Launch   <[ Open the shop ]>    opens <[ Browser ]>   with <[ --user-data-dir={{temp}} https://www.saucedemo.com ]>
Launch   <[ Open the notes ]>   <[ notepad.exe notes.txt ]>
```

The step's name comes first, because a `CHECK_VALUE` or typed text reads what a command printed by
it, `{{Read it}}`.

## What success means

Success means the command **executed** and its exit code was one of the accepted ones. It does not
mean the output said what you wanted.

Checking the content is a separate job: put a `CHECK_VALUE` step in the Success branch and point it
at this step.

`IS_PROCESS_RUNNING` failing means the process is not running. `IS_PROCESS_RUNNING` on the Failure
branch is how you test for absence.

## Which part of the output becomes the result

The result source can be standard output, standard error, both, or the exit code. That is the value
a `CHECK_VALUE` step below reads.

**Keep only** applies a regular expression to it first, keeping the first capture group.

## Testing a command

The **Test** button executes the command for real and shows the resolved command text, the exit
code, how long it took, and both output streams.

It executes for real, so a destructive preset asks for confirmation first.
