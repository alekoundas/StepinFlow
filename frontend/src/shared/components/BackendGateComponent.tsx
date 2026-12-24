import { useEffect, useState, type ReactNode } from "react";

import FullWindowErrorComponent from "@/shared/components/FullWindowErrorComponent";
import FullWindowWaitComponent from "@/shared/components/FullWindowWaitComponent";
import { ElectronApiService } from "@/shared/services/electron-api-service";
import { BackendStateEnum, type BackendStatus } from "../../../../electron/shared/types";

const STARTING: BackendStatus = {
  state: BackendStateEnum.STARTING,
  hadStarted: false,
  reason: "",
  logPath: "",
};

/**
 * Holds the app back until the backend can answer, since every page asks it for something as it
 * opens. Until then the window shows the startup screen in index.html.
 */
export default function BackendGateComponent({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState(STARTING);

  useEffect(() => {
    const unsubscribe = ElectronApiService.BackendApi.onStatusChange(setStatus);
    void ElectronApiService.BackendApi.getStatus().then(setStatus);

    return unsubscribe;
  }, []);

  useEffect(() => {
    if (status.state !== BackendStateEnum.STARTING) document.getElementById("startup-screen")?.remove();
  }, [status.state]);

  if (status.state === BackendStateEnum.STARTING) return null;
  if (status.state === BackendStateEnum.STOPPING) return <FullWindowWaitComponent text="Closing…" />;

  if (status.state === BackendStateEnum.STOPPED)
    return (
      <FullWindowErrorComponent
        title={status.hadStarted ? "StepinFlow stopped unexpectedly" : "StepinFlow could not start"}
        note="Trying again restarts the app. If this keeps happening, the log has the details."
        reason={status.reason}
        logPath={status.logPath}
        relaunchLabel="Try again"
      />
    );

  return children;
}
