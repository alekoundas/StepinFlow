import type { CSSProperties, ReactNode } from "react";
import { NavLink, Outlet, useLocation } from "react-router-dom";
import { ScrollPanel } from "primereact/scrollpanel";
import { Tooltip } from "primereact/tooltip";

import AutoUpdaterRailBlockComponent from "@/features/auto-updater/components/AutoUpdaterRailBlockComponent";
import WhatsNewOnStartComponent from "@/features/auto-updater/components/WhatsNewOnStartComponent";
import AiChatPanelComponent from "@/features/ai/components/AiChatPanelComponent";
import { AiChatHooks } from "@/features/ai/hooks/use-ai-chat";
import { useAiChatStore } from "@/features/ai/store/ai-chat-store";
import { AiHooks } from "@/features/ai/hooks/use-ai";
import { RepositoryHooks } from "@/features/repository/hooks/use-repository";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";
import SystemPermissionBannerComponent from "@/features/system-permission/components/SystemPermissionBannerComponent";
import { AppSettingHooks } from "@/features/settings/hooks/use-app-settings";
import { AppSettingKeyEnum } from "@/shared/enums/backend/app-setting-key-enum";
import { AiCloudProviderEnum } from "@/shared/enums/backend/ai/ai-cloud-provider-enum";

// Pages that want the width: the rail keeps only its icons there.
const NARROW_PATHS = ["/workflow/", "/execution/"];

const RAIL: CSSProperties = {
  background: "color-mix(in srgb, var(--surface-card) 55%, var(--surface-ground))",
  borderColor: "var(--surface-border)",
};

/**
 * The app around every page: the rail on the left and the page beside it. Home, then the flows,
 * sub-flows and executions you work with; Import and Ask AI sit apart, Settings at the bottom with
 * the model the AI features use always in view.
 */
export default function AppLayout() {
  const { pathname } = useLocation();
  const isAiChatOpen = useAiChatStore((state) => state.isOpen);
  const toggleAiChat = useAiChatStore((state) => state.toggle);
  RepositoryHooks.useRepositoryEvents();
  AiChatHooks.useAiChatEvents();
  SystemPermissionHooks.useEvents();
  SystemPermissionHooks.useAskAtLaunch();

  const isNarrow = NARROW_PATHS.some((x) => pathname.startsWith(x));

  return (
    <div className="flex h-screen">
      <nav
        aria-label="Main"
        className="flex flex-column flex-none gap-1 py-3 border-right-1 h-screen"
        style={{ ...RAIL, width: isNarrow ? 64 : 232, paddingInline: isNarrow ? 10 : 12 }}
      >
        <Tooltip
          target=".nav-rail-item"
          position="right"
          disabled={!isNarrow}
        />

        <LogoComponent isNarrow={isNarrow} />

        <NavItemComponent
          to="/"
          icon="home"
          label="Home"
          isNarrow={isNarrow}
        />
        <NavItemComponent
          to="/flows"
          icon="sitemap"
          label="Flows"
          isNarrow={isNarrow}
        />
        <NavItemComponent
          to="/sub-flows"
          icon="clone"
          label="Sub-flows"
          isNarrow={isNarrow}
        />
        <NavItemComponent
          to="/executions"
          icon="wave-pulse"
          label="Executions"
          isNarrow={isNarrow}
        />

        <div
          className="my-2 mx-2"
          style={{ height: 1, background: "var(--surface-border)" }}
        />

        <NavItemComponent
          to="/import"
          icon="file-import"
          label="Import"
          isNarrow={isNarrow}
        />

        <button
          type="button"
          onClick={toggleAiChat}
          className="nav-rail-item flex align-items-center gap-2 border-none border-round-lg cursor-pointer"
          style={{ ...itemStyle(isAiChatOpen, isNarrow), fontFamily: "inherit", fontSize: "inherit" }}
          aria-label={isNarrow ? "Ask AI" : undefined}
          aria-pressed={isAiChatOpen}
          data-pr-tooltip="Ask AI"
        >
          <i
            className="pi pi-sparkles"
            aria-hidden="true"
          />
          {!isNarrow && "Ask AI"}
        </button>

        <div className="flex-grow-1" />

        <AutoUpdaterRailBlockComponent isNarrow={isNarrow} />

        <NavItemComponent
          to="/settings"
          icon="sliders-h"
          label="Settings"
          isNarrow={isNarrow}
        />
        <AiModelComponent isNarrow={isNarrow} />
      </nav>

      <main className="flex flex-column flex-1 min-w-0 h-screen">
        <SystemPermissionBannerComponent />
        <ScrollPanel className="flex-1 min-h-0">
          <Outlet />
        </ScrollPanel>
      </main>

      <AiChatPanelComponent />
      <WhatsNewOnStartComponent />
    </div>
  );
}

function LogoComponent({ isNarrow }: { isNarrow: boolean }) {
  return (
    <div
      className="flex align-items-center gap-2 pb-3 px-2"
      style={{ justifyContent: isNarrow ? "center" : undefined }}
    >
      <svg
        width="24"
        height="24"
        viewBox="0 0 512 512"
        fill="var(--primary-color)"
        aria-hidden="true"
      >
        <rect
          x="32"
          y="96"
          width="192"
          height="96"
          rx="48"
        />
        <rect
          x="96"
          y="224"
          width="192"
          height="96"
          rx="48"
        />
        <path
          d="M208 400 H296 C384 400 424 356 424 296"
          fill="none"
          stroke="var(--primary-color)"
          strokeWidth="96"
          strokeLinecap="round"
        />
        <path
          transform="translate(330 14) scale(1.5)"
          d="M0 0 L0 110 L27 84 L46 128 L68 118 L50 76 L86 76 Z"
          stroke="var(--primary-color)"
          strokeWidth="12"
          strokeLinejoin="round"
        />
      </svg>
      {!isNarrow && <span className="font-semibold text-lg">StepinFlow</span>}
    </div>
  );
}

function NavItemComponent({ to, icon, label, isNarrow }: { to: string; icon: string; label: string; isNarrow: boolean }) {
  return (
    // Home is only home at "/" itself; every other path is under it.
    <NavLink
      to={to}
      end={to === "/"}
      className="nav-rail-item flex align-items-center gap-2 border-round-lg no-underline"
      style={({ isActive }) => itemStyle(isActive, isNarrow)}
      aria-label={isNarrow ? label : undefined}
      data-pr-tooltip={label}
    >
      <i
        className={`pi pi-${icon}`}
        aria-hidden="true"
      />
      {!isNarrow && label}
    </NavLink>
  );
}

// The model every AI feature uses, and where it runs; Settings is where it changes.
function AiModelComponent({ isNarrow }: { isNarrow: boolean }) {
  const { data: settings } = AppSettingHooks.useAppSettings();
  const { data: isConfigured } = AiHooks.useAiStatus();

  const settingOf = (key: AppSettingKeyEnum) => settings?.find((x) => x.key === key);
  const ollamaModel = settingOf(AppSettingKeyEnum.AI_OLLAMA_MODEL)?.value ?? "";
  const cloudModel = settingOf(AppSettingKeyEnum.AI_CLOUD_MODEL)?.value ?? "";
  const isCloud =
    (settingOf(AppSettingKeyEnum.AI_CLOUD_PROVIDER)?.value ?? AiCloudProviderEnum.NONE) !== AiCloudProviderEnum.NONE &&
    cloudModel !== "" &&
    settingOf(AppSettingKeyEnum.AI_API_KEY)?.isSet === true;

  let name = ollamaModel || "No model chosen";
  let where = "Ollama · on this machine";
  let dot = "var(--surface-400)";

  if (isCloud) name = cloudModel;
  if (isCloud) where = "OpenAI · in the cloud";
  if (isConfigured === false) name = "AI is off";
  if (isConfigured === false) where = "Needs Ollama and a model";
  if (isConfigured) dot = "var(--green-400)";

  return (
    <NavLink
      to="/settings/ai"
      className="nav-rail-item flex align-items-center gap-2 mt-2 p-2 border-1 border-round-lg no-underline"
      style={{
        borderColor: "var(--surface-border)",
        background: "var(--surface-card)",
        justifyContent: isNarrow ? "center" : undefined,
      }}
      aria-label={`${name}, ${where}`}
      data-pr-tooltip={`${name} · ${where}`}
    >
      <span
        className="flex-none border-circle"
        style={{ width: 8, height: 8, background: dot }}
      />
      {!isNarrow && (
        <span className="flex flex-column min-w-0">
          <TruncatedComponent style={{ color: "var(--text-color)" }}>{name}</TruncatedComponent>
          <TruncatedComponent style={{ color: "var(--text-color-secondary)" }}>{where}</TruncatedComponent>
        </span>
      )}
    </NavLink>
  );
}

function TruncatedComponent({ style, children }: { style: CSSProperties; children: ReactNode }) {
  return (
    <span
      className="text-xs white-space-nowrap overflow-hidden text-overflow-ellipsis"
      style={style}
    >
      {children}
    </span>
  );
}

function itemStyle(isActive: boolean, isNarrow: boolean): CSSProperties {
  let style: CSSProperties = {
    padding: "9px 10px",
    background: "transparent",
    color: "var(--text-color-secondary)",
  };

  if (isNarrow) style = { ...style, width: 44, height: 44, padding: 0, justifyContent: "center" };
  if (isActive)
    style = {
      ...style,
      background: "color-mix(in srgb, var(--text-color) 9%, transparent)",
      color: "var(--text-color)",
      fontWeight: 500,
    };

  return style;
}
