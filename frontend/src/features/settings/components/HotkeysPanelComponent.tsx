import { useEffect, useRef, useState } from "react";
import { Button } from "primereact/button";
import { Message } from "primereact/message";
import { Panel } from "primereact/panel";

import DisabledTooltipComponent from "@/shared/components/DisabledTooltipComponent";
import LabelComponent from "@/shared/components/LabelComponent";
import { BackendApiService } from "@/shared/services/backend-api-service";
import { ElectronApiService } from "@/shared/services/electron-api-service";
import {
  BroadcastTypeEnum,
  InputCaptureEnum,
  RecordedInputTypeEnum,
  type RecordedInput,
} from "../../../../../electron/shared/types";
import { AppSettingKindEnum } from "@/shared/enums/backend/app-setting-kind-enum";
import type { AppSettingDto } from "@/shared/models/database/app-setting-dto";
import { AppSettingHooks } from "@/features/settings/hooks/use-app-settings";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";
import { toHotkeyDisplay } from "@/shared/utils/hotkey";

// The hook's names for the keys a gesture may hold: either side of Ctrl, Alt, Shift and Win.
const MODIFIER_KEYS = [
  "VcLeftControl",
  "VcRightControl",
  "VcLeftAlt",
  "VcRightAlt",
  "VcLeftShift",
  "VcRightShift",
  "VcLeftMeta",
  "VcRightMeta",
];

interface Props {
  header: string;
  description: string;

  /**
   * Which hotkeys belong to this panel. A panel is one context - recording, or debugging - so the
   * same key may be bound once in each, never twice in one.
   */
  keyPrefix: string;
}

/**
 * A group of global key bindings.
 *
 * Recorded through the same global hook that will later match them, because while a flow runs the
 * focused window belongs to the application being automated - a key handler in this window would
 * never fire at the only moment it matters. Capturing the same way it is matched also means no
 * translation between the browser's key names and the hook's, so a key the hook cannot see can
 * never be bound by accident.
 *
 * The backend only reports keys. What counts as a combination, and when one is finished, is decided
 * here: keys accumulate while they are held, and the first release commits what was down.
 *
 * A recording gesture is modifiers and a mouse button, so for one the click commits what was held,
 * and a key let go first only stops being held. The click lands on a box that does nothing.
 */
export default function HotkeysPanelComponent({
  header,
  description,
  keyPrefix,
}: Props) {
  const { data: all = [] } = AppSettingHooks.useAppSettings();
  const { setSettingMutation } = AppSettingHooks.useAppSettingMutations();
  const { isGranted, reason } = SystemPermissionHooks.useGranted();

  const hotkeys = all.filter(
    (x) =>
      (x.kind === AppSettingKindEnum.HOTKEY || x.kind === AppSettingKindEnum.GESTURE) &&
      x.key.startsWith(keyPrefix),
  );

  const [capturingKey, setCapturingKey] = useState<string | null>(null);
  const [heldKeys, setHeldKeys] = useState<string[]>([]);
  const [error, setError] = useState<string | null>(null);

  const isCapturingGesture = hotkeys.find((x) => x.key === capturingKey)?.kind === AppSettingKindEnum.GESTURE;

  // Written in an effect rather than during render: the subscription below needs the current
  // bindings to spot a clash, but re-subscribing whenever the list identity changes would tear
  // down the capture halfway through a combination being held.
  const hotkeysRef = useRef<AppSettingDto[]>([]);
  useEffect(() => {
    hotkeysRef.current = hotkeys;
  });

  // The authoritative list while keys are down. State mirrors it for display only, because a
  // handler cannot read state it closed over before the first key arrived.
  const heldRef = useRef<string[]>([]);

  useEffect(() => {
    if (!capturingKey) return;

    heldRef.current = [];

    const commit = (combination: string) => {
      setCapturingKey(null);
      setHeldKeys([]);
      heldRef.current = [];
      void BackendApiService.System.stopInputCapture(InputCaptureEnum.HOTKEY);

      // Two commands on one combination means one of them can never fire, so it is refused here
      // rather than silently lost.
      const clash = hotkeysRef.current.find(
        (x) => x.key !== capturingKey && x.value === combination,
      );

      if (clash) {
        setError(`${toHotkeyDisplay(combination)} is already ${clash.label.toLowerCase()}.`);
        return;
      }

      setError(null);
      setSettingMutation.mutate({ key: capturingKey as never, value: combination });
    };

    const isGesture = hotkeysRef.current.find((x) => x.key === capturingKey)?.kind === AppSettingKindEnum.GESTURE;

    const unsubscribe = ElectronApiService.BackendApi.onBroadcast((message) => {
      if (message.type !== BroadcastTypeEnum.HOTKEY_CAPTURE_EVENT) return;

      const input = message.payload as RecordedInput;

      // A gesture's click commits the modifiers held for it, in the backend's name for the button.
      if (isGesture && input.type === RecordedInputTypeEnum.BUTTON_DOWN) {
        const held = heldRef.current;
        if (held.length > 0 && held.every((x) => MODIFIER_KEYS.includes(x)))
          commit([...held, input.cursorButtonType].join("+"));
        else setError("Hold Ctrl, Alt, Shift or Win, and nothing else, as you click.");
        return;
      }

      // The hook's own name for the key, which is what gets stored: nothing translates it.
      const name = input.keyChar;
      if (!name) return;

      if (input.type === RecordedInputTypeEnum.KEY_DOWN) {
        // A held key repeats, so the same one arriving twice is not a second key.
        if (heldRef.current.includes(name)) return;

        heldRef.current = [...heldRef.current, name];
        setHeldKeys(heldRef.current);
        return;
      }

      // For a gesture a key let go is only no longer held: the click is what commits it.
      if (isGesture && input.type === RecordedInputTypeEnum.KEY_UP) {
        heldRef.current = heldRef.current.filter((x) => x !== name);
        setHeldKeys(heldRef.current);
        return;
      }

      // Letting one go ends the combination, so what was down is what gets bound.
      if (input.type === RecordedInputTypeEnum.KEY_UP && heldRef.current.length > 0)
        commit(heldRef.current.join("+"));
    });

    // Also covers leaving the page mid-capture, which would otherwise leave the hook
    // broadcasting every key.
    return () => {
      unsubscribe?.();
      void BackendApiService.System.stopInputCapture(InputCaptureEnum.HOTKEY);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [capturingKey]);

  const rebind = async (setting: AppSettingDto) => {
    setError(null);
    setHeldKeys([]);
    setCapturingKey(setting.key);
    try {
      await BackendApiService.System.startInputCapture(InputCaptureEnum.HOTKEY);
    } catch (err) {
      setCapturingKey(null);
      setError(err instanceof Error ? err.message : "StepinFlow cannot hear the keyboard.");
    }
  };

  const cancel = async () => {
    setCapturingKey(null);
    setHeldKeys([]);
    await BackendApiService.System.stopInputCapture(InputCaptureEnum.HOTKEY);
  };

  const clear = (setting: AppSettingDto) =>
    setSettingMutation.mutate({ key: setting.key, value: "" });

  return (
    <Panel header={header}>
      <LabelComponent
        text={description}
        size="sm"
        color="secondary"
      />

      {error && (
        <Message
          severity="error"
          className="w-full justify-content-start mt-3"
          text={error}
        />
      )}

      <div className="flex flex-column gap-3 mt-4">
        {hotkeys.map((setting) => (
          <div
            key={setting.key}
            className="flex align-items-center justify-content-between gap-3"
          >
            <div className="flex flex-column">
              <LabelComponent text={setting.label} />
              <LabelComponent
                text={setting.description}
                size="xs"
                color="secondary"
              />
            </div>

            <div className="flex align-items-center gap-2 flex-shrink-0">
              {capturingKey === setting.key ? (
                <>
                  <span
                    className="font-mono text-sm"
                    style={{ minWidth: "9rem", textAlign: "right" }}
                  >
                    {heldKeys.length > 0 ? (
                      toHotkeyDisplay(heldKeys.join("+"))
                    ) : (
                      <span className="text-color-secondary">press the keys...</span>
                    )}
                  </span>

                  {isCapturingGesture && (
                    <span
                      className="text-xs border-1 border-dashed border-round-md px-3 py-2 select-none"
                      style={{ borderColor: "var(--surface-border)", color: "var(--text-color-secondary)" }}
                    >
                      Hold them and click here
                    </span>
                  )}

                  <Button
                    type="button"
                    label="Cancel"
                    onClick={() => void cancel()}
                    className="p-button-text p-button-sm"
                  />
                </>
              ) : (
                <>
                  <span
                    className="font-mono text-sm"
                    style={{ minWidth: "9rem", textAlign: "right" }}
                  >
                    {setting.value ? (
                      toHotkeyDisplay(setting.value)
                    ) : (
                      <span className="text-color-secondary">not bound</span>
                    )}
                  </span>

                  <DisabledTooltipComponent tooltip={reason}>
                    <Button
                      type="button"
                      label="Rebind"
                      onClick={() => void rebind(setting)}
                      disabled={capturingKey !== null || !isGranted}
                      className="p-button-outlined p-button-sm"
                    />
                  </DisabledTooltipComponent>

                  <Button
                    type="button"
                    icon="pi pi-times"
                    aria-label={`Clear the ${setting.label} binding`}
                    onClick={() => clear(setting)}
                    disabled={!setting.value || capturingKey !== null}
                    className="p-button-text p-button-sm"
                  />
                </>
              )}
            </div>
          </div>
        ))}
      </div>

      {hotkeys.some((x) => x.kind === AppSettingKindEnum.GESTURE) && (
        <LabelComponent
          text="To rebind a click, hold its keys and click with the button it should use."
          size="xs"
          color="secondary"
          className="mt-3"
        />
      )}
    </Panel>
  );
}
