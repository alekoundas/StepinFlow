// Executes StepinFlow's script as KWin does, on a test's windows. The script gets what KWin gives one
// and nothing of Node's, and the windows do what KWin's do, as read in its source (Plasma 6.8).
//
// node fake-kwin.mjs <script file> <bus address> <desktop file>, the desktop being FakeDesktop.cs.
import { execFile } from "node:child_process";
import { readFileSync } from "node:fs";
import { createContext, runInContext } from "node:vm";

const [scriptFile, busAddress, desktopFile] = process.argv.slice(2);
const desktop = JSON.parse(readFileSync(desktopFile, "utf8"));

const SCREEN = { x: 0, y: 0, width: 1920, height: 1080 };

// KWin gives up on a call after this, and tells a script nothing when one fails.
const CALL_TIMEOUT_MS = 25000;

class Window {
    #given;
    #free; // Its place while it does not fill the screen
    #place;
    #titleBar;
    #isFullScreen;

    constructor(given) {
        this.#given = given;
        this.#free = { x: given.x, y: given.y, width: given.width, height: given.height };
        this.#place = this.#free;
        this.#titleBar = given.titleBar;
        this.#isFullScreen = given.isFullScreen;
        if (given.isFullScreen || given.isMaximized) this.#place = SCREEN;
        if (given.isTiled) this.#place = { ...SCREEN, width: SCREEN.width / 2 };

        this.internalId = { toString: () => "{" + given.id + "}" };
        this.pid = given.processId;
        this.resourceClass = given.windowClass;
        this.caption = given.title + " <2>";
        this.minimized = given.isMinimized;
        this.closeable = given.isCloseable;
        this.managed = given.kind !== "unmanaged";
        this.specialWindow = given.kind === "panel";
        this.popupWindow = given.kind === "menu";
        this.deleted = given.hasClosed;
        this.transientFor = null;

        // An older Plasma has no unmanage on a tile, and lets go of the window when it is given none.
        this.tile = null;
        if (given.isTiled && desktop.isOldVersion) {
            const tile = {};
            Object.defineProperty(this, "tile", { get: () => (this.#place === this.#free ? null : tile), set: () => this.#take(this.#free) });
        } else if (given.isTiled) {
            this.tile = {
                unmanage: (window) => {
                    window.tile = null;
                    window.#take(window.#free);
                },
            };
        }

        if (desktop.isOldVersion) return;
        this.captionNormal = given.title;
        this.maximizeMode = given.isMaximized ? 3 : 0;
    }

    get takesKeys() {
        return this.#given.takesKeys;
    }

    get frameGeometry() {
        return { ...this.#place };
    }

    set frameGeometry(wanted) {
        const { x, y, width, height } = wanted;
        const isResized = width !== this.#place.width || height !== this.#place.height;
        if (isResized && this.#given.endsWhenResized) {
            setTimeout(() => (this.deleted = true), 30);
            return;
        }
        this.#take(this.#given.isFixedSize ? { ...this.#place, x, y } : { x, y, width, height });

        if (isResized && this.#given.titleBarOnceResized > 0) this.#titleBar = this.#given.titleBarOnceResized;
    }

    get clientGeometry() {
        const titleBar = this.#isFullScreen ? 0 : this.#titleBar;
        const border = this.#place === SCREEN ? 0 : this.#given.border;
        const { x, y, width, height } = this.#place;

        return { x: x + border, y: y + titleBar, width: width - 2 * border, height: height - titleBar - border };
    }

    get bufferGeometry() {
        const { x, y, width, height } = this.clientGeometry;
        const shadow = this.#given.shadow;

        return { x: x - shadow, y: y - shadow, width: width + 2 * shadow, height: height + 2 * shadow };
    }

    get fullScreen() {
        return this.#isFullScreen;
    }

    set fullScreen(isWanted) {
        if (this.#isFullScreen && !isWanted) this.#take(this.#free);
        this.#isFullScreen = isWanted;
    }

    setMaximize(vertically, horizontally) {
        if (this.#given.isMaximized && !vertically && !horizontally) this.#comeBack();
        if (!desktop.isOldVersion) this.maximizeMode = (vertically ? 1 : 0) + (horizontally ? 2 : 0);
    }

    // It stays listed while it fades out.
    closeWindow() {
        if (this.closeable && !this.#given.asksBeforeClosing) setTimeout(() => (this.deleted = true), 30);
    }

    // Where it was before it filled the screen, for one in steps at the third place it draws itself.
    #comeBack() {
        if (!this.#given.comesBackInSteps) {
            this.#take(this.#free);
            return;
        }

        const { x, y, width, height } = this.#free;
        [80, 40, 0].forEach((left, step) => {
            setTimeout(() => (this.#place = { x: x + left, y: y + left, width, height }), (step + 1) * this.#given.drawsAfterMs);
        });
    }

    // An X11 window is put there. A Wayland one is asked, and is there once its program has drawn.
    #take(place) {
        if (this.#given.drawsAfterMs > 0) setTimeout(() => (this.#place = place), this.#given.drawsAfterMs);
        else this.#place = place;
    }
}

const windows = desktop.windows.map((x) => new Window(x));
desktop.windows.forEach((x, i) => {
    if (x.dialogOf) windows[i].transientFor = windows.find((y) => String(y.internalId) === "{" + x.dialogOf + "}");
});

let active = windows[desktop.windows.findIndex((x) => x.isInFront)] ?? null;

const workspace = {
    get stackingOrder() {
        if (desktop.error) throw new Error(desktop.error);
        return [...windows];
    },

    get activeWindow() {
        return active;
    },

    // Out of the taskbar and above the others. A dialog of it takes the keys in its place.
    set activeWindow(window) {
        if (!window.takesKeys) return;

        window.minimized = false;
        windows.push(...windows.splice(windows.indexOf(window), 1));
        active = windows.find((x) => x.transientFor === window && !x.deleted) ?? window;
    },

    windowAt(point, count) {
        const holds = (x) => point.x >= x.x && point.x < x.x + x.width && point.y >= x.y && point.y < x.y + x.height;
        return windows
            .filter((x) => !x.deleted && !x.minimized && holds(x.frameGeometry))
            .reverse()
            .slice(0, count);
    },
};

class QTimer {
    interval = 0;
    singleShot = false;
    #timer;
    #heard = [];

    timeout = { connect: (hear) => this.#heard.push(hear) };

    start() {
        clearTimeout(this.#timer);
        this.#timer = setTimeout(() => {
            if (!this.singleShot) this.start();
            this.#heard.forEach((hear) => hear());
        }, this.interval / desktop.timesFaster);
    }
}

function callDBus(service, path, interfaceName, method, ...rest) {
    const callback = typeof rest[rest.length - 1] === "function" ? rest.pop() : () => {};
    const timeout = Math.round(CALL_TIMEOUT_MS / desktop.timesFaster);
    const message = [`--dest=${service}`, path, `${interfaceName}.${method}`, ...rest.map((x) => "string:" + x)];

    execFile("dbus-send", [`--bus=${busAddress}`, "--print-reply=literal", `--reply-timeout=${timeout}`, ...message], (error, answer) => {
        if (!error) callback(answer.trim());
    });
}

runInContext(readFileSync(scriptFile, "utf8"), createContext({ workspace, callDBus, QTimer }));
