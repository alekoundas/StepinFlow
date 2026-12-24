import { Button } from "primereact/button";

import StatusPillComponent from "@/shared/components/StatusPillComponent";
import type { StatusPillSeverity } from "@/shared/components/StatusPillComponent";
import { PermissionStateEnum } from "@/shared/enums/backend/permission-state-enum";
import type { PermissionStatusDto } from "@/shared/models/system-permission/permission-status-dto";
import HomeCardComponent from "@/features/home/components/HomeCardComponent";
import { HomeFormat } from "@/features/home/home-format";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";

const ICON = "shield";
const TITLE = "Permissions";

/**
 * The permissions StepinFlow needs, a row each: what it is, whether it is on, and Request or Stop.
 * Desktop control is the desktop's own dialog; input monitoring is StepinFlow's explanation, then
 * the desktop's password dialog; window control, on GNOME alone, is StepinFlow's explanation, then
 * its extension; browser tabs, on Linux alone, is the desktop's accessibility, which launch turns on.
 * Never on Windows, where none is asked.
 */
export default function SystemPermissionCardComponent() {
  const { data: status } = SystemPermissionHooks.useStatus();
  const requestDesktop = SystemPermissionHooks.useRequestDesktop();
  const stopDesktop = SystemPermissionHooks.useStopDesktop();
  const askInput = SystemPermissionHooks.useAskInput();
  const stopInput = SystemPermissionHooks.useStopInput();
  const askWindow = SystemPermissionHooks.useAskWindow();
  const stopWindow = SystemPermissionHooks.useStopWindow();
  const requestBrowserTabs = SystemPermissionHooks.useRequestBrowserTabs();
  const stopBrowserTabs = SystemPermissionHooks.useStopBrowserTabs();

  if (!status || !status.isAsked) return null;

  return (
    <HomeCardComponent
      icon={ICON}
      title={TITLE}
    >
      <PermissionRowComponent
        name="Desktop control"
        description="Lets flows see the screen and press keys. Your desktop asks once and remembers."
        status={status.desktop}
        waitingText="Waiting for the desktop"
        error={requestDesktop.error?.message ?? stopDesktop.error?.message}
        onRequest={() => requestDesktop.mutate()}
        onStop={() => stopDesktop.mutate()}
      />
      <PermissionRowComponent
        name="Input monitoring"
        description="Lets StepinFlow hear the keyboard and mouse, for its hotkeys, picking on the screen and recording."
        status={status.input}
        waitingText="Waiting for the password"
        error={stopInput.error?.message}
        onRequest={askInput}
        onStop={() => stopInput.mutate()}
      />
      {status.window && (
        <PermissionRowComponent
          name="Window control"
          description="Lets flows find the windows of other programs, and focus, move, resize and close them. Lets recordings name what you click."
          status={status.window}
          waitingText="Waiting for GNOME"
          error={stopWindow.error?.message}
          onRequest={askWindow}
          onStop={() => stopWindow.mutate()}
        />
      )}
      {status.browserTabs && (
        <PermissionRowComponent
          name="Browser tabs"
          description="Lets flows read a browser's tabs and bring one to the front, and recordings name what you click, through the desktop's accessibility. StepinFlow turns it on as it starts; Stop turns it off for every program."
          status={status.browserTabs}
          waitingText="Waiting for the desktop"
          error={requestBrowserTabs.error?.message ?? stopBrowserTabs.error?.message}
          onRequest={() => requestBrowserTabs.mutate()}
          onStop={() => stopBrowserTabs.mutate()}
        />
      )}
    </HomeCardComponent>
  );
}

interface RowProps {
  name: string;
  description: string;
  status: PermissionStatusDto;
  waitingText: string;
  error: string | undefined;
  onRequest: () => void;
  onStop: () => void;
}

// Its name, whether it is on, and Request or Stop; what the backend has to say under them.
function PermissionRowComponent({ name, description, status, waitingText, error, onRequest, onStop }: RowProps) {
  let pillText = "Off";
  let pillSeverity: StatusPillSeverity = "warning";
  if (status.state === PermissionStateEnum.GRANTED) pillText = "On";
  if (status.state === PermissionStateEnum.GRANTED) pillSeverity = "success";
  if (status.state === PermissionStateEnum.WAITING) pillText = waitingText;
  if (status.state === PermissionStateEnum.WAITING) pillSeverity = "running";
  if (status.state === PermissionStateEnum.SIGN_OUT_NEEDED) pillText = "Sign out to finish";
  if (status.state === PermissionStateEnum.UNSUPPORTED) pillText = "Not available";
  if (status.state === PermissionStateEnum.UNSUPPORTED) pillSeverity = "neutral";

  return (
    <div className="flex flex-column gap-1">
      <div className="flex align-items-center gap-3">
        <div className="flex flex-column flex-1 min-w-0">
          <span className="font-medium">{name}</span>
          <span
            className="text-sm"
            style={HomeFormat.MUTED}
          >
            {description}
          </span>
        </div>

        <StatusPillComponent
          text={pillText}
          severity={pillSeverity}
          pulse={status.state === PermissionStateEnum.WAITING}
        />

        <div
          className="flex justify-content-end flex-none"
          style={{ width: 112 }}
        >
          {status.state === PermissionStateEnum.NOT_GRANTED && (
            <Button
              type="button"
              label="Request"
              icon="pi pi-unlock"
              size="small"
              onClick={onRequest}
            />
          )}
          {(status.state === PermissionStateEnum.GRANTED || status.state === PermissionStateEnum.SIGN_OUT_NEEDED) && (
            <Button
              type="button"
              label="Stop"
              icon="pi pi-lock"
              size="small"
              severity="secondary"
              outlined
              onClick={onStop}
            />
          )}
          {status.state === PermissionStateEnum.WAITING && (
            <Button
              type="button"
              label="Waiting..."
              size="small"
              loading
              disabled
            />
          )}
        </div>
      </div>

      {status.message && (
        <span
          className="text-sm"
          style={HomeFormat.MUTED}
        >
          {status.message}
        </span>
      )}

      {error && (
        <span
          className="text-xs"
          style={{ color: "var(--red-400)" }}
        >
          {error}
        </span>
      )}
    </div>
  );
}
