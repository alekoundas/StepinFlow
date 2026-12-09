// Publishes the backend for the system this runs on, one self-contained App (App.exe on Windows) in
// dist/backend, with the Visual C++ runtime beside it on Windows. Arguments after the script's name
// go to dotnet publish as they are.
import { spawnSync } from "node:child_process";
import path from "node:path";
import { fileURLToPath } from "node:url";

const ROOT = path.join(path.dirname(fileURLToPath(import.meta.url)), "..");

// Windows has a framework of its own, for WinRT; Linux is net10.0 (backend/App/App.csproj).
const TARGETS = {
  win32: { runtime: "win-x64", framework: "net10.0-windows10.0.22621.0" },
  linux: { runtime: "linux-x64", framework: "net10.0" },
};

const target = TARGETS[process.platform];
if (!target || process.arch !== "x64")
  throw new Error(`The backend is built on Windows or Linux, on x64, and this is ${process.platform} on ${process.arch}.`);

const publish = spawnSync(
  "dotnet",
  [
    "publish",
    path.join(ROOT, "backend/App/App.csproj"),
    "-c", "Release",
    "-f", target.framework,
    "-r", target.runtime,
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-o", path.join(ROOT, "dist/backend"),
    ...process.argv.slice(2),
  ],
  { stdio: "inherit" },
);
if (publish.error) throw publish.error;
if (publish.status !== 0) process.exit(publish.status ?? 1);

if (process.platform === "win32") await import("./copy-vc-runtime.mjs");
