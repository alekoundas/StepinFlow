// What a cleanup is working through, in order.
export const CleanupStageEnum = {
  EXECUTIONS: "EXECUTIONS", // The deleted executions: their steps, screenshots and rows
  FLOWS: "FLOWS", // The deleted flows: the links to their steps, then their rows
  SPACE: "SPACE", // The freed pages handed back to the disk
} as const;

export type CleanupStageEnum = (typeof CleanupStageEnum)[keyof typeof CleanupStageEnum];
