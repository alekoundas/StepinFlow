export const SystemActionTypeEnum = {
  LOCK_WORKSTATION: "LOCK_WORKSTATION",
  SLEEP_PC: "SLEEP_PC",
  SHUTDOWN_IN: "SHUTDOWN_IN",
  CANCEL_SHUTDOWN: "CANCEL_SHUTDOWN",
} as const;

export type SystemActionTypeEnum =
  (typeof SystemActionTypeEnum)[keyof typeof SystemActionTypeEnum];
