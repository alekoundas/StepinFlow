# Keyboard Input, Notify and System Action

## Keyboard Input

`KEYBOARD_INPUT` types text or presses a key combination. The type is either `TEXT` or
`COMBINATION`.

It types wherever the keyboard focus already is. If focus matters, put a `WINDOW_FOCUS` step or a
click before it.

`KEYBOARD_INPUT` is a leaf: it has no branches and holds no steps. Only a check, a command and a
window step have a `Success:` and a `Failure:`. One written under a press is not a branch of it but
the `STEP_MISPLACED` error, and what is in it would execute every time, whether the press worked or
not. To act on what a press did, check the screen after it.

Windows types any character. On Linux, text is typed on the keyboard layout that is active as the
step starts, and typing never switches it: a character that layout lacks, Greek while English is
active or an emoji, fails the step before anything is typed, and its message names the character and
the layout. The person switches to a layout that has the whole text before the flow gets there: on
KDE, a flow that presses the layout's shortcut itself does not always switch it.

### Press, Hold and Release

A `COMBINATION` step does one of three things with its keys (`KeyboardKeyActionType`):

| | what it does |
|---|---|
| `PRESS` | presses the keys and lets them go, the way a shortcut arrives. What an empty value means. |
| `HOLD` | puts the keys down and leaves them down for the steps that follow. |
| `RELEASE` | lets them back up. |

Hold and Release are two halves of one gesture, the way a click's hold and release are. A
Ctrl+click is three steps: hold `Ctrl`, click, release `Ctrl` - the click stays an ordinary click.
A hold may name a modifier on its own (`Ctrl`, `Ctrl+Shift`), and so may a press: `Win` on its own
opens the Start menu. Write that key `Win` on every system: Linux calls it Super and the UI there
shows Super+L for a flow's `Win+L`, but the flow keeps `Win`, so it presses the same key anywhere.

A hold with no release of the same keys below it is the `KEYS_NOT_RELEASED` warning. Whatever is
still held when an execution ends, however it ends, is let go - so a flow that fails between the
two does not leave Ctrl down on the machine.

The recorder writes the same thing from what it saw: every Ctrl, Alt or Win is a hold where it went
down and a release where it came up, with the keys between pressed on their own - Ctrl+C is hold
`Ctrl`, press `C`, release `Ctrl`. A Shift held only while typing is already in the text's capitals,
so it is not a step.

### Key names

A combination names its keys in any case, joined with `+`. A press is its modifiers and then one
key, `Ctrl+Shift+T`; a hold and a release take theirs in any order. A name outside this list is the
`KEYS_INVALID` error, and so is a press with anything but a modifier before its last key - `Ctrl+C`,
never `C+Ctrl`. A combination holding a `{{Name}}` is checked only as it executes, once the value is
in.

| keys | names |
|---|---|
| modifiers | `Ctrl`, `Alt`, `Shift`, `Win`, also read as `Control`, `Cmd`, `Super` and `Meta`; one side only: `LeftCtrl`, `RightCtrl`, `LeftAlt`, `RightAlt`, `LeftShift`, `RightShift`, `LeftMeta`, `RightMeta` |
| letters and digits | `A` to `Z`; `0` to `9`, also `Num0` to `Num9` |
| function keys | `F1` to `F24` |
| editing and moving | `Enter`, `Escape`, `Backspace`, `Tab`, `Space`, `Delete`, `Insert`, `Home`, `End`, `PageUp`, `PageDown`, `ArrowUp`, `ArrowDown`, `ArrowLeft`, `ArrowRight` |
| the same, by other names | `Return`, `Esc`, `Del`, `Ins`, `PgUp`, `PgDn`, `Up`, `Down`, `Left`, `Right` |
| system | `PrintScreen`, `ScrollLock`, `Pause`, `ContextMenu` (also `Menu`), `Help`, `CapsLock`, `NumLock` |
| punctuation, as a US keyboard prints it | `Comma`, `Period`, `Slash`, `Backslash`, `Semicolon`, `Quote`, `BracketLeft`, `BracketRight`, `Minus`, `Equal`, `Backtick`, and `IntlBackslash`, the extra key beside the left Shift on a European keyboard |
| number pad | `Numpad0` to `Numpad9`, `NumpadEnter`, `NumpadPlus`, `NumpadMinus`, `NumpadMultiply`, `NumpadDivide`, `NumpadDecimal` |
| media | `MediaPlayPause`, `MediaStop`, `MediaPrevious`, `MediaNext`, `VolumeMute`, `VolumeDown`, `VolumeUp` |
| browser and mail | `BrowserBack`, `BrowserForward`, `BrowserRefresh`, `BrowserHome`, `BrowserSearch`, `BrowserFavorites`, `LaunchMail` |

These are the keys both Windows and Linux press. The recorder writes each by its first name here,
`ArrowUp` rather than `Up`. Power and Sleep are left out, since a System Action does that on
purpose, and so are the Japanese and Korean input keys and the keys only one system has: a
recording leaves them out unless they typed a character, which it keeps as text.

**The text is stored as plain text.** A flow that types a password holds that password in the
database in readable form.

## System Action

`SYSTEM_ACTION` asks one thing of the PC itself:

| | what it does |
|---|---|
| `LOCK_WORKSTATION` | locks the screen |
| `SLEEP_PC` | puts the PC to sleep. The next step executes once it is awake again |
| `SHUTDOWN_IN` | shuts the PC down after a delay, and the flow carries on meanwhile. A delay of 0 is at once |
| `CANCEL_SHUTDOWN` | calls off a shutdown that has not happened yet. With none scheduled, nothing is left to do and the step succeeds |

It is always a leaf: no output, no branches, no timeout. When the system refuses, the step fails
with the reason and the flow carries on. Only one shutdown can be scheduled, so a second
`SHUTDOWN_IN` is refused until the first is cancelled. On Linux a program can hold back a sleep or a
shutdown, as a terminal does while something is running in it, and the reason names it.

Nothing can be seen or clicked behind a locked screen, and a PC often wakes up locked, so lock and
sleep belong after the steps that need the desktop.

## Notify

`NOTIFY` posts a message to Discord through a webhook.

Bots are configured in Settings: a name, the webhook URL, the bot name to post as, an avatar, and a
rate limit in seconds. The webhook URL is the credential, so it is never written to a log.

Sending happens off the flow's thread, and a send that fails never stops a flow. A notification is
about the execution; it should not be able to end it.

### Including another step's result

A `NOTIFY` step can include the result of a step it sits under, on either side: **Include the
result of**. The message then names that step and says how it went, above the message itself:

| Step | What the message says |
|---|---|
| `SEARCH_IMAGE` | the template found, its accuracy and the accuracy it needed; when nothing was found, the closest one |
| `SEARCH_TEXT` | the text it read, or why it did not match |
| `CHECK_VALUE` | the value and the condition |
| `SYSTEM_COMMAND` | the exit code, and what it printed |
| anything else | whether it succeeded, and the engine's reason |

It is read from what this execution recorded, not from how the step is set up, so it says what
actually came back. Only a step it sits under has a result to read: a result is kept for the steps
under its step and dropped once the flow moves past it. If the notify stops being under it,
validation reports `REPORTED_STEP_UNREACHABLE`.

The script line carries the pick: `Notify <[ message ]>   with result of <[ Read the total ]>`. A
`{{Name}}` in the message is another way to put a text search's read or a command's output into it.
