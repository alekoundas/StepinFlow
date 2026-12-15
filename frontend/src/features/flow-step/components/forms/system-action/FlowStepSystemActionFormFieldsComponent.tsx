import { useWatch, useFormContext } from "react-hook-form";

import { FormInputNumberComponent } from "@/shared/components/form/FormInputNumberComponent";
import { FormSelectButtonComponent } from "@/shared/components/form/FormSelectButtonComponent";
import { SystemActionTypeEnum } from "@/shared/enums/backend/system-action-type-enum";
import { humanizeMilliseconds } from "@/shared/utils/humanize-milliseconds";
import { SYSTEM_ACTIONS } from "@/features/flow-step/components/forms/system-action/system-actions";

interface Props {
  isDisabled?: boolean;
}

export default function FlowStepSystemActionFormFieldsComponent({
  isDisabled = false,
}: Props) {
  const { control } = useFormContext();
  const systemActionType = useWatch({ control, name: "systemActionType" });
  const delay = useWatch({ control, name: "waitForMilliseconds" }) as number | undefined;

  return (
    <>
      <FormSelectButtonComponent
        fieldName="systemActionType"
        labelText="Action"
        options={SYSTEM_ACTIONS.map((x) => ({
          label: x.label,
          value: x.systemActionType,
        }))}
        isRequired={true}
        isDisabled={isDisabled}
      />

      {systemActionType === SystemActionTypeEnum.SHUTDOWN_IN && (
        <FormInputNumberComponent
          fieldName="waitForMilliseconds"
          label="Shut down in (ms)"
          hintText={humanizeMilliseconds(delay) || "At once"}
          min={0}
          max={2147483647} // signed int32 Max
          isRequired={true}
          isDisabled={isDisabled}
        />
      )}
    </>
  );
}
