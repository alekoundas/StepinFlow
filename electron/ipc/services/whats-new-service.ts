import { app, net } from "electron";
import log from "electron-log";
import { readFile, writeFile } from "fs/promises";
import path from "path";
import { IS_DEVELOPING } from "../../app-paths.js";
import type { ReleaseNotes } from "../../shared/types.js";

// The repository the updater publishes to, as build.publish in package.json names it.
const RELEASES_URL = "https://api.github.com/repos/alekoundas/StepinFlow/releases?per_page=100";

const FETCH_TIMEOUT_MS = 10_000;

// Only an X.Y.Z tag is an app release, as the Release workflow has it: the models have releases of
// their own, and the old v0.1.0-build16 and v13 are passed over.
const VERSION_TAG = /^v(\d+\.\d+\.\d+)$/;

interface GitHubRelease {
  tag_name: string;
  body: string | null;
  published_at: string | null;
  draft: boolean;
}

const copyPath = (): string => path.join(app.getPath("userData"), "release-notes.json");
const shownPath = (): string => path.join(app.getPath("userData"), "release-notes-shown.txt");

/** Newest first. Null when GitHub cannot be reached and nothing it said before was kept. */
export async function getReleaseNotes(fromVersion: string | null, toVersion: string): Promise<ReleaseNotes[] | null> {
  const releases = await readReleases();
  if (!releases) return null;

  return releases
    .filter((x) => isWanted(x.version, fromVersion, toVersion))
    .sort((a, b) => compareVersions(b.version, a.version));
}

/**
 * At the first start of a new version, every version's notes since they were last shown: only this
 * one's the first time, or after going back to an older one. Those without notes are left out, so a
 * release published before its notes were written opens nothing until they are.
 */
export async function getUnshownReleaseNotes(): Promise<ReleaseNotes[]> {
  if (IS_DEVELOPING) return [];

  const current = app.getVersion();
  const shown = await readShownVersion();
  if (shown === current) return [];

  let fromVersion: string | null = null;
  if (shown && compareVersions(shown, current) < 0) fromVersion = shown;

  const releases = await getReleaseNotes(fromVersion, current);
  return (releases ?? []).filter((x) => x.body.trim() !== "");
}

export async function markReleaseNotesShown(): Promise<void> {
  try {
    await writeFile(shownPath(), app.getVersion(), "utf-8");
  } catch (err) {
    log.warn("[WhatsNew]: Could not remember the notes were shown.", err);
  }
}

// GitHub's answer when it gives one, and a copy kept of it for when it does not.
async function readReleases(): Promise<ReleaseNotes[] | null> {
  try {
    const releases = await fetchReleases();
    await writeFile(copyPath(), JSON.stringify(releases), "utf-8");
    return releases;
  } catch (err) {
    log.warn("[WhatsNew]: GitHub could not be reached, so the copy kept is read.", err);
  }

  try {
    return JSON.parse(await readFile(copyPath(), "utf-8")) as ReleaseNotes[];
  } catch {
    return null;
  }
}

async function fetchReleases(): Promise<ReleaseNotes[]> {
  const response = await net.fetch(RELEASES_URL, {
    headers: { Accept: "application/vnd.github+json", "User-Agent": "StepinFlow" },
    signal: AbortSignal.timeout(FETCH_TIMEOUT_MS),
  });
  if (!response.ok) throw new Error(`GitHub answered ${response.status}.`);

  const releases = (await response.json()) as GitHubRelease[];

  return releases.flatMap((release): ReleaseNotes[] => {
    const version = VERSION_TAG.exec(release.tag_name)?.[1];
    if (!version || release.draft) return [];

    return [{ version, body: release.body ?? "", publishedAt: release.published_at ?? "" }];
  });
}

async function readShownVersion(): Promise<string> {
  try {
    return (await readFile(shownPath(), "utf-8")).trim();
  } catch {
    return "";
  }
}

// The releases after fromVersion up to toVersion, or toVersion's alone.
function isWanted(version: string, fromVersion: string | null, toVersion: string): boolean {
  if (fromVersion === null) return version === toVersion;

  return compareVersions(version, fromVersion) > 0 && compareVersions(version, toVersion) <= 0;
}

// Below zero when a is older. Anything that is not X.Y.Z counts as 0.0.0.
function compareVersions(a: string, b: string): number {
  const partsOf = (version: string): number[] => {
    const parts = version.split(".").map(Number);
    if (parts.length !== 3 || parts.some((x) => !Number.isInteger(x))) return [0, 0, 0];

    return parts;
  };

  const left = partsOf(a);
  const right = partsOf(b);

  for (let i = 0; i < 3; i++) if (left[i] !== right[i]) return left[i] - right[i];

  return 0;
}
