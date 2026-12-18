# Validation messages

## What validation checks

Validation catches what one step assumes about another — the search a cursor step reads, the branch
a step now sits in. It deliberately does not repeat the form rules, because the form already tells
you a name is required while you type.

This is exactly what a drag and drop breaks quietly, which is why it is checked separately.

Errors are shown as badges on the tree and as messages on each step. An error stops an execution;
a warning and a note do not.

## Flow

**FLOW_HAS_NO_STEPS** — the flow is empty. Add a step.

**STEP_MISPLACED** — a step sits where it cannot execute as written, and the message names it and
the step it is under. Only a check, a command and a window step have a Success and a Failure, and
only those two branches, a loop and an `End Execution` hold steps directly. A step under a check
itself rather than in one of its branches never executes, and neither does what is in a second
`Success:` or `Failure:`. A `Success:` or `Failure:` under any other step is not a branch of it:
what is in a `Failure:` under a `Press` executes every time. A step under one that holds none, a
press, a click or a wait, executes after it whatever it did, and under a `Sub Flow` it never
executes. A script's indentation is what puts a step there: move it into a branch, or out to sit
after the step it is under.

## Points and step results

**POINT_MISSING** — a move or a drag has nowhere to go. Pick a saved point, or an earlier search
whose result gives one. A click and a scroll never need one: they act where the cursor is, so a
move goes on the step above them.

**STEP_RESULT_MISSING** — the step reads another step's result but none is picked.

**STEP_RESULT_UNREACHABLE** — the step it reads is not above it. A picked step must be above it on
the Success side. A `{{Name}}` written in text may be on either side, because a value is kept
whichever way its step went, but it must still be above: a step's result is kept for the steps
under it and dropped once the flow moves past it. Usually caused by moving one of the two steps, or
by writing `{{Name}}` in a step after it rather than under it. Move the step under the one it reads.

**STEP_RESULT_NOT_GIVEN** — the step it reads keeps nothing to use: a search in
`WAIT_UNTIL_NOT_FOUND`, or a `{{Name}}` naming a step that keeps no value. Only a `SEARCH_TEXT` or a
`SYSTEM_COMMAND` keeps what it read or printed. Pick a different source.

**VARIABLE_UNKNOWN** — a `{{Name}}` names nothing in the flow: no input, no step and not `width` or
`height`. Usually a typo, or a step that was renamed.

## Areas

**AREA_MISSING** — the step searches an area, or acts on a window area, and the area is not set or
was deleted.

**MONITOR_NOT_CONNECTED** — the step's area, or a point it uses, is on a named monitor that is not
connected, as in a flow made on another PC or system: `monitor <[ \\.\DISPLAY2 ]>` is a Windows
name, and Linux names its monitors by their connectors, `DP-1`, and has only the ones shared in the
desktop's dialog. A region inside the monitor and a point measured from it count. `monitor primary`
means the same monitor on every PC; otherwise the person picks one of this PC's monitors for the
area.

## Searches

**NO_TEMPLATES** — an image search has no template images.

**SEARCH_TEXT_MISSING** — a text search's rule compares the text read with something, and there is
nothing to compare it with. Is empty and is not empty need none.

**OCR_READER_NOT_DOWNLOADED** — the text search reads with a reader this machine does not have.
Every reader but Latin is downloaded per machine, so a flow from a repository can name one that is
missing here. Download it in Settings, under Text recognition, or pick another in the step. When the
reader is Latin, the app's own files are missing: reinstall.

## Conditions

**CONDITION_TYPE_MISSING** — no condition is picked.

**CONDITION_VALUE_MISSING** — the condition needs a value and none is set.

**CONDITION_RANGE_INCOMPLETE** — `BETWEEN` needs both ends.

## Commands

**COMMAND_MISSING** — a custom command step has no command.

**COMMAND_PARAMETER_MISSING** — the chosen preset takes a parameter and none is set, or a launch
opens an area that says nothing about what starts it.

**LAUNCH_ARGUMENTS_ON_LINK** — a launch gives arguments to an area started by a link, such as a
Steam game's, which takes none. A Steam game's are set in Steam, in its launch options.

**LAUNCH_PROGRAM_NOT_FOUND** — a launch starts a program this machine does not have, as a flow made
on another PC or system can: a Windows path on Linux, say. Picking the app under Application, or the
browser under Browser, while it is open fills in Started by; otherwise change Started by, or the
program and arguments of a launch with no area.

## Windows

**AREA_NOT_A_WINDOW** — a window step names an area that is a monitor or a region.
Only a window can be focused, resized, moved or closed, so pick a window area.

**WINDOW_SIZE_MISSING** — a resize step has no width or height.

**CLOSE_FORCED_ON_TAB** — a close of a browser tab says `then force`. Forcing ends the window's
program, and a tab's program is the whole browser, every window and tab of it. A tab closes the way
Ctrl+W closes it, or stays open: take `then force` off.

## Keyboard

**KEYS_INVALID** — a key combination names something that is not a key, and the message names it,
or a press puts a key that is not a modifier before its last one: `C+Ctrl` rather than `Ctrl+C`.
The names are listed under Key names in the Keyboard Input document; `Up`, `Esc` or `PgDn` read
too. A combination holding a `{{Name}}` is checked only as it executes, once the value is in.

## Control

**LOOP_COUNT_MISSING** — a loop is neither infinite nor given a count.

**WAIT_RANGE_INVALID** — the upper bound of a wait is below its lower bound.

**SUB_FLOW_MISSING** — the flow this step calls has been deleted, or was never picked.

**BREAK_TARGET_MISSING** — a Break has no step picked to break out of. A Break goes inside a loop
or a check; at the top of a flow there is nothing to leave.

**BREAK_TARGET_UNREACHABLE** — a Break names a step it does not sit inside: one beside it, one in
the other branch of a check, or a Success or Failure row. Usually the result of a move. Pick one of
the steps it sits inside.

## Notifications

**DISCORD_BOT_MISSING** — a notify step has no bot picked.

**REPORTED_STEP_UNREACHABLE** — the step whose result a notify includes is no longer one it sits
under, on either side. Usually caused by moving one of the two. Move the notify under it, or pick
another.

## Warnings

**BRANCHES_EMPTY** — a step has Success and Failure branches and both are empty, so the step's
result changes nothing.

**NAME_MISSING** — the step has no name. It still executes; it is just hard to find in an
execution. A cursor, wait, keyboard, window or system action step never has this: the app names it
from its settings.

**SCREEN_COORDINATES** — the step uses an area or a point in screen coordinates: a region drawn
with nothing around it, a point measured from nothing, or anything inside such a region. It works
on this screen and lands somewhere else on any other. Put the region inside a window or a monitor,
or measure the point from one.

**DISCORD_BOT_NO_WEBHOOK** — a notify step sends through a bot with no webhook yet, so it sends
nothing. An import adds a bot like that when the flow's file names one this machine does not have,
so the steps keep it. Paste the webhook in under Settings, Discord bots.

**KEYS_NOT_RELEASED** — a `KEYBOARD_INPUT` step holds keys and nothing below it lets go of the same
keys, so they stay down for the rest of the execution and every key typed after them reads as a
shortcut. Add a step that releases them after the steps they are held for. The engine lets go of
anything still held when the execution ends, however it ends.

## Notes

A note is quieter than a warning and never stops an execution. Only a QA test gets them.

**CHECK_CANNOT_FAIL** — a check with no `End Execution` failed anywhere under its Failure branch,
neither its own nor under a check inside it, so failing it changes nothing and the test passes
whichever way it goes. Fine for a search that only decides which way the flow goes, such as closing
a banner when there is one. When the check is meant to prove something, end its Failure branch with
`End Execution` failed. A check under an `End Execution` never gets one: the verdict is decided by
then.
