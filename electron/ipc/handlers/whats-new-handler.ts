/**
 * What's new IPC Handler
 *
 *  - getNotes: the notes of a range of releases, from GitHub, or the copy kept when it cannot be reached.
 *  - getUnshown: at the first start of a new version, the notes of what came since they were last shown.
 *  - markShown: they have been shown, so nothing opens again until the next version.
 */

import { ipcMain } from "electron";
import { IPC_CHANNELS } from "../../shared/channels.js";
import type { ReleaseNotes } from "../../shared/types.js";
import {
  getReleaseNotes,
  getUnshownReleaseNotes,
  markReleaseNotesShown,
} from "../services/whats-new-service.js";

export function registerWhatsNewHandler(): void {
  ipcMain.handle(
    IPC_CHANNELS.WHATS_NEW_GET_NOTES,
    (_event, fromVersion: string | null, toVersion: string): Promise<ReleaseNotes[] | null> =>
      getReleaseNotes(fromVersion, toVersion),
  );

  ipcMain.handle(IPC_CHANNELS.WHATS_NEW_GET_UNSHOWN, (): Promise<ReleaseNotes[]> => getUnshownReleaseNotes());

  ipcMain.handle(IPC_CHANNELS.WHATS_NEW_MARK_SHOWN, (): Promise<void> => markReleaseNotesShown());
}
