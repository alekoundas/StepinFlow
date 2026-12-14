import { useNavigate } from "react-router-dom";
import { Button } from "primereact/button";

import DisabledTooltipComponent from "@/shared/components/DisabledTooltipComponent";
import StatusPillComponent from "@/shared/components/StatusPillComponent";
import type { FlowExecutionSummaryDto } from "@/shared/models/database/flow-execution-summary-dto";
import { DayAndTime } from "@/shared/utils/day-and-time";
import HomeHeroComponent from "@/features/home/components/HomeHeroComponent";
import { SystemPermissionHooks } from "@/features/system-permission/hooks/use-system-permission";

interface Props {
  flow: FlowExecutionSummaryDto | undefined;
  isExecuting: boolean;
}

/** Execute goes to the flow's execution page and stops there: starting it is that page's button. */
export default function LastExecutedCardComponent({ flow, isExecuting }: Props) {
  const navigate = useNavigate();
  const { isGranted, reason } = SystemPermissionHooks.useGranted();

  if (!flow)
    return (
      <HomeHeroComponent
        eyebrow="Nothing executed yet"
        title="Pick a flow to execute"
      >
        <Button
          type="button"
          label="Open flows"
          icon="pi pi-sitemap"
          size="large"
          onClick={() => navigate("/flows")}
        />
      </HomeHeroComponent>
    );

  let eyebrow = <>Last executed</>;
  if (flow.lastExecutedOn) eyebrow = <>Last executed · {DayAndTime.dayAndTime(flow.lastExecutedOn)}</>;
  if (isExecuting)
    eyebrow = (
      <StatusPillComponent
        text="Executing"
        severity="running"
        pulse
      />
    );

  return (
    <HomeHeroComponent
      eyebrow={eyebrow}
      title={flow.flowName}
    >
      <DisabledTooltipComponent tooltip={isExecuting ? null : reason}>
        <Button
          type="button"
          label={isExecuting ? "View execution" : "Execute"}
          icon={isExecuting ? "pi pi-eye" : "pi pi-play"}
          size="large"
          disabled={!isExecuting && !isGranted}
          onClick={() => navigate(`/execution/${flow.flowId}`)}
        />
      </DisabledTooltipComponent>
    </HomeHeroComponent>
  );
}
