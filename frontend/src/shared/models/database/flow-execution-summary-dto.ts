import type { ExecutionStatusEnum } from "@/shared/enums/backend/execution/execution-status-enum";

/** One flow's execution history, in the shape the executions list reads it. */
export interface FlowExecutionSummaryDto {
  flowId: number;
  flowName: string;
  isSubFlow: boolean;

  executionCount: number;
  completedCount: number;

  /** Failed or errored: with completedCount, every execution that ended with a verdict. */
  failedCount: number;

  lastExecutedOn?: string | null;
  lastStatus?: ExecutionStatusEnum | null;

  /** Oldest first, so a row of bars reads left to right like a timeline. */
  recentOutcomes: ExecutionStatusEnum[];
}
