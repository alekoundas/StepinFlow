export const EngineStateEnum = {
  EXECUTING: "EXECUTING",
  PAUSED: "PAUSED",
  STOPPING: "STOPPING",
  FINISHED: "FINISHED",
} as const;

export type EngineStateEnum = (typeof EngineStateEnum)[keyof typeof EngineStateEnum];
