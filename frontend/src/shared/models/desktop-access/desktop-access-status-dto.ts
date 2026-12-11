import type { DesktopAccessStateEnum } from "@/shared/enums/backend/desktop-access-state-enum";

/** Whether StepinFlow may see the screen and press keys, and why not. */
export interface DesktopAccessStatusDto {
  state: DesktopAccessStateEnum;

  /** Why access is not granted, in a sentence for the person; empty when there is nothing to say. */
  message: string;
}
