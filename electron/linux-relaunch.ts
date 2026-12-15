import { app } from "electron";
import { spawn } from "child_process";

/**
 * Closes StepinFlow and starts it again with these arguments, once this process has exited. Not
 * app.relaunch: Chromium starts that copy with Linux's no-new-privileges flag, which no process can
 * drop and every child keeps, so pkexec and sudo could never become root from StepinFlow again.
 */
export function relaunchOnLinux(args: string[]): void {
  // An AppImage unpacks to a folder that goes when this process does, so the AppImage file starts.
  const executable = process.env.APPIMAGE ?? process.execPath;

  // The shell's input closes as this process exits, so the new copy finds the single-instance lock free.
  const starter = spawn("/bin/sh", ["-c", 'cat >/dev/null; exec "$@" </dev/null', "sh", executable, ...args], {
    detached: true,
    stdio: ["pipe", "ignore", "ignore"],
  });
  starter.unref();

  app.exit(0);
}
