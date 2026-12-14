/**
 * Cross-monitor selection overlay.
 *
 * Coordinate contract:
 *  - All selection state (startPhys, endPhys) is in PHYSICAL ABSOLUTE coords
 *  - logical coords are used ONLY at the edges (mouse input → broadcast,
 *    broadcast → render clip)
 *
 * Flow:
 *  1. signalReady()      -> Get screenshot + monitor metadata
 *  2. Broadcast listener -> Listen for broadcasted mouse events and convert to physical rect to logical rect
 *  4. render             -> Use logical rect for rendering selection + dim
 *  5. confirm            -> send physical absolute rect via signalCloseWindow()
 */

import { ElectronApiService } from "@/shared/services/electron-api-service";
import type { Point, Rectangle } from "electron";
import { Button } from "primereact/button";
import {
  useCallback,
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
} from "react";
import type {
  IpcBroadcastMessage,
  RecordedInput,
  SignalReadyResponse,
} from "../../../../electron/shared/types";
import OverlaySelectionDimmer from "@/windows/overlay/components/OverlaySelectionDimmer";
import OverlaySelection from "@/windows/overlay/components/OverlaySelection";
import OverlayConfirmBar from "@/windows/overlay/components/OverlayConfirmBar";
import OverlayParentAreaFrame from "@/windows/overlay/components/OverlayParentAreaFrame";

export type Phase = "idle" | "dragging" | "confirming";

// ============================================================================
// Helpers
// ============================================================================
function createRectangle(a: Point, b: Point): Rectangle {
  const x = Math.min(a.x, b.x);
  const y = Math.min(a.y, b.y);
  return {
    x,
    y,
    width: Math.abs(b.x - a.x),
    height: Math.abs(b.y - a.y),
  };
}

function clampToParentSearchArea(
  point: Point,
  bounds: Rectangle | null,
): Point {
  if (!bounds) return point;

  return {
    x: Math.min(Math.max(point.x, bounds.x), bounds.x + bounds.width),
    y: Math.min(Math.max(point.y, bounds.y), bounds.y + bounds.height),
  };
}

// This window's monitor, set once on ready: where it is in physical pixels, and how many of the
// page's pixels one physical pixel is across and down. The two rectangles give the ratio on every
// system, where a scale factor holds only on Windows.
interface Monitor {
  physicalBounds: Rectangle;
  ratioX: number;
  ratioY: number;
}

// Clip a physical absolute rect to this monitor and return local CSS rect.
// Returns null if the selection doesn't overlap this monitor at all.
function physicalToLogicalRect(
  physRect: Rectangle,
  monitor: Monitor | null,
): Rectangle | null {
  if (!monitor) return null;

  const bounds = monitor.physicalBounds;

  // Clip
  const clipX = Math.max(physRect.x, bounds.x);
  const clipY = Math.max(physRect.y, bounds.y);
  const clipRight = Math.min(physRect.x + physRect.width, bounds.x + bounds.width);
  const clipBottom = Math.min(physRect.y + physRect.height, bounds.y + bounds.height);

  if (clipRight <= clipX || clipBottom <= clipY) return null;

  // Convert clipped physical → local CSS
  return {
    x: Math.round((clipX - bounds.x) * monitor.ratioX),
    y: Math.round((clipY - bounds.y) * monitor.ratioY),
    width: Math.round((clipRight - clipX) * monitor.ratioX),
    height: Math.round((clipBottom - clipY) * monitor.ratioY),
  };
}

// How far around Cancel a press still counts as on it: on Linux a press is placed by the screen's
// stream, a few pixels behind a moving pointer.
const CANCEL_PRESS_MARGIN = 8;

// Whether a press the hook heard, in physical absolute coords, landed on the element in this window.
function isPressOn(
  element: HTMLElement | null,
  physical: Point,
  monitor: Monitor | null,
): boolean {
  if (!element || !monitor) return false;

  const x = (physical.x - monitor.physicalBounds.x) * monitor.ratioX;
  const y = (physical.y - monitor.physicalBounds.y) * monitor.ratioY;
  const box = element.getBoundingClientRect();
  return (
    x >= box.left - CANCEL_PRESS_MARGIN &&
    x <= box.right + CANCEL_PRESS_MARGIN &&
    y >= box.top - CANCEL_PRESS_MARGIN &&
    y <= box.bottom + CANCEL_PRESS_MARGIN
  );
}

function sendResult(rect: Rectangle | null) {
  ElectronApiService.Overlay.signalCloseWindow(rect);
}

function base64ToBlob(
  base64: string,
  contentType = "image/png",
  sliceSize = 512 * 1024,
): Blob {
  const byteCharacters = atob(base64);
  const byteArrays: Uint8Array[] = [];
  for (let offset = 0; offset < byteCharacters.length; offset += sliceSize) {
    const slice = byteCharacters.slice(offset, offset + sliceSize);
    const byteNumbers = new Uint8Array(slice.length);
    for (let i = 0; i < slice.length; i++)
      byteNumbers[i] = slice.charCodeAt(i);
    byteArrays.push(byteNumbers);
  }
  return new Blob(byteArrays as Uint8Array<ArrayBuffer>[], {
    type: contentType,
  });
}

export default function OverlayCapturePage() {
  const [screenshot, setScreenshot] = useState<string | null>(null);
  const [phase, setPhase] = useState<Phase>("idle");
  const startPhysRef = useRef<Point | null>(null);
  const phaseRef = useRef<Phase>("idle");

  // Selection stored in physical absolute coords
  const [startPhys, setStartPhys] = useState<Point | null>(null);
  const [endPhys, setEndPhys] = useState<Point | null>(null);

  const [monitor, setMonitor] = useState<Monitor | null>(null);
  const monitorRef = useRef<Monitor | null>(null);

  // Cancel in the hint. The hook hears a press on it too, and a selection started there would
  // hide the button before its click lands.
  const cancelRef = useRef<HTMLSpanElement | null>(null);

  // Parent search area the selection has to stay inside, when there is one. Kept in a ref as
  // well because the broadcast listener is registered once and never sees later state.
  const [parentSearchAreaBounds, setParentSearchAreaBounds] =
    useState<Rectangle | null>(null);
  const [parentAreaName, setParentAreaName] = useState<
    string | null
  >(null);
  const parentSearchAreaBoundsRef = useRef<Rectangle | null>(null);

  // ============================================================================
  // Signal ready
  // ============================================================================
  useLayoutEffect(() => {
    ElectronApiService.Overlay
      .signalReady()
      .then((res: SignalReadyResponse | null) => {
        if (!res) return;

        const shown: Monitor = {
          physicalBounds: res.physicalBounds,
          ratioX: res.logicalWidth / res.physicalBounds.width,
          ratioY: res.logicalHeight / res.physicalBounds.height,
        };
        monitorRef.current = shown;
        setMonitor(shown);
        parentSearchAreaBoundsRef.current = res.parentSearchAreaBounds;
        setParentSearchAreaBounds(res.parentSearchAreaBounds);
        setParentAreaName(res.parentAreaName);

        const blob = base64ToBlob(res.screenshot.toString());
        setScreenshot(URL.createObjectURL(blob));
      })
      .catch((err: any) => console.error("[Overlay] signalReady failed:", err));
  }, []);

  // ============================================================================
  // Broadcast listener  -  single source of truth for all state
  // ============================================================================
  useEffect(() => {
    const unsub = ElectronApiService.BackendApi.onBroadcast(
      (event: IpcBroadcastMessage<RecordedInput>) => {
        // Point capture broadcasts on the same channel, so only react to our own events.
        if (event.type !== "OVERLAY_MOUSE_EVENT") return;

        const pt: Point = clampToParentSearchArea(
          {
            x: event.payload.physicalX,
            y: event.payload.physicalY,
          },
          parentSearchAreaBoundsRef.current,
        );

        // Each event is only meaningful from one phase. Testing "not confirming" instead let
        // the release of a Redraw click land as the end of a drag that never started.
        if (event.payload.type === "BUTTON_DOWN") {
          if (phaseRef.current !== "idle") return;
          const pressed: Point = { x: event.payload.physicalX, y: event.payload.physicalY };
          if (isPressOn(cancelRef.current, pressed, monitorRef.current)) return;
          setStartPhys(pt);
          setEndPhys(pt);
          setPhase("dragging");
        } else if (event.payload.type === "CURSOR_DRAG") {
          if (phaseRef.current !== "dragging") return;
          setEndPhys(pt);
        } else if (event.payload.type === "BUTTON_UP") {
          if (phaseRef.current !== "dragging") return;
          setEndPhys(pt);
          // Too small = accidental click → back to idle
          if (startPhysRef.current) // ← ref, not state
          {
            const r = createRectangle(startPhysRef.current, pt); // ← ref, not state
            if (r.width < 4 || r.height < 4) {
              setPhase("idle");
              setStartPhys(null);
              setEndPhys(null);
              return;
            }
          }
          setPhase("confirming");
        } else if (event.payload.type === "KEY_UP") {
          // ESC cancels selection
          if (event.payload.keyCode === "Escape") {
            sendResult(null);
          }
        }
      },
    );
    return unsub;
  }, []);

  useEffect(() => {
    startPhysRef.current = startPhys;
  }, [startPhys]);

  useEffect(() => {
    phaseRef.current = phase;
  }, [phase]);

  // ── Result ─────────────────────────────────────────────────────────────────

  const handleConfirm = useCallback(() => {
    if (!startPhys || !endPhys) return;
    // Send physical absolute rect — backend speaks physical
    sendResult(createRectangle(startPhys, endPhys));
  }, [startPhys, endPhys]);

  const handleCancel = useCallback(() => sendResult(null), []);
  const onRedraw = useCallback(() => {
    setPhase("idle");
    setStartPhys(null);
    setEndPhys(null);
  }, []);

  const physRect =
    startPhys && endPhys ? createRectangle(startPhys, endPhys) : null;
  const logicalRect = physRect ? physicalToLogicalRect(physRect, monitor) : null;
  const isDraggingOrConfirming = phase === "dragging" || phase === "confirming";

  const parentSearchAreaLogicalRect = parentSearchAreaBounds
    ? physicalToLogicalRect(parentSearchAreaBounds, monitor)
    : null;

  // ── Render ─────────────────────────────────────────────────────────────────

  return (
    <div
      style={{
        position: "fixed",
        inset: 0,
        userSelect: "none",
        cursor: phase === "confirming" ? "default" : "crosshair",
        overflow: "hidden",
        pointerEvents: phase === "confirming" ? "auto" : "none", // TODO test
      }}
    >
      {/*========   Display Frozen desktop screenshot   ========*/}
      {screenshot && (
        <img
          src={screenshot}
          alt=""
          draggable={false}
          style={{
            position: "absolute",
            inset: 0,
            width: "100%",
            height: "100%",
            objectFit: "fill",
            pointerEvents: "none",
          }}
        />
      )}

      {/*========   Display the area the selection is confined to   ========*/}
      {parentSearchAreaBounds && (
        <OverlayParentAreaFrame
          logicalRect={parentSearchAreaLogicalRect}
          name={parentAreaName ?? ""}
        />
      )}

      {/*========   Display Dimmer    ========*/}
      <OverlaySelectionDimmer selectionRect={logicalRect} />

      {/*========   Display selection box   ========*/}
      {isDraggingOrConfirming &&
        physRect &&
        logicalRect &&
        logicalRect.width > 0 && (
          <OverlaySelection
            logicalSelectionRect={logicalRect}
            physicalSelectionRect={physRect}
            phase={phase}
          />
        )}

      {/*========   Display Confirm bar (on every monitor that has part of the selection)  ========*/}
      {phase === "confirming" && logicalRect && physRect && (
        <OverlayConfirmBar
          logicalRect={logicalRect}
          physicalRect={physRect}
          onConfirm={handleConfirm}
          onRedraw={onRedraw}
          onCancel={handleCancel}
        />
      )}

      {/*========   Display Hint Banner (top of every monitor), with a way out that needs no key   ========*/}
      {phase === "idle" && (
        <div
          className="flex align-items-center gap-3"
          style={{
            position: "absolute",
            top: 16,
            left: "50%",
            transform: "translateX(-50%)",
            background: "rgba(15,23,42,0.75)",
            color: "rgba(255,255,255,0.6)",
            fontSize: 13,
            fontFamily: "sans-serif",
            padding: "6px 6px 6px 16px",
            borderRadius: 8,
            pointerEvents: "none",
            whiteSpace: "nowrap",
          }}
        >
          <span>
            {parentSearchAreaBounds && parentAreaName
              ? `Click and drag inside "${parentAreaName}"`
              : "Click and drag to select a screen area"}
            &nbsp;·&nbsp; ESC to cancel
          </span>
          <span ref={cancelRef} style={{ pointerEvents: "auto" }}>
            <Button
              label="Cancel"
              size="small"
              severity="secondary"
              text
              onClick={handleCancel}
            />
          </span>
        </div>
      )}
    </div>
  );
}
