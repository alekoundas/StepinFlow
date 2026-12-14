import { Link } from "react-router-dom";
import { Button } from "primereact/button";

import type { FlowDto } from "@/shared/models/database/flow-dto";
import DisabledTooltipComponent from "@/shared/components/DisabledTooltipComponent";
import { useFlowValidation } from "@/features/flow/hooks/use-flow-validation";
import { useWorkflowStore } from "@/features/workflow/store/workflow-store";
import RepositoryChipComponent from "@/features/repository/components/RepositoryChipComponent";
import { FlowValidation } from "@/features/flow/flow-validation";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";

interface Props {
  flow: FlowDto | undefined;

  /** This flow is executing: Execute opens it as it goes. */
  isExecuting: boolean;
  isAnotherExecuting: boolean;
  onExport: () => void;
  onExecute: () => void;
}

/**
 * Where the flow sits, what kind it is, whether it would execute, what is not committed yet, and
 * the things to do with it.
 */
export function WorkflowHeaderComponent({ flow, isExecuting, isAnotherExecuting, onExport, onExecute }: Props) {
  const { data: validation } = useFlowValidation(flow?.id ?? null);
  const { setActiveTab, setScriptView } = useWorkflowStore();
  const { isGranted, reason } = SystemPermissionHooks.useGranted();

  let executeTooltip: string | null = null;
  if (!isExecuting) executeTooltip = reason;
  if (isAnotherExecuting) executeTooltip = "Another flow is executing";

  const showChanges = () => {
    setActiveTab("script");
    setScriptView("changes");
  };

  const health = FlowValidation.flowHealthOf(validation?.issues ?? []);

  return (
    <header className="flex align-items-center justify-content-between flex-wrap gap-3 px-4 py-3 border-bottom-1 surface-border">
      <div className="flex align-items-center flex-wrap gap-3 min-w-0">
        <Link
          to={flow?.isSubFlow ? "/sub-flows" : "/flows"}
          className="text-sm text-color-secondary no-underline"
        >
          {flow?.isSubFlow ? "Sub-flows" : "Flows"}
        </Link>
        <span
          aria-hidden="true"
          className="text-color-secondary"
        >
          /
        </span>
        <h1 className="m-0 text-lg font-semibold">{flow?.name}</h1>

        {flow && (
          <span className="text-xs text-color-secondary border-1 surface-border border-round px-2">
            {flow.isSubFlow ? "Sub-flow" : flow.isQaTest ? "QA test" : "Automation"}
          </span>
        )}

        {validation && (
          <Button
            type="button"
            text
            size="small"
            className="flex align-items-center gap-2 text-xs py-1 px-2"
            style={{ color: health.color }}
            onClick={() => setActiveTab("issues")}
          >
            <span
              className="border-circle"
              style={{ width: 7, height: 7, background: health.color }}
            />
            {health.text}
          </Button>
        )}
      </div>

      <div className="flex flex-wrap gap-2">
        <RepositoryChipComponent
          flowId={flow?.id}
          onShowChanges={showChanges}
        />
        <Button
          label="Export .sflw"
          icon="pi pi-download"
          onClick={onExport}
          disabled={!flow}
          severity="secondary"
          outlined
        />
        <DisabledTooltipComponent tooltip={executeTooltip}>
          <Button
            label={isExecuting ? "Executing" : "Execute"}
            icon={isExecuting ? "pi pi-spin pi-spinner" : "pi pi-play"}
            onClick={onExecute}
            disabled={!flow || isAnotherExecuting || (!isExecuting && !isGranted)}
          />
        </DisabledTooltipComponent>
      </div>
    </header>
  );
}
