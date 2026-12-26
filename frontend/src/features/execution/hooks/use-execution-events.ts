import { useEffect } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { BroadcastTypeEnum } from "../../../../../electron/shared/types";

import { ElectronApiService } from "@/shared/services/electron-api-service";
import { ExecutionEventTypeEnum } from "@/shared/enums/backend/execution/execution-event-type-enum";
import { EngineStateEnum } from "@/shared/enums/backend/execution/engine-state-enum";
import type { ExecutionStatusEnum } from "@/shared/enums/backend/execution/execution-status-enum";
import { StepOutcomeEnum } from "@/shared/enums/backend/execution/step-outcome-enum";
import { useExecutionStore } from "@/features/execution/store/execution-store";
import { ExecutionHooks } from "@/features/execution/hooks/use-execution";
import type { ExecutionEventDto } from "@/shared/models/execution-event-dto";
import type { ExecutionStepDto } from "@/shared/models/database/execution-step-dto";

// At most this often, however fast the engine sends them. Drawing on every event cost more than a
// fast flow left between two, and the page fell further and further behind.
const APPLY_INTERVAL_MILLISECONDS = 100;

/**
 * Follows an execution as it happens.
 *
 * Every row the page shows while executing arrives here, the hits a Find all search serves included:
 * the engine reports each one as a step of its own, so nothing here has to know they are special.
 *
 * Events are collected and applied together on a screen refresh, so a window nobody can see draws
 * nothing and catches up in one go when it is shown.
 */
export function useExecutionEvents(flowId: number) {
  const queryClient = useQueryClient();

  const apply = (events: ExecutionEventDto[]) => {
    const finished: ExecutionStepDto[] = [];
    let current: { flowStepId: number | undefined; name: string | undefined } | null = null;
    let engineState: EngineStateEnum | null = null;
    let endedExecutionId: number | null = null;
    let endedStatus: ExecutionStatusEnum | null = null;
    let endedFlowStepId: number | null | undefined;
    let isStopping = false;

    for (const event of events) {
      // Going again, from a Continue pressed here or its key pressed in another window.
      if (event.type === ExecutionEventTypeEnum.STEP_STARTED) {
        current = { flowStepId: event.flowStepId ?? undefined, name: event.name };
        if (!isStopping) engineState = EngineStateEnum.EXECUTING;
      }

      if (event.type === ExecutionEventTypeEnum.STEP_FINISHED) finished.push(toExecutionStep(event));

      // Parked before a step, so the step has not executed and there is no row for it yet. The
      // tree marks where the execution is sitting instead.
      if (event.type === ExecutionEventTypeEnum.PAUSED) {
        if (!isStopping) engineState = EngineStateEnum.PAUSED;
        current = { flowStepId: event.flowStepId ?? undefined, name: event.name };
      }

      // From its key as from the button here, which said so already.
      if (event.type === ExecutionEventTypeEnum.STOPPING) {
        isStopping = true;
        engineState = EngineStateEnum.STOPPING;
      }

      if (event.type === ExecutionEventTypeEnum.EXECUTION_ENDED) {
        isStopping = false;
        engineState = EngineStateEnum.FINISHED;
        current = { flowStepId: undefined, name: undefined };
        endedExecutionId = event.executionId;
        endedStatus = event.status ?? null;
        endedFlowStepId = event.flowStepId;
      }
    }

    const store = useExecutionStore.getState();

    // A step under way when Stop was pressed still reports, and the page keeps saying it stops. A
    // Stop for an execution the page has seen end already changes nothing.
    const isGoing = engineState === EngineStateEnum.EXECUTING || engineState === EngineStateEnum.PAUSED;
    if (isGoing && store.engineState === EngineStateEnum.STOPPING) engineState = null;
    if (engineState === EngineStateEnum.STOPPING && store.engineState === EngineStateEnum.FINISHED) engineState = null;

    if (finished.length > 0) store.addExecutionSteps(finished);
    if (current) store.setCurrentStep(current.flowStepId, current.name);
    if (engineState) store.setEngineState(engineState);
    if (endedStatus) store.setEndedStatus(endedStatus, endedFlowStepId);

    // The execution is only in the history list once it has ended.
    if (endedExecutionId !== null) {
      queryClient.invalidateQueries({ queryKey: ExecutionHooks.keys.list(flowId) });
      queryClient.invalidateQueries({ queryKey: ExecutionHooks.keys.flowSummaries() });
    }
  };

  useEffect(() => {
    let pending: ExecutionEventDto[] = [];
    let frame: number | null = null;
    let appliedAt = 0;

    const onFrame = (now: number) => {
      frame = null;

      if (now - appliedAt < APPLY_INTERVAL_MILLISECONDS) {
        frame = requestAnimationFrame(onFrame);
        return;
      }

      appliedAt = now;
      const events = pending;
      pending = [];
      apply(events);
    };

    const unsubscribe = ElectronApiService.BackendApi.onBroadcast((message) => {
      if (message.type !== BroadcastTypeEnum.EXECUTION_EVENT) return;

      pending.push(message.payload as ExecutionEventDto);
      if (frame === null) frame = requestAnimationFrame(onFrame);
    });

    return () => {
      unsubscribe?.();
      if (frame !== null) cancelAnimationFrame(frame);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [flowId]);
}

/**
 * The event carries everything the row does, because both are built from the same execution step.
 * Only the database id is missing, and a live row has not got one yet.
 */
function toExecutionStep(event: ExecutionEventDto): ExecutionStepDto {
  return {
    id: 0,
    sequence: event.sequence ?? 0,
    parentSequence: event.parentSequence,
    depth: event.depth ?? 0,
    loopPass: event.loopPass,

    name: event.name,
    flowStepType: event.flowStepType,
    outcome: event.outcome ?? StepOutcomeEnum.SUCCESS,
    startedOn: event.startedOn ?? new Date().toISOString(),
    durationMilliseconds: event.durationMilliseconds ?? 0,

    resultLocationX: event.resultLocationX,
    resultLocationY: event.resultLocationY,
    bestScore: event.bestScore,
    bestTemplateId: event.bestTemplateId,
    matchIndex: event.matchIndex,
    matchCount: event.matchCount,

    value: event.value,
    message: event.message,

    executionId: event.executionId,
    flowStepId: event.flowStepId,
  };
}
