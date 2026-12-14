import type { FormMode } from "@/shared/enums/form-mode-enum";
import type z from "zod";
import { FlowStepDto } from "@/shared/models/database/flow-step-dto";

import { zodResolver } from "@hookform/resolvers/zod";
import { FormProvider, useForm } from "react-hook-form";
import { useEffect, useState } from "react";
import { Button } from "primereact/button";

import { BackendApiService } from "@/shared/services/backend-api-service";
import DisabledTooltipComponent from "@/shared/components/DisabledTooltipComponent";
import type { SearchTextTestResultDto } from "@/shared/models/database/search-text-test-result-dto";
import { FlowStepSearchTextSchema } from "@/features/flow-step/components/forms/search-text/flow-step-search-text.zod";
import FlowStepSearchTextFormFieldsComponent from "@/features/flow-step/components/forms/search-text/FlowStepSearchTextFormFieldsComponent";
import { FlowStepFormLayoutComponent } from "@/features/flow-step/components/forms/shared/FlowStepFormLayoutComponent";
import FlowStepSearchTextTestPanelComponent from "@/features/flow-step/components/forms/search-text/FlowStepSearchTextTestPanelComponent";
import { OcrLanguageHooks } from "@/features/settings/hooks/use-ocr-languages";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";

interface Props {
  formMode: FormMode;
  defaultValues: FlowStepDto;
  onSubmit: (formValues: FlowStepDto) => void;
  onCancel: () => void;
  onEdit: () => void;
}

export default function FlowStepSearchTextFormComponent({
  formMode,
  defaultValues,
  onSubmit,
  onCancel,
  onEdit,
}: Props) {
  // A step from a recording, a file or a new one names no reader, and reads with Latin.
  const form = useForm<z.infer<typeof FlowStepSearchTextSchema>>({
    resolver: zodResolver(FlowStepSearchTextSchema),
    mode: "onChange",
    defaultValues: { ...defaultValues, ocrLanguage: defaultValues.ocrLanguage || OcrLanguageHooks.DEFAULT_OCR_READER } as never,
  });

  const {
    formState: { isValid, isDirty },
    trigger,
  } = form;

  const [isTesting, setIsTesting] = useState(false);
  const { isGranted, reason } = SystemPermissionHooks.useGranted();
  const [testResult, setTestResult] = useState<SearchTextTestResultDto | null>(null);

  useEffect(() => {
    const timer = setTimeout(() => {
      trigger();
    }, 0);
    return () => clearTimeout(timer);
  }, [trigger]);

  const handleTest = async () => {
    setIsTesting(true);
    try {
      setTestResult(
        await BackendApiService.FlowStep.testSearchText(buildDto(form.getValues())),
      );
    } catch (err) {
      console.error(err);
    } finally {
      setIsTesting(false);
    }
  };

  const buildDto = (data: z.infer<typeof FlowStepSearchTextSchema>) =>
    new FlowStepDto({
      ...defaultValues,
      ...data,
      flowAreaId: data.flowAreaId ?? undefined,
    });

  const handleSubmit = (data: z.infer<typeof FlowStepSearchTextSchema>) =>
    onSubmit(buildDto(data));

  return (
    <FormProvider {...form}>
      <form onSubmit={form.handleSubmit(handleSubmit)}>
        <FlowStepFormLayoutComponent
          formMode={formMode}
          isValid={isValid}
          isDirty={isDirty}
          onEdit={onEdit}
          onCancel={onCancel}
          baseValues={defaultValues}
          testAction={
            <DisabledTooltipComponent
              tooltip={reason}
              position="top"
            >
              <Button
                type="button"
                label={isTesting ? "Reading..." : "Test now"}
                icon="pi pi-play"
                loading={isTesting}
                disabled={!isValid || isTesting || !isGranted}
                onClick={handleTest}
                outlined
                tooltip="Reads the area now so you can see what Windows makes of it"
                tooltipOptions={{ position: "top" }}
              />
            </DisabledTooltipComponent>
          }
        >
          <FlowStepSearchTextFormFieldsComponent
            flowId={defaultValues.flowId ?? defaultValues.rootId}
            isDisabled={formMode === "VIEW"}
          />

          {testResult && (
            <FlowStepSearchTextTestPanelComponent result={testResult} />
          )}
        </FlowStepFormLayoutComponent>
      </form>
    </FormProvider>
  );
}
