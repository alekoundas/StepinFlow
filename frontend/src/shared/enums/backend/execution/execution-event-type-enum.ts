export const ExecutionEventTypeEnum = {
  STEP_STARTED: "STEP_STARTED",
  STEP_FINISHED: "STEP_FINISHED",
  PAUSED: "PAUSED",
  STOPPING: "STOPPING",
  EXECUTION_ENDED: "EXECUTION_ENDED",
} as const;

export type ExecutionEventTypeEnum =
  (typeof ExecutionEventTypeEnum)[keyof typeof ExecutionEventTypeEnum];
