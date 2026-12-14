import type { PermissionStateEnum } from "@/shared/enums/backend/permission-state-enum";

/** Where one system permission stands, and why not. */
export interface PermissionStatusDto {
  state: PermissionStateEnum;

  /** Why it is not granted, or how the last request or stop went, in a sentence for the person; empty when there is nothing to say. */
  message: string;
}
