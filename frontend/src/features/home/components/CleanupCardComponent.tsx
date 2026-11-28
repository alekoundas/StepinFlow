import { Button } from "primereact/button";
import { ProgressBar } from "primereact/progressbar";

import StatusPillComponent from "@/shared/components/StatusPillComponent";
import { CleanupStageEnum } from "@/shared/enums/backend/cleanup-stage-enum";
import { AiFormat } from "@/features/ai/ai-format";
import HomeCardComponent from "@/features/home/components/HomeCardComponent";
import StatTileComponent from "@/features/home/components/StatTileComponent";
import { useCleanup } from "@/features/home/hooks/use-cleanup";
import { HomeFormat } from "@/features/home/home-format";
import type { CleanupProgressDto } from "@/shared/models/cleanup/cleanup-progress-dto";

const ICON = "database";
const TITLE = "Disk space";

const stageOf = (progress: CleanupProgressDto): string => {
  const counted = progress.total > 0 ? ` · ${progress.done.toLocaleString()} of ${progress.total.toLocaleString()}` : "";

  switch (progress.stage) {
    case CleanupStageEnum.EXECUTIONS:
      return `Deleting the executions' steps${counted}`;
    case CleanupStageEnum.FLOWS:
      return `Deleting the flows${counted}`;
    default:
      return "Giving the space back to the disk";
  }
};

/**
 * What the deletes left on the disk. A delete hides what it deletes at once, everywhere, and the
 * rows and screenshots wait here until the person cleans them up. Only there once there is enough to
 * win back, or while a cleanup is going.
 */
export default function CleanupCardComponent() {
  const { status, progress, isCleaning, error, start } = useCleanup();

  if (!status) return null;
  if (!status.isWorthCleaning && !isCleaning && !error) return null;

  return (
    <HomeCardComponent
      icon={ICON}
      title={TITLE}
      action={
        isCleaning && (
          <StatusPillComponent
            text="Cleaning up"
            severity="running"
            pulse
          />
        )
      }
    >
      <div className="flex gap-2">
        <StatTileComponent
          value={HomeFormat.diskSize(status.bytes)}
          label="To win back"
        />
        <StatTileComponent
          value={status.executionCount.toLocaleString()}
          label="Deleted executions"
        />
        {status.flowCount > 0 && (
          <StatTileComponent
            value={status.flowCount.toLocaleString()}
            label="Deleted flows"
          />
        )}
      </div>

      {isCleaning && progress && (
        <div className="flex flex-column gap-1">
          <span
            className="text-xs"
            style={HomeFormat.MUTED}
          >
            {stageOf(progress)}
          </span>
          <ProgressBar
            value={AiFormat.percentOf(progress.done, progress.total)}
            mode={progress.total > 0 ? "determinate" : "indeterminate"}
            showValue={false}
            style={{ height: 6 }}
            aria-label="Cleaned up so far"
          />
        </div>
      )}

      <div className="flex align-items-center justify-content-between flex-wrap gap-2">
        <span
          className="text-sm"
          style={HomeFormat.MUTED}
        >
          Deleting hides at once. This gives the disk back, and the app keeps working meanwhile.
        </span>

        <Button
          type="button"
          label={isCleaning ? "Cleaning up..." : "Clean up"}
          icon="pi pi-trash"
          size="small"
          severity="secondary"
          outlined
          className="ml-auto"
          loading={isCleaning}
          disabled={isCleaning}
          onClick={start}
        />
      </div>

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
