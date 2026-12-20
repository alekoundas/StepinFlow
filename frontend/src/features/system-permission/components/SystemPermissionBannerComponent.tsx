import { useLocation, useNavigate } from "react-router-dom";
import { Button } from "primereact/button";

import { PermissionStateEnum } from "@/shared/enums/backend/permission-state-enum";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";

/**
 * Above every page while a permission is missing: what is missing, and the way to Home's card,
 * which says the same on Home itself. Never on Windows, where nothing is asked.
 */
export default function SystemPermissionBannerComponent() {
  const { pathname } = useLocation();
  const navigate = useNavigate();
  const { data: status } = SystemPermissionHooks.useStatus();
  const { isGranted } = SystemPermissionHooks.useGranted();

  if (!status || !status.isAsked || isGranted || pathname === "/") return null;

  const isDesktopOff = status.desktop.state !== PermissionStateEnum.GRANTED;
  const isInputOff = status.input.state !== PermissionStateEnum.GRANTED;
  const isBrowserTabsOff = !!status.browserTabs && status.browserTabs.state !== PermissionStateEnum.GRANTED;
  const isUnsupported = status.desktop.state === PermissionStateEnum.UNSUPPORTED;

  let text = "";
  if (isInputOff) text = "Input monitoring is off: StepinFlow cannot hear the keyboard and mouse, for its hotkeys and for picking on the screen.";
  if (isDesktopOff) text = "Desktop control is off: StepinFlow cannot see the screen or press keys.";
  if (isDesktopOff && isInputOff) text = "Desktop control and input monitoring are off: StepinFlow cannot see the screen, press keys, or hear the keyboard and mouse.";
  if (isBrowserTabsOff) text = `${text} Browser tabs are off: StepinFlow cannot read a browser's tabs.`.trim();
  if (isUnsupported) text = status.desktop.message;

  return (
    <div
      role="status"
      className="flex align-items-center gap-3 px-4 py-2 border-bottom-1 flex-none"
      style={{ borderColor: "var(--surface-border)", background: "color-mix(in srgb, var(--orange-500) 10%, transparent)" }}
    >
      <i
        className="pi pi-exclamation-triangle"
        style={{ color: "var(--orange-500)" }}
        aria-hidden="true"
      />
      <span className="text-sm flex-1">{text}</span>
      {!isUnsupported && (
        <Button
          type="button"
          label="Allow on Home"
          icon="pi pi-home"
          size="small"
          text
          onClick={() => navigate("/")}
        />
      )}
    </div>
  );
}
