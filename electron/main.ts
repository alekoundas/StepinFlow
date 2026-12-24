import { app, BrowserWindow, Menu } from "electron";
import type { ChildProcess } from "child_process";
// import { app, session } from 'electron';
// import installExtension, {
//   REACT_DEVELOPER_TOOLS,
// } from "electron-devtools-installer";

import { registerElectronProcessHandler } from "./ipc/handlers/electron-process-handler.js";
import { registerImageEditorHandler } from "./ipc/handlers/image-editor-handler.js";
import { registerBackendRequestHandler } from "./ipc/handlers/backend-request-handler.js";
import { registerBroadcastHandler } from "./ipc/handlers/backend-broadcast-handler.js";

import { BackendService, shouldSpawnBackend } from "./ipc/services/backend-service.js";
import { getBackendStatus, setBackendStopping } from "./ipc/services/backend-status-service.js";
import { registerOverlayCaptureHandler } from "./ipc/handlers/overlay-capture-handler.js";
import { registerRecordingBarHandler } from "./ipc/handlers/recording-bar-handler.js";
import { registerRecordingGestureHandler } from "./ipc/handlers/recording-gesture-handler.js";
import { registerFilesHandler } from "./ipc/handlers/files-handler.js";
import { registerAutoUpdaterHandler } from "./ipc/handlers/auto-updater-handler.js";
import { registerWhatsNewHandler } from "./ipc/handlers/whats-new-handler.js";
import { hasUpdateToInstall, installUpdate, startAutoUpdaterChecks } from "./ipc/services/auto-updater-service.js";
import { BackendStateEnum } from "./shared/types.js";
import { IS_DEVELOPING, loadPage, PRELOAD_PATH } from "./app-paths.js";
import { relaunchOnLinux } from "./linux-relaunch.js";

let mainWindow: BrowserWindow | null = null;

// The one this process started, until it has left. Null when the backend is the one in Visual Studio.
let backendProcess: ChildProcess | null = null;

function createWindow() {
  mainWindow = new BrowserWindow({
    width: 1200,
    height: 800,
    // Chromium's canvas under the theme's color-scheme, which is the colour behind every page.
    // Electron's default is white, and this shows before the page has painted anything.
    backgroundColor: "#121212",
    webPreferences: {
      preload: PRELOAD_PATH,
      nodeIntegration: false,
      contextIsolation: true,
      sandbox: true,
    },
  });

  loadPage(mainWindow);
  if (IS_DEVELOPING) mainWindow.webContents.openDevTools();

  // The window stays, saying so, while the backend stops and an update installs. macOS closes it and
  // keeps the app open.
  mainWindow.on("close", (event) => {
    if (!hasWorkBeforeQuit() || process.platform === "darwin") return;

    event.preventDefault();
    app.quit();
  });

  mainWindow.on("closed", () => {
    mainWindow = null;
  });
}

function showMainWindow() {
  // macOS keeps the app open after its window closes.
  if (!mainWindow) {
    createWindow();
    return;
  }

  if (mainWindow.isMinimized()) mainWindow.restore();
  mainWindow.focus();
}

function startBackend(): void {
  const started = BackendService().spawnDotNetProcess();
  const forget = () => {
    backendProcess = null;
  };

  backendProcess = started;
  started.once("exit", forget);
  started.once("error", forget);
}

function hasWorkBeforeQuit(): boolean {
  return backendProcess !== null || hasUpdateToInstall();
}

async function finishAndQuit(): Promise<void> {
  // It stops an execution still going and writes its history before it leaves.
  if (backendProcess) {
    setBackendStopping();
    await BackendService().stopDotNetProcess(backendProcess);
    backendProcess = null;
  }

  // After the backend, whose files it replaces too.
  if (hasUpdateToInstall()) {
    const canQuit = await installUpdate();
    if (!canQuit) return;
  }

  app.quit();
}

async function startApp() {
  if (IS_DEVELOPING) {
    // try {
    //   await installExtension(REACT_DEVELOPER_TOOLS, {
    //     loadExtensionOptions: { allowFileAccess: true },
    //   });
    //   console.log("React DevTools installed");
    // } catch (err) {
    //   console.error("Failed to install React DevTools", err);
    // }
  }

  // Before the window, since the page asks for the backend's status and the auto-updater's as it loads.
  registerElectronProcessHandler();
  registerAutoUpdaterHandler();
  registerWhatsNewHandler();
  startAutoUpdaterChecks();

  // macOS keeps it: Cmd+C and Cmd+V reach a text box only through its Edit menu.
  if (process.platform !== "darwin") Menu.setApplicationMenu(null); //Remove application window menu bar.

  createWindow();

  if (shouldSpawnBackend()) startBackend();

  // ======== Register IPC handlers ==========
  // One failure here used to leave every later handler unregistered while the window was
  // already open, which surfaces as "No handler registered for ..." on the first click.
  try {
    const request = await registerBackendRequestHandler(mainWindow);
    await registerBroadcastHandler(mainWindow);
    await registerOverlayCaptureHandler(mainWindow, request.invokeBackend);
    await registerImageEditorHandler(mainWindow);
    registerRecordingBarHandler(mainWindow);
    registerRecordingGestureHandler(mainWindow);
    registerFilesHandler(mainWindow);
  } catch (err) {
    console.error("[Main]: Failed to register IPC handlers:", err);
  }

  app.on("activate", () => {
    if (BrowserWindow.getAllWindows().length === 0) {
      createWindow();
    }
  });
}

// Native on Wayland, Electron cannot place the overlay, keep a window on top, show one without the
// focus or read the cursor, so on Linux StepinFlow runs under XWayland. npm run dev passes the flag,
// and a start on anything else starts again with it: before the lock below, which the new one takes.
// Chromium picks the platform before this runs, too early for appendSwitch, and writes its pick onto
// the command line, so the switch's value counts, not its presence.
const needsXWayland = process.platform === "linux" && app.commandLine.getSwitchValue("ozone-platform") !== "x11";

// A second launch leaves before it opens a window or starts a backend, and the open copy comes forward.
if (needsXWayland) {
  relaunchOnLinux([...process.argv.slice(1), "--ozone-platform=x11"]);
  app.exit(0);
} else if (!app.requestSingleInstanceLock()) {
  app.quit();
} else {
  app.on("second-instance", showMainWindow);
  app.whenReady().then(startApp);
}

// Held until the backend has left and a waiting update is installed, and then asked for again.
app.on("before-quit", (event) => {
  if (!hasWorkBeforeQuit()) return;

  event.preventDefault();
  if (getBackendStatus().state !== BackendStateEnum.STOPPING) void finishAndQuit();
});

app.on("window-all-closed", () => {
  if (process.platform !== "darwin") {
    app.quit();
  }
});
