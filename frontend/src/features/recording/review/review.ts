import { RecordedWindowEnum } from "../../../../../electron/shared/types";
import { CursorButtonActionTypeEnum } from "@/shared/enums/backend/cursor-button-action-type-enum";
import { ElementFoundByEnum } from "@/shared/enums/backend/element-found-by-enum";
import { RecordedActionKindEnum } from "@/shared/enums/backend/recorded-action-kind-enum";
import { ReviewChoiceEnum } from "@/shared/enums/backend/review-choice-enum";
import { SearchByEnum } from "@/shared/enums/backend/search-by-enum";
import type { RecordedActionDto } from "@/shared/models/database/recorded-action-dto";
import type { ClickedElementDto } from "@/shared/models/clicked-element-dto";
import type { ClickGroupDto } from "@/shared/models/click-group-dto";
import type { PressedElementDto } from "@/shared/models/pressed-element-dto";
import type { RecordingResultDto } from "@/shared/models/recording-result-dto";
import type { ReviewedRecordingDto } from "@/shared/models/reviewed-recording-dto";
import { Gesture, type GestureFields } from "@/features/recording/gesture/gesture";

// A wait is three times what the tester waited, and never under 10 s, because the machine a flow
// executes on is often slower than the one it was recorded on; never over 60 s either.
const WAIT_FACTOR = 3;
const MINIMUM_WAIT_MILLISECONDS = 10_000;
const MAXIMUM_WAIT_MILLISECONDS = 60_000;

const SECRET_LABEL = /pass(word|code)?|\bpin\b|secret/i;

/** In the main area's pixels. */
export interface ElementRectangle {
  x: number;
  y: number;
  width: number;
  height: number;
}

/**
 * What the tester has decided about one action so far: what a gesture's window asks, and for any
 * action the template's rectangle and whether typed text is a secret. A search goes by the picture
 * cut along the rectangle, or by the words read inside it; a stage's name is of a stage marked
 * while recording, or one beginning at this action.
 */
export interface ActionReview extends GestureFields {
  element: ElementRectangle | null;
  isSecret: boolean;
}

interface ReviewOption {
  label: string;
  value: ReviewChoiceEnum;
}

/** What Review lists: everything the tester did. A pause is a wait, not something they did. */
function listedActions(result: RecordingResultDto): RecordedActionDto[] {
  return result.actions.filter((x) => x.kind !== RecordedActionKindEnum.PAUSE);
}

/** Where it was pressed matters: a click, a drag, a check. */
function isPointed(action: RecordedActionDto): boolean {
  return (
    action.kind === RecordedActionKindEnum.CLICK ||
    action.kind === RecordedActionKindEnum.DRAG ||
    action.kind === RecordedActionKindEnum.CHECK
  );
}

/** Searches for the template Review's rectangle cuts. */
function isTemplateChoice(choice: ReviewChoiceEnum): boolean {
  return (
    choice === ReviewChoiceEnum.WAIT_AND_CLICK ||
    choice === ReviewChoiceEnum.CHECK_THERE ||
    choice === ReviewChoiceEnum.CHECK_GONE
  );
}

function isOutside(action: RecordedActionDto): boolean {
  return action.window === RecordedWindowEnum.OTHER;
}

function elementOf(result: RecordingResultDto, action: RecordedActionDto): ClickedElementDto | undefined {
  return result.clickedElements.find((x) => x.actionIndex === action.index);
}

/** What the press landed on, as its application described it. None for a game. */
function pressedOf(result: RecordingResultDto, action: RecordedActionDto): PressedElementDto | undefined {
  return result.pressedElements.find((x) => x.actionIndex === action.index);
}

/** As its application has it: button “Add to cart”, not enabled. */
function describePressed(pressed: PressedElementDto): string {
  const parts = [pressed.name.length > 0 ? `${pressed.role} “${pressed.name}”` : pressed.role];
  if (pressed.isPassword) parts.push("a password field");
  if (!pressed.isEnabled) parts.push("not enabled");
  if (pressed.isChecked === true) parts.push("ticked");
  if (pressed.isChecked === false) parts.push("not ticked");

  return parts.join(", ");
}

/** Where a new page began, by its words or by the window's title: where a stage may begin. */
function startsPage(result: RecordingResultDto, action: RecordedActionDto): boolean {
  return result.screenChanges.some((x) => x.nextActionIndex === action.index && (x.isNewScreen || x.isNewTitle));
}

function groupOf(result: RecordingResultDto, action: RecordedActionDto): ClickGroupDto | undefined {
  return result.clickGroups.find((x) => x.actionIndexes.includes(action.index));
}

/** A QA test can also type a value wrong on purpose, to prove the application rejects it. */
function optionsFor(
  action: RecordedActionDto,
  element: ClickedElementDto | undefined,
  isQaTest: boolean,
): ReviewOption[] {
  const leaveOut = { label: "Leave out", value: ReviewChoiceEnum.LEAVE_OUT };

  // A check looks inside the window the flow works in, so one outside it has nothing to look at.
  if (action.kind === RecordedActionKindEnum.CHECK) {
    if (isOutside(action)) return [leaveOut];

    return [
      { label: "Wait until it is there", value: ReviewChoiceEnum.CHECK_THERE },
      { label: "Wait until it has gone", value: ReviewChoiceEnum.CHECK_GONE },
      leaveOut,
    ];
  }

  if (action.kind === RecordedActionKindEnum.STAGE) return [{ label: "A stage", value: ReviewChoiceEnum.KEEP }, leaveOut];

  if (action.kind === RecordedActionKindEnum.SUBSTITUTE)
    return [
      { label: "A command", value: ReviewChoiceEnum.EXECUTE_COMMAND },
      { label: "Open an application", value: ReviewChoiceEnum.LAUNCH_APP },
      { label: "A notification", value: ReviewChoiceEnum.NOTIFY },
      { label: "Type an input", value: ReviewChoiceEnum.TYPE_INPUT },
      { label: "A wait", value: ReviewChoiceEnum.WAIT },
      { label: "A stage begins", value: ReviewChoiceEnum.BEGIN_STAGE },
      leaveOut,
    ];

  if (isPointed(action)) {
    const isDrag = action.kind === RecordedActionKindEnum.DRAG;
    const atSpot = {
      label: isDrag ? "Drag from this exact spot" : "Click this exact spot",
      value: ReviewChoiceEnum.CLICK_AT_SPOT,
    };

    if (isOutside(action)) return [leaveOut, atSpot];
    if (!element) return [atSpot, leaveOut];

    const waitFor = {
      label: isDrag ? "Wait for it, then drag" : "Wait for it, then click",
      value: ReviewChoiceEnum.WAIT_AND_CLICK,
    };

    // With nothing there to look for, a search would click the wrong place.
    if (element.foundBy === ElementFoundByEnum.NOTHING) return [atSpot, waitFor, leaveOut];

    return [waitFor, atSpot, leaveOut];
  }

  if (action.kind === RecordedActionKindEnum.TYPING) {
    const typing: ReviewOption[] = [
      { label: "An input", value: ReviewChoiceEnum.INPUT },
      { label: "Type it as written", value: ReviewChoiceEnum.TYPE_AS_WRITTEN },
    ];
    if (isQaTest) typing.push({ label: "Wrong on purpose", value: ReviewChoiceEnum.WRONG_ON_PURPOSE });

    return [...typing, leaveOut];
  }

  if (action.kind === RecordedActionKindEnum.SCROLL)
    return [{ label: "Scroll", value: ReviewChoiceEnum.KEEP }, leaveOut];

  if (action.kind === RecordedActionKindEnum.KEY_HOLD)
    return [{ label: "Hold it", value: ReviewChoiceEnum.KEEP }, leaveOut];

  if (action.kind === RecordedActionKindEnum.KEY_RELEASE)
    return [{ label: "Release it", value: ReviewChoiceEnum.KEEP }, leaveOut];

  return [{ label: "Press it", value: ReviewChoiceEnum.KEEP }, leaveOut];
}

/**
 * Each action's first option, with typed text named from the field it went into, and a gesture as
 * the tester answered it while recording.
 */
function initialReviews(result: RecordingResultDto): Record<number, ActionReview> {
  const reviews: Record<number, ActionReview> = {};
  const usedNames = new Set<string>();

  for (const action of listedActions(result)) {
    const element = elementOf(result, action);
    const label = fieldLabelBefore(result, action);

    let inputName = "";
    if (action.kind === RecordedActionKindEnum.TYPING) inputName = uniqueName(toInputName(label), usedNames);

    // The first option is the same in either kind of flow.
    const fields = Gesture.blankFields(optionsFor(action, element, false)[0].value);

    const review: ActionReview = {
      ...fields,
      element: element ? { x: element.x, y: element.y, width: element.width, height: element.height } : null,
      inputName,
      isSecret: isSecretFieldBefore(result, action, label),
      searchText: element?.text ?? "",
    };

    const answer = result.gestureAnswers?.find((x) => x.actionIndex === action.index);
    reviews[action.index] = answer ? { ...review, ...Gesture.fromReviewed(answer, review) } : review;
  }

  return reviews;
}

/**
 * The label of the field typed text went into, the last click before it: its name as its
 * application has it, which is the field's label, else the text read on it, which may be its
 * placeholder or what it already held.
 */
function fieldLabelBefore(result: RecordingResultDto, action: RecordedActionDto): string | null {
  const last = fieldBefore(result, action);
  if (!last) return null;

  const text = pressedOf(result, last)?.name || elementOf(result, last)?.text || "";
  return text.length > 0 ? text : null;
}

// A password field as its application has it, or a field whose label says so.
function isSecretFieldBefore(result: RecordingResultDto, action: RecordedActionDto, label: string | null): boolean {
  const last = fieldBefore(result, action);
  if (last && pressedOf(result, last)?.isPassword) return true;

  return label !== null && SECRET_LABEL.test(label);
}

function fieldBefore(result: RecordingResultDto, action: RecordedActionDto): RecordedActionDto | undefined {
  const before = result.actions.filter((x) => x.index < action.index && isPointed(x));
  return before[before.length - 1];
}

function toInputName(label: string | null): string {
  const name = (label ?? "")
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "_")
    .replace(/^_+|_+$/g, "");

  return name.length > 0 ? name : "input";
}

function uniqueName(name: string, used: Set<string>): string {
  let unique = name;
  for (let suffix = 2; used.has(unique); suffix++) unique = `${name}_${suffix}`;

  used.add(unique);
  return unique;
}

function waitFor(waitedMilliseconds: number): number {
  const scaled = waitedMilliseconds * WAIT_FACTOR;
  return Math.min(MAXIMUM_WAIT_MILLISECONDS, Math.max(MINIMUM_WAIT_MILLISECONDS, scaled));
}

function toSeconds(milliseconds: number): string {
  return `${(milliseconds / 1000).toFixed(1)} s`;
}

/** A press by what it is called, as the step it becomes is named. */
function titleOf(result: RecordingResultDto, action: RecordedActionDto): string {
  const name = result.pressNames[action.index] ?? "";

  if (action.kind === RecordedActionKindEnum.CLICK && name.length > 0) {
    const isDouble = action.cursorButtonActionType === CursorButtonActionTypeEnum.DOUBLE_CLICK;
    return `${isDouble ? "Double-clicked" : "Clicked"} “${name}”`;
  }

  if (action.kind === RecordedActionKindEnum.DRAG && name.length > 0) return `Dragged “${name}”`;

  if (action.kind === RecordedActionKindEnum.CHECK) return name.length > 0 ? `Check “${name}”` : "A check";
  if (action.kind === RecordedActionKindEnum.SUBSTITUTE) return "Instead of a click";
  if (action.kind === RecordedActionKindEnum.STAGE) return "A stage begins";

  if (action.kind === RecordedActionKindEnum.TYPING) {
    const count = [...(action.text ?? "")].length;
    return count === 1 ? "Typed 1 character" : `Typed ${count} characters`;
  }

  return action.summary;
}

function subtitleOf(action: RecordedActionDto, review: ActionReview): string {
  if (review.choice === ReviewChoiceEnum.LEAVE_OUT && isOutside(action)) return "outside the window you picked";
  if (review.choice === ReviewChoiceEnum.LEAVE_OUT) return "left out";

  if (action.kind === RecordedActionKindEnum.STAGE) {
    const name = review.stageName.trim();
    return name ? `## ${name}` : "no name yet, so no stage";
  }

  if (action.kind === RecordedActionKindEnum.TYPING) {
    if (review.choice === ReviewChoiceEnum.TYPE_AS_WRITTEN) return "typed as written";
    if (review.choice === ReviewChoiceEnum.WRONG_ON_PURPOSE) return "wrong on purpose";
    return `becomes the input ${review.inputName}${review.isSecret ? " · secret" : ""}`;
  }

  if (review.choice === ReviewChoiceEnum.CHECK_THERE) return `until it is there${byWords(review)}${tellsDiscord(review)}`;
  if (review.choice === ReviewChoiceEnum.CHECK_GONE) return `until it has gone${byWords(review)}${tellsDiscord(review)}`;

  // With nothing to execute, open, type or send through it is no step, so the list says so.
  const command = review.commandText.trim();
  if (review.choice === ReviewChoiceEnum.EXECUTE_COMMAND) return command ? command : "no command yet, so no step";
  if (review.choice === ReviewChoiceEnum.LAUNCH_APP) return command ? `opens ${command}` : "no program yet, so no step";
  if (review.choice === ReviewChoiceEnum.TYPE_INPUT)
    return review.inputName ? `types {{${review.inputName}}}` : "no input yet, so no step";
  if (review.choice === ReviewChoiceEnum.NOTIFY) {
    if (review.discordBotId === null) return "no bot yet, so no step";
    return review.isReadingText ? "tells Discord what it reads" : "tells Discord";
  }
  if (review.choice === ReviewChoiceEnum.WAIT) return `waits ${toSeconds(review.waitMilliseconds)}`;
  if (review.choice === ReviewChoiceEnum.BEGIN_STAGE) {
    const name = review.stageName.trim();
    return name ? `## ${name}` : "no name yet, so no stage";
  }

  if (isPointed(action) && action.waitedMilliseconds > 0)
    return `after ${toSeconds(action.waitedMilliseconds)}${isTemplateChoice(review.choice) ? byWords(review) : ""}`;
  return "";
}

/**
 * Whether a search goes by the words, which an empty field does not, unless a check's rule
 * compares none. A click's search always waits for words it contains.
 */
function isByWords(review: ActionReview): boolean {
  if (review.searchBy !== SearchByEnum.TEXT) return false;
  if (Gesture.isCheckChoice(review.choice) && !Gesture.ruleNeedsWords(review.conditionType)) return true;

  return review.searchText.trim().length > 0;
}

function byWords(review: ActionReview): string {
  if (!isByWords(review)) return "";
  if (!Gesture.isCheckChoice(review.choice)) return ` · reads “${review.searchText.trim()}”`;

  return ` · ${Gesture.describeRule(review.conditionType, review.searchText, review.conditionTextEnd)}`;
}

function tellsDiscord(review: ActionReview): string {
  if (!review.notifyOnSuccess && !review.notifyOnFailure) return "";
  if (review.discordBotId === null) return " · no bot to tell yet";

  return " · tells Discord";
}

/** The first option that keeps it, for a checkbox ticked back on. */
function keepingChoice(options: ReviewOption[]): ReviewChoiceEnum {
  return options.find((x) => x.value !== ReviewChoiceEnum.LEAVE_OUT)?.value ?? ReviewChoiceEnum.KEEP;
}

function toReviewed(result: RecordingResultDto, reviews: Record<number, ActionReview>): ReviewedRecordingDto {
  return {
    actions: listedActions(result).map((action) => {
      const review = reviews[action.index];
      const isInput = review.choice === ReviewChoiceEnum.INPUT;
      const fields = Gesture.toReviewedFields(review);

      return {
        ...fields,
        actionIndex: action.index,
        elementX: review.element?.x ?? null,
        elementY: review.element?.y ?? null,
        elementWidth: review.element?.width ?? null,
        elementHeight: review.element?.height ?? null,
        inputName: isInput ? review.inputName : fields.inputName,
        isSecret: isInput && review.isSecret,
      };
    }),
  };
}

export const Review = {
  listedActions,
  isPointed,
  isTemplateChoice,
  isOutside,
  elementOf,
  pressedOf,
  describePressed,
  startsPage,
  groupOf,
  optionsFor,
  initialReviews,
  fieldLabelBefore,
  waitFor,
  toSeconds,
  titleOf,
  subtitleOf,
  isByWords,
  keepingChoice,
  toReviewed,
};
