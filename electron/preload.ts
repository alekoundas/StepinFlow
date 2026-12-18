// Types come from the shared contract via import() type expressions rather than import
// statements. An import statement would make this a module, and tsc would then emit "export {}"
// into the output, which a sandboxed CommonJS preload cannot load.
//
// IPC_CHANNELS below is still inlined because it is a runtime value, and a sandboxed preload
// cannot require its own modules. Bundling the preload is what removes that last duplication.
type ElectronApi = import("./shared/electron-api.js").ElectronApi;
type IpcRequestMessage = import("./shared/types.js").IpcRequestMessage;
type IpcBroadcastMessage<T> =
  import("./shared/types.js").IpcBroadcastMessage<T>;
type ResultDto<T> = import("./shared/types.js").ResultDto<T>;
type BackendStatus = import("./shared/types.js").BackendStatus;
type AutoUpdaterStatus = import("./shared/types.js").AutoUpdaterStatus;
type ReleaseNotes = import("./shared/types.js").ReleaseNotes;
type SignalReadyResponse = import("./shared/types.js").SignalReadyResponse;
type OverlayCaptureResult = import("./shared/types.js").OverlayCaptureResult;
type ImageEditorOpenRequest =
  import("./shared/types.js").ImageEditorOpenRequest;
type ImageEditorReadyResponse =
  import("./shared/types.js").ImageEditorReadyResponse;
type ImageEditorResult = import("./shared/types.js").ImageEditorResult;

const { contextBridge, ipcRenderer, webUtils } = require("electron");

const IPC_CHANNELS = {
  // ========== Backend pipe channels =================
  BACKEND_SEND: "BACKEND_SEND",
  BACKEND_RECEIVE: "BACKEND_RECEIVE",
  BACKEND_BROADCAST: "BACKEND_BROADCAST",
  BACKEND_STATUS_GET: "BACKEND_STATUS_GET",
  BACKEND_STATUS_CHANGED: "BACKEND_STATUS_CHANGED",

  // ========== Electron process channels ==========
  ELECTRON_PROCESS_GET_ID: "ELECTRON_PROCESS_GET_ID",
  ELECTRON_PROCESS_RELAUNCH: "ELECTRON_PROCESS_RELAUNCH",

  // ========== Auto-updater channels ==========
  AUTO_UPDATER_STATUS_GET: "AUTO_UPDATER_STATUS_GET",
  AUTO_UPDATER_STATUS_CHANGED: "AUTO_UPDATER_STATUS_CHANGED",
  AUTO_UPDATER_CHECK: "AUTO_UPDATER_CHECK",
  AUTO_UPDATER_RESTART: "AUTO_UPDATER_RESTART",

  // ========== What's new channels ==========
  WHATS_NEW_GET_NOTES: "WHATS_NEW_GET_NOTES",
  WHATS_NEW_GET_UNSHOWN: "WHATS_NEW_GET_UNSHOWN",
  WHATS_NEW_MARK_SHOWN: "WHATS_NEW_MARK_SHOWN",

  // ========== Overlay (Search-area)  channels ==========
  OVERLAY_OPEN_CAPTURE_WINDOW: "OVERLAY_OPEN_CAPTURE_WINDOW",
  OVERLAY_OPEN_PREVIEW_WINDOW: "OVERLAY_OPEN_PREVIEW_WINDOW",
  OVERLAY_SIGNAL_READY: "OVERLAY_SIGNAL_READY",
  OVERLAY_SIGNAL_CLOSE_WINDOW: "OVERLAY_SIGNAL_CLOSE_WINDOW",

  // ========== Image editor channels ==========
  EDITOR_OPEN_WINDOW: "EDITOR_OPEN_WINDOW",
  EDITOR_SIGNAL_READY: "EDITOR_SIGNAL_READY",
  EDITOR_SIGNAL_CLOSE_WINDOW: "EDITOR_SIGNAL_CLOSE_WINDOW",

  // ========== Recording bar channels ==========
  RECORDING_BAR_OPEN_WINDOW: "RECORDING_BAR_OPEN_WINDOW",
  RECORDING_BAR_CLOSE_WINDOW: "RECORDING_BAR_CLOSE_WINDOW",
  RECORDING_BAR_RESIZE_WINDOW: "RECORDING_BAR_RESIZE_WINDOW",

  // ========== Recording gesture channels ==========
  RECORDING_GESTURE_OPEN_WINDOW: "RECORDING_GESTURE_OPEN_WINDOW",
  RECORDING_GESTURE_CLOSE_WINDOW: "RECORDING_GESTURE_CLOSE_WINDOW",
  RECORDING_GESTURE_RESIZE_WINDOW: "RECORDING_GESTURE_RESIZE_WINDOW",

  // ========== Files channels ==========
  FILES_CHOOSE_FOLDER: "FILES_CHOOSE_FOLDER",
  FILES_CHOOSE_SCRIPT: "FILES_CHOOSE_SCRIPT",
  FILES_SHOW_IN_FOLDER: "FILES_SHOW_IN_FOLDER",
} as const;

// Typed against the contract so the renderer and this file cannot drift.
const api: ElectronApi = {
  backendApi: {
    // Send message to backend → returns Promise with response
    invoke: <T = unknown>(msg: IpcRequestMessage): Promise<ResultDto<T>> =>
      ipcRenderer.invoke(IPC_CHANNELS.BACKEND_SEND, msg) as Promise<
        ResultDto<T>
      >,

    // Listen for messages coming FROM backend. Returns unsubscribe function
    onBroadcast: <T = unknown>(
      callback: (msg: IpcBroadcastMessage<T>) => void,
    ): (() => void) => {
      const listener = (_: any, msg: any) => {
        callback(msg);
      };

      ipcRenderer.on(IPC_CHANNELS.BACKEND_BROADCAST, listener);

      return () => {
        ipcRenderer.removeListener(IPC_CHANNELS.BACKEND_BROADCAST, listener);
      };
    },

    getStatus: (): Promise<BackendStatus> =>
      ipcRenderer.invoke(IPC_CHANNELS.BACKEND_STATUS_GET),

    onStatusChange: (callback: (status: BackendStatus) => void): (() => void) => {
      const listener = (_: any, status: BackendStatus) => {
        callback(status);
      };

      ipcRenderer.on(IPC_CHANNELS.BACKEND_STATUS_CHANGED, listener);

      return () => {
        ipcRenderer.removeListener(IPC_CHANNELS.BACKEND_STATUS_CHANGED, listener);
      };
    },
  },

  // A sandboxed preload's process still has the platform.
  platform: process.platform as ElectronApi["platform"],

  electronProcess: {
    getId: (): Promise<number> =>
      ipcRenderer.invoke(IPC_CHANNELS.ELECTRON_PROCESS_GET_ID),
    relaunch: (): Promise<void> =>
      ipcRenderer.invoke(IPC_CHANNELS.ELECTRON_PROCESS_RELAUNCH),
  },

  autoUpdater: {
    getStatus: (): Promise<AutoUpdaterStatus> =>
      ipcRenderer.invoke(IPC_CHANNELS.AUTO_UPDATER_STATUS_GET),

    onStatusChange: (callback: (status: AutoUpdaterStatus) => void): (() => void) => {
      const listener = (_: any, status: AutoUpdaterStatus) => {
        callback(status);
      };

      ipcRenderer.on(IPC_CHANNELS.AUTO_UPDATER_STATUS_CHANGED, listener);

      return () => {
        ipcRenderer.removeListener(IPC_CHANNELS.AUTO_UPDATER_STATUS_CHANGED, listener);
      };
    },

    check: (): Promise<void> => ipcRenderer.invoke(IPC_CHANNELS.AUTO_UPDATER_CHECK),
    restart: (): Promise<void> => ipcRenderer.invoke(IPC_CHANNELS.AUTO_UPDATER_RESTART),
  },

  whatsNew: {
    getNotes: (fromVersion: string | null, toVersion: string): Promise<ReleaseNotes[] | null> =>
      ipcRenderer.invoke(IPC_CHANNELS.WHATS_NEW_GET_NOTES, fromVersion, toVersion),
    getUnshown: (): Promise<ReleaseNotes[]> => ipcRenderer.invoke(IPC_CHANNELS.WHATS_NEW_GET_UNSHOWN),
    markShown: (): Promise<void> => ipcRenderer.invoke(IPC_CHANNELS.WHATS_NEW_MARK_SHOWN),
  },

  overlay: {
    openCaptureWindow: (
      parentSearchAreaBounds?: Electron.Rectangle | null,
      parentAreaName?: string | null,
      withImage?: boolean,
    ): Promise<OverlayCaptureResult | null> =>
      ipcRenderer.invoke(
        IPC_CHANNELS.OVERLAY_OPEN_CAPTURE_WINDOW,
        parentSearchAreaBounds ?? null,
        parentAreaName ?? null,
        withImage ?? false,
      ),
    openPreviewWindow: (): Promise<null> =>
      ipcRenderer.invoke(IPC_CHANNELS.OVERLAY_OPEN_PREVIEW_WINDOW),
    signalReady: (): Promise<SignalReadyResponse | null> =>
      ipcRenderer.invoke(IPC_CHANNELS.OVERLAY_SIGNAL_READY),
    signalCloseWindow: (rect: Electron.Rectangle | null): void =>
      ipcRenderer.send(IPC_CHANNELS.OVERLAY_SIGNAL_CLOSE_WINDOW, rect),
  },

  // Images are passed as base64 PNG strings (same shape .Net returns for byte[])
  imageEditor: {
    openWindow: (request: ImageEditorOpenRequest): Promise<ImageEditorResult> =>
      ipcRenderer.invoke(IPC_CHANNELS.EDITOR_OPEN_WINDOW, request),
    signalReady: (): Promise<ImageEditorReadyResponse | null> =>
      ipcRenderer.invoke(IPC_CHANNELS.EDITOR_SIGNAL_READY),
    signalCloseWindow: (result: ImageEditorResult): void =>
      ipcRenderer.send(IPC_CHANNELS.EDITOR_SIGNAL_CLOSE_WINDOW, result),
  },

  recordingBar: {
    openWindow: (flowId: number, setupFlowId?: number | null): Promise<void> =>
      ipcRenderer.invoke(IPC_CHANNELS.RECORDING_BAR_OPEN_WINDOW, flowId, setupFlowId ?? null),
    closeWindow: (): Promise<void> =>
      ipcRenderer.invoke(IPC_CHANNELS.RECORDING_BAR_CLOSE_WINDOW),
    resizeWindow: (width: number, height: number): void =>
      ipcRenderer.send(IPC_CHANNELS.RECORDING_BAR_RESIZE_WINDOW, width, height),
  },

  recordingGesture: {
    openWindow: (pressIndex: number, gesture: string): Promise<void> =>
      ipcRenderer.invoke(IPC_CHANNELS.RECORDING_GESTURE_OPEN_WINDOW, pressIndex, gesture),
    closeWindow: (): Promise<void> =>
      ipcRenderer.invoke(IPC_CHANNELS.RECORDING_GESTURE_CLOSE_WINDOW),
    resizeWindow: (height: number): void =>
      ipcRenderer.send(IPC_CHANNELS.RECORDING_GESTURE_RESIZE_WINDOW, height),
  },

  files: {
    chooseFolder: (defaultPath?: string | null): Promise<string | null> =>
      ipcRenderer.invoke(IPC_CHANNELS.FILES_CHOOSE_FOLDER, defaultPath ?? null),
    chooseScript: (defaultPath?: string | null): Promise<string | null> =>
      ipcRenderer.invoke(IPC_CHANNELS.FILES_CHOOSE_SCRIPT, defaultPath ?? null),
    showInFolder: (path: string): Promise<void> =>
      ipcRenderer.invoke(IPC_CHANNELS.FILES_SHOW_IN_FOLDER, path),
    // A dropped File carries no path in the page; only the preload can ask for it.
    pathOf: (file: File): string => webUtils.getPathForFile(file),
  },
};

// Expose only what we want. The renderer's Window augmentation lives in
// frontend/src/shared/services/electron-api.service.ts and points at the same ElectronApi.
contextBridge.exposeInMainWorld("electronApi", api);
