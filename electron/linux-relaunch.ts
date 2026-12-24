import { spawn } from "child_process";

// Closes the files and sockets a shell got from here, or what it starts would keep them. It takes bash,
// since Ubuntu's sh closes no more than the first ten.
export const CLOSE_INHERITED = "for fd in $(ls /proc/$$/fd); do ((fd > 2)) && exec {fd}>&-; done";

/**
 * Starts StepinFlow again with these arguments once this process has exited, which the caller sees
 * to. Not app.relaunch: Chromium starts that copy with Linux's no-new-privileges flag, which no process
 * can drop and every child keeps, so pkexec and sudo could never become root from StepinFlow again.
 */
export function relaunchOnLinux(args: string[]): void {
  // An AppImage unpacks to a folder that goes when this process does, so the AppImage file starts.
  const executable = process.env.APPIMAGE ?? process.execPath;

  // The shell's input closes as this process exits, so the new copy finds the single-instance lock free.
  const script = `${CLOSE_INHERITED}; cat >/dev/null; exec "$@" </dev/null`;
  const starter = spawn("/bin/bash", ["-c", script, "bash", executable, ...args], {
    detached: true,
    stdio: ["pipe", "ignore", "ignore"],
  });
  starter.unref();
}
