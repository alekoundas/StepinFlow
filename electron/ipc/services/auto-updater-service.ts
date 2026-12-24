import { readFileSync } from "fs";
import path from "path";
import { app, BrowserWindow } from "electron";
import log from "electron-log";
import pkg from "electron-updater";
import { IS_DEVELOPING } from "../../app-paths.js";
import { installOnLinux, PASSWORD_DIALOG_CLOSED } from "../../linux-install.js";
import { relaunchOnLinux } from "../../linux-relaunch.js";
import { IPC_CHANNELS } from "../../shared/channels.js";
import { AutoUpdaterStateEnum, type AutoUpdaterStatus } from "../../shared/types.js";

const { autoUpdater } = pkg;

const CHECK_EVERY_MS = 4 * 60 * 60 * 1000;

// Checking again from these would announce the same update and start its progress over.
const STATES_WITH_AN_UPDATE: AutoUpdaterStateEnum[] = [
  AutoUpdaterStateEnum.DOWNLOADING,
  AutoUpdaterStateEnum.READY,
  AutoUpdaterStateEnum.INSTALLING,
  AutoUpdaterStateEnum.INSTALL_FAILED,
];

let status: AutoUpdaterStatus = {
  state: AutoUpdaterStateEnum.NOT_CHECKED,
  currentVersion: app.getVersion(),
  isAskedCheck: false,
  lastCheckedAt: "",
  version: "",
  transferredBytes: 0,
  totalBytes: 0,
  installerOutput: "",
  logPath: "",
};

// Started from source there is no installer to update, and Electron's own version would show.
if (IS_DEVELOPING) status = { ...status, state: AutoUpdaterStateEnum.UNAVAILABLE, currentVersion: "dev" };

let stateBeforeCheck = status.state;
let downloadedFile = "";
let isRestartAsked = false;

export function getAutoUpdaterStatus(): AutoUpdaterStatus {
  return status;
}

// Every few hours as well as at start, since the app is left open all day for a flow.
export function startAutoUpdaterChecks(): void {
  if (IS_DEVELOPING) return;

  autoUpdater.logger = log;
  autoUpdater.disableWebInstaller = true;
  // On Linux installUpdate does it.
  autoUpdater.autoInstallOnAppQuit = process.platform !== "linux";

  autoUpdater.on("update-not-available", () =>
    change({ ...status, state: AutoUpdaterStateEnum.UP_TO_DATE, lastCheckedAt: new Date().toISOString() }),
  );
  autoUpdater.on("update-available", (info) =>
    change({
      ...status,
      state: AutoUpdaterStateEnum.DOWNLOADING,
      lastCheckedAt: new Date().toISOString(),
      version: info.version,
      transferredBytes: 0,
      totalBytes: 0,
    }),
  );
  autoUpdater.on("download-progress", (progress) =>
    change({ ...status, transferredBytes: progress.transferred, totalBytes: progress.total }),
  );
  autoUpdater.on("update-downloaded", (info) => {
    downloadedFile = info.downloadedFile;
    change({ ...status, state: AutoUpdaterStateEnum.READY, version: info.version });
  });
  autoUpdater.on("error", onAutoUpdaterError);

  check(false);
  setInterval(() => check(false), CHECK_EVERY_MS);
}

export function checkForNewVersion(): void {
  check(true);
}

export function restartToInstall(): void {
  if (status.state !== AutoUpdaterStateEnum.READY) return;

  // Quitting installs it.
  if (process.platform === "linux") {
    isRestartAsked = true;
    app.quit();
    return;
  }

  // Silent, and the installer opens the app again when it is done.
  autoUpdater.quitAndInstall(true, true);
}

// Only Linux's has to be in before StepinFlow quits. Elsewhere the installer starts as it leaves.
export function hasUpdateToInstall(): boolean {
  return process.platform === "linux" && status.state === AutoUpdaterStateEnum.READY;
}

// In place of electron-updater's own install, which holds this whole process still until it is done.
// False when it failed, so StepinFlow stays open and the window says so.
export async function installUpdate(): Promise<boolean> {
  change({ ...status, state: AutoUpdaterStateEnum.INSTALLING });

  const logPath = path.join(path.dirname(log.transports.file.getFile().path), "install.log");
  const exitCode = await installOnLinux(downloadedFile, logPath);
  log.info(`[ELECTRON] The update's installer exited with code ${exitCode}`);

  if (exitCode !== 0 && exitCode !== PASSWORD_DIALOG_CLOSED) {
    // Without the progress, which apt-get draws over one line again and again.
    const output = readFileSync(logPath, "utf8").replace(/.*\r(?!\n)/g, "").trim();
    const installerOutput = output.split("\n").slice(-10).join("\n");
    change({ ...status, state: AutoUpdaterStateEnum.INSTALL_FAILED, installerOutput, logPath });
    return false;
  }

  if (isRestartAsked) relaunchOnLinux(process.argv.slice(1));
  return true;
}

function check(isAsked: boolean): void {
  if (status.state === AutoUpdaterStateEnum.UNAVAILABLE) return;
  if (STATES_WITH_AN_UPDATE.includes(status.state)) return;

  if (status.state === AutoUpdaterStateEnum.CHECKING) {
    if (isAsked) change({ ...status, isAskedCheck: true });
    return;
  }

  stateBeforeCheck = status.state;
  change({ ...status, state: AutoUpdaterStateEnum.CHECKING, isAskedCheck: isAsked });

  // A failed download rejects here too. Its error event is what reports both.
  autoUpdater
    .checkForUpdates()
    .then((result) => result?.downloadPromise)
    .catch(() => {});
}

function onAutoUpdaterError(): void {
  // A check nobody asked for fails whenever the machine is offline, which is not worth interrupting for.
  if (status.state === AutoUpdaterStateEnum.CHECKING && !status.isAskedCheck) {
    change({ ...status, state: stateBeforeCheck });
    return;
  }

  change({ ...status, state: AutoUpdaterStateEnum.FAILED, logPath: log.transports.file.getFile().path });
}

function change(next: AutoUpdaterStatus): void {
  status = next;

  BrowserWindow.getAllWindows().forEach((window) => {
    if (!window.isDestroyed()) window.webContents.send(IPC_CHANNELS.AUTO_UPDATER_STATUS_CHANGED, status);
  });
}
