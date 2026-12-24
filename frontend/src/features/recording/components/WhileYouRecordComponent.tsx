import type { CSSProperties } from "react";

import { AppSettingHooks } from "@/features/settings/hooks/use-app-settings";
import { AppSettingKeyEnum } from "@/shared/enums/backend/app-setting-key-enum";
import { GestureBinding } from "@/shared/utils/gesture-binding";
import { toHotkeyDisplay } from "@/shared/utils/hotkey";
import { PlatformWords } from "@/shared/utils/platform-words";

const CARD: CSSProperties = { background: "var(--surface-card)", borderColor: "var(--surface-border)" };
const MUTED: CSSProperties = { color: "var(--text-color-secondary)" };

/** What happens once Record now is pressed. The keys are the ones in Settings, so what this says is what works. */
export default function WhileYouRecordComponent() {
  const { data: settings = [] } = AppSettingHooks.useAppSettings();

  const valueOf = (key: AppSettingKeyEnum) => settings.find((x) => x.key === key)?.value ?? "";
  const pauseKeys = toHotkeyDisplay(valueOf(AppSettingKeyEnum.RECORDING_HOTKEY_PAUSE));
  const stopKeys = toHotkeyDisplay(valueOf(AppSettingKeyEnum.RECORDING_HOTKEY_STOP));
  const checkKeys = GestureBinding.toDisplay(valueOf(AppSettingKeyEnum.RECORDING_HOTKEY_CHECK));
  const substituteKeys = GestureBinding.toDisplay(valueOf(AppSettingKeyEnum.RECORDING_HOTKEY_SUBSTITUTE));

  const entries = [
    { keys: pauseKeys, does: "Pause or resume" },
    { keys: stopKeys, does: "Stop and review" },
    { keys: checkKeys, does: "Check what the cursor is on: that it is there, or that it goes, and tell Discord" },
    { keys: substituteKeys, does: "A step that is not a click: a command, an application, a notification, an input, a wait" },
  ];

  return (
    <section
      className="flex flex-column gap-3 p-4 border-1 border-round-xl"
      style={CARD}
    >
      <h2 className="m-0 text-base font-semibold">While you record</h2>
      <p
        className="m-0"
        style={MUTED}
      >
        StepinFlow steps aside to a small bar that stays on top. Arrange your windows, then press
        Start on it. Clicks on the bar are never recorded, {PlatformWords.barInScreenshots}.
      </p>
      {/* Each key above what it does: one as long as "Ctrl + Right click" beside its words left them two to a line. */}
      <dl
        className="m-0"
        style={{ display: "grid", gridTemplateColumns: "repeat(auto-fill, minmax(220px, 1fr))", gap: "14px 20px" }}
      >
        {entries.map((x) => (
          <div
            key={x.does}
            className="flex flex-column align-items-start gap-1"
          >
            <dt>
              <KeysComponent keys={x.keys} />
            </dt>
            <dd
              className="m-0"
              style={MUTED}
            >
              {x.does}
            </dd>
          </div>
        ))}
      </dl>
      <span
        className="text-xs"
        style={MUTED}
      >
        They work whatever window is in front, and are never recorded. {PlatformWords.recordingKeys}{" "}
        Marking a check or a step pauses the recording, and a window asks what it is for, or leaves it
        for Review. All four, and whether the window asks, are under Settings, Recording keys.
      </span>
      <span
        className="text-xs"
        style={MUTED}
      >
        Before you stop, let the last screen finish loading: it shows what your last click changed.
      </span>
    </section>
  );
}

function KeysComponent({ keys }: { keys: string }) {
  if (!keys)
    return (
      <span
        className="text-sm"
        style={MUTED}
      >
        Not set
      </span>
    );

  return (
    <kbd
      className="text-xs border-1 border-round-md px-2 py-1 white-space-nowrap"
      style={{ fontFamily: "inherit", borderColor: "var(--surface-border)", borderBottomWidth: 2 }}
    >
      {keys}
    </kbd>
  );
}
