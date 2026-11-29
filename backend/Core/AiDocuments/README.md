
# StepinFlow help

StepinFlow builds and executes GUI automation. A **flow** is a list of **steps** that click, type,
search the screen for an image, read text off it, execute commands, and call other flows.

## Where to start

- **Concepts** — [Flows](concepts/flows.md), [Areas](concepts/areas.md), [Points](concepts/points.md),
  [Steps and branches](concepts/steps-and-branches.md), [Checks](concepts/checks.md),
  [How execution works](concepts/how-execution-works.md)
- **Step reference** — one page per family, in [steps/](steps/)
- **Guides** — [Recording a flow](guides/recording-a-flow.md), [Debugging an execution](guides/debugging-an-execution.md)
- **Reference** — [Validation messages](reference/validation-messages.md), [Settings](reference/settings.md),
  [Flow format](reference/flow-format.md), the text form of a flow
- **Examples** — real flows, finished by hand: [an idle game](examples/example-firestone.md), built
  from pictures and loops, and [a website](examples/example-crude-oil-price.md), read with OCR, as
  recorded and as fixed
- **When something goes wrong** — [Troubleshooting](troubleshooting.md)

## What StepinFlow is not

It does not read a program's internals. It works from what is on screen: pixels it matches against
saved images, text it reads with OCR, and windows it finds by process name and title. Anything it
cannot see, it cannot act on.
