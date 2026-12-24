export interface IpcRequestMessage {
  action: string;
  payload: unknown;
  correlationId?: string;
}

export interface IpcResponseMessage<T> {
  action: string;
  payload: T;
  correlationId: string;
  error?: string;
}

export interface IpcBroadcastMessage<T> {
  type: string;
  payload: T;
}

// What every backend action resolves to. Part of the IPC contract, not a frontend model:
// keeping it here is what stops the preload and the renderer disagreeing about it.
export interface ResultDto<T = unknown> {
  isSuccess: boolean;
  data?: T | null;
  errorMessage?: string;
  errors?: string[];
}

export const BackendStateEnum = {
  STARTING: "STARTING",
  READY: "READY",
  // Asked to, because the app is closing.
  STOPPING: "STOPPING",
  STOPPED: "STOPPED",
} as const;
export type BackendStateEnum =
  (typeof BackendStateEnum)[keyof typeof BackendStateEnum];

export interface BackendStatus {
  state: BackendStateEnum;
  // Whether it had been answering before it stopped.
  hadStarted: boolean;
  // Why it stopped and where the log is. Empty until it has.
  reason: string;
  logPath: string;
}

export const AutoUpdaterStateEnum = {
  // Started from source, so there is no installer to update.
  UNAVAILABLE: "UNAVAILABLE",
  NOT_CHECKED: "NOT_CHECKED",
  CHECKING: "CHECKING",
  UP_TO_DATE: "UP_TO_DATE",
  DOWNLOADING: "DOWNLOADING",
  READY: "READY",
  // Only on Linux, where StepinFlow installs it with the window open and the backend stopped.
  INSTALLING: "INSTALLING",
  INSTALL_FAILED: "INSTALL_FAILED",
  // The check or the download.
  FAILED: "FAILED",
} as const;
export type AutoUpdaterStateEnum =
  (typeof AutoUpdaterStateEnum)[keyof typeof AutoUpdaterStateEnum];

export interface AutoUpdaterStatus {
  state: AutoUpdaterStateEnum;
  currentVersion: string;
  // Whether someone asked for this check, rather than the timer.
  isAskedCheck: boolean;
  // When a check last got an answer, as an ISO date. Empty until one has.
  lastCheckedAt: string;
  // The version found. Empty until one is.
  version: string;
  // Only what has to be fetched, which is less than the installer when just part of it changed.
  // Both are 0 until the first bytes arrive.
  transferredBytes: number;
  totalBytes: number;
  // The end of what the installer said, when an install failed. Empty until one.
  installerOutput: string;
  // Where the reason for a failure is. Empty until one.
  logPath: string;
}

/** One release's notes, as the description of its GitHub release has them. */
export interface ReleaseNotes {
  version: string;
  // Markdown. Empty when the release was published without notes.
  body: string;
  // As an ISO date.
  publishedAt: string;
}

export interface MonitorInfo {
  deviceId: string;
  logicalBounds: Electron.Rectangle;
  physicalBounds: Electron.Rectangle;
  scaleFactor: number;
}
export interface SystemMonitor {
  displays: MonitorInfo[];
  minVirtualX: number;
  minVirtualY: number;
  physicalVirtualWidth: number;
  physicalVirtualHeight: number;
  logicalVirtualWidth: number;
  logicalVirtualHeight: number;
}
// The window's monitor in physical pixels, and its size in the page's own.
export interface SignalReadyResponse {
  screenshot: Uint8Array;
  physicalBounds: Electron.Rectangle;
  logicalWidth: number;
  logicalHeight: number;

  parentSearchAreaBounds: Electron.Rectangle | null;
  parentAreaName: string | null;
}

// The selection in physical pixels. image is the PNG of it as base64, cut from the desktop as it
// was before the overlay opened, and only when asked for.
export interface OverlayCaptureResult {
  rect: Electron.Rectangle;
  image: string | null;
}

// Bounds are physical pixels. The overlay pairs each monitor with an Electron display to place a
// window (overlay-capture-handler.ts).
export interface ScreenshotMonitorResponseDto {
  screenshot: Uint8Array;
  deviceId: string;
  x: number;
  y: number;
  width: number;
  height: number;
  dpi: number;
}

// Image editor. The window is reused for both jobs so picking a click point gets the same
// zoom and pixel grid as editing does.
export const ImageEditorModeEnum = {
  EDIT: "EDIT",
  PICK_POINT: "PICK_POINT",
} as const;
export type ImageEditorModeEnum =
  (typeof ImageEditorModeEnum)[keyof typeof ImageEditorModeEnum];

export interface ImageEditorOpenRequest {
  imageBase64: string;
  mode: ImageEditorModeEnum;
}

export interface ImageEditorReadyResponse {
  imageBase64: string;
  mode: ImageEditorModeEnum;
}

export interface ImageEditorPoint {
  x: number;
  y: number;
}

// EDIT returns the edited PNG, PICK_POINT returns a point in template pixels.
export type ImageEditorResult = string | ImageEditorPoint | null;

export interface RecordedInput {
  type: RecordedInputTypeEnum;

  // Cursor
  physicalX: number;
  physicalY: number;
  cursorButtonType: CursorButtonTypeEnum;

  // Keyboard
  keyCode?: KeyCodeEnum;
  keyChar?: string; // Human readable
  typedCharacter?: string | null; // On KEY_TYPED: what the key-down before it typed, as the layout made it

  // Scroll
  scrollDirection?: CursorScrollDirectionTypeEnum;
  scrollRotation?: number; // Unsigned, in the platform's wheel units
  scrollUnitsPerNotch?: number;

  // Recording session only. Position in the session, which is also the screenshot key, so the
  // live feed can name an image it never carries.
  index: number;
  windowTitle?: string | null;
  hasScreenshot: boolean;

  // Which window a press or a scroll landed on. Null with no main area to sort against.
  window?: RecordedWindowEnum | null;

  createdOn: Date;
}

// Enums

export const BroadcastTypeEnum = {
  OVERLAY_MOUSE_EVENT: "OVERLAY_MOUSE_EVENT",
  POINT_CAPTURE_EVENT: "POINT_CAPTURE_EVENT",
  RECORDING_PROGRESS: "RECORDING_PROGRESS",
  HOTKEY_CAPTURE_EVENT: "HOTKEY_CAPTURE_EVENT",
  EXECUTION_EVENT: "EXECUTION_EVENT",
  AI_MODEL_DOWNLOAD_EVENT: "AI_MODEL_DOWNLOAD_EVENT",
  AI_CHAT_EVENT: "AI_CHAT_EVENT",
  FLOW_GENERATION_PROGRESS: "FLOW_GENERATION_PROGRESS",
  REPOSITORY_CHANGED: "REPOSITORY_CHANGED",
  REPOSITORY_BRANCH_SWITCH: "REPOSITORY_BRANCH_SWITCH",
  CLEANUP_PROGRESS: "CLEANUP_PROGRESS",
  SYSTEM_PERMISSION_CHANGED: "SYSTEM_PERMISSION_CHANGED",
  HEALTH: "HEALTH",
  LOG: "LOG",
} as const;
export type BroadcastTypeEnum =
  (typeof BroadcastTypeEnum)[keyof typeof BroadcastTypeEnum];

export const InputCaptureEnum = {
  OVERLAY: "OVERLAY",
  POINT: "POINT",
  HOTKEY: "HOTKEY",
} as const;
export type InputCaptureEnum =
  (typeof InputCaptureEnum)[keyof typeof InputCaptureEnum];

export const RecordedInputTypeEnum = {
  // Cursor
  BUTTON_UP: "BUTTON_UP",
  BUTTON_DOWN: "BUTTON_DOWN",
  CURSOR_DRAG: "CURSOR_DRAG",
  CURSOR_MOVE: "CURSOR_MOVE",
  CURSOR_SCROLL: "CURSOR_SCROLL",
  // Keyboard
  KEY_UP: "KEY_UP",
  KEY_DOWN: "KEY_DOWN",
  KEY_TYPED: "KEY_TYPED", // What a key-down typed, raised right after it
  // Session: the tester resumed after a pause
  RESUMED: "RESUMED",
} as const;
export type RecordedInputTypeEnum =
  (typeof RecordedInputTypeEnum)[keyof typeof RecordedInputTypeEnum];

export const RecordedWindowEnum = {
  MAIN_AREA: "MAIN_AREA",
  SAME_APPLICATION: "SAME_APPLICATION",
  OTHER: "OTHER",
} as const;
export type RecordedWindowEnum =
  (typeof RecordedWindowEnum)[keyof typeof RecordedWindowEnum];

export const CursorScrollDirectionTypeEnum = {
  UP: "UP",
  DOWN: "DOWN",
  LEFT: "LEFT",
  RIGHT: "RIGHT",
} as const;
export type CursorScrollDirectionTypeEnum =
  (typeof CursorScrollDirectionTypeEnum)[keyof typeof CursorScrollDirectionTypeEnum];

export const CursorButtonTypeEnum = {
  LEFT_BUTTON: "LEFT_BUTTON",
  RIGHT_BUTTON: "RIGHT_BUTTON",
  MIDDLE_BUTTON: "MIDDLE_BUTTON",
} as const;
export type CursorButtonTypeEnum =
  (typeof CursorButtonTypeEnum)[keyof typeof CursorButtonTypeEnum];

export const KeyCodeEnum = {
  // Letters
  A: "A",
  B: "B",
  C: "C",
  D: "D",
  E: "E",
  F: "F",
  G: "G",
  H: "H",
  I: "I",
  J: "J",
  K: "K",
  L: "L",
  M: "M",
  N: "N",
  O: "O",
  P: "P",
  Q: "Q",
  R: "R",
  S: "S",
  T: "T",
  U: "U",
  V: "V",
  W: "W",
  X: "X",
  Y: "Y",
  Z: "Z",

  // Numbers (row)
  Num0: "Num0",
  Num1: "Num1",
  Num2: "Num2",
  Num3: "Num3",
  Num4: "Num4",
  Num5: "Num5",
  Num6: "Num6",
  Num7: "Num7",
  Num8: "Num8",
  Num9: "Num9",

  // Numpad
  Numpad0: "Numpad0",
  Numpad1: "Numpad1",
  Numpad2: "Numpad2",
  Numpad3: "Numpad3",
  Numpad4: "Numpad4",
  Numpad5: "Numpad5",
  Numpad6: "Numpad6",
  Numpad7: "Numpad7",
  Numpad8: "Numpad8",
  Numpad9: "Numpad9",
  NumpadEnter: "NumpadEnter",
  NumpadPlus: "NumpadPlus",
  NumpadMinus: "NumpadMinus",
  NumpadMultiply: "NumpadMultiply",
  NumpadDivide: "NumpadDivide",
  NumpadDecimal: "NumpadDecimal",

  // Function
  F1: "F1",
  F2: "F2",
  F3: "F3",
  F4: "F4",
  F5: "F5",
  F6: "F6",
  F7: "F7",
  F8: "F8",
  F9: "F9",
  F10: "F10",
  F11: "F11",
  F12: "F12",
  F13: "F13",
  F14: "F14",
  F15: "F15",
  F16: "F16",
  F17: "F17",
  F18: "F18",
  F19: "F19",
  F20: "F20",
  F21: "F21",
  F22: "F22",
  F23: "F23",
  F24: "F24",

  // Control
  Enter: "Enter",
  Escape: "Escape",
  Backspace: "Backspace",
  Tab: "Tab",
  Space: "Space",
  Delete: "Delete",
  Insert: "Insert",
  Home: "Home",
  End: "End",
  PageUp: "PageUp",
  PageDown: "PageDown",
  ArrowUp: "ArrowUp",
  ArrowDown: "ArrowDown",
  ArrowLeft: "ArrowLeft",
  ArrowRight: "ArrowRight",
  PrintScreen: "PrintScreen",
  ScrollLock: "ScrollLock",
  Pause: "Pause",
  ContextMenu: "ContextMenu",
  Help: "Help",

  // Modifiers
  LeftShift: "LeftShift",
  RightShift: "RightShift",
  LeftCtrl: "LeftCtrl",
  RightCtrl: "RightCtrl",
  LeftAlt: "LeftAlt",
  RightAlt: "RightAlt",
  LeftMeta: "LeftMeta",
  RightMeta: "RightMeta", // Win/Cmd key
  CapsLock: "CapsLock",
  NumLock: "NumLock",

  // Punctuation
  Comma: "Comma",
  Period: "Period",
  Slash: "Slash",
  Backslash: "Backslash",
  Semicolon: "Semicolon",
  Quote: "Quote",
  BracketLeft: "BracketLeft",
  BracketRight: "BracketRight",
  Minus: "Minus",
  Equal: "Equal",
  Backtick: "Backtick",
  IntlBackslash: "IntlBackslash", // between left Shift and Z on a 102-key keyboard

  // Media
  MediaPlayPause: "MediaPlayPause",
  MediaStop: "MediaStop",
  MediaPrevious: "MediaPrevious",
  MediaNext: "MediaNext",
  VolumeMute: "VolumeMute",
  VolumeDown: "VolumeDown",
  VolumeUp: "VolumeUp",

  // Browser and mail
  BrowserBack: "BrowserBack",
  BrowserForward: "BrowserForward",
  BrowserRefresh: "BrowserRefresh",
  BrowserHome: "BrowserHome",
  BrowserSearch: "BrowserSearch",
  BrowserFavorites: "BrowserFavorites",
  LaunchMail: "LaunchMail",

  Unknown: "Unknown",
};

export type KeyCodeEnum = (typeof KeyCodeEnum)[keyof typeof KeyCodeEnum];
