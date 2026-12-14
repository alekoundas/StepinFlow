import { useNavigate } from "react-router-dom";
import { Button } from "primereact/button";
import { Dropdown } from "primereact/dropdown";

import DisabledTooltipComponent from "@/shared/components/DisabledTooltipComponent";
import LabelComponent from "@/shared/components/LabelComponent";
import { useDialogStore } from "@/shared/components/modal-component/store/dialog-store";
import { EngineStateEnum } from "@/shared/enums/backend/execution/engine-state-enum";
import { ExecutionHistoryLevelEnum } from "@/shared/enums/backend/execution/execution-history-level-enum";
import { toHotkeyDisplay } from "@/shared/utils/hotkey";
import { ExecutionFormat } from "@/features/execution/execution-format";
import { useExecutionStore } from "@/features/execution/store/execution-store";
import { ExecutionHooks } from "@/features/execution/hooks/use-execution";
import { useDebuggerKeys } from "@/features/execution/hooks/use-debugger-keys";
import { useFlowValidation } from "@/features/flow/hooks/use-flow-validation";
import type { ExecutionStartDto } from "@/shared/models/execution-start-dto";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";

interface Props {
  flowId: number;
}

const HISTORY_LEVEL_OPTIONS = [
  { label: "Steps and images", value: ExecutionHistoryLevelEnum.STEPS_AND_IMAGES },
  { label: "Steps only", value: ExecutionHistoryLevelEnum.STEPS },
  { label: "Nothing", value: ExecutionHistoryLevelEnum.NONE },
];

/**
 * Start, and the debugger. Which buttons are live is decided by the execution state alone, so the
 * page never has to keep a second idea of what is going on.
 *
 * The keys on the buttons are matched by the backend's hook, whatever window is in front, and act
 * on the engine there; the page follows from its events (DebuggerHotkeyService).
 */
export default function ExecutionToolbarComponent({ flowId }: Props) {
  const engineState = useExecutionStore((x) => x.engineState);
  const breakpointStepIds = useExecutionStore((x) => x.breakpointStepIds);
  const historyLevel = useExecutionStore((x) => x.historyLevel);
  const setHistoryLevel = useExecutionStore((x) => x.setHistoryLevel);
  const setEngineState = useExecutionStore((x) => x.setEngineState);
  const setExecutionId = useExecutionStore((x) => x.setExecutionId);
  const resetExecution = useExecutionStore((x) => x.resetExecution);

  const {
    startExecutionMutation,
    stopExecutionMutation,
    pauseExecutionMutation,
    continueExecutionMutation,
    stepIntoExecutionMutation,
    stepOverExecutionMutation,
  } = ExecutionHooks.useExecutionMutations();

  const { openConfirm } = useDialogStore();
  const keys = useDebuggerKeys();
  const navigate = useNavigate();

  // The same answer Start is refused on, so the button and the backend cannot disagree.
  const { data: validation } = useFlowValidation(flowId);
  const hasErrors = validation?.hasErrors ?? false;
  const { isGranted, reason } = SystemPermissionHooks.useGranted();

  const isIdle = engineState === EngineStateEnum.FINISHED;
  const isPaused = engineState === EngineStateEnum.PAUSED;
  const canPause = engineState === EngineStateEnum.EXECUTING;
  const canStop = !isIdle && engineState !== EngineStateEnum.STOPPING;

  const handleStart = async () => {
    resetExecution();

    const dto: ExecutionStartDto = {
      flowId: flowId,
      historyLevel: historyLevel,
      breakpoints: breakpointStepIds,
    };

    setEngineState(EngineStateEnum.EXECUTING);

    try {
      const executionId = await startExecutionMutation.mutateAsync(dto);
      setExecutionId(executionId);
    } catch (err) {
      setEngineState(EngineStateEnum.FINISHED);
      openConfirm("execution-start-error", {
        headerText: "The flow did not start",
        hideConfirm: true,
        cancelLabel: "Close",
        children: <LabelComponent text={err instanceof Error ? err.message : String(err)} />,
      });
    }
  };

  const handleContinue = () => {
    setEngineState(EngineStateEnum.EXECUTING);
    continueExecutionMutation.mutate();
  };

  const handleStop = () => {
    // Said at once rather than when the engine's last events have arrived.
    setEngineState(EngineStateEnum.STOPPING);
    stopExecutionMutation.mutate();
  };

  if (isIdle)
    return (
      <div className="flex flex-wrap align-items-center gap-2">
        <span
          className="text-sm"
          style={ExecutionFormat.MUTED}
        >
          Keep
        </span>
        <Dropdown
          value={historyLevel}
          options={HISTORY_LEVEL_OPTIONS}
          onChange={(e) => setHistoryLevel(e.value)}
          className="p-inputtext-sm"
        />

        <DisabledTooltipComponent
          tooltip={reason ?? (hasErrors ? "Fix the errors in this flow before executing it" : null)}
        >
          <Button
            label="Start"
            icon="pi pi-play"
            size="small"
            disabled={hasErrors || !isGranted}
            onClick={handleStart}
          />
        </DisabledTooltipComponent>

        {hasErrors && (
          <Button
            label="Show the errors"
            size="small"
            link
            className="py-1 px-2"
            onClick={() => navigate(`/workflow/${flowId}?tab=issues`)}
          />
        )}
      </div>
    );

  return (
    <div
      role="toolbar"
      aria-label="Debugger"
      className="flex flex-wrap align-items-center gap-2"
    >
      {isPaused ? (
        <Button
          label="Continue"
          icon="pi pi-play"
          size="small"
          onClick={handleContinue}
        >
          <KeyChip keys={keys.continue} />
        </Button>
      ) : (
        <Button
          label="Pause"
          icon="pi pi-pause"
          size="small"
          outlined
          disabled={!canPause}
          onClick={() => pauseExecutionMutation.mutate()}
        >
          <KeyChip keys={keys.pause} />
        </Button>
      )}

      <Button
        label="Step into"
        icon="pi pi-arrow-down"
        size="small"
        outlined
        disabled={!isPaused}
        onClick={() => stepIntoExecutionMutation.mutate()}
      >
        <KeyChip keys={keys.stepInto} />
      </Button>

      <Button
        label="Step over"
        icon="pi pi-replay"
        size="small"
        outlined
        disabled={!isPaused}
        onClick={() => stepOverExecutionMutation.mutate()}
      >
        <KeyChip keys={keys.stepOver} />
      </Button>

      <span
        aria-hidden="true"
        className="mx-1"
        style={{ width: 1, height: 24, background: "var(--surface-border)" }}
      />

      <Button
        label="Stop"
        icon="pi pi-stop"
        size="small"
        outlined
        severity="danger"
        disabled={!canStop}
        onClick={handleStop}
      >
        <KeyChip keys={keys.stop} />
      </Button>
    </div>
  );
}

interface KeyChipProps {
  keys?: string;
}

function KeyChip({ keys }: KeyChipProps) {
  if (!keys) return null;

  return (
    <kbd
      className="ml-2 px-1 border-1 border-round-sm"
      style={{ fontFamily: ExecutionFormat.MONO, fontSize: 11, opacity: 0.7, borderColor: "currentColor" }}
    >
      {toHotkeyDisplay(keys)}
    </kbd>
  );
}
