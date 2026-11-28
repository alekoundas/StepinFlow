import { useEffect, useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { BroadcastTypeEnum } from "../../../../../electron/shared/types";

import { ElectronApiService } from "@/shared/services/electron-api-service";
import { BackendApiService } from "@/shared/services/backend-api-service";
import { CleanupStageEnum } from "@/shared/enums/backend/cleanup-stage-enum";
import type { CleanupProgressDto } from "@/shared/models/cleanup/cleanup-progress-dto";

const cleanupKeys = {
  status: ["cleanup"] as const,
} as const;

/**
 * What the deletes left, and the cleanup that takes it. The backend owns the cleanup and it goes on
 * with Home closed, so the card reads how far it is from the status when it opens and from the
 * broadcasts after, and asks again once it is done.
 */
export function useCleanup() {
  const queryClient = useQueryClient();
  const [progress, setProgress] = useState<CleanupProgressDto | null>(null);
  const [error, setError] = useState<string | null>(null);

  const { data: status } = useQuery({
    queryKey: cleanupKeys.status,
    queryFn: () => BackendApiService.Cleanup.getStatus(),
    // Asked each time Home opens: what it counts is deleted on other pages.
    staleTime: 0,
  });

  useEffect(() => {
    const unsubscribe = ElectronApiService.BackendApi.onBroadcast((message) => {
      if (message.type !== BroadcastTypeEnum.CLEANUP_PROGRESS) return;

      const event = message.payload as CleanupProgressDto;
      setProgress(event);

      if (!event.isDone) return;

      if (event.error) setError(event.error);
      queryClient.invalidateQueries({ queryKey: cleanupKeys.status });
    });

    return () => {
      unsubscribe?.();
    };
  }, [queryClient]);

  const start = async () => {
    setError(null);

    try {
      await BackendApiService.Cleanup.start();
    } catch (startError) {
      setError(startError instanceof Error ? startError.message : "The cleanup could not be started.");
      return;
    }

    // Until its first broadcast, which may have come already.
    setProgress((previous) => {
      if (previous && !previous.isDone) return previous;

      return { stage: CleanupStageEnum.EXECUTIONS, done: 0, total: 0, isDone: false, error: "" };
    });
  };

  const current = progress ?? status?.progress ?? null;
  const isCleaning = !!current && !current.isDone;

  return { status, progress: current, isCleaning, error, start };
}
