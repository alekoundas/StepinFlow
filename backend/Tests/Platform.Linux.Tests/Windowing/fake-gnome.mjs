// Loads StepinFlow's extension from its folder as GNOME Shell does, on a test's windows and keyboard
// layouts. The extension gets what GNOME Shell gives one and nothing of Node's, and the windows and the
// keyboard do what Mutter's do, as read in its source (GNOME 46 to 51). A name Mutter does not have
// throws, and so does a call with too few arguments, as under GNOME Shell, or too many.
//
// node --experimental-vm-modules fake-gnome.mjs <socket>, with FakeGnomeShell.cs at the other end. Each
// of its requests is a line of JSON, and so is the answer.
import { readFileSync } from "node:fs";
import { createConnection } from "node:net";
import { join } from "node:path";
import { createInterface } from "node:readline";
import { createContext, SourceTextModule, SyntheticModule } from "node:vm";

const SCREEN = { x: 0, y: 0, width: 1920, height: 1080 };
const SESSION_BUS = {};
const WORKSPACE = {};

// The person's last press, on Mutter's clock. Asking for something at an earlier time does nothing.
const PRESSED_AT = 5000;

// GNOME 50's description of the keymap Mutter has, which the extension may only give back.
const KEYMAP = Object.freeze({});

let desktop;
let stack = []; // The windows, from the back to the front
let focused = null;
let layout = 0; // The keymap's layout that types
let mutter; // Mutter's keyboard, as the GNOME version has it
let extension;
const givens = new Map(); // What the test said of each window
const exported = new Map(); // What the extension has on the bus, by path

function strict(object) {
    return new Proxy(object, {
        get(target, name) {
            if (!(name in target)) throw new TypeError(`Mutter has no ${String(name)}.`);

            const value = target[name];
            if (typeof value !== "function") return value;
            return (...given) => {
                if (given.length !== value.length) throw new TypeError(`${name} takes ${value.length} arguments, not ${given.length}.`);
                return value.apply(target, given);
            };
        },
        set(_, name) {
            throw new TypeError(`${String(name)} is not for a script to set.`);
        },
    });
}

function rectangle(x, y, width, height) {
    return strict({
        x,
        y,
        width,
        height,
        intersect(other) {
            const left = Math.max(x, other.x);
            const top = Math.max(y, other.y);
            const right = Math.min(x + width, other.x + other.width);
            const bottom = Math.min(y + height, other.y + other.height);
            return right > left && bottom > top ? [true, rectangle(left, top, right - left, bottom - top)] : [false, rectangle(0, 0, 0, 0)];
        },
    });
}

class Window {
    #given;
    #id;
    #self;
    #free; // Its place while it does not fill the screen
    #place;
    #titleBar;
    #isFullScreen;

    constructor(given, id) {
        this.#given = given;
        this.#id = id;
        this.#free = { x: given.x, y: given.y, width: given.width, height: given.height };
        this.#place = this.#free;
        this.#titleBar = given.titleBar;
        this.#isFullScreen = given.isFullScreen;
        if (given.isFullScreen || given.isMaximized) this.#place = SCREEN;
        if (given.isTiled) this.#place = { ...SCREEN, width: SCREEN.width / 2 };

        this.minimized = given.isMinimized;
        this.maximized_horizontally = given.isMaximized;
        this.maximized_vertically = given.isMaximized || given.isTiled;

        this.set_unmaximize_flags = desktop.isOldVersion ? undefined : (flags) => this.#unmaximize(flags);
        this.unmaximize = desktop.isOldVersion ? (flags) => this.#unmaximize(flags) : () => this.#unmaximize(Meta.MaximizeFlags.BOTH);

        this.#self = strict(this);
        return this.#self;
    }

    get_id() {
        return this.#id;
    }

    get_pid() {
        return this.#given.processId;
    }

    get_title() {
        return this.#given.title || null;
    }

    get_wm_class() {
        return this.#given.windowClass || null;
    }

    get_window_type() {
        if (this.#given.kind in Meta.WindowType) return Meta.WindowType[this.#given.kind];
        if (this.#given.kind === "panel") return Meta.WindowType.DOCK;
        if (this.#given.kind === "menu") return Meta.WindowType.DROPDOWN_MENU;
        if (this.#given.kind === "unmanaged") return Meta.WindowType.OVERRIDE_OTHER;
        return this.#given.dialogOf ? Meta.WindowType.MODAL_DIALOG : Meta.WindowType.NORMAL;
    }

    get_transient_for() {
        return stack.find((x) => givens.get(x).id === this.#given.dialogOf) ?? null;
    }

    can_close() {
        return this.#given.isCloseable;
    }

    is_fullscreen() {
        return this.#isFullScreen;
    }

    showing_on_its_workspace() {
        return !this.minimized;
    }

    located_on_workspace(workspace) {
        return workspace === WORKSPACE && !this.#given.isOnAnotherWorkspace;
    }

    get_frame_rect() {
        return rectangle(this.#place.x, this.#place.y, this.#place.width, this.#place.height);
    }

    // Inside the frame Mutter drew, or with the shadow where the program draws its own.
    frame_rect_to_client_rect({ x, y, width, height }) {
        const shadow = this.#given.shadow;
        if (shadow > 0) return rectangle(x - shadow, y - shadow, width + 2 * shadow, height + 2 * shadow);

        const titleBar = this.#isFullScreen ? 0 : this.#titleBar;
        const border = this.#place === SCREEN ? 0 : this.#given.border;
        return rectangle(x + border, y + titleBar, width - 2 * border, height - titleBar - border);
    }

    unminimize() {
        this.minimized = false;
    }

    unmake_fullscreen() {
        if (!this.#isFullScreen) return;
        this.#isFullScreen = false;
        this.#take(this.maximized_horizontally ? { ...SCREEN } : this.#free);
    }

    // One that fills the screen is kept there.
    move_resize_frame(isByPerson, x, y, width, height) {
        if (typeof isByPerson !== "boolean") throw new TypeError("Whether a person placed it is a boolean.");
        for (const number of [x, y, width, height]) {
            if (!Number.isInteger(number)) throw new TypeError(`${number} is not a whole number.`);
        }
        if (this.#isFullScreen || this.maximized_horizontally || this.maximized_vertically) return;

        const isResized = width !== this.#place.width || height !== this.#place.height;
        this.#take(this.#given.isFixedSize ? { ...this.#place, x, y } : { x, y, width, height });

        if (isResized && this.#given.titleBarOnceResized > 0) this.#titleBar = this.#given.titleBarOnceResized;
    }

    // Its program is told, with a close button or without.
    delete(time) {
        if (time < PRESSED_AT || this.#given.asksBeforeClosing) return;
        setTimeout(() => stack.splice(stack.indexOf(this.#self), 1), 30);
    }

    #unmaximize(flags) {
        if (!this.maximized_horizontally && !this.maximized_vertically) return;
        if (flags & Meta.MaximizeFlags.HORIZONTAL) this.maximized_horizontally = false;
        if (flags & Meta.MaximizeFlags.VERTICAL) this.maximized_vertically = false;
        if (!this.maximized_horizontally && !this.maximized_vertically && !this.#isFullScreen) this.#take(this.#free);
    }

    // An X11 window is put there. A Wayland one is told its new size, and is there once its program
    // has drawn.
    #take(place) {
        const isResized = place.width !== this.#place.width || place.height !== this.#place.height;
        if (this.#given.drawsAfterMs > 0 && isResized) setTimeout(() => (this.#place = place), this.#given.drawsAfterMs);
        else this.#place = place;
    }
}

const Meta = strict({
    MaximizeFlags: strict({ HORIZONTAL: 1, VERTICAL: 2, BOTH: 3 }),
    WindowType: strict({ NORMAL: 0, DESKTOP: 1, DOCK: 2, DIALOG: 3, MODAL_DIALOG: 4, TOOLBAR: 5, MENU: 6, UTILITY: 7, SPLASHSCREEN: 8, DROPDOWN_MENU: 9, POPUP_MENU: 10, TOOLTIP: 11, NOTIFICATION: 12, COMBO: 13, DND: 14, OVERRIDE_OTHER: 15 }),
});

// Mutter's keyboard as each GNOME has it: 46 to 48 lock a layout at once, 49 switches it with a wait,
// and 50 sets it as a part of the keymap. What a version does not have is not there.
function keyboard(version) {
    const switchTo = (to) => {
        if (!Number.isInteger(to) || to < 0 || to >= desktop.layoutCount) throw new TypeError(`Mutter has no layout ${to}.`);
        layout = to;
    };
    const later = () => new Promise((resolve) => setTimeout(resolve, 20));

    let setKeymap;
    if (version === 49) {
        setKeymap = async (layouts, variants, options, model, cancellable) => {
            throw new TypeError("GNOME 49 sets the keymap by its names, which the extension has none of.");
        };
    } else if (version >= 50) {
        setKeymap = async (description, to, cancellable) => {
            if (description !== KEYMAP) throw new TypeError("That is not the keymap Mutter has.");
            await later();
            switchTo(to);
        };
    }

    return strict({
        get_keymap_layout_group: () => layout,
        lock_layout_group: version <= 48 ? (to) => switchTo(to) : undefined,
        set_keymap_layout_group_async:
            version === 49
                ? async (to, cancellable) => {
                      await later();
                      switchTo(to);
                  }
                : undefined,
        set_keymap_async: setKeymap,
        get_keymap_description: version >= 50 ? () => KEYMAP : undefined,
    });
}

const global = strict({
    get backend() {
        return mutter;
    },

    display: strict({
        get focus_window() {
            return focused;
        },

        // In no order of theirs, the menus and tooltips of every program included.
        list_all_windows() {
            if (desktop.error) throw new Error(desktop.error);
            return [...stack].sort((x, y) => y.get_id() - x.get_id());
        },

        sort_windows_by_stacking(windows) {
            return stack.filter((x) => windows.includes(x));
        },

        get_current_time_roundtrip() {
            return PRESSED_AT + Math.ceil(performance.now());
        },
    }),

    workspace_manager: strict({
        get_active_workspace() {
            return WORKSPACE;
        },
    }),
});

const Main = strict({
    // Out of the taskbar and above the others. A dialog of it takes the keys in its place.
    activateWindow(window, time) {
        if (time < PRESSED_AT) return;

        window.unminimize();
        const takesKeys = stack.find((x) => x.get_transient_for() === window) ?? window;
        for (const raised of new Set([window, takesKeys])) stack.push(...stack.splice(stack.indexOf(raised), 1));

        const given = givens.get(takesKeys);
        if (given.takesKeys && given.takesKeysAfterMs > 0) setTimeout(() => (focused = takesKeys), given.takesKeysAfterMs);
        else if (given.takesKeys) focused = takesKeys;
    },
});

// GJS's: it finds the method by its name, and hands it the arguments and the message's files. Where the
// extension has none of that name, its Async one gets the arguments together and the call to answer.
class ExportedObject {
    #xml;
    #object;
    #path;

    constructor(xml, object) {
        this.#xml = xml.replaceAll("\n", " ");
        this.#object = object;
    }

    export(bus, path) {
        if (bus !== SESSION_BUS || exported.has(path)) throw new Error("It cannot be exported at " + path + ".");
        this.#path = path;
        exported.set(path, this);
    }

    unexport() {
        exported.delete(this.#path);
    }

    // The answer's signature and value. Nothing where the interface has no such method.
    async call(interfaceName, method, args) {
        const methods = this.#xml.match(`<interface name="${interfaceName}">(.+)</interface>`)?.[1];
        const description = methods?.match(`<method name="${method}">(.+?)</method>`)?.[1];
        if (!description) return {};

        const ins = [...description.matchAll(/<arg type="(\w+)" direction="in"/g)].map((x) => x[1]).join("");
        const outs = [...description.matchAll(/<arg type="(\w+)" direction="out"/g)].map((x) => x[1]).join("");
        if (args.length !== ins.length) throw new Error(`${method} takes ${ins.length} arguments, not ${args.length}.`);

        if (this.#object[method]) return { signature: outs, value: packed(outs, this.#object[method](...args, null)) };
        if (!this.#object[method + "Async"]) throw new Error(`Missing handler for DBus method ${method}`);

        return await new Promise((resolve) => {
            const invocation = strict({
                return_value(value) {
                    if (value !== null || outs.length > 0) throw new TypeError("The fake answers nothing but an empty answer.");
                    resolve({ signature: outs });
                },
                return_dbus_error(name, message) {
                    resolve({ error: message, errorName: name });
                },
            });
            this.#object[method + "Async"](args, invocation, null);
        });
    }
}

// As GJS packs what a method returns by its signature, which fails for a value of another type.
function packed(signature, value) {
    if (signature === "" && value === undefined) return undefined;
    if (signature === "s" && typeof value === "string") return value;
    if (signature === "u" && Number.isInteger(value) && value >= 0) return value;
    throw new TypeError(`Service implementation returned an incorrect value type for ${signature}: ${value}`);
}

const Gio = strict({
    DBus: strict({ session: SESSION_BUS }),
    DBusExportedObject: strict({
        wrapJSObject(xml, object) {
            return strict(new ExportedObject(xml, object));
        },
    }),
});

class Extension {
    constructor(metadata) {
        this.metadata = metadata;
    }
}

// What an extension may import.
const modules = {
    "gi://Gio": { default: Gio },
    "gi://Meta": { default: Meta },
    "resource:///org/gnome/shell/extensions/extension.js": { Extension },
    "resource:///org/gnome/shell/ui/main.js": { activateWindow: Main.activateWindow },
};

async function load(folder) {
    const context = createContext({ global });
    const script = new SourceTextModule(readFileSync(join(folder, "extension.js"), "utf8"), { context, identifier: "extension.js" });

    await script.link((name) => {
        if (!modules[name]) throw new Error("GNOME Shell has no " + name + ".");
        return new SyntheticModule(
            Object.keys(modules[name]),
            function () {
                for (const [key, value] of Object.entries(modules[name])) this.setExport(key, value);
            },
            { context },
        );
    });
    await script.evaluate();

    return new script.namespace.default(JSON.parse(readFileSync(join(folder, "metadata.json"), "utf8")));
}

async function answerTo(request) {
    switch (request.type) {
        case "load":
            desktop = request.desktop;
            stack = desktop.windows.filter((x) => !x.hasClosed).map((given, i) => {
                const window = new Window(given, 2879000 + i);
                givens.set(window, given);
                return window;
            });
            focused = stack.find((x) => givens.get(x).isInFront) ?? null;
            layout = 0;
            mutter = keyboard(Number.parseInt(request.version));
            extension = await load(request.folder);
            return {};

        case "enable":
            extension.enable();
            return {};

        case "disable":
            extension.disable();
            return {};

        // Nothing where the extension has no such method on the bus.
        case "call":
            return (await exported.get(request.path)?.call(request.interface, request.method, request.arguments)) ?? {};

        default:
            throw new Error("There is no request named " + request.type + ".");
    }
}

const socket = createConnection(process.argv[2]);
for await (const line of createInterface({ input: socket })) {
    let answer;
    try {
        answer = await answerTo(JSON.parse(line));
    } catch (error) {
        answer = { error: String(error) };
    }
    socket.write(JSON.stringify(answer) + "\n");
}
