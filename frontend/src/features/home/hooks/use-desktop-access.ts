import { useEffect, useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { BroadcastTypeEnum } from "../../../../../electron/shared/types";

import { ElectronApiService } from "@/shared/services/electron-api-service";
import { BackendApiService } from "@/shared/services/backend-api-service";
import type { DesktopAccessStatusDto } from "@/shared/models/desktop-access/desktop-access-status-dto";

const desktopAccessKeys = {
  status: ["desktop-access"] as const,
} as const;

/**
 * Whether StepinFlow may see the screen and press keys. The backend requests access and hears when
 * the desktop ends it, so the card reads the status when it opens and takes each broadcast after.
 */
export function useDesktopAccess() {
  const queryClient = useQueryClient();
  const [error, setError] = useState<string | null>(null);

  const { data: status } = useQuery({
    queryKey: desktopAccessKeys.status,
    queryFn: () => BackendApiService.DesktopAccess.getStatus(),
    staleTime: 0,
  });

  useEffect(() => {
    const unsubscribe = ElectronApiService.BackendApi.onBroadcast((message) => {
      if (message.type !== BroadcastTypeEnum.DESKTOP_ACCESS_STATUS_CHANGE) return;

      queryClient.setQueryData(desktopAccessKeys.status, message.payload as DesktopAccessStatusDto);
    });

    return () => {
      unsubscribe?.();
    };
  }, [queryClient]);

  const request = async () => {
    setError(null);

    try {
      await BackendApiService.DesktopAccess.request();
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : "Access could not be requested.");
    }
  };

  return { status, error, request };
}
