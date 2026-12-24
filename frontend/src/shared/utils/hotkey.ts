import { PlatformWords } from "@/shared/utils/platform-words";

// The Win key goes by this system's name for it.
const KEY_NAMES: Record<string, string> = {
  VcLeftMeta: PlatformWords.metaKey,
  VcRightMeta: PlatformWords.metaKey,
};

/**
 * A hotkey is stored in the hook's vocabulary - "VcLeftControl+VcF10" - because that is what gets
 * matched. The Vc prefix is the hook's, not something a person should have to read.
 */
export const toHotkeyDisplay = (combination: string): string =>
  combination
    .split("+")
    .map((part) => KEY_NAMES[part] ?? (part.startsWith("Vc") ? part.slice(2) : part))
    .join(" + ");
