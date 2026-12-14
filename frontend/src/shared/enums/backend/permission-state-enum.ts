// Where a system permission stands: desktop control or input monitoring.
export const PermissionStateEnum = {
  GRANTED: "GRANTED", // Always, on Windows
  NOT_GRANTED: "NOT_GRANTED", // Not yet, or no longer: Home's card requests it
  WAITING: "WAITING", // The desktop's dialog or its password dialog is up
  UNSUPPORTED: "UNSUPPORTED", // Not on this desktop: the message says why
} as const;

export type PermissionStateEnum = (typeof PermissionStateEnum)[keyof typeof PermissionStateEnum];
