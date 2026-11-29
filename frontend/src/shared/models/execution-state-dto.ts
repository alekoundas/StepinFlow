import type { EngineStateEnum } from "@/shared/enums/backend/execution/engine-state-enum";

/**
 * What the engine is doing right now. Read on mount, because the engine outlives the page and a
 * run started before you navigated away is still going.
 */
export interface ExecutionStateDto {
  state: EngineStateEnum;
  isExecuting: boolean;
  executionId: number;
  flowId: number;

  /** The steps executed so far. The broadcast adds each one after that. */
  stepCount: number;
}
