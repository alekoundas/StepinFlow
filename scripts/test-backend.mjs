// Runs the backend's tests: the whole solution on Windows, and elsewhere the projects that build
// there (backend/backend.linux.slnf). Arguments after the script's name go to dotnet test as they are.
import { spawnSync } from "node:child_process";
import path from "node:path";
import { fileURLToPath } from "node:url";

const BACKEND = path.join(path.dirname(fileURLToPath(import.meta.url)), "../backend");
const SOLUTION = process.platform === "win32" ? "backend.slnx" : "backend.linux.slnf";

const tests = spawnSync("dotnet", ["test", "--solution", SOLUTION, ...process.argv.slice(2)], { cwd: BACKEND, stdio: "inherit" });
if (tests.error) throw tests.error;

process.exit(tests.status ?? 1);
