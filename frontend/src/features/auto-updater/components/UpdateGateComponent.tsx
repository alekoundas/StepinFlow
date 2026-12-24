import type { ReactNode } from "react";

import FullWindowErrorComponent from "@/shared/components/FullWindowErrorComponent";
import FullWindowWaitComponent from "@/shared/components/FullWindowWaitComponent";
import { useAutoUpdaterStatus } from "@/features/auto-updater/hooks/use-auto-updater-status";
import { AutoUpdaterStateEnum } from "../../../../../electron/shared/types";

/** Covers the app while an update installs, which only Linux does with the window open. */
export default function UpdateGateComponent({ children }: { children: ReactNode }) {
  const status = useAutoUpdaterStatus();

  if (status?.state === AutoUpdaterStateEnum.INSTALLING)
    return (
      <FullWindowWaitComponent
        text={`Installing ${status.version}…`}
        note="Linux may ask for your password."
      />
    );

  if (status?.state === AutoUpdaterStateEnum.INSTALL_FAILED)
    return (
      <FullWindowErrorComponent
        title={`${status.version} could not be installed`}
        note="This is the end of what the installer said. The log has all of it."
        reason={status.installerOutput}
        logPath={status.logPath}
        relaunchLabel="Open StepinFlow"
      />
    );

  return children;
}
