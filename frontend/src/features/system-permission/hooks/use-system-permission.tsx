import { useEffect, useRef } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { BroadcastTypeEnum } from "../../../../../electron/shared/types";

import { ElectronApiService } from "@/shared/services/electron-api-service";
import { BackendApiService } from "@/shared/services/backend-api-service";
import { useDialogStore } from "@/shared/components/modal-component/store/dialog-store";
import { PermissionStateEnum } from "@/shared/enums/backend/permission-state-enum";
import type { SystemPermissionStatusDto } from "@/shared/models/system-permission/system-permission-status-dto";
import InputPermissionExplanationComponent from "@/features/system-permission/components/InputPermissionExplanationComponent";
import WindowPermissionExplanationComponent from "@/features/system-permission/components/WindowPermissionExplanationComponent";

const systemPermissionKeys = {
  status: () => ["system-permission"] as const,
} as const;

/** The permissions. Kept current by useEvents. */
function useStatus() {
  return useQuery({
    queryKey: systemPermissionKeys.status(),
    queryFn: () => BackendApiService.SystemPermission.getStatus(),
    staleTime: Infinity,
  });
}

/** Each change the backend broadcasts, with all of them. Once, in the layout. */
function useEvents() {
  const queryClient = useQueryClient();

  useEffect(() => {
    const unsubscribe = ElectronApiService.BackendApi.onBroadcast((message) => {
      if (message.type !== BroadcastTypeEnum.SYSTEM_PERMISSION_CHANGED) return;

      // A read still on its way is older than the change.
      void queryClient.cancelQueries({ queryKey: systemPermissionKeys.status() });
      queryClient.setQueryData(systemPermissionKeys.status(), message.payload as SystemPermissionStatusDto);
    });

    return () => {
      unsubscribe?.();
    };
  }, [queryClient]);
}

/**
 * Whether desktop control, input monitoring and, on Linux, browser tabs are granted, for every
 * button that works on the screen, and the reason they are not, for the button's tooltip. Granted
 * until the status is read, so nothing flickers off on Windows, where all of them always are. Window
 * control is left out: only a step that uses a window needs it, and says so when it has not.
 */
function useGranted() {
  const { data: status } = useStatus();

  const missing: string[] = [];
  if (status && status.desktop.state !== PermissionStateEnum.GRANTED) missing.push("desktop control");
  if (status && status.input.state !== PermissionStateEnum.GRANTED) missing.push("input monitoring");
  if (status?.browserTabs && status.browserTabs.state !== PermissionStateEnum.GRANTED) missing.push("browser tabs");

  // "A and B", or "A, B and C"; browser tabs are "them" on their own too.
  let reason: string | null = null;
  if (missing.length > 0) {
    const last = missing[missing.length - 1];
    let names = last;
    if (missing.length > 1) names = `${missing.slice(0, -1).join(", ")} and ${last}`;
    let pronoun = "them";
    if (missing.length === 1 && last !== "browser tabs") pronoun = "it";
    reason = `Needs ${names}. Allow ${pronoun} on Home.`;
  }

  return { isGranted: reason === null, reason };
}

/** Requests it and returns. The desktop's own dialog explains what it is. */
function useRequestDesktop() {
  return useMutation({
    mutationFn: () => BackendApiService.SystemPermission.requestDesktop(),
  });
}

function useStopDesktop() {
  return useMutation({
    mutationFn: () => BackendApiService.SystemPermission.stopDesktop(),
  });
}

/** StepinFlow's explanation first, then the request, which brings up the desktop's password dialog. */
function useAskInput() {
  const { openConfirm } = useDialogStore();

  return () =>
    openConfirm("input-permission-explanation", {
      headerText: "Input monitoring",
      confirmLabel: "Continue",
      confirmIcon: "pi pi-lock",
      cancelLabel: "Not now",
      children: <InputPermissionExplanationComponent />,
      onConfirm: () => BackendApiService.SystemPermission.requestInput(),
    });
}

/** The desktop asks for the password again, to remove the rule. */
function useStopInput() {
  return useMutation({
    mutationFn: () => BackendApiService.SystemPermission.stopInput(),
  });
}

/** StepinFlow's explanation first, then the request, which puts its extension in GNOME. */
function useAskWindow() {
  const { openConfirm } = useDialogStore();

  return () =>
    openConfirm("window-permission-explanation", {
      headerText: "Window control",
      confirmLabel: "Continue",
      confirmIcon: "pi pi-window-maximize",
      cancelLabel: "Not now",
      children: <WindowPermissionExplanationComponent />,
      onConfirm: () => BackendApiService.SystemPermission.requestWindow(),
    });
}

/** Removes the extension. */
function useStopWindow() {
  return useMutation({
    mutationFn: () => BackendApiService.SystemPermission.stopWindow(),
  });
}

/** Turns the desktop's accessibility on. A browser open from before shows its tabs once it is started again. */
function useRequestBrowserTabs() {
  return useMutation({
    mutationFn: () => BackendApiService.SystemPermission.requestBrowserTabs(),
  });
}

/** Turns the desktop's accessibility off, for every program. */
function useStopBrowserTabs() {
  return useMutation({
    mutationFn: () => BackendApiService.SystemPermission.stopBrowserTabs(),
  });
}

/**
 * Asks for input monitoring once a launch, after the desktop's dialog for desktop control is
 * answered, so the two never show together. Once, in the layout.
 */
function useAskAtLaunch() {
  const { data: status } = useStatus();
  const askInput = useAskInput();
  const hasAsked = useRef(false);

  useEffect(() => {
    if (hasAsked.current || !status) return;

    // A NOT_GRANTED with nothing to say is launch's request for desktop control still to come.
    const desktop = status.desktop;
    const isAnswered =
      desktop.state === PermissionStateEnum.GRANTED ||
      desktop.state === PermissionStateEnum.UNSUPPORTED ||
      (desktop.state === PermissionStateEnum.NOT_GRANTED && desktop.message !== "");
    if (!isAnswered) return;

    hasAsked.current = true;
    if (status.isAsked && status.input.state === PermissionStateEnum.NOT_GRANTED) askInput();
  }, [status, askInput]);
}

export const SystemPermissionHooks = {
  keys: systemPermissionKeys,
  useStatus,
  useEvents,
  useGranted,
  useAskAtLaunch,
  useRequestDesktop,
  useStopDesktop,
  useAskInput,
  useStopInput,
  useAskWindow,
  useStopWindow,
  useRequestBrowserTabs,
  useStopBrowserTabs,
};
