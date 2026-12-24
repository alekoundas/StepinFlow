import type { PermissionStatusDto } from "@/shared/models/system-permission/permission-status-dto";

/** The system permissions StepinFlow needs. */
export interface SystemPermissionStatusDto {
  /** Whether this system asks the person for them. Windows never does, so Home's card and the banner never show there. */
  isAsked: boolean;

  /** Desktop control: seeing the screen and pressing keys and buttons. */
  desktop: PermissionStatusDto;

  /** Input monitoring: hearing the keyboard and mouse. */
  input: PermissionStatusDto;

  /** Window control: finding and changing other programs' windows. Null where it takes no permission, which is everywhere but on GNOME. */
  window: PermissionStatusDto | null;

  /** Browser tabs: the desktop's switch for accessibility, which a browser's tabs and what was clicked are read through. Null where there is none, which is Windows. */
  browserTabs: PermissionStatusDto | null;
}
