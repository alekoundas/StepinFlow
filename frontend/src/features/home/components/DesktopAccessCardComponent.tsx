import { Button } from "primereact/button";

import StatusPillComponent from "@/shared/components/StatusPillComponent";
import { DesktopAccessStateEnum } from "@/shared/enums/backend/desktop-access-state-enum";
import HomeCardComponent from "@/features/home/components/HomeCardComponent";
import { useDesktopAccess } from "@/features/home/hooks/use-desktop-access";
import { HomeFormat } from "@/features/home/home-format";

const ICON = "desktop";
const TITLE = "Desktop access";

/**
 * Whether StepinFlow can see the screen and press keys. A Wayland desktop on Linux grants it only
 * once the person allows it in the desktop's own dialog, which the button brings up, and remembers
 * the answer for the next launch. Only there while access is not granted, so never on Windows.
 */
export default function DesktopAccessCardComponent() {
  const { status, error, request } = useDesktopAccess();

  if (!status || status.state === DesktopAccessStateEnum.GRANTED) return null;

  const isRequesting = status.state === DesktopAccessStateEnum.REQUESTING;
  const isUnsupported = status.state === DesktopAccessStateEnum.UNSUPPORTED;

  let hint = "Flows cannot find anything on the screen or press keys until access is allowed. Your desktop asks once and remembers.";
  if (isRequesting) hint = "Answer the dialog your desktop shows.";

  return (
    <HomeCardComponent
      icon={ICON}
      title={TITLE}
      action={
        isRequesting && (
          <StatusPillComponent
            text="Waiting for the desktop"
            severity="running"
            pulse
          />
        )
      }
    >
      {status.message && <span className="text-sm">{status.message}</span>}

      {!isUnsupported && (
        <div className="flex align-items-center justify-content-between flex-wrap gap-2">
          <span
            className="text-sm"
            style={HomeFormat.MUTED}
          >
            {hint}
          </span>

          <Button
            type="button"
            label={isRequesting ? "Waiting..." : "Allow access"}
            icon="pi pi-desktop"
            size="small"
            className="ml-auto"
            loading={isRequesting}
            disabled={isRequesting}
            onClick={request}
          />
        </div>
      )}

      {error && (
        <span
          className="text-xs"
          style={{ color: "var(--red-400)" }}
        >
          {error}
        </span>
      )}
    </HomeCardComponent>
  );
}
