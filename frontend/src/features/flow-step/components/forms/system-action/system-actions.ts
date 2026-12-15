import { SystemActionTypeEnum } from "@/shared/enums/backend/system-action-type-enum";

interface SystemAction {
  systemActionType: SystemActionTypeEnum;
  label: string;
  description: string;
}

export const SYSTEM_ACTIONS: SystemAction[] = [
  {
    systemActionType: SystemActionTypeEnum.LOCK_WORKSTATION,
    label: "Lock",
    description:
      "Locks the PC. The flow carries on behind the lock screen, where no step can see or click anything.",
  },
  {
    systemActionType: SystemActionTypeEnum.SLEEP_PC,
    label: "Sleep PC",
    description:
      "Puts the PC to sleep. The flow carries on once it is awake again, often behind the lock screen.",
  },
  {
    systemActionType: SystemActionTypeEnum.SHUTDOWN_IN,
    label: "Shut down in",
    description:
      "Shuts the PC down after a delay. The flow carries on meanwhile, and Cancel shutdown calls it off.",
  },
  {
    systemActionType: SystemActionTypeEnum.CANCEL_SHUTDOWN,
    label: "Cancel shutdown",
    description: "Calls off a shutdown that has not happened yet, if there is one.",
  },
];
