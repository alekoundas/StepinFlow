import { Button } from "primereact/button";
import { Dropdown } from "primereact/dropdown";
import { SelectButton } from "primereact/selectbutton";

import DisabledTooltipComponent from "@/shared/components/DisabledTooltipComponent";
import LabelComponent from "@/shared/components/LabelComponent";
import type { AppSettingDto } from "@/shared/models/database/app-setting-dto";
import { GestureBinding } from "@/shared/utils/gesture-binding";
import { toHotkeyDisplay } from "@/shared/utils/hotkey";

const MOUSE = "Mouse";
const KEYBOARD = "Keyboard";

interface Props {
  setting: AppSettingDto;

  /** Its key is being captured. */
  isCapturing: boolean;
  /** A key is being captured, for this row or another. */
  isDisabled: boolean;
  /** Why no key can be captured. Null when one can. */
  reason: string | null;

  onSave: (combination: string) => void;
  onMouse: () => void;
  onKeyboard: () => void;
  onCancel: () => void;
}

/**
 * A recording gesture: where the cursor is, which never changes, a key held, and a click or
 * another key pressed with it.
 */
export default function GestureRowComponent({
  setting,
  isCapturing,
  isDisabled,
  reason,
  onSave,
  onMouse,
  onKeyboard,
  onCancel,
}: Props) {
  const { modifiers, press } = GestureBinding.parse(setting.value);
  const isButton = GestureBinding.isButton(press);

  let device: string | null = null;
  if (isButton) device = MOUSE;
  if (isCapturing || (press && !isButton)) device = KEYBOARD;

  // Several held at once, as they could be bound before.
  const heldOptions = [...GestureBinding.MODIFIERS];
  if (!heldOptions.some((x) => x.value === modifiers))
    heldOptions.push({ label: GestureBinding.toDisplay(modifiers), value: modifiers });

  return (
    <div className="flex flex-column gap-2">
      <div className="flex align-items-center justify-content-between gap-3">
        <div className="flex flex-column">
          <LabelComponent text={setting.label} />
          <LabelComponent
            text={setting.description}
            size="xs"
            color="secondary"
          />
        </div>

        <Button
          type="button"
          icon="pi pi-times"
          aria-label={`Clear the ${setting.label} binding`}
          onClick={() => onSave("")}
          disabled={!setting.value || isDisabled}
          className="p-button-text p-button-sm flex-shrink-0"
        />
      </div>

      <div className="flex flex-wrap align-items-center gap-2">
        <span className="text-sm text-color-secondary white-space-nowrap">Cursor location</span>

        <div className="flex align-items-center gap-2">
          <PlusComponent />

          <Dropdown
            value={modifiers}
            options={heldOptions}
            onChange={(e) => onSave(`${e.value}+${press}`)}
            disabled={isDisabled || !press}
            aria-label={`The key held for ${setting.label}`}
            className="p-inputtext-sm"
            style={{ minWidth: "7rem" }}
            pt={{ input: { className: "w-auto" } }}
          />
        </div>

        <div className="flex align-items-center gap-2">
          <PlusComponent />

          <DisabledTooltipComponent tooltip={reason}>
            <SelectButton
              value={device}
              options={[MOUSE, KEYBOARD]}
              onChange={(e) => (e.value === MOUSE ? onMouse() : onKeyboard())}
              allowEmpty={false}
              disabled={isDisabled}
              optionDisabled={(x: string) => x === KEYBOARD && reason !== null}
              aria-label={`What is pressed for ${setting.label}`}
              className="white-space-nowrap"
              pt={{ button: { className: "p-2 text-sm" } }}
            />
          </DisabledTooltipComponent>

          {device === MOUSE && (
            <Dropdown
              value={press}
              options={GestureBinding.BUTTONS}
              onChange={(e) => onSave(`${modifiers}+${e.value}`)}
              disabled={isDisabled}
              aria-label={`The click for ${setting.label}`}
              className="p-inputtext-sm"
              style={{ minWidth: "9rem" }}
              pt={{ input: { className: "w-auto" } }}
            />
          )}

          {device === KEYBOARD && (
            <span
              className="font-mono text-sm white-space-nowrap"
              style={{ minWidth: "3rem" }}
            >
              {isCapturing ? <span className="text-color-secondary">press a key...</span> : toHotkeyDisplay(press)}
            </span>
          )}

          {device === KEYBOARD && !isCapturing && (
            <DisabledTooltipComponent tooltip={reason}>
              <Button
                type="button"
                label="Rebind"
                onClick={onKeyboard}
                disabled={isDisabled || reason !== null}
                className="p-button-outlined p-button-sm"
              />
            </DisabledTooltipComponent>
          )}

          {isCapturing && (
            <Button
              type="button"
              label="Cancel"
              onClick={onCancel}
              className="p-button-text p-button-sm px-2"
            />
          )}

          {!device && <span className="text-sm text-color-secondary white-space-nowrap">not bound</span>}
        </div>
      </div>
    </div>
  );
}

function PlusComponent() {
  return (
    <span
      className="text-color-secondary"
      aria-hidden="true"
    >
      +
    </span>
  );
}
