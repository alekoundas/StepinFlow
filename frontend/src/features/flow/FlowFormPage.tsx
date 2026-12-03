import { useState } from "react";
import { FormMode } from "@/shared/enums/form-mode-enum";
import { Button } from "primereact/button";
import { Message } from "primereact/message";
import { useNavigate, useParams } from "react-router-dom";
import { FlowFormComponent } from "@/features/flow/components/form/FlowFormComponent";
import { FlowHooks } from "@/features/flow/hooks/use-flow";
import { FlowDto } from "@/shared/models/database/flow-dto";
import PageComponent from "@/shared/components/PageComponent";

interface Props {
  formMode: FormMode;
}

export default function FlowFormPage({ formMode }: Props) {
  const { id } = useParams<{ id?: string }>();
  const navigate = useNavigate();
  const { createFlowMutation, cloneFlowMutation, updateFlowMutation } = FlowHooks.useFlowMutations();
  const [error, setError] = useState<string>();

  const flowId = id ? Number(id) : null;
  const { data: flow } = FlowHooks.useFlow(flowId);

  const handleSubmit = async (data: FlowDto) => {
    setError(undefined);
    try {
      if (formMode === FormMode.CLONE && flowId) {
        const clonedId = await cloneFlowMutation.mutateAsync({
          flowId,
          name: data.name,
          description: data.description,
        });
        navigate(`/workflow/${clonedId}`);
        return;
      }

      if (formMode === FormMode.ADD) {
        const createdId = await createFlowMutation.mutateAsync(data);
        navigate(`/workflow/${createdId}`);
        return;
      }

      if (flowId) await updateFlowMutation.mutateAsync({ ...data, id: flowId });
      navigate("/flows");
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    }
  };

  // A copy is a new flow, so it has no id and a name of its own.
  let defaultValues = new FlowDto();
  if (flow && formMode === FormMode.CLONE)
    defaultValues = new FlowDto({
      name: `${flow.name} copy`,
      description: flow.description,
      isSubFlow: flow.isSubFlow,
      isQaTest: flow.isQaTest,
    });
  else if (flow) defaultValues = flow;

  let title = "New Flow";
  if (formMode === FormMode.EDIT) title = "Edit Flow";
  else if (formMode === FormMode.VIEW) title = "View Flow";
  else if (formMode === FormMode.CLONE) title = "Clone Flow";

  return (
    <PageComponent width="form">
      <div className="flex items-center gap-4 mb-6">
        <Button
          icon="pi pi-arrow-left"
          text
          onClick={() => navigate("/flows")}
        />
        <h1 className="text-3xl">{title}</h1>
      </div>

      {/* The form takes its values once, so it waits for the flow. */}
      {flowId && !flow ? (
        <i className="pi pi-spin pi-spinner" />
      ) : (
        <FlowFormComponent
          formMode={formMode}
          defaultValues={defaultValues}
          onSubmit={handleSubmit}
          onCancel={() => navigate("/flows")}
          onEdit={() => navigate(`/flows/${id}/edit`)}
        />
      )}

      {error && (
        <Message
          severity="error"
          className="w-full justify-content-start mt-3"
          text={error}
        />
      )}
    </PageComponent>
  );
}
