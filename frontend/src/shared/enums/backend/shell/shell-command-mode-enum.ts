export const ShellCommandModeEnum = {
  CUSTOM: "CUSTOM",
  KILL_PROCESS: "KILL_PROCESS",
  IS_PROCESS_RUNNING: "IS_PROCESS_RUNNING",
  CHECK_INTERNET: "CHECK_INTERNET",
  LAUNCH_APP: "LAUNCH_APP",
} as const;

export type ShellCommandModeEnum =
  (typeof ShellCommandModeEnum)[keyof typeof ShellCommandModeEnum];
