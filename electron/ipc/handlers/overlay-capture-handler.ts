import { BrowserWindow, ipcMain, Rectangle, screen } from "electron";
import { IPC_CHANNELS } from "../../shared/channels.js";
import { InvokeBackend } from "./backend-request-handler.js";
import {
  InputCaptureEnum,
  OverlayCaptureResult,
  ScreenshotMonitorResponseDto,
  SignalReadyResponse,
} from "../../shared/types.js";
import { IS_DEVELOPING, loadPage, PRELOAD_PATH } from "../../app-paths.js";

// Make sure user cant open second window.
let isWindowOpen = false;

interface MonitorEntry {
  screenshotMonitorResponse: ScreenshotMonitorResponseDto; // physical bounds + screenshot bytes
  dipBounds: Rectangle; // its Electron display's bounds, which is what BrowserWindow wants
  electronWindow: BrowserWindow | null; // Electron ovelay window
}

export async function registerOverlayCaptureHandler(
  mainWindow: BrowserWindow | null,
  invokeBackend: InvokeBackend,
): Promise<void> {
  ipcMain.handle(
    IPC_CHANNELS.OVERLAY_OPEN_CAPTURE_WINDOW,
    async (
      _event,
      parentSearchAreaBounds: Rectangle | null,
      parentAreaName: string | null,
      withImage: boolean,
    ): Promise<OverlayCaptureResult | null> => {
      if (isWindowOpen) {
        console.warn("[OverlayHandler]: Overlay already open");
        return null;
      }
      isWindowOpen = true;
      let monitorEntries: MonitorEntry[] = [];

      try {
        // 1. Get screenshots from .Net (physical bounds + physical px screenshots, PNG). A template
        //    is cut from these, so it shows the screen as it was before any overlay window existed.
        const responses = await getScreenshot(invokeBackend);
        if (!responses || responses.length === 0) {
          console.error("[OverlayHandler]: Cant get the screenshot!");
          return null;
        }

        // 2. Pair each monitor with its Electron display, which places its window.
        monitorEntries = toMonitorEntries(responses);
        if (monitorEntries.length === 0) return null;

        // 3. Create new window per monitor.
        for (const monitorEntry of monitorEntries) {
          const newWindow = createElectronWindow(monitorEntry.dipBounds);
          monitorEntry.electronWindow = newWindow;
        }

        // 4. Ask .Net to start broadcasting mouse click and drag.
        //    Every event the overlay reacts to arrives this way, Escape included, so failing
        //    here and carrying on leaves a fullscreen window the user cannot get out of.
        const started = await invokeBackend("System.startInputCapture", InputCaptureEnum.OVERLAY);
        if (!started?.isSuccess) {
          console.error(
            "[OverlayHandler]: Could not start the input capture:",
            started?.errorMessage,
          );
          closeWindows(monitorEntries);
          return null;
        }

        // 5. Register per-window ready signal handler BEFORE loading pages
        registerSignalReadyHandlers(
          monitorEntries,
          parentSearchAreaBounds ?? null,
          parentAreaName ?? null,
        );

        // 6. Navigate to overlay page on every window.
        await Promise.all(
          monitorEntries.map((x) => {
            if (!x.electronWindow) return; // will never happen

            loadPage(x.electronWindow, "/overlay-capture");
            if (IS_DEVELOPING) x.electronWindow.webContents.openDevTools();
          }),
        );

        // 7. Wait for result (any window can send it — first one wins)
        return await registerSignalCloseHandler(monitorEntries, invokeBackend, withImage);
      } catch (err) {
        // Without this an exception after step 3 leaves fullscreen always-on-top windows with
        // no close handler attached, which is unrecoverable for the user.
        console.error("[OverlayHandler]: Failed to open overlay:", err);
        ipcMain.removeHandler(IPC_CHANNELS.OVERLAY_SIGNAL_READY);
        await invokeBackend("System.stopInputCapture", InputCaptureEnum.OVERLAY);
        closeWindows(monitorEntries);
        return null;
      } finally {
        isWindowOpen = false;
      }
    },
  );
}

//=====================================================================
// Call .Net to get the screenshot byte[]
//=====================================================================
async function getScreenshot(
  invokeBackend: InvokeBackend,
): Promise<ScreenshotMonitorResponseDto[]> {
  try {
    const result = await invokeBackend("System.captureForOverlay", null);

    return (
      (result as { success: boolean; data: ScreenshotMonitorResponseDto[] })
        .data ?? []
    );
  } catch (err) {
    console.error("[OverlayHandler] Screenshot failed:", err);
    return [];
  }
}

//=====================================================================
// Create and open window
//=====================================================================
function createElectronWindow(dipBounds: Rectangle): BrowserWindow {
  // Create window
  const newWindow = new BrowserWindow({
    x: dipBounds.x,
    y: dipBounds.y,
    width: dipBounds.width,
    height: dipBounds.height,
    fullscreen: true,
    frame: false,
    transparent: true,
    alwaysOnTop: true,
    skipTaskbar: true,
    resizable: false,
    movable: false,
    focusable: false,
    hasShadow: false,
    backgroundColor: "#00000000",
    webPreferences: {
      preload: PRELOAD_PATH,
      nodeIntegration: false,
      contextIsolation: true,
      sandbox: true,
    },
  });

  newWindow.setVisibleOnAllWorkspaces(true, { visibleOnFullScreen: true });
  newWindow.setAlwaysOnTop(true, "screen-saver"); // highest possible level
  newWindow.setIgnoreMouseEvents(false);

  return newWindow;
}

//=====================================================================
// Listen for signals from react.
// 'SignalReady' => page loaded and return image from .Net
// 'SignalCloseWindow' => operation completed - return user selection to main electron window
//=====================================================================
function closeWindows(monitorEntries: MonitorEntry[]): void {
  for (const entry of monitorEntries) {
    if (entry.electronWindow && !entry.electronWindow.isDestroyed())
      entry.electronWindow.destroy();
  }
}

function registerSignalReadyHandlers(
  monitorEntries: MonitorEntry[],
  parentSearchAreaBounds: Rectangle | null,
  parentAreaName: string | null,
): void {
  // Clear any handler left behind by a session that ended abnormally: ipcMain.handle throws on
  // a duplicate, and that throw would happen after the windows are already on screen.
  ipcMain.removeHandler(IPC_CHANNELS.OVERLAY_SIGNAL_READY);

  ipcMain.handle(
    IPC_CHANNELS.OVERLAY_SIGNAL_READY,
    async (event): Promise<SignalReadyResponse | null> => {
      // Find which window sent this
      const senderId = event.sender.id;
      const monitorEntry = monitorEntries.find(
        (x) => x.electronWindow?.webContents.id === senderId,
      );

      if (monitorEntry) {
        const monitor = monitorEntry.screenshotMonitorResponse;

        return {
          screenshot: monitor.screenshot,
          physicalBounds: { x: monitor.x, y: monitor.y, width: monitor.width, height: monitor.height },
          logicalWidth: monitorEntry.dipBounds.width,
          logicalHeight: monitorEntry.dipBounds.height,
          // Physical absolute, so every monitor's overlay gets the same rect and clips it itself.
          parentSearchAreaBounds,
          parentAreaName,
        };
      }
      return null;
    },
  );
}

function registerSignalCloseHandler(
  monitorEntries: MonitorEntry[],
  invokeBackend: InvokeBackend,
  withImage: boolean,
): Promise<OverlayCaptureResult | null> {
  return new Promise<OverlayCaptureResult | null>((resolve) => {
    const electronWindows = monitorEntries
      .map((x) => x.electronWindow)
      .filter((x) => x !== null);

    // Runs once. Closing the windows fires their own "closed" listeners, which call back in here.
    let isCleanedUp = false;

    // Whoever gets here first decides the answer, and it is decided before any awaiting starts.
    // Closing the windows is the last thing a confirm does, so their "closed" events arrive after
    // a result already exists - and a window closing only means "cancelled" when nothing was sent.
    let isSettled = false;

    // Resolves only after the capture has stopped, so a late stop cannot end the one of an
    // overlay opened again.
    const cleanup = async () => {
      if (isCleanedUp) return;
      isCleanedUp = true;

      ipcMain.removeHandler(IPC_CHANNELS.OVERLAY_SIGNAL_READY); //remove the READY handler if the user cancelled before signalReady fired
      electronWindows.forEach((window) => {
        if (!window.isDestroyed()) window.close();
      });

      try {
        await invokeBackend("System.stopInputCapture", InputCaptureEnum.OVERLAY);
      } catch (err) {
        console.error("[OverlayHandler]: Could not stop the input capture:", err);
      }
    };

    const settle = (rect: Rectangle | null): void => {
      if (isSettled) return;
      isSettled = true;

      // The listener never fires on the cancelled paths, and a leftover one would answer for the
      // next overlay as well as this one.
      ipcMain.removeListener(
        IPC_CHANNELS.OVERLAY_SIGNAL_CLOSE_WINDOW,
        onSignalClose,
      );

      void cleanup()
        .then(() => cutSelection(rect, withImage, monitorEntries, invokeBackend))
        .then(resolve);
    };

    const onSignalClose = (_event: unknown, rect: Rectangle | null): void =>
      settle(rect);

    ipcMain.once(IPC_CHANNELS.OVERLAY_SIGNAL_CLOSE_WINDOW, onSignalClose);

    // If user force-closes the overlay window (e.g. Alt+F4)
    electronWindows.forEach((win) => {
      win.once("closed", () => settle(null));
    });
  });
}

// The template is cut from the screenshots the overlay showed, not grabbed from the screen now:
// Windows can still be fading the overlay out, and a fresh grab catches its border. Only the
// monitors the selection lies on are sent back.
async function cutSelection(
  rect: Rectangle | null,
  withImage: boolean,
  monitorEntries: MonitorEntry[],
  invokeBackend: InvokeBackend,
): Promise<OverlayCaptureResult | null> {
  if (!rect) return null;
  if (!withImage) return { rect, image: null };

  const screenshots = monitorEntries
    .map((x) => x.screenshotMonitorResponse)
    .filter((x) => overlaps(x, rect));

  try {
    const result = await invokeBackend("System.cropScreenshots", {
      region: rect,
      screenshots,
    });
    if (result?.isSuccess) return { rect, image: result.data };

    console.error("[OverlayHandler]: Could not cut the selection:", result?.errorMessage);
  } catch (err) {
    console.error("[OverlayHandler]: Could not cut the selection:", err);
  }

  return { rect, image: null };
}

function overlaps(monitor: ScreenshotMonitorResponseDto, rect: Rectangle): boolean {
  return (
    rect.x < monitor.x + monitor.width &&
    monitor.x < rect.x + rect.width &&
    rect.y < monitor.y + monitor.height &&
    monitor.y < rect.y + rect.height
  );
}

//=====================================================================
// Monitor Matching
// The backend's bounds are physical pixels. Electron's are its own, and under XWayland they depend
// on how the desktop scales it, so no conversion between the two holds everywhere. The two lists
// pair by place instead, left to right then top to bottom, and the overlay page converts by each
// monitor's two rectangles. The backend lists a cloned monitor once per screen, so equal
// rectangles count once.
//=====================================================================

function toMonitorEntries(
  responses: ScreenshotMonitorResponseDto[],
): MonitorEntry[] {
  const monitors = responses
    .filter((x, index) => responses.findIndex((y) => isSameRectangle(x, y)) === index)
    .sort(byPlace);
  const displays = screen.getAllDisplays().map((x) => x.bounds).sort(byPlace);

  if (monitors.length !== displays.length) {
    console.error(
      `[OverlayHandler]: ${monitors.length} monitors from .Net but ${displays.length} displays here`,
    );
    return [];
  }

  return monitors.map((monitor, index) => ({
    screenshotMonitorResponse: monitor,
    dipBounds: displays[index],
    electronWindow: null,
  }));
}

function byPlace(a: Rectangle, b: Rectangle): number {
  return a.x - b.x || a.y - b.y;
}

function isSameRectangle(a: Rectangle, b: Rectangle): boolean {
  return a.x === b.x && a.y === b.y && a.width === b.width && a.height === b.height;
}
