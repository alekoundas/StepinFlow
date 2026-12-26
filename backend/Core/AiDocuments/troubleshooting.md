# Troubleshooting

## An image search finds nothing

In rough order of likelihood:

**The area is not where you think.** The search only looks inside its area. If the area is anchored
to a window that moved, resized, or is not running, the search is looking at the wrong pixels. Test
the area first, then the search.

**Accuracy is too high.** Anti-aliasing, a different theme, or a slightly different scroll position
all lower the match score. Use **Test now** — it reports the score for each template, so you can see
how close it got. Each template has its own accuracy; a score just under it is this.

**The template did not scale to this screen.** A score far under the accuracy, on a screen other
than the one it was captured on, usually means the area's **Contents scale with** is wrong: Screen
DPI for a browser or a normal app, Area size for a game. With Area size, check the aspect ratio is
the game's; a wrong one only shows when the window's shape changes. Some games size their interface
their own way - a UI scale setting, steps of whole sizes, a layout that rearranges itself - and for
those, resize the window at the start of the flow to the size its templates were captured at. A
template of text does not survive a change of Windows scaling at all - read words with Search Text.
A template with no captured size or DPI is never scaled; recapture it.

**The thing is not there yet.** `FIND_BEST` searches once. If the screen is still loading, use
`WAIT_UNTIL_STILL` with a timeout instead.

**It never stops moving.** "found but still moving when the time ran out" is a `WAIT_UNTIL_STILL`
that found it in another place on every look: an idle animation, a ticker. `WAIT_UNTIL_FOUND`
takes the first match.

**It is there in another state.** "refused by its colour" or "refused by its contrast" is a
`SHAPE_AND_COLOUR` search that found the shape and saw it greyed, faded or recoloured. That is the
step working. Lowering the accuracy changes nothing; if that state should count too, switch the step
to `SHAPE`, or add a template of that state.

## An image search finds the wrong thing

Accuracy is too low, so a roughly-similar region scores above the threshold. Raise it, and use
**Test now** to see what score the correct match gets — set the threshold between the two. Its
**Details** shows the closest wrong place and suggests the accuracy between them.

A very small or very plain template matches too many things. Capture more around it. A template
of one flat colour matches everywhere.

It finds the right thing in the wrong state - a disabled button instead of the live one. `SHAPE`
forgives colour and brightness; switch the step to `SHAPE_AND_COLOUR`. A state shown only by a small
detail, such as a badge, is not told apart by colour: search for the badge as a template of its own.

## A click lands in the wrong place

**The step has no position.** `CURSOR_CLICK` clicks wherever the cursor already is. Clicking
somewhere specific needs a `CURSOR_RELOCATE` first.

**The point is absolute but the window moved.** Anchor the point to an area instead.

**The point is in pixels and the screen's scaling changed.** A point in pixels inside an area that
scales with DPI moves with the monitor's scaling, but only if the DPI it was captured at was
recorded. Capture it again, or use percent.

**The click offset is wrong.** Each template stores where inside it to click. Open the template in
the image editor and check the point.

**The step reads a search that failed.** If a cursor step reads a search result and the search
took its Failure branch, there is no result. Check the cursor step is inside the search's Success
branch.

## Read Text reads the wrong characters

Use the **Test** button. It shows the full text read and what survived the Keep only expression, so
you can tell a misread from a wrong condition.

Common causes: the area includes too much, the text is small, or the text is anti-aliased against a
busy background. Tightening the area usually helps more than anything else.

If the text is not in Latin letters, pick its reader in the step - Greek, Cyrillic, Chinese and
others - after downloading it in Settings. A step with no language reads with Latin.

## A window step does not find its window

A window step finds its window through the window area it names, so check that area on the Areas
tab: the process name is the program's own, with or without its `.exe` or `.x86_64`, so one name
finds a game on Windows and on Linux, and the title pattern is matched with the mode chosen there —
a title that changes as the app is used will not match `EQUALS`. Test the match from the area's form.

Where several windows match, the frontmost one wins.

## The flow works on my machine but not another

This is what areas and points are for. A flow that uses absolute positions is tied to one screen
layout - validation warns about each one with `SCREEN_COORDINATES`.

Start the flow with a `WINDOW_FOCUS` and a `WINDOW_RESIZE`, define areas inside that window, and
anchor points to those areas. Everything then resolves relative to a window of a known size, on any
machine.

Then check what each area's contents scale with. A browser or a normal app keeps its contents' size
when the window changes and only the monitor's scaling moves them - Screen DPI. A game grows and
shrinks its picture with the window, keeping its shape - Area size, with the game's aspect ratio.
The wrong one makes every template in the area the wrong size.

## An execution ended and I do not know why

Open the execution. The check that failed it is red and marked **ended the execution**. Failures
that a Failure branch caught are amber and marked **handled** — those are the flow working, not the
problem.

An execution that says **Errored** broke at a step, which leaves no row of its own. The Executions
list names the step and says what went wrong.

If screenshots were kept, the last ones lead up to the step that ended it. Most of them belong to
earlier steps, which is the point: the screenshot at the moment of failure usually shows a screen the
thing was never on. Only the last few are kept, so in a loop that searches several times a second
they cover its last seconds; raise **Screenshots kept per execution** in Settings, Execution to see
further back.

If AI is on, **Explain this execution** asks the assistant what went wrong and what to change.

## The execution will not start

Only one execution happens at a time. A second start is refused while one is going.

Check the flow's validation badges too — a flow with errors can still be started, but a step with a
missing area or point will fail when it is reached.

## A loop never ends

That is a supported thing to build. Stop it with the debugger's stop key, or put a step inside the
loop that ends the execution.

## Nothing types where I expect

`KEYBOARD_INPUT` types wherever the keyboard focus already is. Put a `WINDOW_FOCUS` step or a click
before it.
