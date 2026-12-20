// Where a system permission stands: desktop control, input monitoring, window control or browser tabs.
export const PermissionStateEnum = {
  GRANTED: "GRANTED", // Always, on Windows
  NOT_GRANTED: "NOT_GRANTED", // Not yet, or no longer: Home's card requests it
  WAITING: "WAITING", // The desktop's dialog or its password dialog is up, or it is being changed
  SIGN_OUT_NEEDED: "SIGN_OUT_NEEDED", // Granted, and on from the next sign-in: only window control
  UNSUPPORTED: "UNSUPPORTED", // Not on this desktop: the message says why
} as const;

export type PermissionStateEnum = (typeof PermissionStateEnum)[keyof typeof PermissionStateEnum];
