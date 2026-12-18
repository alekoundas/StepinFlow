import { useEffect } from "react";
import { useFormContext, useWatch } from "react-hook-form";
import { Button } from "primereact/button";
import { Tag } from "primereact/tag";

import DisabledTooltipComponent from "@/shared/components/DisabledTooltipComponent";
import LabelComponent from "@/shared/components/LabelComponent";
import { FormInputTextComponent } from "@/shared/components/form/FormInputTextComponent";
import { FormSelectButtonComponent } from "@/shared/components/form/FormSelectButtonComponent";
import { KeyboardInputTypeEnum } from "@/shared/enums/backend/keyboard-input-type-enum";
import { KeyboardKeyActionTypeEnum } from "@/shared/enums/backend/keyboard-key-action-type-enum";
import { KeyboardModes } from "@/features/flow-step/components/forms/keyboard/keyboard-modes";
import { useCaptureCombination } from "@/features/flow-step/hooks/use-capture-combination";
import { FlowStepInputPickerComponent } from "@/features/flow-step/components/forms/keyboard/FlowStepInputPickerComponent";
import { KeyCombination } from "@/features/flow-step/key-combination";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";

interface Props {
  // The flow whose inputs the text can type.
  flowId: number | undefined;
  isDisabled?: boolean;
}

export default function FlowStepKeyboardFormFieldsComponent({
  flowId,
  isDisabled = false,
}: Props) {
  const { control, setValue } = useFormContext();
  const mode = useWatch({ control, name: "keyboardInputType" });
  const combination = useWatch({ control, name: "keyboardInputText" }) as string;
  const keyAction = useWatch({ control, name: "keyboardKeyActionType" });

  const { captureCombination, cancelCapture, isCapturing, heldKeys } =
    useCaptureCombination();
  const { isGranted, reason } = SystemPermissionHooks.useGranted();

  const isCombination = mode === KeyboardInputTypeEnum.COMBINATION;

  // A hold of Ctrl on its own is a hold; a press of Ctrl on its own is nothing the engine can send.
  const isHoldOrRelease =
    keyAction === KeyboardKeyActionTypeEnum.HOLD || keyAction === KeyboardKeyActionTypeEnum.RELEASE;

  // Steps saved before Hold existed have no key action, and read as a press.
  useEffect(() => {
    if (isCombination && !keyAction)
      setValue("keyboardKeyActionType", KeyboardKeyActionTypeEnum.PRESS);
  }, [isCombination, keyAction, setValue]);

  const record = async () => {
    const captured = await captureCombination(isHoldOrRelease);
    if (captured === null) return;

    setValue("keyboardInputText", captured, {
      shouldDirty: true,
      shouldValidate: true,
    });
  };

  return (
    <>
      <FormSelectButtonComponent
        fieldName="keyboardInputType"
        labelText="Mode"
        options={KeyboardModes.KEYBOARD_MODES.map((x) => ({ label: x.label, value: x.value }))}
        isRequired={true}
        isDisabled={isDisabled || isCapturing}
        hintText={KeyboardModes.KEYBOARD_MODES.find((x) => x.value === mode)?.description}
      />

      {!isCombination && (
        <FormInputTextComponent
          fieldName="keyboardInputText"
          label="Text to type"
          isRequired={true}
          isDisabled={isDisabled}
          hintText="Typed as written, each {{name}} as that input's value. To press Enter or Tab, add a Send Keys step after this one."
        />
      )}

      {!isCombination && (
        <FlowStepInputPickerComponent
          flowId={flowId}
          isDisabled={isDisabled}
        />
      )}

      {isCombination && (
        <FormSelectButtonComponent
          fieldName="keyboardKeyActionType"
          labelText="Keys"
          options={KeyboardModes.KEY_ACTIONS.map((x) => ({ label: x.label, value: x.value }))}
          isRequired={true}
          isDisabled={isDisabled || isCapturing}
          hintText={KeyboardModes.KEY_ACTIONS.find((x) => x.value === keyAction)?.description}
        />
      )}

      {isCombination && (
        <div className="mt-3">
          <LabelComponent
            text="Keys to send"
            isRequired={true}
          />

          <div className="flex align-items-center gap-3 mt-2">
            {isCapturing ? (
              <>
                <Tag
                  severity="info"
                  value={heldKeys.length > 0 ? KeyCombination.toDisplay(heldKeys) : "Press the keys..."}
                />
                <Button
                  type="button"
                  label="Cancel"
                  icon="pi pi-times"
                  onClick={cancelCapture}
                  className="p-button-text"
                />
              </>
            ) : (
              <>
                {combination ? (
                  <Tag
                    severity="success"
                    value={KeyCombination.toShown(combination)}
                  />
                ) : (
                  <LabelComponent
                    text="Nothing recorded yet."
                    size="sm"
                  />
                )}

                <DisabledTooltipComponent tooltip={reason}>
                  <Button
                    type="button"
                    label={combination ? "Record again" : "Record keys"}
                    icon="pi pi-circle-fill"
                    onClick={record}
                    disabled={isDisabled || !isGranted}
                    className="p-button-outlined"
                  />
                </DisabledTooltipComponent>
              </>
            )}
          </div>

          {/* Captured through the global hook, so it sees keys this window never would - and
              records them the way the engine reads them back. */}
          <LabelComponent
            text="Press the combination anywhere; letting a key go finishes it. Escape is recorded like any other key."
            size="sm"
            className="mt-2"
          />
        </div>
      )}
    </>
  );
}
