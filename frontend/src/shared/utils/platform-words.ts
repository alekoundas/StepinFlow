import type { ElectronApi } from "../../../../electron/shared/electron-api";

interface Words {
  /** The key beside Alt, which a flow writes Win on every system. */
  metaKey: string;
  /** What executes a Shell step's own command. */
  shell: string;
  /** A Shell step's own command. */
  command: string;
  /** A command marked while recording. */
  recordedCommand: string;
  /** Where a command starts. */
  folder: string;
  /** What starts an app. */
  program: string;
  /** What starts a browser. */
  browser: string;
  /** A launch with no area: its program and arguments. */
  programAndArguments: string;
  /** A program a launch marked while recording starts. */
  programName: string;
  /** Which of the recording's keys the application gets too. */
  recordingKeys: string;
  /** Whether the recording bar is in the screenshots, after what its clicks do. */
  barInScreenshots: string;
}

const WORDS: Record<ElectronApi["platform"], Words> = {
  win32: {
    metaKey: "Win",
    shell: "PowerShell",
    command: "ipconfig /flushdns",
    recordedCommand: "Remove-Item C:\\Exports\\*.csv",
    folder: "C:\\Projects",
    program: '"C:\\Program Files\\App\\app.exe"',
    browser: '"C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe"',
    programAndArguments: '"C:\\Program Files\\App\\app.exe" --flag',
    programName: "notepad.exe",
    recordingKeys:
      "The application still gets the keys that pause and stop, so pick ones it does not use. What marks a check or a step never reaches it.",
    barInScreenshots: "and it never shows up in a screenshot",
  },
  linux: {
    metaKey: "Super",
    shell: "bash",
    command: "resolvectl flush-caches",
    recordedCommand: "rm -f ~/Exports/*.csv",
    folder: "/home/me/Projects",
    program: "/usr/bin/app",
    browser: "firefox",
    programAndArguments: "/usr/bin/app --flag",
    programName: "firefox",
    recordingKeys: "The application gets them too, so pick ones it does not use.",
    barInScreenshots: "but it does show up in the screenshots",
  },
  // Not a system StepinFlow runs on yet.
  darwin: {
    metaKey: "Cmd",
    shell: "zsh",
    command: "dscacheutil -flushcache",
    recordedCommand: "rm -f ~/Exports/*.csv",
    folder: "/Users/me/Projects",
    program: "/Applications/App.app/Contents/MacOS/App",
    browser: "/Applications/Firefox.app/Contents/MacOS/firefox",
    programAndArguments: "/Applications/App.app/Contents/MacOS/App --flag",
    programName: "/Applications/TextEdit.app/Contents/MacOS/TextEdit",
    recordingKeys:
      "The application still gets the keys that pause and stop, so pick ones it does not use. What marks a check or a step never reaches it.",
    barInScreenshots: "and it never shows up in a screenshot",
  },
};

/**
 * The words and examples of the system StepinFlow runs on: Super where Windows has Win, bash where
 * it has PowerShell, its own paths, and what a recording can hold back there. A page with no
 * preload, as in a test, gets Windows'.
 */
export const PlatformWords: Words = WORDS[window.electronApi?.platform] ?? WORDS.win32;
