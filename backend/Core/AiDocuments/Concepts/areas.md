# Areas

## What an area is

An area is a rectangle on screen, worked out fresh every time a flow executes. Steps that look at
the screen — image search and read text — search inside an area rather than the whole desktop, and
the window steps — focus, resize and move — act on the window an `APPLICATION` area finds.

An area is not fixed coordinates. It is a rule for finding a rectangle, which is why a flow built
on one machine can work on another.

## Area types

| Type | What it finds |
|---|---|
| `CUSTOM` | A rectangle you drew. Can sit inside another area; with nothing around it, it is fixed screen coordinates. |
| `APPLICATION` | A window, found by process name and title pattern. |
| `MONITOR` | A whole screen. **Primary monitor** is whichever monitor is primary, the one choice that means the same thing on another PC. A named one (`\\.\DISPLAY2`, or `DP-1` on Linux, which names monitors by their connectors) can be renumbered when monitors are plugged in or out, and one that is not connected is an error, `MONITOR_NOT_CONNECTED`. |
| `BROWSER_TAB` | A tab of a browser, by its address - `tab <[ shop.example.com/cart ]>` after the browser's process in the script. The area is the tab's page. |

## Application areas

An `APPLICATION` area finds a window when it is resolved, by process name plus a title pattern.
The pattern is matched with one of `CONTAINS`, `EQUALS`, `STARTS_WITH` or `REGEX`.

When several windows match, the frontmost one is used. There is no instance index.

The same area is what a window step names, so one description of a window serves the searches
inside it and every step that focuses, resizes or moves it.

**Client area** is an option. With it on, the area covers the window's content and excludes the
title bar and borders, so a window with a different border style does not shift everything inside,
and a `Resize Window` of it sets that content's size. It is on unless the window's line in the
script ends with `with frame`.

The **Application** field lists one row per app, with its open windows' titles under it, because
the area matches the app, not one of its windows.

**Started by** says what a `Launch` of the area starts when the app is not open - a command line, or
a link. Picking an open app fills it in: a Steam game's `steam://rungameid/<id>`, since a Steam game
started from its own program file restarts through Steam or refuses, then on Linux its package's
launcher - a Snap's `/snap/bin/firefox`, a Flatpak's, an AppImage's file - since those programs'
paths change with each update or go when the app quits, then its program file.
`started by <[ … ]>` on the window's line in the script. A Windows path in a flow from Windows is
not found on Linux (`LAUNCH_PROGRAM_NOT_FOUND`): the person picks the app again on this PC.

## Browser tab areas

A `BROWSER_TAB` area is a tab of a browser - Chrome, Edge, Brave or Firefox - found by its
**address**, and the area is the tab's page: what is below the address bar, not the browser around
it. The tab whose address starts with the area's is the one, `https://` and `www.` left out on both
sides, so an address pasted from the address bar matches what the address bar shows.

It names its **browser** and no window title. A browser's title is its front tab's, so a title
would only match while the tab was already in front. Every window of the browser is looked in.

Only a window's front tab says its address, which decides what each step does:

| step | a tab behind another |
|---|---|
| a search in the area | not on screen: the search fails, and never switches tabs behind your back |
| `Focus Window`, `Resize Window`, `Move Window` | brought to the front of its window first, then the window acted on |
| `Launch` | brought to the front rather than opened again |

Bringing one to the front tries the front tab of each window first, then each tab in turn, and a
window it is not in goes back to the tab it showed. Several tabs flick past while it looks.

**Started by** is the browser, filled in when an open one is picked. A `Launch` with no tab at the
address starts it with `--new-window` and the address, so the tab does not land among whatever the
browser's last window had open.

The tabs are read through the desktop's accessibility interface, the way a screen reader reads them:
UI Automation on Windows, AT-SPI on Linux. On Linux StepinFlow turns the desktop's accessibility on
as it starts, and a browser open from before shows its tabs once it is started again. It is the
Browser tabs row on Home's Permissions card, where it can be turned off; while it is off, no flow
executes. On macOS a tab area does not resolve yet.

## Nesting areas inside other areas

A `CUSTOM` area can sit inside another area, one level deep. The parent can be any type; the child
is always `CUSTOM`, because the other types find their own rectangle and ignore a parent.

One level deep means the parent sits inside nothing, and an area with areas inside it cannot go
inside another. The form only offers areas that sit inside nothing, and hides **Inside** on an area
that has regions inside it. A save or an import that breaks this is refused.

The child is stored as an offset from the parent, either in pixels or as a percentage. When the
flow executes, the parent is resolved first and the child is placed relative to wherever the
parent turned out to be.

Pixels are stored with the DPI they were captured at, so inside a parent that scales with DPI they
grow with the monitor's scaling. Inside a parent that scales with its size, percent is the form
that survives a resize.

This is what makes a flow portable. Resize the application window at the start of a flow, and
everything defined inside it lands in the same relative place on any machine.

## The main area

One area can be marked **Main area** - `IsMain` in the data, `main` on its line in the script. It
is the window the flow works in. A recording is stored relative to it.

There is at most one, and it always sits inside nothing: the main area is the window itself, never
a region of one. Saving a second area as main is refused until the first is unmarked, and so is an
import with two, or with one inside another area.

A main area that is a `CUSTOM` rectangle on screen is fixed screen coordinates, so the flow works on
the machine it was made on and nowhere else. Make the main area an application window instead.

## What an area's contents scale with

Every area says what makes the things inside it bigger or smaller on another screen - **Contents
scale with** on the form, `ScalesWith` in the data. It decides how every template searched in the
area is scaled.

| Setting | For | What it follows |
|---|---|---|
| `DPI` - Screen DPI | browsers, normal apps, the OS | the monitor's scaling. Resizing the window moves things but does not resize them. |
| `AREA` - Area size | games | the game's picture: the largest rectangle of the game's shape that fits the area. |

Left unset, a region inside another area follows its parent, and any other area follows the DPI.
An **application** has no default and must be told, because a normal app and a game look the same
from outside. A game running inside a browser is the case for the two to differ: the browser tab
scales with DPI, the game region inside it with its size.

An area set to Area size also names the game's shape - **Aspect ratio** on the form,
`AspectRatioWidth` and `AspectRatioHeight` in the data, 16:9 unless changed. A game draws its picture
in the largest rectangle of that shape that fits its window, and fills the rest with more of its
world or with black bars, so its buttons grow and shrink with that rectangle's height. Most PC games
are 16:9; one that shows bars at the sides of a wide window is often 4:3; a phone game is 9:16. The
shape only matters when the window's shape changes: at the shape the templates were captured at,
every aspect ratio gives the same size.

That area is the game's area. A region inside it that follows it is measured on the whole game,
because the game sized what is in the region. A region given its own Area size is a game of its own,
like a game drawn in a web page.

Some games size their interface their own way - a UI scale setting, steps of whole sizes, a layout
that rearranges itself in a narrow window. For those, resize the window at the start of the flow to
the size its templates were captured at; that works for every game.

The wrong setting makes every template in the area the wrong size on another screen, which shows up
as a search scoring far below its accuracy.

## Screen coordinates

A `CUSTOM` area with no parent - and a region inside one - is fixed screen coordinates. It is right
on the screen it was drawn on and somewhere else on any other. Every step that uses one gets a
`SCREEN_COORDINATES` warning. Put it inside a window or a monitor instead.

## Capturing an area

Choose capture, and a transparent overlay covers the screen. Drag a box.

If the area has a parent, the overlay dims everything outside the parent, outlines it, names it,
and stops the drag from leaving it — so you cannot draw a region that would be cropped away when
the flow executes.

The parent is resolved before the overlay opens. An application that is not running stops you
before you draw rather than after.

The offset is worked out for you, and so is the DPI it was captured at. You never type
coordinates.

## Editing an area that has children

Editing a parent warns about any pixel-positioned children inside it. Children that no longer fit
are detached when you save and keep their position on screen. They are never cropped and never
deleted — the same policy applies when a parent area is deleted.

## Deleting an area a step uses

The step survives and its area reference is cleared. Validation then reports `AREA_MISSING` on that
step.
