import type z from "zod";
import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Button } from "primereact/button";
import { SelectButton } from "primereact/selectbutton";
import { Controller, useFormContext, useWatch } from "react-hook-form";

import DisabledTooltipComponent from "@/shared/components/DisabledTooltipComponent";
import LabelComponent from "@/shared/components/LabelComponent";
import { FormDropdownComponent } from "@/shared/components/form/FormDropdownComponent";
import { useDialogStore } from "@/shared/components/modal-component/store/dialog-store";
import { BackendApiService } from "@/shared/services/backend-api-service";
import { FlowPointDto } from "@/shared/models/database/flow-point-dto";
import { FlowAreaDto } from "@/shared/models/database/flow-area-dto";
import FlowPointFormComponent from "@/features/flow-point/components/forms/FlowPointFormComponent";
import { useFlowPointMutations } from "@/features/flow-point/hooks/use-flow-point";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";
import type { FlowStepCursorZod } from "@/features/flow-step/components/forms/cursor/flow-step-cursor.zod";

type CursorForm = z.infer<typeof FlowStepCursorZod.FlowStepCursorSchema>;

// The dropdowns speak numbers, the lookup endpoint speaks strings.
interface LocationOption {
  label: string;
  value: number;
  description?: string;
}

interface StepOption {
  label: string;
  value: number;
  description?: string;
}

interface Props {
  // Which of the two points this block edits.
  isEndPoint?: boolean;
  title: string;
  // Scope for the two lookups: locations belong to the flow, step results to the parent chain.
  flowId: number | undefined;
  parentFlowStepId: number | undefined;
  isDisabled?: boolean;
}

export default function FlowStepCursorLocationFieldsComponent({
  isEndPoint = false,
  title,
  flowId,
  parentFlowStepId,
  isDisabled = false,
}: Props) {
  const { control, setValue } = useFormContext();
  const { openForm, closeAll } = useDialogStore();
  const { createFlowPointMutation } = useFlowPointMutations();
  const { isGranted, reason } = SystemPermissionHooks.useGranted();
  const [testError, setTestError] = useState<string | null>(null);

  // A location created from here should still be anchorable to an area, so the flow's areas
  // are fetched rather than passed down from the flow form. What each scales with comes along,
  // since it decides what a location in it is measured in.
  const { data: areaOptions = [] } = useQuery({
    queryKey: ["lookup", "flowArea", flowId],
    queryFn: () =>
      BackendApiService.Lookup.flowArea({ flowId }).then((res) =>
        res.data.map(
          (item) =>
            new FlowAreaDto({
              id: Number(item.value),
              name: item.label,
              scalesWith: item.extraData?.scalesWith,
            }),
        ),
      ),
    enabled: !!flowId,
  });

  const isCustomFieldName = isEndPoint
    ? "isPointEndCustom"
    : "isPointCustom";
  const locationFieldName = isEndPoint ? "flowPointEndId" : "flowPointId";
  const referenceFieldName = isEndPoint
    ? "flowStepReferenceEndId"
    : "flowStepReferenceId";

  const isCustom = useWatch({ control, name: isCustomFieldName });
  const flowPointId = useWatch({ control, name: locationFieldName });

  const sourceOptions = [
    { label: "Step result", value: false },
    { label: "Saved location", value: true },
  ];

  const loadLocations = (filter?: string): Promise<LocationOption[]> =>
    BackendApiService.Lookup.flowPoint({
      searchText: filter,
      flowId,
    }).then((res) =>
      res.data.map((item) => ({
        label: item.label,
        value: Number(item.value),
        description: item.description,
      })),
    );

  const loadStepReferences = (filter?: string): Promise<StepOption[]> =>
    BackendApiService.Lookup.flowStep({
      searchText: filter,
      flowStepId: parentFlowStepId,
    }).then((res) =>
      res.data.map((item) => ({
        label: item.label,
        value: Number(item.value),
        description: item.description,
      })),
    );

  // Created straight away so the dropdown has a real id to bind to.
  const openAddLocation = () => {
    openForm("flow-point-form", {
      headerText: "Add Location",
      formId: "flow-point-form",
      children: (
        <FlowPointFormComponent
          defaultValues={new FlowPointDto({ flowId: flowId ?? 0 })}
          formId="flow-point-form"
          isFormInDialog={true}
          formMode="ADD"
          areaOptions={areaOptions}
          onEdit={() => closeAll()}
          onCancel={() => closeAll()}
          onSubmit={async (data) => {
            closeAll();
            const newId = await createFlowPointMutation.mutateAsync({
              ...data,
              flowId: flowId ?? 0,
            });
            setValue(locationFieldName, newId, {
              shouldValidate: true,
              shouldDirty: true,
            });
          }}
        />
      ),
    });
  };

  // Worked out from its area the way an execution does, not read off the stored numbers.
  const handleTest = async () => {
    if (!flowPointId) return;
    setTestError(null);

    try {
      const point = await BackendApiService.FlowPoint.getPreview(flowPointId);
      await BackendApiService.System.moveCursor(point);
    } catch (err) {
      setTestError(err instanceof Error ? err.message : "The location could not be worked out.");
    }
  };

  return (
    <div className="mt-5">
      <LabelComponent
        text={title}
        weight="bold"
      />

      <Controller
        name={isCustomFieldName}
        control={control}
        render={({ field }) => (
          <SelectButton
            value={field.value}
            options={sourceOptions}
            disabled={isDisabled}
            onChange={(e) => (e.value !== null ? field.onChange(e.value) : null)}
            className="mt-2"
          />
        )}
      />

      {isCustom ? (
        <div className="mt-3">
          <FormDropdownComponent<CursorForm, LocationOption>
            fieldName={locationFieldName}
            labelText="Location"
            mode="remote"
            queryKey={["lookup", "flowPoint", flowId]}
            queryFn={loadLocations}
            optionLabel="label"
            optionValue="value"
            placeholderText="Select a location..."
            isRequired={true}
            isDisabled={isDisabled}
            action={
              <>
                <Button
                  type="button"
                  icon="pi pi-plus"
                  label="New"
                  onClick={openAddLocation}
                  disabled={isDisabled || !flowId}
                  className="p-button-outlined"
                  tooltip="Create a location and use it here"
                  tooltipOptions={{ position: "top" }}
                />

                <DisabledTooltipComponent
                  tooltip={reason}
                  position="top"
                >
                  <Button
                    type="button"
                    icon="pi pi-play"
                    label="Test"
                    onClick={handleTest}
                    disabled={!flowPointId || !isGranted}
                    className="p-button-outlined"
                    tooltip="Move the real cursor to where the flow will put it"
                    tooltipOptions={{ position: "top" }}
                  />
                </DisabledTooltipComponent>
              </>
            }
          />
        </div>
      ) : (
        <div className="mt-3">
          <FormDropdownComponent<CursorForm, StepOption>
            fieldName={referenceFieldName}
            labelText="Use the result of"
            mode="remote"
            queryKey={["lookup", "flowStep", parentFlowStepId]}
            queryFn={loadStepReferences}
            staleTime={0}
            optionLabel="label"
            optionValue="value"
            placeholderText="Select a step..."
            hintText="Only Image Search / Read Text steps this step executes under on the Success side can be used."
            isRequired={true}
            isDisabled={isDisabled}
          />
        </div>
      )}

      <LabelComponent
        text={testError ?? ""}
        hidden={testError === null}
        size="sm"
        color="error"
      />
    </div>
  );
}
