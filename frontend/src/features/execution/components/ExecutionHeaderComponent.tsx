import { memo } from "react";
import { Link } from "react-router-dom";
import { Button } from "primereact/button";

import StatusPillComponent from "@/shared/components/StatusPillComponent";
import ExecutionToolbarComponent from "@/features/execution/components/ExecutionToolbarComponent";
import ExecutedVersionComponent from "@/features/repository/components/ExecutedVersionComponent";
import { AiHooks } from "@/features/ai/hooks/use-ai";
import { AiChatHooks } from "@/features/ai/hooks/use-ai-chat";
import { useAiChatStore } from "@/features/ai/store/ai-chat-store";
import { useExecutionStore } from "@/features/execution/store/execution-store";
import { ExecutionFormat } from "@/features/execution/execution-format";
import { EngineStateEnum } from "@/shared/enums/backend/execution/engine-state-enum";
import { ExecutionStatusEnum } from "@/shared/enums/backend/execution/execution-status-enum";
import { ExecutionHistoryLevelEnum } from "@/shared/enums/backend/execution/execution-history-level-enum";
import { ExecutionStatus } from "@/shared/utils/execution-status";
import type { ExecutionDto } from "@/shared/models/database/execution-dto";
import type { StatusPillSeverity } from "@/shared/components/StatusPillComponent";

const KEEPS_TEXT: Record<ExecutionHistoryLevelEnum, string> = {
  [ExecutionHistoryLevelEnum.STEPS_AND_IMAGES]: "Keeps steps and images",
  [ExecutionHistoryLevelEnum.STEPS]: "Keeps steps only",
  [ExecutionHistoryLevelEnum.NONE]: "Keeps nothing",
};

interface Props {
  flowId: number;
  flowName: string;

  /** The execution being read. Absent while a live one is followed through the store. */
  execution?: ExecutionDto;

  /** History being read back, rather than an execution this page can drive. */
  isPastExecution: boolean;
}

/** Which execution this is and how it is going, with the debugger beside it. */
function ExecutionHeaderComponent({
  flowId,
  flowName,
  execution,
  isPastExecution,
}: Props) {
  const engineState = useExecutionStore((x) => x.engineState);
  const liveExecutionId = useExecutionStore((x) => x.executionId);
  const endedStatus = useExecutionStore((x) => x.endedStatus);
  const liveHistoryLevel = useExecutionStore((x) => x.historyLevel);

  const executionId = isPastExecution ? execution?.id : liveExecutionId;

  let pill: Pill | undefined;
  if (isPastExecution) pill = execution ? statusPill(execution.status) : undefined;
  else pill = livePill(engineState, endedStatus);

  // Before a start the dropdown says it, so only an execution under way or over.
  let keeps: ExecutionHistoryLevelEnum | undefined;
  if (isPastExecution) keeps = execution?.historyLevel;
  else if (pill) keeps = liveHistoryLevel;

  return (
    <div className="flex flex-column gap-3">
      <div className="flex flex-wrap align-items-center justify-content-between gap-3">
        <nav
          aria-label="Breadcrumb"
          className="flex align-items-center gap-2 text-sm"
          style={ExecutionFormat.MUTED}
        >
          <Link
            to="/executions"
            style={{ color: "inherit", textDecoration: "none" }}
          >
            Executions
          </Link>
          <i
            className="pi pi-angle-right text-xs"
            aria-hidden="true"
          />
          <span style={{ color: "var(--text-color)" }}>{flowName}</span>
        </nav>

        <div
          className="flex flex-wrap align-items-center gap-2 text-xs"
          style={ExecutionFormat.MUTED}
        >
          {keeps ? <span>{KEEPS_TEXT[keeps]}</span> : null}
          {execution ? (
            <ExecutedVersionComponent
              commitSha={execution.commitSha}
              hasUncommittedChanges={execution.hasUncommittedChanges}
            />
          ) : null}
        </div>
      </div>

      <div className="flex flex-wrap align-items-center justify-content-between gap-3">
        <div className="flex flex-wrap align-items-center gap-3">
          <h1 className="m-0 text-3xl font-semibold">{flowName}</h1>

          {pill ? (
            <StatusPillComponent
              text={pill.text}
              severity={pill.severity}
              pulse={pill.pulse}
            />
          ) : null}

          {executionId ? (
            <span
              className="text-sm"
              style={{ ...ExecutionFormat.MUTED, fontFamily: ExecutionFormat.MONO }}
            >
              Execution {executionId}
            </span>
          ) : null}
        </div>

        {/* A past execution has already happened. Offering to start, pause or step it is a lie. */}
        {isPastExecution ? (
          execution ? (
            <AskAiButtons execution={execution} />
          ) : null
        ) : (
          <ExecutionToolbarComponent flowId={flowId} />
        )}
      </div>
    </div>
  );
}

// Not redrawn by every batch of rows the page draws for.
export default memo(ExecutionHeaderComponent);

interface Pill {
  text: string;
  severity: StatusPillSeverity;
  pulse: boolean;
}

function statusPill(status: ExecutionStatusEnum): Pill {
  return {
    text: ExecutionStatus.executionStatusText(status),
    severity: ExecutionStatus.executionStatusSeverity(status),
    pulse: status === ExecutionStatusEnum.RUNNING,
  };
}

function livePill(
  engineState: EngineStateEnum,
  endedStatus: ExecutionStatusEnum | undefined,
): Pill | undefined {
  switch (engineState) {
    case EngineStateEnum.EXECUTING:
      return { text: "Executing", severity: "running", pulse: true };
    case EngineStateEnum.PAUSED:
      return { text: "Paused", severity: "paused", pulse: false };
    case EngineStateEnum.STOPPING:
      return { text: "Stopping", severity: "danger", pulse: false };
    default:
      return endedStatus ? statusPill(endedStatus) : undefined;
  }
}

interface AskAiButtonsProps {
  execution: ExecutionDto;
}

/**
 * Explain asks at once. Ask opens the chat and waits for the question: what this page is about
 * already goes with it.
 *
 * Explain used to be a tab holding one answer with nowhere to go. An execution raises "why", then
 * "what else could it be" and "has it always done this", and only a conversation takes those.
 */
function AskAiButtons({ execution }: AskAiButtonsProps) {
  const { data: isConfigured } = AiHooks.useAiStatus();
  const { askInNewConversation } = AiChatHooks.useAskAi();

  if (!isConfigured) return null;

  return (
    <div className="flex align-items-center gap-2">
      <Button
        label="Explain this execution"
        icon="pi pi-sparkles"
        size="small"
        onClick={() =>
          askInNewConversation("Explain this execution: what happened, and what should I change?", {
            executionId: execution.id,
            sendScreenshots: true,
          })
        }
      />
      <Button
        label="Ask about this execution"
        icon="pi pi-comments"
        size="small"
        outlined
        onClick={() => {
          // Read when clicked: subscribing would redraw this for every word of an answer.
          const { open, focusInput } = useAiChatStore.getState();

          open();
          focusInput();
        }}
      />
    </div>
  );
}
