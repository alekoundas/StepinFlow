# Flows and sub-flows

## What a flow is

A flow is a named tree of steps, plus the areas and points those steps refer to. Executing a flow
walks the tree from the top and does what each step says.

Everything a flow needs travels with it: its steps, its areas, its points, and the template images
its searches look for. Nothing is stored globally, so two flows never interfere with each other.

## A flow's name

A flow's name is also the name of the file it exports to, and that file can be opened on Windows,
macOS or Linux. So a name cannot contain `< > : " / \ | ? *`, cannot start or end with a space or a
dot, and cannot be a name Windows keeps for a device, such as `CON`, `PRN`, `AUX`, `NUL`, `COM1` or
`LPT1`. No two flows can share a name either, even one that differs only in capital letters:
`Login` and `login` would be the same file on Windows and macOS. The same rules apply when a step is
extracted into a sub-flow and when a flow is imported from a file.

Step names have none of these rules. They only have to be unique within their flow.

## A flow's description

What the flow is for, in up to 5000 characters and as many lines as it takes. The list of flows
shows its first line, so that line should be the one that tells two flows apart. The rest is room
for what someone - or a model - needs to know to fix it later: what the flow proves, what the
application does that is easy to forget, what a failure usually means.

In the script it sits under `Kind:` as `Description:`, one `#` per line, a blank line a bare `#`.
Each line is trimmed, so indentation does not survive an export.

## Inputs

An input is a named value the flow types, such as `{{username}}`. It keeps the value it was
recorded with as its default, written in the flow's file. A **secret** input has no default: its
value is typed once on the Inputs tab and kept only in this machine's database, never in the flow,
its file or the repository, and never shown again. Until it has one, the flow has an error on that
input and does not start; the same goes for an input a step types whose default is empty.

The editor's **Inputs** tab lists them, with the steps that type each one. A Type step's form puts
any of them into its text, or adds a new one. Renaming an input there
does not rename it in those steps: each one still typing the old name shows an error until it is
changed.

## What a sub-flow is

A sub-flow is a flow meant to be called by another flow rather than started on its own. It has the
same tree, the same areas and points, the same recorder and the same editor as a normal flow. The
only difference is where it appears and how it is started.

Sub-flows are listed on their own page, separate from the flows you start yourself.

## Turning a flow into a sub-flow

A normal flow shows a **Make this a sub-flow** button. A sub-flow shows **Used by**, listing the
flows that call it.

Promotion is one way. It is a button rather than a checkbox because a checkbox reads as something
you can undo, and undoing it would leave every caller pointing at a flow that can no longer be
called.

## Calling a sub-flow

A `SUB_FLOW` step calls another flow and then carries on with the next step beside it. It is a leaf:
it has no Success or Failure branches of its own.

Nesting is allowed, and so are cycles — a flow may call itself. There is no cycle detection,
because a self-call with an exit condition is recursion rather than a mistake, and an infinite loop
is already something you can build on purpose. Instead the engine stops at a nesting depth of 50.

## What a sub-flow cannot see

A sub-flow cannot read results from the flow that called it. Steps refer to each other by id, and
those references only resolve inside one flow, so a sub-flow is self-contained by construction.

If a sub-flow needs a value from its caller, the value has to be something the sub-flow can obtain
itself — read from the screen, or from the clipboard by a `Get-Clipboard` command.

## Deleting a flow that is used as a sub-flow

The `SUB_FLOW` step survives and its reference is cleared. Validation then reports
`SUB_FLOW_MISSING` on that step. The step is never deleted along with the flow it pointed at,
because that would silently remove work from a flow you were not looking at.
