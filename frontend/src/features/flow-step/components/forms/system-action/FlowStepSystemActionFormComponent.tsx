import type { FormMode } from "@/shared/enums/form-mode-enum";
import type z from "zod";
import { FlowStepDto } from "@/shared/models/database/flow-step-dto";

import { zodResolver } from "@hookform/resolvers/zod";
import { FormProvider, useForm } from "react-hook-form";

import { SystemActionTypeEnum } from "@/shared/enums/backend/system-action-type-enum";
import { FlowStepFormLayoutComponent } from "@/features/flow-step/components/forms/shared/FlowStepFormLayoutComponent";
import { FlowStepSystemActionSchema } from "@/features/flow-step/components/forms/system-action/flow-step-system-action.zod";
import FlowStepSystemActionFormFieldsComponent from "@/features/flow-step/components/forms/system-action/FlowStepSystemActionFormFieldsComponent";

const DEFAULT_SHUTDOWN_DELAY = 60_000;

interface Props {
  formMode: FormMode;
  defaultValues: FlowStepDto;
  onSubmit: (formValues: FlowStepDto) => void;
  onCancel: () => void;
  onEdit: () => void;
}

export default function FlowStepSystemActionFormComponent({
  formMode,
  defaultValues,
  onSubmit,
  onCancel,
  onEdit,
}: Props) {
  const isShutdown = defaultValues.systemActionType === SystemActionTypeEnum.SHUTDOWN_IN;

  const form = useForm<z.infer<typeof FlowStepSystemActionSchema>>({
    resolver: zodResolver(FlowStepSystemActionSchema),
    mode: "onChange",
    defaultValues: {
      ...defaultValues,
      // What a step switched to a shutdown starts from: the 0 the others are saved with is at once.
      waitForMilliseconds: isShutdown ? defaultValues.waitForMilliseconds : DEFAULT_SHUTDOWN_DELAY,
    } as never,
  });

  const {
    formState: { isValid, isDirty },
  } = form;

  // Only a shutdown has a delay. The script line under the form is printed from the same step.
  const toDto = (data: z.infer<typeof FlowStepSystemActionSchema>): FlowStepDto =>
    new FlowStepDto({
      ...defaultValues,
      ...data,
      waitForMilliseconds:
        data.systemActionType === SystemActionTypeEnum.SHUTDOWN_IN ? data.waitForMilliseconds : 0,
    });

  return (
    <>
      <FormProvider {...form}>
        <form
          onSubmit={form.handleSubmit((data) => onSubmit(toDto(data)))}
          className="flex flex-column h-full"
        >
          <FlowStepFormLayoutComponent
            formMode={formMode}
            isValid={isValid}
            isDirty={isDirty}
            onEdit={onEdit}
            onCancel={onCancel}
            baseValues={defaultValues}
            toDto={(values) => toDto(values as z.infer<typeof FlowStepSystemActionSchema>)}
          >
            <FlowStepSystemActionFormFieldsComponent isDisabled={formMode === "VIEW"} />
          </FlowStepFormLayoutComponent>
        </form>
      </FormProvider>
    </>
  );
}
