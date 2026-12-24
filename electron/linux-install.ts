import { spawn } from "child_process";
import { closeSync, openSync } from "fs";
import { CLOSE_INHERITED } from "./linux-relaunch.js";

// What pkexec exits with when its password dialog is closed.
export const PASSWORD_DIALOG_CLOSED = 126;

/**
 * Installs a downloaded deb or rpm with the admin password pkexec asks for, and gives the exit code.
 * It goes on by itself when StepinFlow is closed or killed, which would otherwise leave the package
 * half installed.
 */
export function installOnLinux(packagePath: string, logPath: string): Promise<number> {
  // Ubuntu's own updates may be installing, so apt-get waits for them.
  let install = "/usr/bin/apt-get install -y -o DPkg::Lock::Timeout=300";
  if (packagePath.endsWith(".rpm")) install = "/usr/bin/dnf install -y --nogpgcheck";

  // pkexec gives up when the shell that started it leaves, so the shell stays to the end.
  const script = `${CLOSE_INHERITED}; pkexec --disable-internal-agent ${install} "$1"; exit $?`;

  const output = openSync(logPath, "w");
  const installer = spawn("/bin/bash", ["-c", script, "bash", packagePath], {
    detached: true,
    stdio: ["ignore", output, output],
  });
  closeSync(output);

  return new Promise((resolve) => {
    installer.once("error", () => resolve(1));
    installer.once("exit", (code) => resolve(code ?? 1));
  });
}
