import { useEffect, useState } from "react";

import { ElectronApiService } from "@/shared/services/electron-api-service";
import WhatsNewDialogComponent from "@/features/auto-updater/components/WhatsNewDialogComponent";
import type { ReleaseNotes } from "../../../../../electron/shared/types";

/**
 * Opens by itself at the first start of a new version, once, with the notes of every version since
 * they were last shown. With GitHub out of reach it opens nothing, and the next start asks again.
 */
export default function WhatsNewOnStartComponent() {
  const [releases, setReleases] = useState<ReleaseNotes[]>([]);
  const [isOpen, setIsOpen] = useState(false);

  useEffect(() => {
    void ElectronApiService.WhatsNew.getUnshown()
      .then((unshown) => {
        if (unshown.length === 0) return;

        setReleases(unshown);
        setIsOpen(true);
        void ElectronApiService.WhatsNew.markShown();
      })
      .catch(() => undefined);
  }, []);

  return (
    <WhatsNewDialogComponent
      visible={isOpen}
      releases={releases}
      isLoading={false}
      onHide={() => setIsOpen(false)}
    />
  );
}
