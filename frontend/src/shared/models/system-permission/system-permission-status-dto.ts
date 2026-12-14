import type { PermissionStatusDto } from "@/shared/models/system-permission/permission-status-dto";

/** Both system permissions StepinFlow needs. */
export interface SystemPermissionStatusDto {
  /** Whether this system asks the person for them. Windows never does, so Home's card and the banner never show there. */
  isAsked: boolean;

  /** Desktop control: seeing the screen and pressing keys and buttons. */
  desktop: PermissionStatusDto;

  /** Input monitoring: hearing the keyboard and mouse. */
  input: PermissionStatusDto;
}
