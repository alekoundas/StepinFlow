import { useQuery } from "@tanstack/react-query";

import { ElectronApiService } from "@/shared/services/electron-api-service";

/**
 * The notes of the releases after fromVersion up to toVersion, newest first, or toVersion's alone.
 * Read again each time it is enabled, so an edit on GitHub shows the next time they are opened.
 */
export function useReleaseNotes(fromVersion: string | null, toVersion: string, isEnabled: boolean) {
  return useQuery({
    queryKey: ["release-notes", fromVersion, toVersion],
    queryFn: () => ElectronApiService.WhatsNew.getNotes(fromVersion, toVersion),
    enabled: isEnabled,
    staleTime: 0,
    retry: false,
  });
}
