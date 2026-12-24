import { toHotkeyDisplay } from "@/shared/utils/hotkey";
import { PlatformWords } from "@/shared/utils/platform-words";

interface Option {
  label: string;
  value: string;
}

interface Binding {
  /** What is held. Ctrl for a gesture that is not bound. */
  modifiers: string;
  /** The button or the key pressed with it. Empty for a gesture that is not bound. */
  press: string;
}

// By the hook's name for the left one: a gesture takes either side of the keyboard.
const MODIFIERS: Option[] = [
  { label: "Ctrl", value: "VcLeftControl" },
  { label: "Alt", value: "VcLeftAlt" },
  { label: "Shift", value: "VcLeftShift" },
  { label: PlatformWords.metaKey, value: "VcLeftMeta" },
];

const BUTTONS: Option[] = [
  { label: "Left click", value: "LEFT_BUTTON" },
  { label: "Right click", value: "RIGHT_BUTTON" },
  { label: "Middle click", value: "MIDDLE_BUTTON" },
];

/** A recording gesture as its setting stores it, "VcLeftControl+LEFT_BUTTON" or "VcLeftControl+VcF8". */
function parse(combination: string): Binding {
  if (!combination) return { modifiers: MODIFIERS[0].value, press: "" };

  const at = combination.lastIndexOf("+");
  return { modifiers: toLeftSide(combination.slice(0, at)), press: combination.slice(at + 1) };
}

function toDisplay(combination: string): string {
  return toLeftSide(combination)
    .split("+")
    .map((part) => [...MODIFIERS, ...BUTTONS].find((x) => x.value === part)?.label ?? toHotkeyDisplay(part))
    .join(" + ");
}

function isModifier(keyName: string): boolean {
  return MODIFIERS.some((x) => x.value === toLeftSide(keyName));
}

function isButton(press: string): boolean {
  return BUTTONS.some((x) => x.value === press);
}

/** The same keys, on either side of the keyboard and in any order. */
function isSame(first: string, second: string): boolean {
  const [a, b] = [first, second].map((x) => toLeftSide(x).split("+").sort().join("+"));
  return a === b;
}

// "VcRight" on its own is the arrow.
function toLeftSide(combination: string): string {
  return combination.replace(/VcRight(?=Control|Alt|Shift|Meta)/g, "VcLeft");
}

export const GestureBinding = {
  MODIFIERS,
  BUTTONS,
  parse,
  toDisplay,
  isModifier,
  isButton,
  isSame,
};
