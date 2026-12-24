import { Button } from "primereact/button";

import { ElectronApiService } from "@/shared/services/electron-api-service";

interface Props {
  title: string;
  note: string;
  reason: string;
  logPath: string;
  relaunchLabel: string;
}

/** Over everything, a dialog left open included: nothing on the page answers until StepinFlow opens again. */
export default function FullWindowErrorComponent({ title, note, reason, logPath, relaunchLabel }: Props) {
  return (
    <div
      role="alert"
      className="fixed top-0 left-0 w-screen h-screen flex align-items-center justify-content-center p-4"
      style={{ zIndex: 9999, background: "var(--surface-ground)", color: "var(--text-color)" }}
    >
      <div
        className="flex flex-column gap-3 w-full"
        style={{ maxWidth: 640 }}
      >
        <div className="flex align-items-center gap-2">
          <i
            className="pi pi-exclamation-triangle text-xl"
            style={{ color: "var(--red-400)" }}
            aria-hidden="true"
          />
          <span className="text-xl font-semibold">{title}</span>
        </div>

        <span style={{ color: "var(--text-color-secondary)" }}>{note}</span>

        <pre
          className="border-1 border-round-lg p-3 text-xs overflow-auto m-0"
          style={{
            maxHeight: "40vh",
            whiteSpace: "pre-wrap",
            overflowWrap: "anywhere",
            background: "var(--surface-ground)",
            borderColor: "var(--surface-border)",
          }}
        >
          {reason}
        </pre>

        <div className="flex gap-2">
          <Button
            label={relaunchLabel}
            icon="pi pi-refresh"
            onClick={() => void ElectronApiService.ElectronProcess.relaunch()}
          />
          <Button
            label="Show log"
            icon="pi pi-folder-open"
            severity="secondary"
            outlined
            onClick={() => void ElectronApiService.Files.showInFolder(logPath)}
          />
        </div>
      </div>
    </div>
  );
}
