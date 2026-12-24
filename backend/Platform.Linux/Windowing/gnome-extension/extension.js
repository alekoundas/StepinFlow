// Finds, places and closes windows for StepinFlow from inside GNOME Shell, GNOME's window manager: on
// Wayland no other program sees a window that is not its own. StepinFlow puts it in the person's own
// account once they allow window control on its Home page, and removes it there.
//
// It adds one object to GNOME Shell's name on the session bus. StepinFlow asks it for one thing at a
// time, and is answered with the windows that was about.

import Gio from "gi://Gio";
import Meta from "gi://Meta";

import { Extension } from "resource:///org/gnome/shell/extensions/extension.js";
import * as Main from "resource:///org/gnome/shell/ui/main.js";

const PATH = "/com/AlexPs/Stepinflow/Windows";

const INTERFACE = `
<node>
  <interface name="com.AlexPs.Stepinflow.Windows">
    <method name="Ask">
      <arg type="s" direction="in" name="request"/>
      <arg type="s" direction="out" name="answer"/>
    </method>
  </interface>
</node>`;

// GNOME Shell disables it while the screen is locked, and enables it again after.
export default class StepinFlowExtension extends Extension {
    enable() {
        this._windows = Gio.DBusExportedObject.wrapJSObject(INTERFACE, { Ask: answerTo });
        this._windows.export(Gio.DBus.session, PATH);
    }

    disable() {
        this._windows.unexport();
        this._windows = null;
    }
}

function answerTo(request) {
    try {
        return JSON.stringify({ windows: act(JSON.parse(request)).map(describe) });
    } catch (error) {
        return JSON.stringify({ error: String(error) });
    }
}

// The windows it was about, as they are after it.
function act(request) {
    switch (request.type) {
        case "LIST":
            return windows().filter(isApplication);

        case "AT": {
            const found = windowAt(request.x, request.y);
            return found ? [found] : [];
        }

        case "FRONT":
            return global.display.focus_window ? [global.display.focus_window] : [];
    }

    const window = windows().find((x) => String(x.get_id()) === request.windowId);
    if (!window) return [];

    switch (request.type) {
        case "FIND":
            break;

        // GNOME Shell takes it out of the taskbar and goes to its workspace as it does.
        case "FOCUS":
            Main.activateWindow(window, now());
            break;

        case "RESTORE":
            if (window.minimized) window.unminimize();
            if (window.is_fullscreen()) window.unmake_fullscreen();
            if (isMaximized(window)) unmaximize(window);
            break;

        // Whole numbers only. true says a person placed it, so GNOME insists on no more than a strip of
        // it being on the screen.
        case "PLACE":
            window.move_resize_frame(true, Math.round(request.x), Math.round(request.y), Math.round(request.width), Math.round(request.height));
            break;

        // Mutter would close one without a close button too.
        case "CLOSE":
            if (window.can_close()) window.delete(now());
            break;

        default:
            throw new Error("There is no request named " + request.type + ".");
    }

    return [window];
}

// GNOME brings no window to the front for a time older than the person's last press.
function now() {
    return global.display.get_current_time_roundtrip();
}

// The one in front first. Mutter lists them from the back.
function windows() {
    return global.display.sort_windows_by_stacking(global.display.list_all_windows()).reverse();
}

// The top one to see there, whatever it is: a menu and a panel too.
function windowAt(x, y) {
    const workspace = global.workspace_manager.get_active_workspace();

    return windows().find((window) => {
        const place = window.get_frame_rect();
        const isOnIt = x >= place.x && x < place.x + place.width && y >= place.y && y < place.y + place.height;
        return isOnIt && window.showing_on_its_workspace() && window.located_on_workspace(workspace);
    });
}

// Not the desktop, a panel, a notification, a menu or a tooltip. The same four as GNOME Shell's own
// list for other programs.
function isApplication(window) {
    switch (window.get_window_type()) {
        case Meta.WindowType.NORMAL:
        case Meta.WindowType.DIALOG:
        case Meta.WindowType.MODAL_DIALOG:
        case Meta.WindowType.UTILITY:
            return true;

        default:
            return false;
    }
}

// Half the screen counts: GNOME maximises a window upwards alone there.
function isMaximized(window) {
    return window.maximized_horizontally || window.maximized_vertically;
}

// GNOME 49 took the directions out of the call, and gave them one of their own.
function unmaximize(window) {
    if (window.set_unmaximize_flags) window.unmaximize();
    else window.unmaximize(Meta.MaximizeFlags.BOTH);
}

function describe(window) {
    const outside = window.get_frame_rect();

    return {
        id: String(window.get_id()),
        processId: window.get_pid(),
        title: window.get_title() ?? "",
        windowClass: window.get_wm_class() ?? "",
        outside: rectangle(outside),
        inside: rectangle(insideOf(window, outside)),
        surface: rectangle(window.get_buffer_rect()),
        isInFront: isInFront(window),
        isMinimized: window.minimized,
        isFilling: window.is_fullscreen() || isMaximized(window),
        isCloseable: window.can_close(),
    };
}

// Without the title bar and borders GNOME drew. Where the program draws its own, GNOME knows of none,
// and gives what the program paints with its shadow, which is larger than the window.
function insideOf(window, outside) {
    const [isThere, inside] = window.frame_rect_to_client_rect(outside).intersect(outside);
    return isThere ? inside : outside;
}

function rectangle(geometry) {
    return { x: geometry.x, y: geometry.y, width: geometry.width, height: geometry.height };
}

// With a dialog open, GNOME puts the dialog in front in the window's place.
function isInFront(window) {
    for (let front = global.display.focus_window; front; front = front.get_transient_for()) {
        if (front === window) return true;
    }
    return false;
}
