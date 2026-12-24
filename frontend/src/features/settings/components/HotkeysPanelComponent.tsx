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
import GestureRowComponent from "@/features/settings/components/GestureRowComponent";
import { GestureBinding } from "@/shared/utils/gesture-binding";
import { toHotkeyDisplay } from "@/shared/utils/hotkey";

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
 * A recording gesture's modifiers are picked from a list, so for one the first other key is it.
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

  // A gesture takes either side of the keyboard, a hotkey only the one it was bound with.
  const clashOf = (setting: AppSettingDto, combination: string) =>
    hotkeysRef.current.find((x) => {
      if (x.key === setting.key || !x.value) return false;
      if (x.kind === AppSettingKindEnum.HOTKEY && setting.kind === AppSettingKindEnum.HOTKEY)
        return x.value === combination;

      return GestureBinding.isSame(x.value, combination);
    });

  // Two commands on one combination means one of them can never fire, so it is refused here
  // rather than silently lost.
  const save = (setting: AppSettingDto, combination: string) => {
    const clash = clashOf(setting, combination);
    if (clash) {
      const isGesture = setting.kind === AppSettingKindEnum.GESTURE;
      const keys = isGesture ? GestureBinding.toDisplay(combination) : toHotkeyDisplay(combination);
      setError(`${keys} is already "${clash.label}".`);
      return;
    }

    setError(null);
    setSettingMutation.mutate({ key: setting.key, value: combination });
  };

  useEffect(() => {
    const setting = hotkeysRef.current.find((x) => x.key === capturingKey);
    if (!setting) return;

    heldRef.current = [];

    const commit = (combination: string) => {
      setCapturingKey(null);
      setHeldKeys([]);
      heldRef.current = [];
      void BackendApiService.System.stopInputCapture(InputCaptureEnum.HOTKEY);
      save(setting, combination);
    };

    const unsubscribe = ElectronApiService.BackendApi.onBroadcast((message) => {
      if (message.type !== BroadcastTypeEnum.HOTKEY_CAPTURE_EVENT) return;

      const input = message.payload as RecordedInput;

      // The hook's own name for the key, which is what gets stored: nothing translates it.
      const name = input.keyChar;
      if (!name) return;

      if (setting.kind === AppSettingKindEnum.GESTURE) {
        if (input.type === RecordedInputTypeEnum.KEY_DOWN && !GestureBinding.isModifier(name))
          commit(`${GestureBinding.parse(setting.value).modifiers}+${name}`);
        return;
      }

      if (input.type === RecordedInputTypeEnum.KEY_DOWN) {
        // A held key repeats, so the same one arriving twice is not a second key.
        if (heldRef.current.includes(name)) return;

        heldRef.current = [...heldRef.current, name];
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

  // The first click that is free with the same key held.
  const pickMouse = (setting: AppSettingDto) => {
    const { modifiers } = GestureBinding.parse(setting.value);
    const clicks = GestureBinding.BUTTONS.map((x) => `${modifiers}+${x.value}`);
    save(setting, clicks.find((x) => !clashOf(setting, x)) ?? clicks[0]);
  };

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
        {hotkeys.map((setting) =>
          setting.kind === AppSettingKindEnum.GESTURE ? (
            <GestureRowComponent
              key={setting.key}
              setting={setting}
              isCapturing={capturingKey === setting.key}
              isDisabled={capturingKey !== null}
              reason={reason}
              onSave={(combination) => save(setting, combination)}
              onMouse={() => pickMouse(setting)}
              onKeyboard={() => void rebind(setting)}
              onCancel={() => void cancel()}
            />
          ) : (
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
                      onClick={() => save(setting, "")}
                      disabled={!setting.value || capturingKey !== null}
                      className="p-button-text p-button-sm"
                    />
                  </>
                )}
              </div>
            </div>
          ),
        )}
      </div>
    </Panel>
  );
}
