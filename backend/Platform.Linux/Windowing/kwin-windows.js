// Finds, places and closes windows for StepinFlow from inside KWin, KDE's window manager: on Wayland
// no other program sees a window that is not its own. KWin executes it while StepinFlow is open, and
// nothing is installed.
//
// A script in KWin can call a program, but no program can call the script. So it calls StepinFlow,
// which answers once it wants something done, and the next call says what came of it.
//
// StepinFlow writes two lines above these: SERVICE, its own address on the session bus, and SCRIPT,
// the name KWin has this script under.

// KWin says nothing to a script whose call failed, as it does once StepinFlow is gone. StepinFlow
// answers within 20 seconds, so after 30 the script has KWin take it out.
const gone = new QTimer();
gone.interval = 30000;
gone.singleShot = true;
gone.timeout.connect(() => callDBus("org.kde.KWin", "/Scripting", "org.kde.kwin.Scripting", "unloadScript", SCRIPT));

function call(answer) {
    gone.start();

    callDBus(SERVICE, "/com/AlexPs/Stepinflow/Windows", "com.AlexPs.Stepinflow.Windows", "Next", answer, (request) => {
        // Nothing to do: KWin was about to give up on the call.
        call(request === "" ? "" : answerTo(request));
    });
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
            const found = workspace.windowAt({ x: request.x, y: request.y }, 1);
            return found.length > 0 ? [found[0]] : [];
        }

        case "FRONT":
            return workspace.activeWindow ? [workspace.activeWindow] : [];
    }

    const window = windows().find((x) => String(x.internalId) === request.windowId);
    if (!window) return [];

    switch (request.type) {
        case "FIND":
            break;

        // KWin takes it out of the taskbar and to its own virtual desktop as it does.
        case "FOCUS":
            workspace.activeWindow = window;
            break;

        case "RESTORE":
            window.minimized = false;
            window.fullScreen = false;
            window.setMaximize(false, false);
            leaveTile(window);
            break;

        case "PLACE":
            window.frameGeometry = { x: request.x, y: request.y, width: request.width, height: request.height };
            break;

        case "CLOSE":
            window.closeWindow();
            break;

        default:
            throw new Error("There is no request named " + request.type + ".");
    }

    return [window];
}

// The one in front first. KWin lists them from the back, the ones still fading out included.
function windows() {
    const fromBack = workspace.stackingOrder;
    const fromFront = [];
    for (let i = fromBack.length - 1; i >= 0; i--) {
        if (!fromBack[i].deleted) fromFront.push(fromBack[i]);
    }
    return fromFront;
}

// Not the desktop, a panel, a notification, a menu or a tooltip.
function isApplication(window) {
    return window.managed && !window.specialWindow && !window.popupWindow;
}

// Newer versions of Plasma 6 have the tile let go of the window.
function leaveTile(window) {
    if (window.tile && window.tile.unmanage) window.tile.unmanage(window);
    else if (window.tile) window.tile = null;
}

function describe(window) {
    return {
        id: String(window.internalId),
        processId: window.pid,
        // caption numbers windows with the same title. Plasma 6.0 has no other.
        title: window.captionNormal === undefined ? window.caption : window.captionNormal,
        windowClass: String(window.resourceClass),
        outside: rectangle(window.frameGeometry),
        inside: rectangle(window.clientGeometry),
        surface: rectangle(window.bufferGeometry),
        isInFront: isInFront(window),
        isMinimized: window.minimized,
        // Plasma 6.0 to 6.2 do not say whether it is maximised. Restoring one that is not changes nothing.
        isFilling: window.fullScreen || window.maximizeMode !== 0 || Boolean(window.tile),
        isCloseable: window.closeable,
    };
}

function rectangle(geometry) {
    return { x: geometry.x, y: geometry.y, width: geometry.width, height: geometry.height };
}

// With a dialog open, KWin puts the dialog in front in the window's place.
function isInFront(window) {
    for (let front = workspace.activeWindow; front; front = front.transientFor) {
        if (String(front.internalId) === String(window.internalId)) return true;
    }
    return false;
}

call("");
