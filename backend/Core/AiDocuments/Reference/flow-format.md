# Flow format

The text form of a flow. One file per flow, sitting in the customer's repository beside the
template images it references.

It exists so a test can be reviewed in a pull request by someone who has never opened StepinFlow,
and so a model can read and write flows as easily as it reads code — which is the reason it is a
keyword language and not JSON. JSON has nowhere to put a comment, and intent is the one thing a
screenshot cannot carry.

The app still works from its database. This file is the interchange format: importing it replaces
every step of the flow, and the file wins.

---

## A complete flow

```
Script Language: v1
Flow:    Login and add to cart
Id:      8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111
Kind:    qa test
Description:
  # Signs in to Swag Labs, adds every product on the first page to the cart, and checks out.
  #
  # The site keeps the cart per user, so a failed execution can leave items behind for the next.

Areas:
  <[ Browser ]>       main   window process <[ chrome.exe ]> title contains <[ Swag Labs ]>   started by <[ chrome.exe ]>   scales with dpi   at 120dpi
  <[ Cart badge ]>    inside <[ Browser ]>   ratio 0.88 0.00  size 0.12 0.10
  <[ Inventory ]>     inside <[ Browser ]>   ratio 0.00 0.15  size 1.00 0.85
  <[ Login form ]>    inside <[ Browser ]>   ratio 0.30 0.18  size 0.40 0.40

Inputs:
  <[ username ]>      default <[ standard_user ]>
  <[ password ]>      secret

Templates:
  <[ template-a7k2m.png ]>    click 48 16   captured 2304x1377 at 120dpi
  <[ template-c3x9w.png ]>    click 12 12   captured 276x162 at 120dpi
  <[ template-l8p4w.png ]>    click 150 20   captured 922x648 at 120dpi
  <[ template-f2r6t.png ]>    click 200 150   captured 2304x1620 at 120dpi
  <[ template-p5z1h.png ]>    click 150 18   captured 922x648 at 120dpi
  <[ template-u9d3n.png ]>    click 150 18   captured 922x648 at 120dpi

Steps:

## Start from a clean browser

# A fresh profile every time, so the second execution never inherits the first one's session.
Launch   <[ Open the shop ]>   opens <[ Browser ]>   with <[ --user-data-dir={{temp}} https://www.saucedemo.com ]>

Wait For Still Image  <[ Login form appears ]>   template <[ template-f2r6t.png ]>   in <[ Browser ]>   timeout 15000ms
 Failure:
  End Execution  failed  <[ the site never loaded ]>

## Sign in

Find Image  <[ Find username field ]>   template <[ template-u9d3n.png ]> accuracy 0.85   in <[ Login form ]>
 Failure:
  End Execution  failed  <[ no username field on the login page ]>
 Success:
  Move   to <[ Find username field ]>
  Click
  Type   <[ {{username}} ]>

Find Image  <[ Find password field ]>   template <[ template-p5z1h.png ]> accuracy 0.85   in <[ Login form ]>
 Failure:
  End Execution  failed  <[ no password field on the login page ]>
 Success:
  Move   to <[ Find password field ]>
  Click
  Type   <[ {{password}} ]>

Find Image  <[ Find login button ]>   template <[ template-l8p4w.png ]>   in <[ Login form ]>
 Failure:
  End Execution  failed  <[ no login button ]>
 Success:
  Move   to <[ Find login button ]>
  Click

# The assertion: this is what makes the recording a test.
Wait For Text  <[ Products page loaded ]>   contains <[ Products ]>   in <[ Inventory ]>   timeout 10000ms
 Failure:
  Check Text   <[ Login error ]>   is not empty   in <[ Login form ]>
   Success:
    Notify       <[ Login failed: {{Login error}} ]>
  End Execution  failed  <[ did not reach the products page ]>

## Add everything on the page to the cart

Find All Images  <[ Find add buttons ]>   template <[ template-a7k2m.png ]> accuracy 0.9   in <[ Inventory ]>
 Failure:
  End Execution  failed  <[ no products to add ]>
 Success:
  # Once per button found: inside here, the search's name is this pass's button.
  Move   to <[ Find add buttons ]>
  Click
  # Give the badge a moment to update before the next click.
  Wait For Still Image  <[ Badge updated ]>  template <[ template-c3x9w.png ]>  in <[ Cart badge ]>  timeout 3000ms
   Failure:
    End Execution  failed  <[ the cart did not update after adding an item ]>

## Check out

Sub Flow  <[ Pay for the order ]>   <[ Checkout ]>   id <[ 5d2a7c11-3f4e-4b8a-9c6d-0e1f2a3b4c5d ]>
```

---

## Header

Everything the reader needs before the first step. Declared once, referenced by name.

### Script Language

```
Script Language: v1
```

Which version of this language the file is written in, as the first line. It is raised only when the
grammar changes, never by a StepinFlow release, so updating the app does not change a file's first
line. A file without it is read as v1, so a script written by hand may leave it out.

A file in a newer version than this app reads is refused at that line with `SCRIPT_LANGUAGE_NEWER`,
which names both versions: nothing after it is read, since every word the app does not know would be
an error of its own. An older version is read and upgraded, and the printer writes the newest.

| Version | Since |
|---|---|
| v1 | the first release from the Release workflow |

### Flow and Id

```
Flow:  Login and add to cart
Id:    8f14e45f-ea2b-4c3f-9f1a-77f0d2a3b111
```

`Flow` is the display name. `Id` is the identity, and it is what matters: an integer is unique to
one machine's database, and a repository is cloned into many. Without it a fresh clone cannot tell
"a new version of the login flow" from "a second flow that happens to be called login".

It is generated once and travels with every copy and export of that flow from then on.

`Flow` is also a file name: the flow exports to `<Flow>.sflw` with its templates in a folder of the
same name, and a repository is cloned onto Windows, macOS and Linux. So the name keeps the
strictest of their rules - none of `< > : " / \ | ? *` or the control characters, no space or dot
at either end, and not a Windows device name such as `CON` or `NUL.txt` - or the line is
`FLOW_NAME_INVALID`. No two flows share a name, whatever its case, because Windows and macOS would
make them one file: importing a file whose name a flow with another `Id` already has is refused as
`FLOW_NAME_TAKEN`.

`Kind` is what the flow is for: `automation` does a task, `qa test` checks an application works.
Either can be followed by `sub-flow`, for a flow that other flows call rather than one started on
its own: `Kind:    automation   sub-flow`. The line is always written. A script written by hand may
leave it out, and importing that script over a flow keeps what the flow already was; a new flow from
it is an automation. A sub-flow stays one even when a file says otherwise, because the flows that call it
point at it.

### Text is quoted with `<[` and `]>`

The quotes in this format are `<[` and `]>`. Every name and every piece of text - a message, a
command, a pattern, the text to type - is quoted, in the header and in the steps, whether or not it
contains a space. One rule reads back unambiguously; a rule about which names need quoting means a
parser has to guess where `Login form inside Browser` stops being a name.

```
Notify   <[ Login failed: "bad password" ]>
Shell    <[ List temp ]>   <[ dir C:\temp\ ]>
```

Nothing between the quotes is special. Double quotes and backslashes are text like any other, so
nothing is ever escaped, and what is written is what is read. The price is that a quote ends at its
first `]>`, so quoted text cannot hold one. The forms refuse `<[` and `]>` as they are typed, so
whatever they save can always be quoted.

The spaces just inside the quotes are layout, not text. The printer writes one on each side, and the
reader trims whatever is there, so `<[This text]>` and `<[    This text ]>` are the same text.

Four keywords take the rest of their line as written, without quotes, because nothing can follow
them: `Flow:`, `Id:`, a `#` comment and a `##` section.

### Every word means something

Unquoted, a word is a keyword, a number - `0.85`, `-10`, `800ms`, `120dpi`, `1920x1080` - or the
version `v1`.
Anything else is an error.

A line is read in the order its parts are written here, to its end. A word nothing on that line
expects is an error, and so is one the line needs and does not have - a `Notify` with no message, a
`Move to` with no target. Either way the error names the line and the column, and what could have
stood there:

```
Unexpected "offset", expected "inside" or "on screen".
```

rather than a step quietly losing part of what was written.

### Description

```
Description:
  # Signs in to the billing portal and downloads every invoice from last month as a PDF.
  #
  # The portal signs out after 15 minutes without input.
```

What the flow is for, in as many lines as it takes, under `Kind:`. Each line is written the way a
comment is - one `#`, then the text, trimmed - and a blank line is a bare `#`. A `#` directly under
`Description:` is its text; the first line that is not one ends it. A flow with no description
leaves the block out.

It is the sentence a model needs most: given the steps alone it can see what a flow does, and not
what it was for. The list of flows shows its first line.

### Areas

An area is a rectangle to look inside. Areas are the vocabulary of _where_, which is why steps say
`in <[ Inventory ]>` rather than carrying coordinates.

```
Areas:
  <[ Browser ]>     window process <[ chrome.exe ]> title contains <[ Swag Labs ]>   scales with dpi
  <[ Game ]>        inside <[ Browser ]>   ratio 0.10 0.20  size 0.80 0.70   scales with area 16:9
  <[ Header ]>      inside <[ Browser ]>   offset 0 0  size 1920 90   at 120dpi
  <[ Inventory ]>   inside <[ Browser ]>   ratio 0.00 0.15  size 1.00 0.85
  <[ Screen ]>      monitor primary
```

Roots first, then their children, each group alphabetical - so a child's `inside` always names
something already read, and two exports of one flow are the same bytes.

A root area is one of three things:

| form | what it is |
| --- | --- |
| `window process <[ chrome.exe ]> title contains <[ Swag ]>` | a window, by process and optionally title |
| `window process <[ chrome.exe ]> tab <[ shop.example.com/cart ]>` | a tab of that browser, by its address |
| `monitor primary`, `monitor <[ \\.\DISPLAY2 ]>` | a whole monitor; `primary` is the one that means the same thing on another PC |
| `on screen   offset 10 20  size 300 200` | fixed screen coordinates - right on the machine it was made on and nowhere else |

A window takes two optional clauses after its title, in this order:

- **`with frame`** - the window's title bar and borders are part of the area. Left out, the area is
  the window's content only, which is nearly always wanted: a different border style then shifts
  nothing inside it.
- **`started by <[ … ]>`** - what a `Launch` of the area starts when it is not open: a command line,
  the program first, or a link such as a Steam game's `steam://rungameid/1013320`.

**A browser tab** is `tab <[ address ]>` straight after the browser's process, and the area is that
tab's page. The tab whose address starts with it is the one, `https://` and `www.` left out on both
sides, at a boundary: `shop.example.com/cart` is also `shop.example.com/cart?item=4`, not
`shop.example.com/cartoons`. It names no title, because a browser's title is its front tab's: a
title would only match while the tab was in front. Its `started by` is the browser, which a
`Launch` opens at the address in a new window when no tab has it. `tab title contains` is refused.

```
  <[ Cart ]>        window process <[ chrome.exe ]>   tab <[ shop.example.com/cart ]>   started by <[ chrome.exe ]>
  <[ Game ]>        window process <[ game.exe ]>   with frame   started by <[ steam://rungameid/1013320 ]>
```

A step that searches in a tab looks at the front tab of each window of the browser and never
switches tabs: a tab behind another is not on screen, and the search fails saying so. `Focus Window`
and `Launch` bring it to the front, trying the front tabs first and then each tab in turn.

A child area is placed inside its parent, either by **ratio** (`ratio x y size width height`, each
0–1 with up to four decimals) or by fixed **offset and size** in pixels (`offset x y size width
height`). Both say where the area starts and how big it is, so both are written the same way.

Areas go one level deep: a child is inside a root, and an area inside a child is `AREA_TOO_DEEP`.

**`main`**, right after the name, marks the window the flow works in:

```
  <[ Billing portal ]>   main   window process <[ chrome.exe ]> title contains <[ Billing ]>
```

A recording is stored relative to it, which is what lets the flow work on another machine. There is
at most one - a second is `AREA_MAIN_DUPLICATE` - and it is always a root, so `main inside` is an
error. A main area `on screen` is screen coordinates, so the flow it
belongs to works on this machine only.

Ratios are what make one flow work at several sizes: a region defined as the bottom 85% of the
window is the bottom 85% at every width.

Two optional clauses end the line, in this order:

- **`scales with dpi`** or **`scales with area 16:9`** - what makes the things inside bigger or
  smaller on another screen. A browser or a native app keeps its contents' size when the window
  changes and only the monitor's DPI moves them; a game draws its picture in the largest rectangle
  of its shape that fits the window, so its contents follow that rectangle. `area` always names the
  game's shape, width:height: `16:9` for most PC games, `4:3`, `21:9`, `9:16` for a phone game.
  Left out, a child takes its parent's and a root is `dpi`. A child that takes `area` from its
  parent is measured on the whole parent, the game.
- **`at 120dpi`** - the DPI the area's `offset` and `size` were captured at, so inside a `dpi`
  parent they grow with the monitor. Left out, pixels stay as written.

### Points

A fixed position to click, for the cases where nothing is worth searching for.

```
Points:
  <[ Menu toggle ]>   inside <[ Browser ]>   ratio 0.95 0.05
  <[ Origin ]>        inside <[ Browser ]>   offset 12 12   at 120dpi
```

A point carries its own `at 120dpi`, the DPI its `offset` was captured at, for the same reason an
area does. `on screen` is a screen coordinate: right on this screen and nowhere else, which the
validator warns about.

### Inputs

The values a flow needs, by name, each with the value it was recorded with, so the file is a flow
that executes on its own.

```
Inputs:
  <[ username ]>    default <[ standard_user ]>
  <[ password ]>    secret
```

`default` is the recorded value, kept so a clone and a model's round trip still have it. A default is
quoted text, so like any other it cannot hold `]>`.

`secret` means the value is never written to any file: it is typed once on the Inputs tab and kept
in this machine's database, and an import keeps a secret's saved value when its name stays the same.
So a secret has no `default`, and writing both is an error: a hash cannot be typed back into a field,
and an encrypted value would need its key wherever the flow executes and stay in git history for good.

An input a step types with no value - a secret not set yet, or an empty default - is an error on that
input, so the flow does not start.

### Discord Bots

The bots the flow's `Notify` steps send through, by the names they have in Settings on this machine.

```
Discord Bots:
  <[ Alerts ]>
```

Only the name. The webhook is the credential, so it never reaches a file, and the rest - the name
it posts as, its avatar, its rate limit - is the bot's, shared by every flow on the machine. A
`Notify` names one of these, and a name not listed here is `DISCORD_BOT_UNDECLARED`; one listed twice,
in any case, is `DISCORD_BOT_DUPLICATE`. A bot's name is its own: an area or a step may have it too.
The section is written from the steps, as Templates is, so a bot nothing sends through is not
written back.

A name no bot here has is `DISCORD_BOT_UNKNOWN`, a warning at its line: the import adds a bot by
that name with no webhook, and its steps send through it, so they keep it. What they send goes
nowhere until the webhook is pasted in under Settings, Discord bots.

---

## Steps

One step per line. Nesting is one space per level: a branch sits one space in from its check, and
the steps under it one space in from the branch. A line indented further than one level past the
line above it is an error.

**What a step holds decides what may sit under it.** A check, `Shell`, `Launch`, `Focus Window`,
`Resize Window`, `Move Window` and `Close Window` have one `Success:` and one `Failure:`, and every
step under them goes in one of the two. `Loop`, `End Execution` and a branch hold steps directly.
Every other step - `Press`, `Click`, `Wait`, `Sub Flow` and the rest - holds none. A line anywhere
else is the `STEP_MISPLACED` error, and does not execute as it reads: a step under a check itself
never executes, nor does what is in a second `Success:`, and what is in a `Failure:` under a `Press`
executes every time, whether the press worked or not.

### Names are references

Every step has a name, and **names are unique within a flow** — as are area, point and input names,
because they share one namespace. That single rule is what lets a step be referenced by name rather
than by position, so a later step reads `Move to <[ Find login button ]>` and an edit somewhere above
it changes nothing.

**A name is declared above its first use.** An area is inside one written above it, a point in an
area from the header, and a step only ever names one it passed on the way down. So a file reads top
to bottom in one pass: a name nothing above declares is an error on the line that uses it, and a
name declared twice is an error at the second.

The recorder names steps from what it saw — `Find login button`, not `Check 7` — and falls back
to a number only on a collision.

**A cursor, wait, keyboard, system action, break, `End Execution` or `Notify` line carries no name.**
The app names those steps from their own settings when they are saved or imported — `Click`,
`Wait 2s`, `Type {{email}}`, `End as failed` — so the tree and the execution history can show them.
Nothing refers to them, so a name on their lines is an error. Every other line starts with its step's
name.

**An empty quote is a reference to nothing.** A step saved with no target or no window is written
`<[  ]>` where the name would be, and an import keeps it for the validator to report. A name that
nothing above declares is still an error on its line.

### Comments and sections

```
## Sign in
# A fresh profile every time, so the second execution never inherits the first one's session.
```

`##` marks a **section**, and a section carries a verdict: it fails if any step beneath it failed,
and passes otherwise. Sections do not nest and do not indent the steps under them.

That verdict is what a report is built from. A flow is a test _suite_, and each section in it is a
_test case_:

```xml
<testsuite name="login" tests="3" failures="1">
  <testcase name="Start from a clean browser"   time="2.1"/>
  <testcase name="Sign in"                      time="4.8"/>
  <testcase name="Add everything to the cart"   time="9.2">
    <failure message="the cart did not update after adding an item"/>
  </testcase>
</testsuite>
```

So a CI dashboard shows _"Sign in has failed 4 of the last 20 builds"_ rather than one flow flapping. Name sections after what a person would say they were doing, because those names
end up in front of everyone.

`#` is a **comment**, attached to the line below it, whatever that line is - a step, a `##` section
or a `Success:`/`Failure:` branch. This is where intent lives — the thing a screenshot can never
show, and the first thing a model reads when diagnosing a failure. A branch with nothing under it is
left out of the file, unless it has a comment saying why it is empty.

Only a step can carry a comment. One written above anything else - an area, a template, a header
line, or nothing at the end of the file - is left out with a `COMMENT_UNATTACHED` warning at the
comment, rather than a note that quietly moves onto a step further down. It breaks nothing, so the
file still imports, and the import reports the warning beside its result. The exception is a `#`
under `Description:`, which is the description's text.

### Checks

A check takes its own screenshot, looks at it, decides, and produces a result. Checks are what turn
a recording into a test — a flow holding none of them proves nothing.

```
Find Image  <[ Find login button ]>   template <[ template-l8p4w.png ]> accuracy 0.85   in <[ Login form ]>
 Success:
  Move   to <[ Find login button ]>
  Click
 Failure:
  End Execution  failed  <[ no login button ]>
```

There are three things to check and five ways to look, and the keyword says both at once:

| Keyword                | Produces      | Use                                           |
| ---------------------- | ------------- | --------------------------------------------- |
| `Find Image`           | one location  | the default                                   |
| `Find All Images`      | a list        | Success executes once per hit                 |
| `Wait For Still Image` | one location  | polls until it appears and stops moving       |
| `Wait For Image`       | one location  | polls until it appears, moving or not         |
| `Wait Until No Image`  | nothing       | the spinner is gone; the banner has cleared   |
| `Check Text`           | the text read | assert what the screen says                   |
| `Wait For Text`        | the text read | polls until it says it                        |
| `Wait Until No Text`   | nothing       | the error message has cleared                 |
| `Check Value`          | nothing       | tests a value an earlier step produced        |

The waiting forms take `timeout 10000ms` and poll, taking a fresh screenshot each time until the
answer comes out right or the timeout expires. That replaces every recorded sleep, and recorded
sleeps are the largest single source of flakiness in any record-and-replay tool. `no timeout` waits
for ever. A duration is always written in milliseconds, so it has one spelling.

`Wait For Still Image` is the wait for a picture: found in the same place twice, 100 ms apart, so a
click below it does not land where an animation was. `Wait For Image` takes the first match, for
something that never stops moving.

Making the mode part of the keyword means an impossible combination cannot be written down.
`Find All` reads a single screenshot and hands back every hit, which is meaningful for templates and
not for text, so there is no `Find All Texts` to mistype.

`Wait Until No …` is not "wait until gone": nothing verifies the thing was ever there, so it
succeeds immediately when the screen never matched at all.

The text forms narrow before they judge — `matches <[ total: (\d+) ]>` keeps the captured group, and the
condition is then tested against that. What is kept is what the steps under the check read as
`{{Name}}`, on either side, because a failure that says what was actually on screen is worth far
more than one that only says it failed. It is dropped once the flow moves past the check, so a step
that wants it sits under it.

```
Check Text   <[ Read the total ]>        matches <[ total: (\d+) ]>   in <[ Cart badge ]>
 Success:
  Check Value  <[ Order is large ]>      <[ {{Read the total}} ]> > <[ 100 ]>
```

The conditions are `is`, `is not`, `contains`, `does not contain`, `matches`, `is empty`,
`is not empty`, `>`, `<`, `between <[ 1 ]> and <[ 9 ]>`, and for a length in characters
`has length`, `longer than` and `shorter than`, each followed by a whole number: `has length <[ 6 ]>`.

**A check's result must be read.** One that nothing branches on and nothing references was never
really made, and the validator rejects it before the file is saved. Both branches are optional;
ignoring the check entirely is not.

### Wait once, then branch freely

`Wait For` and `Find` answer different questions, and using the wrong one is what makes a suite slow
rather than wrong.

`Wait For` asks _"has this appeared yet?"_ — a question whose answer changes, so waiting is the
point. `Find` asks _"which state am I in?"_ — a question whose answer is already final. A phone
layout does not turn into a desktop layout after ten seconds, so a timeout there buys nothing and
costs its full length on every execution that takes the fallback.

So wait once, on something that is always present, then branch instantly:

```
Wait For Still Image  <[ Page loaded ]>   template <[ template-o4j7b.png ]>   in <[ Browser ]>   timeout 15000ms
 Failure:
  End Execution  failed  <[ the page never loaded ]>

Find Image  <[ Desktop nav present? ]>   template <[ template-n6v2e.png ]>   in <[ Browser ]>
 Failure:
  Move   to point <[ Hamburger menu ]>
  Click
 Success:
  Move   to <[ Desktop nav present? ]>
  Click
```

The anchor absorbs the patience once per page. Every layout question after it is free and still
safe, because the page is already known to have rendered. Three fallbacks on that page cost nothing
instead of three timeouts.

A step carrying both a populated `Failure:` branch and a long timeout is almost always a branch
point that was written as a wait. That is a warning, not an error - the flow still works, it is
just paying for patience it cannot use.

### Actions

```
Move        to <[ Find login button ]>
Click       right double
Move        to point <[ Menu toggle ]>
Click
Type        <[ {{username}} ]>
Press       <[ Ctrl+C ]>
Press       <[ Ctrl ]>   hold
Click
Press       <[ Ctrl ]>   release
Scroll      down 3
Wait        800ms
System      SHUTDOWN_IN 60000ms
```

**Every step is a line.** These lines carry no name: a step like them is named by what it does,
`Click` or `Wait 800ms`, numbered when the flow has two, and so are `End Execution` and `Notify`. A
click and a scroll act where the cursor is, so the `Move` above them says where and the line itself
says only what. `to` takes a name from the one namespace - a check's
result or a point - and a move saved with neither is written `to <[  ]>`, which the validator
reports. A click is left and single unless it says otherwise: the button (`right`, `middle`) comes
first, then what it does (`double`, `hold`, `release`). `Wait` is a fixed sleep and a last resort;
prefer a `Wait For` check.

**A key held over a click is a line of its own, before and after.** `Press` presses its keys and
lets them go; `hold` leaves them down for the lines that follow and `release` lets them up, the way
a click's `hold` and `release` split a drag. So a Ctrl+click is the three lines above - the click
stays a click, and knows nothing of the key. A hold names any keys, a modifier on its own included
(`<[ Ctrl ]>`, `<[ Ctrl+Shift ]>`); typed text cannot be held. A hold with no release of the same
keys anywhere below it is the `KEYS_NOT_RELEASED` warning, and whatever is still held when an
execution ends - however it ends - is let go, so a flow that fails between the two lines does not
leave Ctrl down on the machine. A press may name a modifier on its own too: `Press <[ Win ]>` opens
the Start menu.

**A key is written by its name, in any case,** and a combination joins names with `+`: a press is
its modifiers and then one key, `<[ Ctrl+Shift+T ]>`, while a hold and a release take theirs in any
order. A name outside this list is the `KEYS_INVALID` error, and so is a press with anything but a
modifier before its last key - `Ctrl+C`, never `C+Ctrl`. What a key types is the layout's business:
to type a character, use `Type`.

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

These are the keys both Windows and Linux press. Power and Sleep are not, since `System` does that
on purpose, nor are the Japanese and Korean input keys or a key only one system has; a recording
leaves them out.

**`System` asks one thing of the PC itself**: `LOCK_WORKSTATION`, `SLEEP_PC`, `CANCEL_SHUTDOWN`, or
`SHUTDOWN_IN` with how long until it shuts down. The flow carries on meanwhile.

**`Launch` starts something and carries on.** Unlike `Shell`, it does not wait for it to close. After
its name it is written one of two ways:

- **`opens <[ area ]>`** - the app, or browser tab, it opens. What starts is what the area is
  `started by`, and `with <[ … ]>` adds arguments after it: a fresh browser profile, or a window
  size. When the area is already open the launch is skipped, and when it is not the step waits for
  it - 30 seconds, or the step's own timeout - so the next line does not act on a screen that is
  still loading. Not `in`, which on every other line means where a step works.
- **`<[ command ]>`** - a command line of its own, the program first, quoted when its path has a
  space: a script, a file or a URL, started and left.

It moves nothing: placing the window is a `Move Window` or `Resize Window` line of its own.

```
Launch   <[ Open the app ]>     opens <[ App ]>   with <[ --profile test ]>
Launch   <[ Start the game ]>   opens <[ Game ]>
Launch   <[ Open the notes ]>   <[ notepad.exe notes.txt ]>
Shell    <[ Read it ]>          <[ Get-Clipboard ]>
```

**A `Launch` or `Shell` line starts with the step's name**, as a check does, because a check or typed
text reads what a command printed by it: `<[ {{Read it}} ]>`. A line without its name is refused.

**A window step starts with its name, then names the area of the window it acts on.** The name comes
first, as a check's does, because a `Break` or a `Notify` under it refers to it by name, and a line
without it is refused. `Focus Window`, `Resize Window`, `Move Window` and `Close Window` then take the
name of a `window` area from the header, so a window is described once, under Areas, and the searches
in it and the steps that place it all follow when its title changes. Several window steps can name
the same area. It has to be a window or a browser tab: a monitor or a region has nothing to focus,
resize, move or close, which is `AREA_NOT_A_WINDOW`. A tab's window is the browser window holding it,
with the tab brought to the front of it first. A step saved with no area is written `<[  ]>` in its
place, which the validator reports. `size` on `Resize Window` is what its area measures: an
application's inside, without the title bar and borders unless the window's line ends `with frame`,
and a tab's whole browser window.

```
Focus Window    <[ Bring the browser up ]>   <[ Browser ]>
Resize Window   <[ Resize window to 1280x720 ]>   <[ Browser ]>   size 1280 720
Move Window     <[ Move window ]>   <[ Browser ]>   to point <[ Left half ]>
Close Window    <[ Close window ]>   <[ Editor ]>
Close Window    <[ Close window, forced ]>   <[ Editor ]>   timeout 10000ms   then force
```

`Close Window` asks the window to close, as its X does, and waits 5 seconds for it to go, or its
`timeout`. `then force` ends the window's program when it is still open after that, nothing saved.
A tab's close is Ctrl+W on that tab, and `then force` on a tab is `CLOSE_FORCED_ON_TAB`, since its
program is the whole browser.

**A key between a hold and its release is written without the held keys.** Under `Press <[ Ctrl ]>
hold`, Ctrl+C is `Press <[ C ]>`: pressed as `Ctrl+C`, the press would let Ctrl go, and the click
after it would arrive without it.

### Loops

```
Loop  <[ Retry sign in ]>   5 times
Loop  <[ Poll the inbox ]>   forever
```

A loop is named, so a `Break` inside it can say which one it leaves.

Working through every hit of a search is not a loop. A `Find All Images` takes one screenshot and
executes its Success branch once per hit, and inside that branch the search's own name is the hit
of the current pass:

```
Find All Images  <[ Find add buttons ]>   template <[ template-a7k2m.png ]>   in <[ Inventory ]>
 Success:
  Move   to <[ Find add buttons ]>
  Click
```

A step after all the hits is the next step after the search.

### Breaking out

```
## Sign in
Loop  <[ Retry sign in ]>   3 times
 Move            to point <[ Sign in button ]>
 Click
 Wait For Still Image  <[ Signed in ]>   template <[ template-v1y8s.png ]>   in <[ Browser ]>   timeout 5000ms
  Success:
   Break  out of <[ Retry sign in ]>
```

`Break` leaves a step it sits inside and carries on with what follows that step: out of a loop, it
does no more passes; out of a `Find All Images`, it works through no more hits; out of any other
check, it skips the rest of that branch. It names a step it sits inside, never one beside it, never
a `Success:` or `Failure:` line - leaving a branch is leaving its check - and never an `End Execution`,
which has already stopped the flow. So the name a `Break` uses is always written above it. A `Break`
saved with no step to leave is written `out of <[  ]>`, which the validator reports.

A retry is a loop with a count and a `Break` on success, as above: it gives up after the count
rather than trying for ever, and the part that repeats is the part indented under the loop.

### Notify

```
Notify   <[ the total looks wrong ]>   through <[ Alerts ]>   with result of <[ Read the total ]>
Notify   <[ the total looks wrong ]>  <[  ]>  <[ check the VPN first ]>
```

Sends the message through the Discord bot `through` names, one under Discord Bots in the header.
Keep the `through` a line has, and send only through a bot the header lists: a bot is a webhook on
this machine, so one made up is a bot nobody has. A line with no `through` sends nothing. A quote
ends with its line, so a message of several lines is a quote for each, a blank line an empty one.
`with result of` puts what a check or command found at the top of the message - the text read, the
template and its accuracy, the exit code - and names one the `Notify` sits under, in its `Success:`
or `Failure:`. One it does not sit under is `REPORTED_STEP_UNREACHABLE`.

### Ending an execution

```
End Execution  failed   <[ did not reach the products page ]>
End Execution  passed
```

Stops the flow and stamps the verdict. Without it a flow ends after its last step: an automation
has completed, and a QA test is inconclusive, because nothing in it said (below).

Cleanup belongs above it, which is why it is a step and not a flag:

```
 Failure:
  Move     to point <[ Log out ]>
  Click
  Notify   <[ checkout failed ]>
  End Execution  failed  <[ could not complete the order ]>
```

### Sub-flows

```
Sub Flow  <[ Pay for the order ]>   <[ Checkout ]>   id <[ 5d2a7c11-3f4e-4b8a-9c6d-0e1f2a3b4c5d ]>
```

The step's name comes first, then the sub-flow it executes; a line without both is refused. The
line names the sub-flow by its name, for the reader, and by its `Id`, which finds it on another
machine or branch even after either side renamed it. A line written by hand may leave the `id` out,
and is matched by the name, which no two flows share. The flow it finds has to be a sub-flow: one that is not here, or is not a sub-flow,
leaves the step with nothing to execute, imported with a warning - `SUB_FLOW_UNKNOWN` or
`SUB_FLOW_NOT_CALLABLE` - and the step's form says to pick one.

### Cleanup under End Execution

`End Execution` decides the verdict and everything indented under it is what happens afterwards -
closing the application, a notification, a webhook. They are ordinary steps, so anything a flow can
do a teardown can do:

```
End Execution  failed  <[ did not reach the products page ]>
 Close Window  <[ Close the browser ]>   <[ Browser ]>   then force
 Notify  <[ login smoke failed ]>
```

`Close Window` lets the application close the way its X does. `Shell KILL_PROCESS` ends every program
of a name at once, nothing saved, and suits one left over from a crash.

The verdict is fixed the moment the step is reached. A cleanup step failing is recorded but changes
nothing, and a second `End Execution` underneath is rejected - the first one already decided.

A QA test that reaches the end without an `End Execution` anywhere is **inconclusive**: not a pass
and not a failure, because nothing in it ever said. A QA test whose every check failed looks exactly
the same from the outside, which is why walking to the end is not reported as success. An automation
that reaches the end has **completed**: it was written to do something, and it did.

A path relative to the repository root, because names are only unique within a flow.

### Disabled steps

```
Disabled Wait    800ms
Disabled Loop    <[ Retry ]>   5 times
 Click
Click
```

`Disabled` ahead of a step's line means an execution skips that step and everything indented under
it, and goes on to the next line. The rest of the line is written as it always is. The Click under
the loop above is skipped with it, and the last Click is executed. A step under a disabled one has
its own word or none, kept for when the one above is enabled again.

A `Success:`, a `Failure:` or a `##` section executes nothing of its own, so the word in front of
one is `TOKEN_UNEXPECTED`.

It is the tester's switch. A revision keeps each `Disabled` as it found it and never adds one to get
past a problem: a step that fails is reported, not switched off.

---

## Templates

`template <[ template-l8p4w.png ]>` names a file in a folder beside the flow:

```
flows/
  login.sflw
  login/
    template-l8p4w.png
    template-u9d3n.png
```

A folder, not an archive: git can then show _which_ image changed, which is the whole point of
putting tests in a repository.

A template made in the app is named once, when it is created: `template-k3x9q.png`, five random
characters from `0-9a-z`, drawn again if the flow already has it. A file written by hand can use any
name a file can have that ends in lowercase `.png`, such as `login-button.png`; any other is
`TEMPLATE_NOT_PNG`. Either way the name is kept exactly as it is through every import and export.
Two names that differ only in case are one file on Windows and macOS, so they are
`TEMPLATE_DUPLICATE`. Only PNGs are read from the folder, by their bytes as well as their name: a
JPEG renamed to `.png` is not one, and its template is imported without a picture.

**Not** a content hash, and not the database id: a hash changes whenever the image is edited and an
id whenever the flow is imported, and either way git would record a delete and an add rather than a
modification, which throws away the one thing this layout is for.

### On the step: how it is searched for

```
Find Image  <[ Find login ]>   template <[ template-k3x9q.png ]> accuracy 0.9  template <[ template-q7m5c.png ]> accuracy 0.85   match shape and colour   in <[ Login form ]>
```

The templates are alternatives: any one found is enough, tried in the order written.

- **`accuracy`** - follows the template it belongs to, so it cannot be read as the step's. Each
  template has its own: one variant of an icon can need a looser bar than another. It is the shape
  score in both modes. Left out, it is 0.8.
- **`match shape and colour`** - the mode, for every template in the step. Written only when it is
  not `match shape`, which is what a line without it is.

| mode | compares |
| --- | --- |
| `shape` | the pattern, with each picture's own brightness and contrast taken out |
| `shape and colour` | the pattern, then the colour and the contrast where it matched - tells an enabled button from a disabled one |

### In the header: what the picture is

```
Templates:
  <[ template-k3x9q.png ]>    click 150 20   captured 922x648 at 120dpi
```

Facts about the picture rather than the search, once per file:

- **`click 150 20`** - the point a match gives, so where a `Move to` the search lands: x and y from
  the template's top left. It scales with the template.
- **`captured 922x648`** - the size of the area the template was captured in, or for an area that
  `scales with area`, of its game's area, even when the template was cut from a region of it. What
  `scales with area` measures against.
- **`at 120dpi`** - the DPI it was captured at. What an area that `scales with dpi` measures
  against.

Every template a step names has a line here, and every line has a `click`: a template always says
where it is clicked. Steps that name the same file share that one picture in the flow, each with
its own `accuracy`. A step naming a file with no line is `TEMPLATE_UNKNOWN`, and a line with no
`click` is a syntax error. The size and DPI are optional; one with neither is searched at the size
it was captured.

---

## What the parser guarantees

**Import is transactional.** Parse the whole file, then replace. Everything before the transaction
is pure, so a typo reports its line and leaves the existing flow untouched rather than
half-replaced.

**Every word is accounted for.** A word left over on a line, and a word a line needs but does not
have, are both errors with a line and a column - nothing is dropped and nothing is guessed. Every
such error is one code, `TOKEN_UNEXPECTED`, because its message already names the token and what
could have stood there. The other codes are kinds of problem rather than places in the grammar: a
newer script language, a line indented too far, a template described twice, a bot listed twice or
not listed, no `Flow:` line, a flow name that cannot be a
file name, a name nothing above declares, a name declared twice, an area inside one that is already
inside another, a second `main` area.

**A warning does not stop an import.** A comment with no step below it is the one warning today.
Errors and warnings come back as two lists, each with its line and column, and a file that imports
still returns its warnings.

**Names correlate history.** Execution history is keyed on step name, and an execution step keeps
the name it executed under while its foreign key is set null rather than cascaded — so a re-import
keeps the trend for every step whose name did not change. Renaming a step starts its history over —
accepted, because renames should be rare. A step named by its settings is renamed when they change,
which starts its history over the same way.

**The file wins.** A UI edit and a `git pull` cannot both be true. Importing overwrites.

**The round trip is the acceptance test.** Export, import, export again, byte identical - and the
imported areas, points and templates equal to the originals field by field, because identical bytes
cannot see a field the printer never prints. Verified two ways: purely, and through a real database
with template bytes written to disk and read back. A file written by hand is checked as well: its
template names come back out as they went in, extension included.

What the parser checks is structural — is that a keyword, is that a condition, does that name exist
above, does every word belong. The semantic validator checks the saved flow, as it does after a
save from a form, so a flow it finds errors in is imported and shows them.

A `Sub Flow` step links to the sub-flow already in the app with its `Id`, else its name; one that
is not there comes in empty, with a warning, rather than refusing the file. Import a sub-flow
before the flows that call it.

---

## Settled

- **`Launch` is one step.** Its target is the area it opens, or an executable or a URL of its own;
  anything else goes in its arguments.
- **The text checks produce a value read as `{{Name}}`**, sharing the syntax with inputs. One
  substitution rule, and a step result and an input read the same because at the point of use they
  are the same thing.
- **There is no separate read step.** A read that nothing checks is a check that was never made, so
  reading and deciding are one step: `Check Text … is not empty` is the read that used to exist,
  and it can no longer silently hand on an empty string.
- **Sections carry a verdict**, and are the unit a report is built from.
